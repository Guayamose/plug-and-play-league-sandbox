"""Manual JSONL console. No action selection, reward calculation or learning."""
import argparse
import json
import sys
from client import WorkerClient


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", required=True)
    parser.add_argument("--dll", required=True)
    parser.add_argument("--config", required=True)
    parser.add_argument("--seed", type=int, default=123)
    parser.add_argument("--port", type=int, default=55201)
    parser.add_argument("--fixed-step-ms", type=float, default=50)
    parser.add_argument("--episode-max-ms", type=float, default=1800000)
    parser.add_argument("--log", required=True)
    parser.add_argument("--trace")
    parser.add_argument("--privileged-telemetry-file")
    parser.add_argument("--item-catalog")
    args = parser.parse_args()
    with WorkerClient(args.dotnet, args.dll, args.config, seed=args.seed, port=args.port,
                      fixed_step_ms=args.fixed_step_ms, episode_max_ms=args.episode_max_ms,
                      log_path=args.log, trace_path=args.trace, telemetry_path=args.privileged_telemetry_file, item_catalog=args.item_catalog) as worker:
        print(json.dumps(worker.ready))
        client_ids = [player["clientId"] for player in worker.ready["roster"]]
        print(json.dumps(worker.request("init", clientIds=client_ids)))
        print(json.dumps(worker.request("start", clientIds=client_ids)))
        print('Enter a JSON request, e.g. {"op":"step","clientIds":[0],"actions":[{"clientId":0,"type":"noop"}]}; {"op":"close"} exits.', file=sys.stderr)
        for line in sys.stdin:
            if not line.strip():
                continue
            try:
                request = json.loads(line)
                op = request.pop("op")
                if op == "close":
                    break
                print(json.dumps(worker.request(op, **request)), flush=True)
            except (ValueError, KeyError, TypeError) as error:
                print(f"Invalid manual request: {error}", file=sys.stderr)
    # Exiting/restarting this program creates a fresh OS process for a new episode.


if __name__ == "__main__":
    main()
