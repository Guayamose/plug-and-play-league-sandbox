"""Replay saved legal JSONL commands unchanged against a supplied worker build."""
import argparse
import json
import pathlib
import time
import driver as d

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--dotnet",type=pathlib.Path,required=True);p.add_argument("--dll",type=pathlib.Path,required=True);p.add_argument("--source-episode",type=pathlib.Path,required=True);p.add_argument("--output",type=pathlib.Path,required=True)
    p.add_argument("--port",type=int,default=64740);p.add_argument("--seed",type=int,default=420);p.add_argument("--timeout",type=float,default=120)
    args=p.parse_args();args.output=args.output.resolve();args.output.mkdir(parents=True,exist_ok=False)
    source=args.source_episode.resolve();commands=[json.loads(line) for line in (source/"commands.jsonl").open(encoding="utf-8")];errors=[];completed=0;status={};start=time.perf_counter()
    try:
        with d.client.WorkerClient(args.dotnet,args.dll,source/"config.json",seed=args.seed,port=args.port,timeout=args.timeout,episode_max_ms=7200000,log_path=args.output/"worker.stderr.log") as worker:
            worker.request("init",clientIds=list(range(10)));worker.request("start",clientIds=list(range(10)))
            for command in commands:
                response=worker.request(**command);status=response["status"];completed+=1
                if response["type"]=="error" or status["invalid"]:errors.append(response);break
        exit_code=worker.process.poll()
    except Exception as exc:errors.append(dict(type=type(exc).__name__,message=str(exc)));exit_code=None
    result=dict(scope="exact_legal_command_replay",passed=not errors and completed==len(commands) and exit_code==0,completedCommands=completed,totalCommands=len(commands),status=status,workerExitCode=exit_code,wallSeconds=time.perf_counter()-start,errors=errors,hashes=dict(worker=d.sha(args.dll),engine=d.sha(args.dll.parent/"GameServerLib.dll"),sourceCommands=d.sha(source/"commands.jsonl"),sourceConfig=d.sha(source/"config.json")))
    d.write(args.output/"result.json",result);print(json.dumps(result),flush=True)
    return 0 if result["passed"] else 1
if __name__=="__main__":raise SystemExit(main())
