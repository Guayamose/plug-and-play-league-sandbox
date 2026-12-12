"""Compare two prepared runtimes on identical 5v5 workloads. No learning."""
import argparse
import hashlib
import json
import math
from pathlib import Path
import statistics
import tempfile
import time

from tools.IntegratedEnvironmentTests.driver import COMPOSITIONS, Policy
from tools.TrainingEnvironment import LocalEnvironment


def record(digest, value):
    digest.update(json.dumps(value, separators=(",", ":"), allow_nan=False).encode())
    digest.update(b"\n")


def verify_action_log(path, expected):
    """Verify every ordered step without keeping a second copy of the episode."""
    actual = hashlib.sha256()
    # Text mode normalizes CRLF to the LF used by record() on all platforms.
    with path.open(encoding="utf-8") as stream:
        for line in stream:
            actual.update(line.encode("utf-8"))
    if actual.digest() != expected.digest():
        raise RuntimeError("Action log differs from submitted commands")


def step_latency_summary(steps, prefix="step"):
    """Summarize env.step wall seconds using nearest-rank percentiles.

    No interpolation: P95/P99 are observed call durations. Empty samples have
    no percentile or maximum; their count of calls at least 50 ms is zero.
    """
    ordered = sorted(steps)
    def percentile(fraction):
        return ordered[math.ceil(len(ordered) * fraction) - 1] * 1000 if ordered else None
    return {
        prefix + "P95Ms": percentile(.95),
        prefix + "P99Ms": percentile(.99),
        prefix + "MaxMs": ordered[-1] * 1000 if ordered else None,
        prefix + "AtLeast50MsCount": sum(value >= .05 for value in ordered),
    }


def measure(args, rotation, variant):
    mode = args.baseline_mode if variant == "baseline" else args.candidate_mode
    runtime = getattr(args, variant)
    blue, purple = COMPOSITIONS[rotation]
    seed = 420 + rotation
    steps = []
    decisions = []
    orders = hashlib.sha256() if mode == "actions" else None
    digest = None if getattr(args, "no_hash", False) else hashlib.sha256()
    hashing = 0.0
    # Temporary directories are private to this benchmark. Never delete or
    # truncate retained runs, and do not leave hundreds of MB per comparison.
    with tempfile.TemporaryDirectory(prefix="league-benchmark-") as root:
        start = time.perf_counter()
        decoder = getattr(args, "decoder", "stdlib")
        with LocalEnvironment(runtime_dir=runtime, trace_mode=mode, decoder=decoder, dotnet=args.dotnet,
                              pwsh=args.pwsh, run_root=root, timeout=90) as env:
            response = env.reset(seed=seed, blue_roster=blue, purple_roster=purple)
            policy = Policy(env.ready["roster"], env.catalog["itemIds"])
            initialized = time.perf_counter()
            if digest is not None:
                record(digest, response)
                hashing += time.perf_counter() - initialized
            for _ in range(args.seconds * 20 // args.ticks):
                before_decision = time.perf_counter()
                actions = [policy.next_action(o) for o in response["observations"]]
                decisions.append(time.perf_counter() - before_decision)
                if orders is not None:
                    record(orders, dict(op="step", actions=actions, ticks=args.ticks))
                before = time.perf_counter()
                response = env.step(actions, ticks=args.ticks)
                steps.append(time.perf_counter() - before)
                if digest is not None:
                    before_hash = time.perf_counter()
                    record(digest, response)
                    hashing += time.perf_counter() - before_hash
                if (response.get("ticksAdvanced") != args.ticks or response["invalid"]
                        or response["terminated"] or response["truncated"]):
                    raise RuntimeError(f"Unexpected stop in benchmark prefix: {response['status']}")
            played = time.perf_counter() - initialized - hashing
        elapsed = time.perf_counter() - start
        if env.last_returncode != 0:
            raise RuntimeError(f"Worker exited with code {env.last_returncode}")
        trace = env.run_directory / "commands-responses.jsonl"
        compact = env.run_directory / "actions.jsonl"
        if trace.exists() != (mode == "full") or compact.exists() != (mode == "actions"):
            raise RuntimeError("Unexpected trace files")
        if orders is not None:
            verify_action_log(compact, orders)
        cut = 90 * 20 // args.ticks
        return dict(variant=variant, mode=mode, decoder=decoder, rotation=rotation, seed=seed,
                    engineSha256=env.manifest["engineSha256"], workerSha256=env.manifest["workerSha256"],
                    responseSha256=digest.hexdigest() if digest is not None else None,
                    actionLogSha256=orders.hexdigest() if orders is not None else None,
                    jointSteps=len(steps), simulatedSeconds=len(steps) * args.ticks / 20,
                    playSeconds=played, hashingSeconds=hashing,
                    diagnosticDecisionSeconds=sum(decisions),
                    post90DiagnosticDecisionSeconds=sum(decisions[cut:]),
                    warnings=response["status"]["errorStats"]["warnings"],
                    startupSeconds=initialized - start, lifecycleSeconds=elapsed,
                    stepSeconds=sum(steps), simulatedSpeed=args.seconds / sum(steps),
                    stepMedianMs=statistics.median(steps)*1000,
                    post90StepSeconds=sum(steps[cut:]),
                    **step_latency_summary(steps),
                    **step_latency_summary(steps[cut:], "post90Step"),
                    traceBytes=sum(path.stat().st_size for path in (trace, compact) if path.exists()),
                    allFilesBytes=sum(p.stat().st_size for p in env.run_directory.iterdir() if p.is_file()))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for variant, default in [("baseline", "full"), ("candidate", "actions")]:
        parser.add_argument("--" + variant, type=Path, required=True)
        parser.add_argument("--" + variant + "-mode", choices=["full", "actions", "none"], default=default)
    parser.add_argument("--dotnet")
    parser.add_argument("--pwsh")
    parser.add_argument("--decoder", choices=["stdlib", "msgspec"], default="stdlib")
    parser.add_argument("--seconds", type=int, default=160)
    parser.add_argument("--ticks", type=int, choices=[1, 2, 4, 8], default=4)
    parser.add_argument("--rotations", type=int, nargs="+", choices=[0, 1, 2], default=[0, 1, 2])
    args = parser.parse_args()
    if args.seconds <= 0 or args.seconds * 20 % args.ticks:
        parser.error("Provide a positive integral number of steps")
    for rotation in args.rotations:
        pair = []
        order = ["baseline", "candidate"] if rotation % 2 == 0 else ["candidate", "baseline"]
        for variant in order:
            row = measure(args, rotation, variant)
            row.update(seconds=args.seconds, ticks=args.ticks)
            print(json.dumps(row), flush=True)
            pair.append(row["responseSha256"])
        if pair[0] != pair[1]:
            raise RuntimeError(f"Observations, actions or status diverged in rotation {rotation}")


if __name__ == "__main__":
    main()
