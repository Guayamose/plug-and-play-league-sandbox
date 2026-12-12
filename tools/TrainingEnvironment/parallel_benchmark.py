"""Measure fixed seeded workloads in separate processes. No learning.

Repeated rotations reuse their original seeds: they measure throughput and
reproducibility, not additional independent training data. Only digests and
small metrics cross process boundaries.
"""
import argparse
from concurrent.futures import FIRST_COMPLETED, ProcessPoolExecutor, wait
import hashlib
import json
from pathlib import Path
import time

from tools.TrainingEnvironment.benchmark import measure


def parse_args(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--runtime-dir", dest="candidate", type=Path, required=True)
    parser.add_argument("--dotnet")
    parser.add_argument("--pwsh")
    parser.add_argument("--decoder", choices=["stdlib", "msgspec"], default="stdlib")
    parser.add_argument("--trace-mode", dest="candidate_mode", choices=["none", "actions"], default="actions")
    parser.add_argument("--seconds", type=int, default=160)
    parser.add_argument("--ticks", type=int, choices=[1, 2, 4, 8], default=4)
    parser.add_argument("--no-hash", action="store_true",
                        help="Timing only: omit response hashing and determinism checks")
    parser.add_argument("--expect-workload-sha256", type=str.lower,
                        help="Fail if the simulated workloads differ from a previous workloadSetSha256")
    parser.add_argument("--workers", type=int, choices=range(1, 17), default=3)
    parser.add_argument("--episodes", type=int,
                        help="Total fixed-seed episodes, at least workers (default: max(3, workers))")
    args = parser.parse_args(argv)
    if args.expect_workload_sha256 is not None:
        expected = args.expect_workload_sha256
        if args.no_hash:
            parser.error("--expect-workload-sha256 requires response hashing")
        if len(expected) != 64 or any(c not in "0123456789abcdef" for c in expected):
            parser.error("--expect-workload-sha256 must have 64 hexadecimal digits")
    if args.seconds <= 0 or args.seconds * 20 % args.ticks:
        parser.error("Provide a positive integral number of steps")
    if args.episodes is None:
        args.episodes = max(3, args.workers)
    if args.episodes < args.workers:
        parser.error("--episodes must be at least --workers")
    return args


def collect(args):
    """Keep at most one outstanding episode per available process slot."""
    rows = [None] * args.episodes
    scheduled = 0
    start = time.perf_counter()
    with ProcessPoolExecutor(max_workers=args.workers) as pool:
        pending = {}
        while scheduled < args.workers:
            pending[pool.submit(measure, args, scheduled % 3, "candidate")] = scheduled
            scheduled += 1
        try:
            while pending:
                completed, _ = wait(pending, return_when=FIRST_COMPLETED)
                for job in completed:
                    index = pending.pop(job)
                    row = job.result()
                    row["episodeIndex"] = index
                    rows[index] = row
                    if scheduled < args.episodes:
                        pending[pool.submit(measure, args, scheduled % 3, "candidate")] = scheduled
                        scheduled += 1
        except BaseException:
            for job in pending:
                job.cancel()
            raise
    wall = time.perf_counter() - start
    return summarize(args, rows, wall)


def summarize(args, rows, wall):
    # Derive completed simulation from actual steps, never from requested work.
    simulated = sum(row.get("simulatedSeconds", row["jointSteps"] * args.ticks / 20)
                    for row in rows)
    workloads = {}
    for row in rows:
        key = (row["rotation"], row["seed"])
        entry = workloads.setdefault(key, dict(rotation=key[0], seed=key[1],
                                               responseSha256=row["responseSha256"], repetitions=0))
        if (not args.no_hash and entry["responseSha256"] != row["responseSha256"]):
            raise RuntimeError(f"Responses diverged for repeated rotation {key[0]}, seed {key[1]}")
        entry["repetitions"] += 1
    workload_rows = [workloads[key] for key in sorted(workloads)]
    # Ignore repetition counts so matching unique workload sets can be compared
    # across different worker/episode counts. Individual digests remain visible.
    fingerprint = [{k: row[k] for k in ("rotation", "seed", "responseSha256")}
                   for row in workload_rows]
    summary = dict(workers=args.workers, seconds=args.seconds, ticks=args.ticks,
                   elapsedSeconds=wall, simulatedSeconds=simulated,
                   aggregateSpeed=simulated / wall,
                   jointStepsPerSecond=sum(row["jointSteps"] for row in rows) / wall,
                   completedEpisodes=len(rows), distinctWorkloads=len(workloads),
                   measurementMode="timing-only" if args.no_hash else "response-hashed",
                   workloadSchedule="rotation = episodeIndex % 3; seed = 420 + rotation",
                   workloadHashes=workload_rows,
                   workloadSetSha256=None if args.no_hash else hashlib.sha256(json.dumps(
                       fingerprint, sort_keys=True, separators=(",", ":")).encode()).hexdigest(),
                   episodes=rows)
    play_seconds = sum(row.get("playSeconds", 0) for row in rows)
    if play_seconds:
        summary.update(samplingWorkerSeconds=play_seconds,
                       samplingSimulatedSecondsPerWorkerSecond=simulated / play_seconds,
                       samplingJointStepsPerWorkerSecond=sum(row["jointSteps"] for row in rows) / play_seconds)
    post90_seconds = sum(row.get("post90StepSeconds", 0) for row in rows)
    if post90_seconds:
        post90_simulated = sum(max(0, row["jointSteps"] - 90 * 20 // args.ticks)
                               * args.ticks / 20 for row in rows)
        summary.update(post90StepWorkerSeconds=post90_seconds,
                       post90SimulatedSecondsPerStepWorkerSecond=post90_simulated / post90_seconds)
    expected = args.expect_workload_sha256
    if expected is not None and summary["workloadSetSha256"] != expected:
        raise RuntimeError(f"Workload digest mismatch. Expected {expected}, "
                           f"got {summary['workloadSetSha256']}. Check seeds, rotations, ticks and responses.")
    return summary


def main(argv=None):
    print(json.dumps(collect(parse_args(argv)), indent=2))


if __name__ == "__main__":
    main()
