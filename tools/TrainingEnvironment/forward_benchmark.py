"""Optional synthetic CPU forward-pass probe; no training or action execution.

This untrained reference policy illustrates a small structured network's cost,
not a complete model or an estimate of its playing quality. All inputs are
synthetic visible-entity/actor features, generated before timing. No environment,
input preprocessing, sampling, or execution of the output logits is measured.

Run in a fresh Python process to configure BLAS before importing NumPy:
    python -m tools.TrainingEnvironment.forward_benchmark --entities 96
NumPy is optional and is imported only when running the probe, never at module
import or during --help. Use an otherwise idle machine for meaningful results.
"""
import argparse
import importlib
import json
import math
import os
import platform
import statistics
import sys
import time


BATCH_SIZE = 10
ENTITY_FEATURES = 32
ACTOR_FEATURES = 32
DEFAULT_WIDTH = 64
ACTION_LOGITS = 24
BUDGET_MS = 5.0
THREAD_VARIABLES = ("OPENBLAS_NUM_THREADS", "MKL_NUM_THREADS", "OMP_NUM_THREADS",
                    "BLIS_NUM_THREADS", "VECLIB_MAXIMUM_THREADS",
                    "NUMEXPR_NUM_THREADS")


def parse_args(argv=None):
    parser = argparse.ArgumentParser(description=__doc__,
                                     formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--width", type=int, choices=[64, 128, 256], default=64,
                        help="Shared embedding and recurrent state width (default: 64)")
    parser.add_argument("--entities", type=int, default=96,
                        help="Synthetic entity slots per actor, from 64 to 128 (default: 96)")
    parser.add_argument("--warmup", type=int, default=100,
                        help="Untimed forward passes (default: 100)")
    parser.add_argument("--repetitions", type=int, default=2000,
                        help="Individually timed forward passes (default: 2000)")
    parser.add_argument("--seed", type=int, default=420,
                        help="Seed for synthetic data and untrained weights (default: 420)")
    parser.add_argument("--blas-threads", type=int, default=1,
                        help="Requested BLAS threads, set before NumPy import (default: 1)")
    args = parser.parse_args(argv)
    if not 64 <= args.entities <= 128:
        parser.error("--entities must be between 64 and 128")
    if args.warmup < 0 or args.repetitions <= 0:
        parser.error("--warmup must be nonnegative and --repetitions must be positive")
    if args.seed < 0 or args.blas_threads <= 0:
        parser.error("--seed must be nonnegative and --blas-threads must be positive")
    return args


def configure_threads(count):
    """Set common BLAS controls before the first NumPy import in this process."""
    if "numpy" in sys.modules:
        raise RuntimeError("Run in a fresh Python process: NumPy is already imported, "
                           "so BLAS thread configuration cannot be established here.")
    for name in THREAD_VARIABLES:
        os.environ[name] = str(count)
    return {name: os.environ[name] for name in THREAD_VARIABLES}


def summarize_latency(samples_ms):
    """Median and nearest-rank tail percentiles of complete batch latencies."""
    ordered = sorted(samples_ms)
    if not ordered or any(not math.isfinite(x) or x < 0 for x in ordered):
        raise ValueError("Latency samples must be nonempty, finite and nonnegative")

    def percentile(fraction):
        return ordered[math.ceil(fraction * len(ordered)) - 1]

    p99 = percentile(.99)
    return dict(samples=len(ordered), medianMs=statistics.median(ordered),
                p95Ms=percentile(.95), p99Ms=p99, minMs=ordered[0], maxMs=ordered[-1],
                percentileMethod="nearest-rank", budgetMs=BUDGET_MS,
                atOrAboveBudgetCount=sum(x >= BUDGET_MS for x in ordered),
                p99BelowBudget=p99 < BUDGET_MS)


def shape_report(entities, width=DEFAULT_WIDTH):
    return dict(entityFeatures=[BATCH_SIZE, entities, ENTITY_FEATURES],
                visibleEntityMask=[BATCH_SIZE, entities],
                actorFeatures=[BATCH_SIZE, ACTOR_FEATURES],
                entityEmbedding=[BATCH_SIZE, entities, width],
                attentionWeights=[BATCH_SIZE, entities],
                pooledEntities=[BATCH_SIZE, width],
                recurrentInput=[BATCH_SIZE, ACTOR_FEATURES + width],
                previousMemory=[BATCH_SIZE, width],
                nextMemory=[BATCH_SIZE, width], logits=[BATCH_SIZE, ACTION_LOGITS])


class ReferencePolicy:
    """Shared entity MLP, actor-query attention, per-actor GRU, logits head.

    All parameters are shared across the ten actors. Memory rows and attention
    operations remain independent; there is no communication between actors.
    The GRU uses n=tanh(xWn + (r*h)Un), h'=(1-z)*n+z*h.
    """

    def __init__(self, np, rng, width=DEFAULT_WIDTH):
        self.width = width
        self.np = np

        def weight(inputs, outputs):
            return (rng.standard_normal((inputs, outputs), dtype=np.float32)
                    * np.float32(1 / math.sqrt(inputs)))

        self.weights = dict(
            entity1=weight(ENTITY_FEATURES, width),
            entity2=weight(width, width),
            queryActor=weight(ACTOR_FEATURES, width),
            queryMemory=weight(width, width),
            gruInput=weight(ACTOR_FEATURES + width, 3 * width),
            gruGatesMemory=weight(width, 2 * width),
            gruCandidateMemory=weight(width, width),
            head=weight(width, ACTION_LOGITS))
        self.biases = dict(entity1=np.zeros(width, dtype=np.float32),
                           entity2=np.zeros(width, dtype=np.float32),
                           gru=np.zeros(3 * width, dtype=np.float32),
                           head=np.zeros(ACTION_LOGITS, dtype=np.float32))

    def forward(self, entities, visible, actors, memory):
        width = self.width
        np, w, b = self.np, self.weights, self.biases
        # Both intermediates are local products. Reuse their storage for
        # activations and attention without mutating caller data or weights.
        hidden = entities @ w["entity1"]
        hidden += b["entity1"]
        np.maximum(hidden, np.float32(0), out=hidden)
        encoded = hidden @ w["entity2"]
        encoded += b["entity2"]
        np.maximum(encoded, np.float32(0), out=encoded)
        query = actors @ w["queryActor"] + memory @ w["queryMemory"]
        np.multiply(encoded, query[:, None, :], out=hidden)
        scores = np.sum(hidden, axis=2) * np.float32(1 / math.sqrt(width))
        scores = np.where(visible, scores, np.float32(-np.inf))
        attention = np.exp(scores - scores.max(axis=1, keepdims=True))
        attention /= attention.sum(axis=1, keepdims=True)
        np.multiply(encoded, attention[:, :, None], out=hidden)
        pooled = np.sum(hidden, axis=1)
        recurrent_input = np.concatenate((actors, pooled), axis=1)
        projected = recurrent_input @ w["gruInput"] + b["gru"]
        gate_values = projected[:, :2 * width] + memory @ w["gruGatesMemory"]
        # Clipping keeps the sigmoid numerically stable in float32.
        gates = np.float32(1) / (np.float32(1) + np.exp(-np.clip(gate_values, -30, 30)))
        update, reset = gates[:, :width], gates[:, width:]
        candidate = np.tanh(projected[:, 2 * width:] + (reset * memory) @ w["gruCandidateMemory"])
        next_memory = (np.float32(1) - update) * candidate + update * memory
        logits = next_memory @ w["head"] + b["head"]
        return logits, next_memory


def measure(args):
    thread_environment = configure_threads(args.blas_threads)
    try:
        np = importlib.import_module("numpy")
    except ImportError as exc:
        raise RuntimeError("This optional probe requires NumPy in the selected Python environment.") from exc
    rng = np.random.default_rng(args.seed)
    policy = ReferencePolicy(np, rng, args.width)
    entities = rng.standard_normal((BATCH_SIZE, args.entities, ENTITY_FEATURES), dtype=np.float32)
    actors = rng.standard_normal((BATCH_SIZE, ACTOR_FEATURES), dtype=np.float32)
    initial_memory = rng.standard_normal((BATCH_SIZE, args.width), dtype=np.float32)
    visible = rng.random((BATCH_SIZE, args.entities), dtype=np.float32) >= np.float32(.2)
    visible[:, 0] = True  # Every synthetic actor has at least one visible entity.
    memory = initial_memory.copy()
    for _ in range(args.warmup):
        _, memory = policy.forward(entities, visible, actors, memory)
    # Reset independent actor memories so warmup length does not change inputs.
    memory = initial_memory.copy()
    samples_ms = []
    for _ in range(args.repetitions):
        start = time.perf_counter_ns()
        logits, memory = policy.forward(entities, visible, actors, memory)
        elapsed = time.perf_counter_ns() - start
        samples_ms.append(elapsed / 1_000_000)
    if (logits.shape != (BATCH_SIZE, ACTION_LOGITS) or memory.shape != (BATCH_SIZE, args.width)
            or logits.dtype != np.float32 or memory.dtype != np.float32
            or not np.isfinite(logits).all() or not np.isfinite(memory).all()):
        raise RuntimeError("Reference forward pass produced invalid outputs")
    parameter_arrays = [*policy.weights.values(), *policy.biases.values()]
    return dict(
        probe="untrained-synthetic-reference-forward", device="CPU", dtype="float32",
        batchSize=BATCH_SIZE, entitySlotsPerActor=args.entities, seed=args.seed,
        warmup=args.warmup, repetitions=args.repetitions,
        width=args.width,
        model=f"Shared 32->{args.width}->{args.width} entity MLP, actor and memory attention, GRU{args.width}, 24 logits",
        syntheticVisibility="Independent 80% visible mask per actor; slot 0 always visible",
        recurrentState="Independent per actor, carried between measured forwards; reset after warmup",
        measuredScope="One complete ten-actor forward call, including NumPy allocations; no preprocessing/environment/actions",
        interpretation="Illustrative cost only; untrained reference, not a complete model or quality claim",
        shapes=shape_report(args.entities, args.width),
        parameterShapes={**{name: list(value.shape) for name, value in policy.weights.items()},
                         **{name + "Bias": list(value.shape) for name, value in policy.biases.items()}},
        parameterCount=sum(int(value.size) for value in parameter_arrays),
        requestedBlasThreads=args.blas_threads, threadEnvironment=thread_environment,
        threadControl="Environment requests set before NumPy import; actual BLAS thread count is not independently verified",
        runtime=dict(python=platform.python_version(), numpy=np.__version__, platform=platform.platform()),
        latency=summarize_latency(samples_ms),
        outputCheck=dict(logitsFinite=True, memoryFinite=True,
                         logitsSum=float(np.sum(logits, dtype=np.float64)),
                         memorySum=float(np.sum(memory, dtype=np.float64))))


def main(argv=None):
    args = parse_args(argv)
    try:
        result = measure(args)
    except RuntimeError as exc:
        raise SystemExit(str(exc)) from exc
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
