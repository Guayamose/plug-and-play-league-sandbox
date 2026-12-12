"""Time an optional untrained reference policy on ten live local actor views.

The diagnostic Policy exclusively supplies environment actions. Neural logits
are checked and discarded, never dispatched. This measures a small illustrative
public numeric encoder plus the untrained reference network, not a
training encoder or a complete playing model. No real client is used.

Example (NumPy must be available in the selected Python environment):
    python -m tools.TrainingEnvironment.live_forward_benchmark --runtime-dir RUNTIME
Use an idle machine and a fresh Python process. Thread requests precede NumPy
import. Temporary episode files, including verified action logs, are removed.
"""
import argparse
import hashlib
import importlib
import json
import math
from pathlib import Path
import platform
import statistics
import tempfile
import time

from tools.IntegratedEnvironmentTests.driver import COMPOSITIONS, Policy
from tools.TrainingEnvironment import LocalEnvironment
from tools.TrainingEnvironment.benchmark import record
from tools.TrainingEnvironment.forward_benchmark import (
    BATCH_SIZE, ACTION_LOGITS, ReferencePolicy, configure_threads, shape_report)


COMMON_FEATURES = ["position.x/15000", "position.y/15000", "direction.x",
                   "direction.y", "direction.z", "health/10000", "maxHealth/10000",
                   "mana/10000", "maxMana/10000", "level/18", "dead"]
ENTITY_FEATURES = COMMON_FEATURES + ["team/200", "targetableToObserver",
                                    "shields.universal/10000", "shields.physical/10000",
                                    "shields.magical/10000"] + ["zero"] * 16
ACTOR_FEATURES = COMMON_FEATURES + ["gameTimeMs/600000", "clientId/9"] + ["zero"] * 19


def parse_args(argv=None):
    parser = argparse.ArgumentParser(description=__doc__,
                                     formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--runtime-dir", type=Path, required=True)
    parser.add_argument("--pwsh")
    parser.add_argument("--dotnet")
    parser.add_argument("--decoder", choices=["stdlib", "msgspec"], default="stdlib")
    parser.add_argument("--width", type=int, choices=[64, 128, 256], default=64,
                        help="Shared embedding and recurrent state width (default: 64)")
    parser.add_argument("--seconds", type=int, default=160,
                        help="Simulated seconds, fixed 50 ms steps (default: 160)")
    parser.add_argument("--warmup", type=int, default=20,
                        help="Untimed reference forwards on the reset views (default: 20)")
    parser.add_argument("--blas-threads", type=int, default=1)
    parser.add_argument("--expect-response-sha256", type=str.lower,
                        help="Fail unless reset and step responses match this reference digest")
    args = parser.parse_args(argv)
    if args.seconds <= 0 or args.warmup < 0 or args.blas_threads <= 0:
        parser.error("--seconds and --blas-threads must be positive; --warmup must be nonnegative")
    expected = args.expect_response_sha256
    if expected is not None and (len(expected) != 64 or any(c not in "0123456789abcdef" for c in expected)):
        parser.error("--expect-response-sha256 must have 64 hexadecimal digits")
    return args


def common_features(unit):
    """Only fields public on visible units; deliberately ignore other state."""
    position, direction = unit["position"], unit["direction"]
    return [position["x"] / 15000, position["y"] / 15000,
            direction["x"], direction["y"], direction["z"],
            unit["health"] / 10000, unit["maxHealth"] / 10000,
            unit["mana"] / 10000, unit["maxMana"] / 10000,
            unit["level"] / 18, float(unit["dead"])]


def feature_rows(observations):
    """Keep every view separate and every visible row, in supplied order.

    Each entity set starts with a public projection of own state, followed by
    ALL visibleUnits rows (even if self appears again). This guarantees one
    unmasked row without inventing a visible unit when the list is empty.
    """
    if [view["clientId"] for view in observations] != list(range(BATCH_SIZE)):
        raise ValueError("Expected ten ordered independent actor views, clientId 0..9")
    entities, actors, counts = [], [], []
    for view in observations:
        own = common_features(view["self"])
        actors.append(own + [view["gameTimeMs"] / 600000, view["clientId"] / 9] + [0.0] * 19)
        # Materialize only the 16 populated channels. The output tensor is
        # already zero-initialized, including all unused channels and padding.
        rows = [own + [0.0] * 5]
        counts.append(len(view["visibleUnits"]))
        for unit in view["visibleUnits"]:
            shields = unit["shields"]
            extra = [unit["team"] / 200, float(unit["targetableToObserver"]),
                     shields["universal"] / 10000, shields["physical"] / 10000,
                     shields["magical"] / 10000]
            rows.append(common_features(unit) + extra)
        entities.append(rows)
    return entities, actors, counts


def featurize(np, observations):
    rows, actor_values, counts = feature_rows(observations)
    slots = max(len(values) for values in rows)
    entities = np.zeros((BATCH_SIZE, slots, 32), dtype=np.float32)
    visible = np.zeros((BATCH_SIZE, slots), dtype=np.bool_)
    for actor, values in enumerate(rows):
        entities[actor, :len(values), :16] = values
        visible[actor, :len(values)] = True
    actors = np.asarray(actor_values, dtype=np.float32)
    if not np.isfinite(entities).all() or not np.isfinite(actors).all():
        raise ValueError("Public feature fields must be finite after float32 conversion")
    return entities, visible, actors, counts


def latency_summary(samples_ms, budget_ms=None):
    ordered = sorted(samples_ms)
    def percentile(fraction):
        return ordered[math.ceil(len(ordered) * fraction) - 1] if ordered else None
    result = dict(samples=len(ordered), totalSeconds=sum(ordered) / 1000,
                  medianMs=statistics.median(ordered) if ordered else None,
                  p95Ms=percentile(.95), p99Ms=percentile(.99),
                  maxMs=ordered[-1] if ordered else None, percentileMethod="nearest-rank")
    if budget_ms is not None:
        result.update(budgetMs=budget_ms,
                      atOrAboveBudgetCount=sum(value >= budget_ms for value in ordered),
                      p99BelowBudget=percentile(.99) < budget_ms if ordered else None)
    return result


def summarize_samples(samples):
    budgets = dict(featurization=5, forward=5, featureAndForward=5,
                   diagnosticDecision=50, environmentStep=50, completeCycle=50)
    return {name: latency_summary(values, budgets[name]) for name, values in samples.items()}


def check_digest(actual, expected):
    if expected is not None and actual != expected:
        raise RuntimeError(f"Response digest mismatch: expected {expected}, got {actual}")


def measure(args):
    thread_environment = configure_threads(args.blas_threads)
    try:
        np = importlib.import_module("numpy")
    except ImportError as exc:
        raise RuntimeError("This optional probe requires NumPy in the selected Python environment.") from exc
    rng = np.random.default_rng(420)
    neural = ReferencePolicy(np, rng, args.width)
    memory = np.zeros((BATCH_SIZE, args.width), dtype=np.float32)
    samples = {name: [] for name in ("featurization", "forward", "featureAndForward",
                                     "diagnosticDecision", "environmentStep", "completeCycle")}
    slot_counts, visible_counts, orders = [], [], []
    digest, hashing_seconds = hashlib.sha256(), 0.0
    blue, purple = COMPOSITIONS[0]
    with tempfile.TemporaryDirectory(prefix="league-live-forward-") as root:
        startup_start = time.perf_counter()
        with LocalEnvironment(runtime_dir=args.runtime_dir, pwsh=args.pwsh, dotnet=args.dotnet,
                              decoder=args.decoder, trace_mode="actions", run_root=root, timeout=90) as env:
            response = env.reset(seed=420, blue_roster=blue, purple_roster=purple)
            diagnostic = Policy(env.ready["roster"], env.catalog["itemIds"])
            initial = featurize(np, response["observations"])
            warm_memory = memory.copy()
            for _ in range(args.warmup):
                _, warm_memory = neural.forward(*initial[:3], warm_memory)
            startup_seconds = time.perf_counter() - startup_start
            before_hash = time.perf_counter()
            record(digest, response)
            hashing_seconds += time.perf_counter() - before_hash
            for _ in range(args.seconds * 20):
                cycle_start = time.perf_counter_ns()
                entities, mask, actors, counts = featurize(np, response["observations"])
                features_done = time.perf_counter_ns()
                logits, memory = neural.forward(entities, mask, actors, memory)
                forward_done = time.perf_counter_ns()
                actions = [diagnostic.next_action(view) for view in response["observations"]]
                diagnostic_done = time.perf_counter_ns()
                response = env.step(actions, ticks=1)
                step_done = time.perf_counter_ns()
                samples["featurization"].append((features_done - cycle_start) / 1e6)
                samples["forward"].append((forward_done - features_done) / 1e6)
                samples["featureAndForward"].append((forward_done - cycle_start) / 1e6)
                samples["diagnosticDecision"].append((diagnostic_done - forward_done) / 1e6)
                samples["environmentStep"].append((step_done - diagnostic_done) / 1e6)
                slot_counts.append(entities.shape[1])
                visible_counts.append(counts)
                orders.append(dict(op="step", actions=actions, ticks=1))
                if (logits.shape != (BATCH_SIZE, ACTION_LOGITS) or memory.shape != (BATCH_SIZE, args.width)
                        or logits.dtype != np.float32 or memory.dtype != np.float32
                        or not np.isfinite(logits).all() or not np.isfinite(memory).all()):
                    raise RuntimeError("Invalid neural probe outputs")
                if (response.get("ticksAdvanced") != 1 or response["invalid"]
                        or response["terminated"] or response["truncated"]):
                    raise RuntimeError("Unexpected stop in diagnostic workload")
                # Direct complete-cycle duration includes validation and sample
                # bookkeeping, but stops before response hashing.
                samples["completeCycle"].append((time.perf_counter_ns() - cycle_start) / 1e6)
                before_hash = time.perf_counter()
                record(digest, response)
                hashing_seconds += time.perf_counter() - before_hash
        if env.last_returncode != 0:
            raise RuntimeError(f"Worker exited with code {env.last_returncode}")
        compact = env.run_directory / "actions.jsonl"
        if not compact.exists() or (env.run_directory / "commands-responses.jsonl").exists():
            raise RuntimeError("Unexpected action trace files")
        with compact.open(encoding="utf-8") as stream:
            if [json.loads(line) for line in stream] != orders:
                raise RuntimeError("Action log differs from diagnostic commands")
        response_digest = digest.hexdigest()
        check_digest(response_digest, args.expect_response_sha256)
        cut = 90 * 20
        return dict(
            probe="live-untrained-reference-forward", seed=420, rotation=0, ticks=1,
            decoder=args.decoder, mode="actions", batchSize=BATCH_SIZE, width=args.width,
            jointSteps=len(slot_counts), simulatedSeconds=len(slot_counts) / 20,
            engineSha256=env.manifest["engineSha256"], workerSha256=env.manifest["workerSha256"],
            responseSha256=response_digest, actionLogVerified=True,
            parameterCount=sum(int(a.size) for a in [*neural.weights.values(), *neural.biases.values()]),
            warmup=args.warmup, startupSeconds=startup_seconds, hashingSeconds=hashing_seconds,
            recurrentState="Ten independent zero-initialized memory rows, carried across measured cycles; warmup uses separate memory",
            timingScope="Sequential CPU features + neural forward + diagnostic decisions + env.step; direct wall samples; completeCycle also includes output checks and sample bookkeeping; hashing excluded",
            neuralActionsDispatched=0,
            limits="Untrained illustrative public numeric subset, not a complete observation encoder or model; neural outputs discarded; no real client",
            entityPolicy="One own public projection plus every visibleUnits row in supplied order; dynamic padding to batch maximum, no cap or truncation; own may appear twice",
            entitySlots=dict(min=min(slot_counts), max=max(slot_counts), median=statistics.median(slot_counts)),
            visibleUnitsPerActor=dict(min=min(min(row) for row in visible_counts),
                                      max=max(max(row) for row in visible_counts),
                                      totalRows=sum(sum(row) for row in visible_counts)),
            maxBatchShapes=shape_report(max(slot_counts), args.width),
            features=dict(entityChannels=ENTITY_FEATURES, actorChannels=ACTOR_FEATURES,
                          ownEntityChannels=COMMON_FEATURES + ["zero"] * 21, dtype="float32"),
            requestedBlasThreads=args.blas_threads, threadEnvironment=thread_environment,
            threadControl="Environment requests before NumPy import; actual BLAS thread count not independently verified",
            runtime=dict(python=platform.python_version(), numpy=np.__version__, platform=platform.platform()),
            firstOverruns={name: [i + 1 for i, ms in enumerate(samples[name]) if ms >= limit][:16]
                           for name, limit in (("completeCycle", 50), ("featureAndForward", 5), ("forward", 5))},
            all=summarize_samples(samples),
            post90Start="Cycles whose input observation starts at or after simulated second 90",
            post90=summarize_samples({name: values[cut:] for name, values in samples.items()}))


def main(argv=None):
    args = parse_args(argv)
    try:
        result = measure(args)
    except RuntimeError as exc:
        raise SystemExit(str(exc)) from exc
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
