"""Concurrent normal 5v5 workers: same-seed replay, isolation and real reset."""
import argparse
import json
import pathlib
import driver as d

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--dotnet",type=pathlib.Path,required=True);p.add_argument("--dll",type=pathlib.Path,required=True);p.add_argument("--output",type=pathlib.Path,required=True);p.add_argument("--catalog",type=pathlib.Path)
    p.add_argument("--port",type=int,default=64730);p.add_argument("--seed",type=int,default=420);p.add_argument("--timeout",type=float,default=120)
    args=p.parse_args();args.output=args.output.resolve();args.dll=args.dll.resolve();args.output.mkdir(parents=True,exist_ok=False)
    assert 64700<=args.port<64849
    config=args.output/"config.json";d.make_profile(0,config);checks={};details={};pids=[]
    def spawn(name,offset=0):
        return d.client.WorkerClient(args.dotnet,args.dll,config,seed=args.seed,port=args.port+offset,timeout=args.timeout,episode_max_ms=30000,item_catalog=args.catalog,log_path=args.output/f"{name}.stderr.log",trace_path=args.output/f"{name}.trace.jsonl")
    def check(name,value):checks[name]=bool(value)
    before_content=d.content_identity()
    try:
        with spawn("left") as left,spawn("right",1) as right:
            pids.extend([left.process.pid,right.process.pid]);ids=list(range(10))
            check("simultaneous_workers_distinct_os_processes",pids[0]!=pids[1])
            initial_left=left.request("init",clientIds=ids)["observations"];initial_right=right.request("init",clientIds=ids)["observations"]
            check("same_seed_initial_ten_observations_equal",initial_left==initial_right)
            left.request("start",clientIds=ids);right.request("start",clientIds=ids)
            untouched=right.request("observe",clientIds=ids)["observations"]
            upgrade=[dict(clientId=n,type="upgrade",slot=0) for n in ids]
            l=left.request("step",ticks=1,clientIds=ids,actions=upgrade)
            check("left_step_does_not_change_right_clock_or_state",untouched==right.request("observe",clientIds=ids)["observations"])
            r=right.request("step",ticks=1,clientIds=ids,actions=upgrade)
            check("same_seed_same_legal_learning_same_observations",l["observations"]==r["observations"])
            move=[dict(clientId=n,type="move",position=dict(x=3200 if n<5 else 11500,y=3200 if n<5 else 11500)) for n in ids]
            l=left.request("step",ticks=100,clientIds=ids,actions=move)
            check("right_is_still_at_50ms",right.request("observe",clientId=0)["observation"]["gameTimeMs"]==50)
            r=right.request("step",ticks=100,clientIds=ids,actions=move)
            check("same_seed_same_legal_movement_same_observations",l["observations"]==r["observations"])
            check("no_engine_error_or_invalid",all(not x["status"]["invalid"] and x["status"]["errorStats"]["errors"]==0 for x in (l,r)))
            enemy_ids={p["netId"] for p in left.ready["roster"] if p["team"]==200}
            check("fog_hides_remote_enemy_champions_at_spawn",not enemy_ids & {u["netId"] for u in initial_left[0]["visibleUnits"]})
            # A hidden-target request must leave time AND every observer unchanged.
            before=right.request("observe",clientIds=ids)["observations"]
            hidden=right.request("step",clientIds=ids,actions=[dict(clientId=0,type="attack",targetNetId=next(iter(enemy_ids)))])
            check("hidden_target_rejected_before_mutation",hidden.get("code")=="invalid_request" and before==right.request("observe",clientIds=ids)["observations"])
            left.close();check("left_close_reaped_process",left.process.poll()==0)
            after=right.request("step",ticks=1,clientIds=ids)
            check("closing_left_does_not_stop_right",after["status"]["gameTimeMs"]==5100 and not after["status"]["invalid"])
        check("right_close_reaped_process",right.process.poll()==0)
        with spawn("reset") as reset:
            pids.append(reset.process.pid);initial_reset=reset.request("init",clientIds=list(range(10)))["observations"]
            check("reset_is_a_new_os_process",reset.process.pid not in pids[:2])
            check("reset_returns_initial_clock_stats_resources_and_fog",initial_reset==initial_left)
    except Exception as exc:details["exception"]=dict(type=type(exc).__name__,message=str(exc));check("driver_completed",False)
    after_content=d.content_identity();check("content_unchanged_during_isolation_checks",before_content["sha256"]==after_content["sha256"])
    report=dict(schemaVersion=1,scope="normal_from_spawn_5v5_worker_isolation",checks=checks,passed=all(checks.values()),pids=pids,details=details,hashes=dict(worker=d.sha(args.dll),engine=d.sha(args.dll.parent/"GameServerLib.dll"),profile=d.sha(config),driver=d.sha(__file__),content=before_content["sha256"]),limitations=["Bounded concurrent-worker protocol check; not a legal complete match or numerical champion-fidelity test."])
    d.write(args.output/"summary.json",report);print(json.dumps(report),flush=True)
    return 0 if report["passed"] else 1
if __name__=="__main__":raise SystemExit(main())
