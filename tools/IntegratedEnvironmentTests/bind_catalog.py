"""Post-hoc bind raw-mode legal runs to an accepted catalog without claiming a whitelist."""
import argparse
import collections
import json
import pathlib
import driver as d

def load(path):return json.loads(path.read_text(encoding="utf-8-sig"))
def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--catalog",type=pathlib.Path,required=True);p.add_argument("--corpus",type=pathlib.Path,required=True);p.add_argument("--prefix",type=pathlib.Path,required=True);p.add_argument("--output",type=pathlib.Path,required=True);args=p.parse_args()
    if args.output.exists():raise FileExistsError(args.output)
    catalog=load(args.catalog);assert catalog["status"]=="accepted" and catalog["revision"]==2 and len(catalog["itemIds"])==74
    allowed=set(catalog["itemIds"]);item_cache={};episodes=[]
    def item_data(id):
        if id not in item_cache:item_cache[id]=load(d.REPO/f"Content/LeagueSandbox-Default/Items/{id}/{id}.json")["Values"]["Data"]
        return item_cache[id]
    def group(id):
        item=item_data(id);g=str(item.get("ItemGroup",""));cat=load(d.REPO/f"Content/LeagueSandbox-Default/Items/{id}/{id}.json")["Values"].get("Categories",{})
        return "Boots" if str(cat.get("Boots",0)) in ("1","True") or g.lower().startswith("boots") else g if g.lower() in ("goldbase","jungleitems","relicbase") else None
    for folder in (args.corpus,args.prefix):
        for resultpath in sorted(folder.glob("rotation-*/result.json")):
            episode=resultpath.parent;run=load(resultpath);config=load(episode/"config.json");violations=[];buy_ids=[];observed_ids=set();snapshots=0;levels=collections.defaultdict(lambda:1)
            def validate_inventory(actor,t,inventory):
                nonlocal snapshots
                snapshots+=1;slots=[i["slot"] for i in inventory]
                if len(slots)!=len(set(slots)) or any(s<0 or s>6 for s in slots) or sum(s<6 for s in slots)>6:violations.append(dict(actor=actor,timeMs=t,code="slot_constraints"))
                exclusive=collections.Counter();counts=collections.Counter()
                for owned in inventory:
                    id=owned["itemId"];observed_ids.add(id);data=item_data(id);kind=group(id);count=owned["count"];counts[id]+=count
                    if id not in allowed:violations.append(dict(actor=actor,timeMs=t,code="unsupported_inventory_id",itemId=id))
                    if count<=0:violations.append(dict(actor=actor,timeMs=t,code="invalid_stack",itemId=id))
                    if (owned["slot"]==6)!=(str(data.get("ItemGroup","")).lower()=="relicbase"):violations.append(dict(actor=actor,timeMs=t,code="trinket_slot",itemId=id))
                    if kind:exclusive[kind.lower()]+=count
                    if levels[actor]<int(data.get("RequiredLevel",1)):violations.append(dict(actor=actor,timeMs=t,code="required_level",itemId=id))
                    required=str(data.get("RequiredSpellName",""))
                    if required and required not in (config["players"][actor]["summoner1"],config["players"][actor]["summoner2"]):violations.append(dict(actor=actor,timeMs=t,code="required_summoner",itemId=id))
                if any(n>1 for n in exclusive.values()):violations.append(dict(actor=actor,timeMs=t,code="exclusive_item_group",groups=dict(exclusive)))
                for id,count in counts.items():
                    limit=max(1,int(item_data(id).get("MaxStack",1)))
                    if count>limit:violations.append(dict(actor=actor,timeMs=t,code="stack_carry_limit",itemId=id,count=count,limit=limit))
            for line in (episode/"commands.jsonl").open(encoding="utf-8"):
                for action in json.loads(line)["actions"]:
                    if action["type"]=="buy":buy_ids.append(action["itemId"])
            for event in load(episode/"events.json"):
                actor=event["actor"];changes=event["changes"];levels[actor]=changes.get("level",levels[actor])
                if changes.get("gold",0)<-.01:violations.append(dict(actor=actor,timeMs=event["t"],code="negative_gold"))
                if "inventory" in changes:validate_inventory(actor,event["t"],changes["inventory"])
            for line in (episode/"checkpoints.jsonl").open(encoding="utf-8"):
                row=json.loads(line)
                for actor in row["actors"]:
                    levels[actor["clientId"]]=actor["level"];validate_inventory(actor["clientId"],row["status"]["gameTimeMs"],actor["inventory"])
            unsupported=sorted(set(buy_ids)-allowed);plan_match=run["hashes"]["buildPlans"]==catalog["validation"]["buildPlanSha256"]
            episodes.append(dict(resultPath=str(resultpath.resolve()),workerItemCatalogArgument=None,workerWhitelistActive=False,mode="raw worker with local candidate purchase-plan restriction",requestedBuyCount=len(buy_ids),requestedBuyIds=sorted(set(buy_ids)),observedInventoryIds=sorted(observed_ids),allRequestedBuyIdsAllowed=not unsupported,unsupportedRequestedIds=unsupported,recordedInventoriesChecked=snapshots,recordedInventoryConstraintsPassed=not violations,violations=violations,buildPlanSha256=run["hashes"]["buildPlans"],buildPlanMatchesAcceptedCatalog=plan_match,passed=not unsupported and not violations and plan_match))
    report=dict(schemaVersion=1,kind="post-hoc accepted74 binding for raw-mode diagnostic gameplay",catalogPath=str(args.catalog.resolve()),catalogSha256=d.sha(args.catalog),catalogRevision=2,itemCount=74,workerWhitelistWasActive=False,acceptedCatalogBuildPlanSha256=catalog["validation"]["buildPlanSha256"],episodes=episodes,passed=bool(episodes) and all(e["passed"] for e in episodes),note="This verifies actual requested purchase IDs and recorded inventories against final accepted catalog bytes. It does not retroactively activate a runtime whitelist; strict enforcement is covered by the separate launcher/worker acceptance.")
    d.write(args.output,report);print(json.dumps(dict(output=str(args.output),passed=report["passed"],episodes=len(episodes),catalogSha256=report["catalogSha256"],violations=sum(len(e["violations"]) for e in episodes))),flush=True)
    return 0 if report["passed"] else 1
if __name__=="__main__":raise SystemExit(main())
