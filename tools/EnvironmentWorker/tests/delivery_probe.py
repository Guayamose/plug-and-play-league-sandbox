"""Bounded real-process check of a supplied delivery profile and accepted catalog."""
import argparse
import hashlib
import json
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
from client import WorkerClient


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("dotnet", "dll", "config", "item-catalog", "output"):
        parser.add_argument("--" + name, required=True)
    parser.add_argument("--port", type=int, default=62304)
    args = parser.parse_args()
    out = pathlib.Path(args.output).resolve()
    out.mkdir(parents=True, exist_ok=True)
    catalog_path = pathlib.Path(args.item_catalog).resolve()
    catalog = json.loads(catalog_path.read_text(encoding="utf-8-sig"))
    expected_hash = hashlib.sha256(catalog_path.read_bytes()).hexdigest()
    checks, replay, pids = {}, [], []

    def check(name, passed):
        checks[name] = bool(passed)
        if not passed:
            raise AssertionError(name)

    try:
        for run in range(2):
            with WorkerClient(args.dotnet, args.dll, args.config, seed=420, port=args.port,
                              log_path=out / f"delivery-{run}.stderr.log", trace_path=out / f"delivery-{run}.trace.jsonl",
                              item_catalog=catalog_path, timeout=90) as worker:
                pids.append(worker.process.pid)
                metadata = worker.ready["itemCatalog"]
                check(f"exact_catalog_bytes_{run}", metadata["sha256"].lower() == expected_hash)
                check(f"exact_accepted_membership_{run}", metadata["itemIds"] == sorted(catalog["itemIds"]))
                check(f"strict_engine_contract_{run}", metadata["constraintsEnforced"] and metadata["inventoryConstraintContract"] == "map11-shop-4.20-v1")
                if catalog["revision"] >= 2:
                    check(f"runtime_identity_verified_before_ready_{run}", metadata["runtimeIdentityVerified"])
                    check(f"accepted_engine_identity_{run}", metadata["engineSha256"].lower() == catalog["validation"]["engineSha256"].lower())
                    check(f"accepted_content_identity_{run}", metadata["contentIdentity"]["fingerprintSha256"] == catalog["validation"]["contentIdentity"]["fingerprintSha256"])
                roster = worker.ready["roster"]
                check(f"ten_real_actors_5v5_{run}", len(roster) == 10 and sum(p["team"] == 100 for p in roster) == 5)
                ids = [p["clientId"] for p in roster]
                initial = worker.request("init", clientIds=ids)
                started = worker.request("start", clientIds=ids)
                step = worker.request("step", clientIds=ids, ticks=2,
                                      actions=[dict(clientId=n, type="buy", itemId=1001) for n in ids])
                check(f"all_actors_receive_same_tick_{run}", len(step["observations"]) == 10 and all(v["gameTimeMs"] == 100 for v in step["observations"]))
                check(f"all_actors_real_shop_action_{run}", all(any(i["itemId"] == 1001 for i in v["self"]["inventory"]) for v in step["observations"]))
                check(f"all_views_preserve_spawn_fog_{run}", all(not ({u["netId"] for u in v["visibleUnits"]} &
                      {p["netId"] for p in roster if p["team"] != roster[v["clientId"]]["team"]}) for v in step["observations"]))
                check(f"no_engine_errors_{run}", not step["status"]["invalid"] and step["status"]["errorStats"]["errors"] == 0)
                replay.append([initial["observations"], started["observations"], step["observations"]])
            check(f"clean_exit_{run}", worker.process.returncode == 0)
        check("reset_is_a_new_process", pids[0] != pids[1])
        check("same_profile_seed_actions_same_all_actor_observations", replay[0] == replay[1])
    except BaseException as exc:
        checks["failure"] = repr(exc)
        raise
    finally:
        (out / "delivery-result.json").write_text(json.dumps(dict(checks=checks, catalogSha256=expected_hash,
            catalogVersion=catalog["catalogVersion"], revision=catalog["revision"], itemCount=len(catalog["itemIds"]),
            configSha256=hashlib.sha256(pathlib.Path(args.config).read_bytes()).hexdigest(),
            limitation="Bounded 100ms real-worker replay; not a legal complete match or independent certification of every catalog item."), indent=2), encoding="utf-8")
    print(json.dumps(checks, indent=2))


if __name__ == "__main__":
    main()
