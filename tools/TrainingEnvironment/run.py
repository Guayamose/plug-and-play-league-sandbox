"""Headless smoke example. No policy, reward, GUI or training dependency."""
import argparse
import json
import pathlib
import sys

if __package__ in (None, ""):
    sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[2]))
from tools.TrainingEnvironment import DEFAULT_EPISODE_MAX_MS, LocalEnvironment


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--runtime-dir", required=True)
    parser.add_argument("--dotnet")
    parser.add_argument("--pwsh")
    parser.add_argument("--decoder", choices=["stdlib", "msgspec"], default="stdlib")
    parser.add_argument("--run-root")
    parser.add_argument("--seed", type=int, default=420)
    parser.add_argument("--episode-max-ms", type=int, default=DEFAULT_EPISODE_MAX_MS)
    parser.add_argument("--steps", type=int, default=10)
    parser.add_argument("--ticks", type=int, default=1)
    parser.add_argument("--trace-mode", choices=["full", "actions", "none"], default="full")
    parser.add_argument("--observer-ids", nargs="+", type=int, choices=range(10))
    args = parser.parse_args()
    if args.steps < 0:
        parser.error("--steps must be nonnegative")
    if not 1 <= args.ticks <= 200:
        parser.error("--ticks must be in 1..200")
    with LocalEnvironment(runtime_dir=args.runtime_dir, dotnet=args.dotnet, pwsh=args.pwsh,
                          run_root=args.run_root, episode_max_ms=args.episode_max_ms,
                          trace_mode=args.trace_mode, observer_ids=args.observer_ids, decoder=args.decoder) as env:
        response = env.reset(seed=args.seed)
        pid = env.pid
        count = 0
        for _ in range(args.steps):
            if any(response[flag] for flag in ("terminated", "truncated", "invalid")):
                break
            response = env.step([dict(clientId=n, type="noop") for n in range(10)], ticks=args.ticks)
            count += 1
            if response["type"] == "error":
                break
        summary = dict(pid=pid, runDirectory=str(env.run_directory), steps=count,
                       traceMode=env.trace_mode, observerIds=env.observer_ids,
                       actorViews=len(response.get("observations", [])), status=response["status"],
                       episodeMaxMs=env.episode_max_ms, contentValidated=env.ready.get("contentValidated"),
                       runtimeIdentityVerified=env.ready["itemCatalog"]["runtimeIdentityVerified"])
    summary["processClosed"] = env.pid is None
    print(json.dumps(summary, indent=2, allow_nan=False))
    return 1 if response["invalid"] or response["type"] == "error" else 0


if __name__ == "__main__":
    raise SystemExit(main())
