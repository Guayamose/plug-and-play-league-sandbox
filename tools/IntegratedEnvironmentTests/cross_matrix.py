"""Small seeded interaction corpus. Diagnostic ONLY; never full-match evidence.

One explicit initial-placement fixture is allowed before start. Stats, health,
gold, XP, cooldowns and ranks retain normal values. Every subsequent action goes
through the worker's ordinary handlers and every timer advances at 50 ms.
"""
import argparse
import json
import pathlib
import types
import driver as d

def action(actor,kind,**fields):return dict(clientId=actor,type=kind,**fields)
def cast(actor,slot,target=None):return action(actor,"cast",slot=slot,**({"targetActor":target} if target is not None else {}))

GAREN={"x":7450,"y":7450}
CASES={
    "leona_stun_control":dict(layout={0:GAREN,9:{"x":7610,"y":7450}},schedule={0:[action(9,"upgrade",slot=0)],100:[cast(9,0)],150:[action(9,"attack",targetActor=0)],850:[action(9,"stop")]},duration=2500),
    "garen_courage_tenacity":dict(layout={0:GAREN,9:{"x":7610,"y":7450}},schedule={0:[action(0,"upgrade",slot=1),action(9,"upgrade",slot=0)],50:[cast(0,1)],100:[cast(9,0)],150:[action(9,"attack",targetActor=0)],850:[action(9,"stop")]},duration=2500),
    "annie_damage_control":dict(layout={0:GAREN,4:{"x":7250,"y":7450},7:{"x":7900,"y":7450},3:{"x":7300,"y":7250}},schedule={0:[action(4,"upgrade",slot=2),action(7,"upgrade",slot=0)],300:[cast(7,0,0)]},duration=2500),
    "janna_shield_absorption":dict(layout={0:GAREN,4:{"x":7250,"y":7450},7:{"x":7900,"y":7450},3:{"x":7300,"y":7250}},schedule={0:[action(4,"upgrade",slot=2),action(7,"upgrade",slot=0)],100:[cast(4,2,0)],300:[cast(7,0,0)]},duration=2500),
    "summoner_heal_after_damage":dict(layout={0:GAREN,4:{"x":7250,"y":7450},7:{"x":7900,"y":7450},3:{"x":7300,"y":7250}},schedule={0:[action(7,"upgrade",slot=0)],300:[cast(7,0,0)],1300:[cast(3,4)]},duration=2500),
    "darius_attack_control":dict(overrides={0:"Darius",5:"Garen"},layout={0:GAREN,5:{"x":7610,"y":7450}},schedule={0:[action(0,"upgrade",slot=1)],150:[action(0,"attack",targetActor=5)],850:[action(0,"stop")]},duration=2500),
    "darius_on_hit":dict(overrides={0:"Darius",5:"Garen"},layout={0:GAREN,5:{"x":7610,"y":7450}},schedule={0:[action(0,"upgrade",slot=1)],100:[cast(0,1)],150:[action(0,"attack",targetActor=5)],850:[action(0,"stop")]},duration=2500),
    "xin_dash_into_janna_tornado":dict(layout={0:GAREN,4:{"x":7650,"y":7450},6:{"x":7950,"y":7450}},schedule={0:[action(4,"upgrade",slot=0),action(6,"upgrade",slot=2)],100:[cast(4,0,6)],200:[cast(4,0,6)],250:[cast(6,2,0)]},duration=2000),
}

def run_case(args,name,case,port):
    out=args.output/name;out.mkdir()
    cfg=d.make_profile(0,out/"config.json")
    overrides={2:"Brand",4:"Janna",6:"XinZhao",7:"Annie",9:"Leona",**case.get("overrides",{})}
    pages=json.loads((d.HERE.parent/"EnvironmentProfiles/loadouts-420.json").read_text(encoding="utf-8-sig"))["pages"]
    for actor,champion in overrides.items():
        page="physical" if champion in d.PHYSICAL else "tank" if champion in d.TANK else "utility" if champion=="Janna" else "magic"
        cfg["players"][actor].update(champion=champion,**pages[page])
    d.write(out/"config.json",cfg);d.write(out/"layout.json",case["layout"])
    local=types.SimpleNamespace(**vars(args));local.audit_layout=out/"layout.json";local.fixed_step_ms=50;local.duration_ms=case["duration"]
    responses=[];errors=[];pids=[]
    try:
        with d.AuditedClient(local,out/"config.json",args.seed,port,out) as worker:
            pids.append(worker.process.pid)
            roster=worker.ready["roster"];ids=list(range(10));response=worker.request("init",clientIds=ids);views=response["observations"]
            worker.request("start",clientIds=ids)
            for t in range(0,case["duration"],50):
                actions=[]
                for planned in case["schedule"].get(t,[]):
                    item=dict(planned);actor=item["clientId"];own=next(v for v in views if v["clientId"]==actor)
                    if "targetActor" in item:
                        target=item.pop("targetActor");target_id=roster[target]["netId"]
                        unit=next((u for u in own["visibleUnits"] if u["netId"]==target_id),None)
                        if unit is None:raise AssertionError(f"Scheduled target {target} hidden from actor {actor} at {t}")
                        if item["type"]=="attack" or item.get("slot") not in (0,) or actor!=4:item["targetNetId"]=target_id
                        if item["type"]=="cast":item["position"]=unit["position"]
                    elif item["type"]=="cast":item["position"]=own["self"]["position"]
                    actions.append(item)
                response=worker.request("step",ticks=1,clientIds=ids,actions=actions);responses.append(response)
                if response["type"]=="error" or response["status"]["invalid"]:errors.append(response);break
                views=response["observations"]
            code=worker.process.poll()
        code=worker.process.poll()
    except Exception as exc:errors.append(dict(type=type(exc).__name__,message=str(exc)));code=None
    rows=[]
    if (out/"world.readonly.jsonl").exists():
        for line in (out/"world.readonly.jsonl").open(encoding="utf-8"):
            row=json.loads(line)
            if "auditError" in row:errors.append(row)
            elif row.get("kind")!="resolved_damage":rows.append(row)
    d.write(out/"responses.json",responses)
    report=dict(schemaVersion=1,mode="seeded_initial_placement_diagnostic",startedFromNormalSpawn=False,onlyFixtureMutation="Once-only champion positions before start, validated against actual terrain/radius.",normalStatsHealthGoldXpCooldownsAndRanks=True,allActionsViaNormalHandlers=True,continuous50MsTicks=True,errors=errors,validRun=not errors and code==0,workerExitCode=code,pids=pids,hashes=dict(worker=d.sha(args.dll),engine=d.sha(args.dll.parent/"GameServerLib.dll"),profile=d.sha(out/"config.json"),layout=d.sha(out/"layout.json"),driver=d.sha(__file__)),rows=rows)
    d.write(out/"result.json",{k:v for k,v in report.items() if k!="rows"})
    print(json.dumps(dict(case=name,validRun=report["validRun"],errors=errors)),flush=True)
    return report,responses

def unit_samples(report,actor=0):
    # NetIDs are returned explicitly by each response. They are never guessed.
    rows=report[0]["rows"];responses=report[1]
    if not responses:return []
    net=responses[0].get("observations",[])[actor]["self"]["netId"]
    return [(r["gameTimeMs"],u) for r in rows for u in r["units"] if u["netId"]==net]
def health_loss(report,actor=0):
    values=[u["health"] for t,u in unit_samples(report,actor)]
    return max(values)-min(values) if values else 0
def buff_durations(report,name,actor=0):
    return [b["duration"] for t,u in unit_samples(report,actor) for b in u["buffs"] if b["name"]==name]

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--dotnet",type=pathlib.Path,required=True);p.add_argument("--dll",type=pathlib.Path,required=True);p.add_argument("--audit-dll",type=pathlib.Path,required=True);p.add_argument("--output",type=pathlib.Path,required=True);p.add_argument("--catalog",type=pathlib.Path)
    p.add_argument("--port",type=int,default=64720);p.add_argument("--seed",type=int,default=420);p.add_argument("--timeout",type=float,default=120)
    args=p.parse_args();args.output=args.output.resolve();args.dll=args.dll.resolve();args.audit_dll=args.audit_dll.resolve()
    assert 64700<=args.port<=64849
    args.output.mkdir(parents=True,exist_ok=False)
    results={name:run_case(args,name,case,args.port) for name,case in CASES.items()}
    checks={"all_seeded_runs_valid":all(r[0]["validRun"] for r in results.values())}
    control=buff_durations(results["leona_stun_control"],"LeonaDaybreakStun");protected=buff_durations(results["garen_courage_tenacity"],"LeonaDaybreakStun")
    checks["leona_q_reaches_real_autoattack_stun"]=bool(control)
    checks["garen_w_reduces_same_leona_stun_duration_30percent"]=bool(control and protected and abs(max(protected)/max(control)-.7)<.015)
    checks["janna_shield_reduces_actual_annie_q_health_loss"]=health_loss(results["annie_damage_control"])>1 and health_loss(results["janna_shield_absorption"])<health_loss(results["annie_damage_control"])-1
    heals=unit_samples(results["summoner_heal_after_damage"])
    checks["summoner_heal_restores_real_lost_health"]=bool(heals and max((u["health"] for t,u in heals if t>=1400),default=0)>min((u["health"] for t,u in heals if 600<=t<=1300),default=1e9)+5)
    checks["darius_w_increases_real_autoattack_damage"]=health_loss(results["darius_on_hit"],5)>health_loss(results["darius_attack_control"],5)+5
    xin=unit_samples(results["xin_dash_into_janna_tornado"],6)
    knocked=[(t,u) for t,u in xin if any(b["name"]=="JannaHowlingGaleKnockup" for b in u["buffs"])]
    first_knockup=min((t for t,u in knocked),default=1e9)
    checks["xin_e_real_forced_movement_observed"]=any(u["forcedMovementActive"] and t<first_knockup and d.dist(u["position"],{"x":7950,"y":7450})>20 for t,u in xin)
    checks["janna_tornado_hits_dashing_xin"]=bool(knocked)
    checks["dash_interrupted_before_arrival_damage"]=bool(knocked and not knocked[0][1]["forcedMovementActive"] and d.dist(knocked[0][1]["position"],GAREN)>250 and not any(b["name"]=="XinEDebuff" for t,u in unit_samples(results["xin_dash_into_janna_tornado"],0) for b in u["buffs"]))
    summary=dict(schemaVersion=1,scope="targeted_seeded_interactions_not_full_matches",checks=checks,passed=all(checks.values()),measurements=dict(leonaStunDurations=sorted(set(control)),garenProtectedStunDurations=sorted(set(protected)),unshieldedHealthLoss=health_loss(results["annie_damage_control"]),shieldedHealthLoss=health_loss(results["janna_shield_absorption"]),dariusNormalAttackHealthLoss=health_loss(results["darius_attack_control"],5),dariusEmpoweredAttackHealthLoss=health_loss(results["darius_on_hit"],5),xinDashAndInterrupt=[dict(timeMs=t,position=u["position"],forcedMovementActive=u["forcedMovementActive"],knockedUp=any(b["name"]=="JannaHowlingGaleKnockup" for b in u["buffs"])) for t,u in xin if 250<=t<=450]),limitations=["Initial placement is an explicit scenario fixture; this is not a match from spawn.","No stat, health, gold, level, rank, cooldown or timer writes; all actions use normal handlers.","Level-one champion interactions only. Finished-item on-hit, Mercury composition, terrain collision and full-match outcomes require separate evidence."])
    d.write(args.output/"summary.json",summary);print(json.dumps(summary),flush=True)
    return 0 if summary["passed"] else 1
if __name__=="__main__":raise SystemExit(main())
