"""Collect independent episodes in separate processes, returning only digests and metrics."""
import argparse
from concurrent.futures import ProcessPoolExecutor
import json
from pathlib import Path
import time

from tools.TrainingEnvironment.benchmark import measure


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--runtime-dir", dest="candidate", type=Path, required=True)
    parser.add_argument("--dotnet")
    parser.add_argument("--pwsh")
    parser.add_argument("--trace-mode", dest="candidate_mode", choices=["none", "actions"], default="actions")
    parser.add_argument("--seconds", type=int, default=160)
    parser.add_argument("--ticks", type=int, choices=[1, 2, 4, 8], default=4)
    parser.add_argument("--workers", type=int, choices=range(1, 4), default=3)
    args = parser.parse_args()
    if args.seconds <= 0 or args.seconds * 20 % args.ticks:
        parser.error("Provide a positive integral number of steps")
    start = time.perf_counter()
    with ProcessPoolExecutor(max_workers=args.workers) as pool:
        jobs = [pool.submit(measure, args, rotation, "candidate") for rotation in range(3)]
        rows = [job.result() for job in jobs]
    wall = time.perf_counter() - start
    print(json.dumps(dict(workers=args.workers, seconds=args.seconds, ticks=args.ticks,
                          elapsedSeconds=wall, aggregateSpeed=len(rows)*args.seconds/wall,
                          jointStepsPerSecond=sum(row["jointSteps"] for row in rows)/wall,
                          episodes=rows), indent=2))


if __name__ == "__main__":
    main()
