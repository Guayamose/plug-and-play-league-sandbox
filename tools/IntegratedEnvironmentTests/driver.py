"""VALIDATION ONLY: deterministic legal-action diagnostic, never a trainer/model/reward.

Each decision receives exactly one actor's fog-filtered observation. No direct
engine-state writes occur, no clock is skipped, and reset starts a new OS process.
"""
from __future__ import annotations
import argparse
import collections
import concurrent.futures
import ctypes
import hashlib
import importlib.util
import json
import math
import os
import pathlib
import queue
import subprocess
import sys
import threading
import time

HERE = pathlib.Path(__file__).resolve().parent
REPO = HERE.parent.parent
spec = importlib.util.spec_from_file_location("environment_client", HERE.parent / "EnvironmentWorker/client.py")
client = importlib.util.module_from_spec(spec)
spec.loader.exec_module(client)

COMPOSITIONS = [
    (["Garen", "Amumu", "Annie", "Ashe", "Leona"], ["Malphite", "Warwick", "Brand", "Ezreal", "Janna"]),
    (["Darius", "XinZhao", "Veigar", "Tristana", "Blitzcrank"], ["Garen", "Amumu", "Annie", "Ashe", "Leona"]),
    (["Malphite", "Warwick", "Brand", "Ezreal", "Janna"], ["Darius", "XinZhao", "Veigar", "Tristana", "Blitzcrank"]),
]
PHYSICAL = {"Garen", "Darius", "Warwick", "XinZhao", "Ezreal", "Ashe", "Tristana"}
TANK = {"Malphite", "Amumu", "Leona", "Blitzcrank"}
JUNGLE = {"Amumu", "Warwick", "XinZhao"}
SUPPORT = {"Leona", "Janna", "Blitzcrank"}
PATHS = {
    "mid": [(1500,1500),(3000,3000),(4500,4500),(6000,6000),(7450,7450),(9000,9000),(10500,10500),(12000,12000),(13400,13400)],
    "top": [(1500,1500),(1350,4000),(1250,6500),(1300,9000),(1400,11200),(3000,13300),(6500,13600),(10000,13800),(13400,13400)],
    "bot": [(1500,1500),(4000,1350),(6500,1250),(9000,1300),(11200,1400),(13300,3000),(13600,6500),(13800,10000),(13400,13400)],
}
DRAGON = {"x":9866, "y":4414}
BARON = {"x":5007, "y":10471}
# (slot, self/enemy/position, maximum diagnostic engagement distance).
CASTS = {
    "Garen": [(0,"self",300),(2,"self",325),(1,"self",600),(3,"enemy",400)],
    "Darius": [(0,"self",425),(1,"self",250),(2,"position",535),(3,"enemy",460)],
    "Malphite": [(0,"enemy",625),(2,"self",375),(1,"self",250),(3,"position",900)],
    "Amumu": [(0,"position",1000),(2,"self",350),(3,"self",500)],
    "Warwick": [(0,"enemy",400),(1,"self",500),(3,"enemy",650)],
    "XinZhao": [(0,"self",250),(1,"self",400),(2,"enemy",600),(3,"self",350)],
    "Annie": [(0,"enemy",625),(1,"position",600),(2,"self",700),(3,"position",600)],
    "Brand": [(0,"position",1000),(1,"position",850),(2,"enemy",625),(3,"enemy",650)],
    "Veigar": [(0,"position",850),(1,"position",850),(2,"position",700),(3,"enemy",650)],
    "Ezreal": [(0,"position",1100),(1,"position",900),(3,"position",1500)],
    "Ashe": [(1,"position",1000),(3,"position",1500)],
    "Tristana": [(0,"self",650),(2,"enemy",600),(3,"enemy",550)],
    "Leona": [(0,"self",250),(1,"self",450),(2,"position",800),(3,"position",1100)],
    "Janna": [(1,"enemy",600),(0,"position",800)],
    "Blitzcrank": [(0,"position",900),(2,"self",250),(1,"self",500),(3,"self",500)],
}

def sha(path):
    return hashlib.sha256(pathlib.Path(path).read_bytes()).hexdigest()

def content_identity():
    entries=[]
    for folder,dirs,files in os.walk(REPO/"Content"):
        dirs[:]=sorted(x for x in dirs if x not in {".git","bin","obj"})
        for name in sorted(files):
            path=pathlib.Path(folder)/name
            if name==".git":continue
            entries.append((path.relative_to(REPO).as_posix(),sha(path)))
    digest=hashlib.sha256(json.dumps(entries,separators=(",",":")).encode()).hexdigest()
    return dict(sha256=digest,fileCount=len(entries),entries=entries)

def verify_authoritative(path,measured):
    if not path:return None
    identity=json.loads(path.read_text(encoding="utf-8-sig"));expected={f["path"]:f["sha256"].lower() for f in identity["files"]};actual={name.removeprefix("Content/"):h for name,h in measured["entries"]}
    mismatches=sorted(name for name,h in expected.items() if actual.get(name)!=h);extra=sorted(set(actual)-set(expected))
    return dict(manifestPath=str(path.resolve()),manifestFileSha256=sha(path),fingerprintSha256=identity["fingerprintSha256"],fileCount=len(expected),matched=not mismatches and not extra and len(actual)==len(expected),mismatches=mismatches,unexpectedFiles=extra)

def write(path, obj):
    pathlib.Path(path).write_text(json.dumps(obj, indent=2, allow_nan=False), encoding="utf-8")

def dist(a,b):
    return math.hypot(a["x"]-b["x"], a["y"]-b["y"])

def point(pair):
    return dict(x=pair[0], y=pair[1])

def percentile(values,fraction):
    if not values:return None
    ordered=sorted(values);index=(len(ordered)-1)*fraction;lo=int(index);hi=min(lo+1,len(ordered)-1)
    return ordered[lo]+(ordered[hi]-ordered[lo])*(index-lo)

def make_profile(rotation, path):
    pages = json.loads((HERE.parent / "EnvironmentProfiles/loadouts-420.json").read_text(encoding="utf-8-sig"))["pages"]
    players = []
    for team, roster in zip(("BLUE","PURPLE"), COMPOSITIONS[rotation]):
        for champion in roster:
            page = "physical" if champion in PHYSICAL else "tank" if champion in TANK else "utility" if champion == "Janna" else "magic"
            summoner = "SummonerSmite" if champion in JUNGLE else "SummonerExhaust" if champion in SUPPORT else "SummonerTeleport" if champion in {"Garen","Darius","Malphite"} else "SummonerDot" if champion in {"Annie","Brand","Veigar"} else "SummonerHeal"
            players.append(dict(playerId=len(players)+1, blowfishKey="17BLOhi6KZsTtldTsizvHg==", rank="DIAMOND", name=f"Validation-{len(players)}", champion=champion, team=team, skin=0, summoner1=summoner, summoner2="SummonerFlash", ribbon=0, icon=0, **pages[page]))
    config = dict(players=players, game=dict(map=11,gameMode="CLASSIC",dataPackage="LeagueSandbox-Scripts"), gameInfo=dict(MANACOSTS_ENABLED=True, COOLDOWNS_ENABLED=True, MINION_SPAWNS_ENABLED=True, CHEATS_ENABLED=False, CONTENT_PATH=str(REPO / "Content"), IS_DAMAGE_TEXT_GLOBAL=False), forcedStart=0)
    write(path,config)
    return config

class Resources:
    """OS process CPU and working set, sampled without engine access."""
    def __init__(self, process):
        self.process = process
    def sample(self):
        if os.name != "nt":
            return dict(cpuSeconds=None, workingSetBytes=None, peakWorkingSetBytes=None)
        from ctypes import wintypes
        class Counters(ctypes.Structure):
            _fields_ = [("cb",wintypes.DWORD),("PageFaultCount",wintypes.DWORD)] + [(n,ctypes.c_size_t) for n in ("PeakWorkingSetSize","WorkingSetSize","QuotaPeakPagedPoolUsage","QuotaPagedPoolUsage","QuotaPeakNonPagedPoolUsage","QuotaNonPagedPoolUsage","PagefileUsage","PeakPagefileUsage")]
        mem = Counters(); mem.cb = ctypes.sizeof(mem)
        handle = wintypes.HANDLE(int(self.process._handle))
        ok = ctypes.windll.psapi.GetProcessMemoryInfo(handle,ctypes.byref(mem),mem.cb)
        times = [ctypes.c_ulonglong() for _ in range(4)]
        cpu_ok = ctypes.windll.kernel32.GetProcessTimes(handle,*(ctypes.byref(x) for x in times))
        return dict(cpuSeconds=(times[2].value+times[3].value)/1e7 if cpu_ok else None, workingSetBytes=mem.WorkingSetSize if ok else None, peakWorkingSetBytes=mem.PeakWorkingSetSize if ok else None)

class AuditedClient(client.WorkerClient):
    """Test adapter retaining the production client's protocol/lifecycle methods."""
    def __init__(self,args,profile,seed,port,out):
        self.timeout=args.timeout;self.responses=queue.Queue();self.sequence=0
        self.log=(out/"worker.stderr.log").open("w",encoding="utf-8")
        command=[str(args.dotnet),str(args.audit_dll),"--worker-dll",str(args.dll),"--audit",str(out/"world.readonly.jsonl"),"--config",str(profile),"--seed",str(seed),"--port",str(port),"--fixed-step-ms",str(args.fixed_step_ms),"--episode-max-ms",str(args.duration_ms)]
        if getattr(args,"audit_layout",None):command[6:6]=["--layout",str(args.audit_layout)]
        if args.catalog:command.extend(["--item-catalog",str(args.catalog)])
        self.process=subprocess.Popen(command,stdin=subprocess.PIPE,stdout=subprocess.PIPE,stderr=self.log,text=True,encoding="utf-8",bufsize=1)
        def read():
            try:
                for line in self.process.stdout:self.responses.put(json.loads(line))
            except Exception as exc:self.responses.put(exc)
            finally:self.responses.put(EOFError("Worker stdout closed"))
        self.reader=threading.Thread(target=read,daemon=True);self.reader.start()
        try:
            self.ready=self.receive()
            if self.ready.get("type")!="ready":raise RuntimeError(self.ready)
        except BaseException:self.kill();raise

class Policy:
    def __init__(self, roster, item_ids, build_plans=None):
        self.roster = {p["clientId"]:p for p in roster}
        self.item_ids = set(item_ids)
        self.bought = collections.defaultdict(set)
        self.recalling = collections.defaultdict(float)
        self.last_cast = collections.defaultdict(lambda:-1e9)
        self.cost_cache = {}
        self.recipes = {}
        self.cast_cursor = collections.defaultdict(int)
        self.camp_cursor = collections.defaultdict(int)
        self.last_order = {}
        self.last_ward = collections.defaultdict(lambda:-1e9)
        self.last_potion = collections.defaultdict(lambda:-1e9)
        plans=json.loads(build_plans.read_text(encoding="utf-8-sig"))["plans"] if build_plans else []
        self.plans={champion:plan for plan in plans for champion in plan["champions"]}
    def next_action(self,obs):
        result=self.action(obs);actor=obs["clientId"];previous=self.last_order.get(actor)
        # Legal orders persist in the engine. Avoid repeatedly recomputing the
        # same expensive navmesh path or resetting the same attack windup.
        if previous and result["type"]==previous["type"]:
            if result["type"]=="move" and obs["self"]["moveOrder"]=="MoveTo" and dist(result["position"],previous["position"])<400:
                return dict(clientId=actor,type="noop")
            if result["type"]=="attack" and result["targetNetId"]==previous["targetNetId"] and obs["self"]["moveOrder"]=="AttackTo":
                return dict(clientId=actor,type="noop")
        if result["type"]!="noop":self.last_order[actor]=result
        return result
    def recipe(self, item):
        # A diagnostic episode uses one pinned Content snapshot. Cache only
        # static recipe data. Owned components must be consumed afresh on
        # every request, including repeated ingredients in nested recipes.
        if item not in self.recipes:
            path = REPO / f"Content/LeagueSandbox-Default/Items/{item}/{item}.json"
            data = json.loads(path.read_text(encoding="utf-8-sig"))["Values"]["Data"]
            parts = (int(data.get(f"RecipeItem{i}", 0)) for i in range(1, 5))
            self.recipes[item] = int(data.get("Price", 0)), tuple(part for part in parts if part > 0)
        return self.recipes[item]

    def cost(self,item):
        if item not in self.cost_cache:
            price, components = self.recipe(item)
            self.cost_cache[item] = price + sum(self.cost(part) for part in components)
        return self.cost_cache[item]
    def purchase_cost(self,item,inventory):
        available=collections.Counter({i["itemId"]:i.get("count",1) for i in inventory})
        def remaining(id,root=False):
            if not root and available[id]>0:available[id]-=1;return 0
            price, components = self.recipe(id)
            return price + sum(remaining(part) for part in components)
        return remaining(item,True)
    def action(self,obs):
        actor=obs["clientId"]; me=obs["self"]; t=obs["gameTimeMs"]; p=self.roster[actor]; champ=p["champion"]; team=p["team"]
        action=dict(clientId=actor,type="noop")
        if me["dead"]: return action
        spells={s["slot"]:s for s in me["spells"]}
        visible=[u for u in obs["visibleUnits"] if not u["dead"] and u["netId"]!=me["netId"]]
        enemies=[u for u in visible if u["team"] not in (team,0) and u["team"] in (100,200) and u.get("targetableToObserver",True)]
        enemy_champs=[u for u in enemies if u["kind"]=="Champion"]
        if self.recalling[actor]>t: return action
        if me["skillPoints"]>0:
            for slot in (3,0,1,2):
                level=spells[slot]["level"]
                maximum = (1 if me["level"]>=6 else 0)+(1 if me["level"]>=11 else 0)+(1 if me["level"]>=16 else 0) if slot==3 else min(5,(me["level"]+1)//2)
                if level<maximum: return dict(action,type="upgrade",slot=slot)
        base=dict(x=500,y=500) if team==100 else dict(x=14300,y=14300)
        atbase=dist(me["position"],base)<1250
        owned={i["itemId"] for i in me["inventory"]}
        self.bought[actor].update(owned)
        if atbase:
            starter=1039 if champ in JUNGLE else 3302 if champ in {"Leona","Blitzcrank"} else 3303 if champ=="Janna" else 1055 if champ in PHYSICAL else 1056
            finished=[3006,3031,3046,3035,1053] if champ in {"Ashe","Tristana"} else [1001,3057,3142,3035,1053] if champ=="Ezreal" else [3111,3110,1011,1033] if champ in TANK else [3020,3089,3135,3108] if champ not in PHYSICAL else [3111,3142,3035,1053,1011]
            start=[starter,3340]
            if champ in self.plans:
                plan=self.plans[champ];start=plan["start"]
                finished=plan["counterbuilds"][0]["inventoryIds"] if team==200 and plan.get("counterbuilds") else plan["late"]
            regular=[i for i in me["inventory"] if i["slot"]<6]
            for item in start+finished:
                if item not in self.item_ids or item in self.bought[actor]:continue
                price=self.purchase_cost(item,me["inventory"])
                if me["gold"]>=price and (len(regular)<6 or item in {3340,3341,3342,3361,3362,3363,3364}):
                    return dict(action,type="buy",itemId=item)
                if item in finished and len(regular)>=6 and me["gold"]>=price:
                    expendable=next((i for i in regular if i["itemId"] in start and i["itemId"] not in finished),None)
                    if expendable:return dict(action,type="sell",slot=expendable["slot"])
            if me["health"]<me["maxHealth"]*.95 or me["maxMana"]>0 and me["mana"]<me["maxMana"]*.8: return action
        nearest_enemy=min((dist(me["position"],u["position"]) for u in enemy_champs), default=99999)
        if not atbase and (me["health"]<me["maxHealth"]*.25 or (me["gold"]>1800 and t%180000<15000)):
            if nearest_enemy>1400 and 13 in spells and spells[13]["name"]=="Recall":
                self.recalling[actor]=t+9000
                return dict(action,type="cast",slot=13,position=me["position"])
            return dict(action,type="move",position=base)
        if not atbase and me["health"]<me["maxHealth"]*.7 and t-self.last_potion[actor]>=15000:
            potion=next((i for i in me["inventory"] if i["itemId"]==2003 and i["slot"]<6),None)
            if potion and 6+potion["slot"] in spells:
                self.last_potion[actor]=t
                return dict(action,type="cast",slot=6+potion["slot"],position=me["position"])
        if not atbase and t>=120000 and t-self.last_ward[actor]>=60000 and 12 in spells and spells[12]["name"].startswith("TrinketTotem") and spells[12]["cooldownSeconds"]<=0:
            self.last_ward[actor]=t
            return dict(action,type="cast",slot=12,position=me["position"])
        # Schedule asks both sides to contest an objective after actual farming.
        objective=DRAGON if 480000<=t<660000 else BARON if 1230000<=t<1410000 else None
        monsters=[u for u in visible if u["kind"]=="Monster" and dist(me["position"],u["position"])<1250]
        smite=spells.get(4)
        if smite and "Smite" in smite["name"] and smite["cooldownSeconds"]<=0 and t-self.last_cast[actor]>=1500:
            secure=next((u for u in monsters if u["model"] in ("SRU_Dragon","SRU_Baron") and u["health"]<=max(390,350+40*me["level"]) and dist(me["position"],u["position"])<=700),None)
            if secure:
                self.last_cast[actor]=t
                return dict(action,type="cast",slot=4,position=secure["position"],targetNetId=secure["netId"])
        threats=[u for u in enemy_champs if dist(me["position"],u["position"])<850]
        candidates=threats
        if objective:
            bosses=[u for u in monsters if u["model"] in ("SRU_Dragon","SRU_Baron")]
            # Junglers work the actual objective while teammates can contest
            # opposing champions. This is a legal diagnostic script, with real
            # boss retaliation, normal resources and no artificial exposure.
            candidates=(bosses or candidates) if champ in JUNGLE else (candidates or bosses)
        elif champ in JUNGLE and t<480000:
            candidates=candidates or monsters
        else:
            lane_minions=[u for u in enemies if u["kind"]=="LaneMinion" and dist(me["position"],u["position"])<1000]
            immediate=[u for u in threats if dist(me["position"],u["position"])<max(300,me["range"]+50)]
            candidates=immediate or lane_minions or threats
            candidates=candidates or [u for u in enemies if u["kind"] in ("LaneTurret","Inhibitor","Nexus") and dist(me["position"],u["position"])<1000]
        target=min(candidates,key=lambda u:(dist(me["position"],u["position"]),u["health"],u["netId"])) if candidates else None
        if target:
            distance=dist(me["position"],target["position"])
            smite=spells.get(4)
            if target["kind"]=="Monster" and target["model"] not in ("SRU_Dragon","SRU_Baron") and distance<=700 and smite and "Smite" in smite["name"] and smite["cooldownSeconds"]<=0 and t-self.last_cast[actor]>=1500:
                self.last_cast[actor]=t
                return dict(action,type="cast",slot=4,position=target["position"],targetNetId=target["netId"])
            if t-self.last_cast[actor]>=2000:
                for item in me["inventory"]:
                    slot=6+item["slot"];spell=spells.get(slot)
                    if item["slot"]>=6 or not spell or spell["name"]=="BaseSpell" or spell["cooldownSeconds"]>0:continue
                    activate=item["itemId"]==3153 and target["kind"]=="Champion" and distance<=450 or item["itemId"]==3143 and distance<=500 or item["itemId"]==3190 and distance<=800 and me["health"]<me["maxHealth"]*.7 or item["itemId"]==3157 and me["health"]<me["maxHealth"]*.35
                    if activate:
                        self.last_cast[actor]=t;result=dict(action,type="cast",slot=slot,position=target["position"] if item["itemId"]==3153 else me["position"])
                        if item["itemId"]==3153:result["targetNetId"]=target["netId"]
                        return result
            # Retain auto-attacks between spell attempts; never overwrite every windup.
            if t-self.last_cast[actor]>=2000 and target["kind"] not in ("LaneTurret","Inhibitor","Nexus"):
                options=CASTS[champ]
                for n in range(len(options)):
                    cursor=(self.cast_cursor[actor]+n)%len(options); slot,aim,radius=options[cursor]; spell=spells[slot]
                    if spell["level"]>0 and spell["cooldownSeconds"]<=0 and distance<=radius:
                        self.cast_cursor[actor]=cursor+1; self.last_cast[actor]=t
                        result=dict(action,type="cast",slot=slot,position=me["position"] if aim=="self" else target["position"])
                        if aim=="enemy": result["targetNetId"]=target["netId"]
                        return result
            return dict(action,type="attack",targetNetId=target["netId"])
        if objective: return dict(action,type="move",position=objective)
        if champ in JUNGLE and t<480000:
            camps=[(3871,7901),(3780,6444),(6707,5521),(7862,4111),(8532,2738),(2091,8428)] if team==100 else [(10932,6991),(11008,8387),(8000,9500),(7000,10800),(6547,12156),(12704,6444)]
            index=self.camp_cursor[actor]%len(camps); destination=point(camps[index])
            if t>120000 and dist(me["position"],destination)<250 and not monsters:
                self.camp_cursor[actor]+=1; destination=point(camps[self.camp_cursor[actor]%len(camps)])
            return dict(action,type="move",position=destination)
        role=actor%5
        # Both teams act throughout. After laning blue groups mid and purple split
        # pushes side lanes; this deliberate diagnostic asymmetry can end matches.
        lane="mid" if team==100 and t>=660000 else "top" if role==0 else "bot" if role in (3,4) else "mid"
        path=PATHS[lane] if team==100 else list(reversed(PATHS[lane]))
        nearest=min(range(len(path)),key=lambda i:dist(me["position"],point(path[i])))
        destination=point(path[min(nearest+1,len(path)-1)])
        allies=[u for u in visible if u["team"]==team and u["kind"]=="LaneMinion" and dist(u["position"],me["position"])<2000]
        # Follow a real allied wave when it is present, keeping structures exposed
        # only by ordinary map dependencies and combat.
        if allies:
            front=max(allies,key=lambda u:u["position"]["x"]+u["position"]["y"] if team==100 else -u["position"]["x"]-u["position"]["y"])
            if dist(front["position"],me["position"])>600: destination=front["position"]
        return dict(action,type="move",position=destination)

class Evidence:
    def __init__(self):
        self.initial=None; self.previous={}; self.first={}; self.events=[]; self.observed=set(); self.objectives={}; self.structures={}; self.combat_batches=0; self.fog_violations=[]
    def consume(self,response,actions):
        views=response.get("observations",[]); t=response["status"]["gameTimeMs"]
        if self.initial is None: self.initial=views
        for obs in views:
            actor=obs["clientId"]; me=obs["self"]; prev=self.previous.get(actor); self.previous[actor]=me
            if actor not in self.first:self.first[actor]=me
            if prev:
                changed={k:me[k] for k in ("level","experience","gold","dead","skillPoints") if me[k]!=prev[k]}
                inventory=me["inventory"]!=prev["inventory"]
                if inventory: changed["inventory"]=me["inventory"]
                if me["counters"]!=prev["counters"]:changed["counters"]=me["counters"]
                if changed:self.events.append(dict(t=t,actor=actor,changes=changed))
                if me["level"]>prev["level"]:self.observed.add("level_up")
                if me["experience"]>prev["experience"]:self.observed.add("earned_xp")
                if sum(s["level"] for s in me["spells"] if s["slot"]<4)>sum(s["level"] for s in prev["spells"] if s["slot"]<4):self.observed.add("legal_spell_allocation")
                # The engine's MinionsKilled counter INCLUDES neutral kills.
                # Subtract them; a jungle clear must never stand in for laning.
                if me["counters"]["minionsKilled"]-me["counters"]["neutralMinionsKilled"]>prev["counters"]["minionsKilled"]-prev["counters"]["neutralMinionsKilled"]:self.observed.add("lane_last_hits")
                if me["counters"]["neutralMinionsKilled"]>prev["counters"]["neutralMinionsKilled"]:self.observed.add("neutral_last_hits")
                if me["gold"]>prev["gold"]+1 and (me["counters"]["minionsKilled"]>prev["counters"]["minionsKilled"] or me["counters"]["kills"]>prev["counters"]["kills"]):self.observed.add("earned_combat_gold")
                if me["dead"] and not prev["dead"]:self.observed.add("champion_death")
                if not me["dead"] and prev["dead"]:self.observed.add("timed_respawn")
                if inventory and me["gold"]<prev["gold"]:self.observed.add("legal_purchase_effect")
                if me["counters"]["kills"]>prev["counters"]["kills"]:self.observed.add("champion_kill")
            team=obs["roster"][actor]["team"]
            for unit in obs["visibleUnits"]:
                if unit["model"] in ("SRU_Dragon","SRU_Baron"):
                    record=self.objectives.setdefault(str(unit["netId"]),dict(model=unit["model"],firstSeen=t,minimumHealth=unit["health"],maximumHealth=unit["maxHealth"],deadObserved=False,contestedObserved=False))
                    record["minimumHealth"]=min(record["minimumHealth"],unit["health"]); record["deadObserved"] |= unit["dead"]
                    nearby=[u for u in obs["visibleUnits"] if u["kind"]=="Champion" and not u["dead"] and dist(u["position"],unit["position"])<1600]
                    record["contestedObserved"] |= {100,200}<={u["team"] for u in nearby} and unit["health"]<unit["maxHealth"]
                if unit["kind"] in ("LaneTurret","Inhibitor","Nexus"):
                    record=self.structures.setdefault(str(unit["netId"]),dict(kind=unit["kind"],team=unit["team"],minimumHealth=unit["health"],maximumHealth=unit["maxHealth"],deadObserved=False))
                    record["minimumHealth"]=min(record["minimumHealth"],unit["health"]);record["deadObserved"] |= unit["dead"]
        for action in actions:
            if "targetNetId" in action:
                actor=action["clientId"]; obs=next(v for v in views if v["clientId"]==actor)
                # Actions used the PREVIOUS observation; validity is authoritatively
                # enforced by the worker before dispatch, not rechecked after ticks.
        return views
    def report(self,status):
        required={name:name in self.observed for name in ("lane_last_hits","earned_xp","earned_combat_gold","level_up","legal_spell_allocation","legal_purchase_effect","champion_death","timed_respawn","champion_kill","neutral_last_hits")}
        required.update(real_objective_combat=any(v["minimumHealth"]<v["maximumHealth"] for v in self.objectives.values()),contested_objective=any(v["contestedObserved"] for v in self.objectives.values()),objective_kill=any(v["deadObserved"] for v in self.objectives.values()),structure_destruction=any(v["deadObserved"] for v in self.structures.values()),legal_nexus_destruction=any(v["kind"]=="Nexus" and v["deadObserved"] for v in self.structures.values()),authoritative_victory_terminal=bool(status.get("terminated") and status.get("winner") is not None))
        return dict(requiredCoverage=required,fullMatchAccepted=all(required.values()),observedFeatures=sorted(self.observed),objectives=self.objectives,structures=self.structures,finalActors=self.previous)

def read_audit(path,evidence):
    """Consume privileged read-only data ONLY after the worker has been reaped."""
    errors=[];snapshots=0;deaths={};buffs=collections.Counter();last_health={};contested_fights=0;contested_pvp=0;nexus_states={};resolved_events=0;resolved_pvp=0;resolved_pvp_samples=[]
    if not path.exists():return dict(enabled=False)
    for line in path.open(encoding="utf-8"):
        row=json.loads(line)
        if "auditError" in row:errors.append(row["auditError"]);continue
        if row.get("kind")=="resolved_damage":
            resolved_events+=1
            if row.get("championVsChampion") and row.get("healthDamage",0)+row.get("absorbedDamage",0)>0 and any(b["health"]<b["maxHealth"] and b["attackerDistance"]<=1600 and b["targetDistance"]<=1600 for b in row.get("nearbyBosses",[])):
                resolved_pvp+=1
                if len(resolved_pvp_samples)<20:resolved_pvp_samples.append(row)
            continue
        snapshots+=1;t=row["gameTimeMs"];units=row["units"]
        for nexus in (u for u in units if u["kind"]=="Nexus" and u["dead"] and u["netId"] not in nexus_states):
            same_team=[u for u in units if u["team"]==nexus["team"]]
            nexus_states[nexus["netId"]]=dict(inhibitorStillDestroyedAtNexusDeath=any(u["kind"]=="Inhibitor" and u["dead"] for u in same_team),bothNexusTurretsDeadAtNexusDeath=sum(u.get("turretType")=="NEXUS_TURRET" and u["dead"] for u in same_team)>=2)
        for u in units:
            key=str(u["netId"])
            for buff in u.get("buffs") or []:buffs[buff["name"]]+=1
            if u["dead"] and key not in deaths:deaths[key]=dict(netId=u["netId"],kind=u["kind"],model=u["model"],team=u["team"],turretType=u.get("turretType"),timeMs=t)
            if u["model"] in ("SRU_Dragon","SRU_Baron"):
                record=evidence.objectives.setdefault(key,dict(model=u["model"],firstSeen=t,minimumHealth=u["health"],maximumHealth=u["maxHealth"],deadObserved=False,contestedObserved=False))
                record["minimumHealth"]=min(record["minimumHealth"],u["health"]);record["deadObserved"] |= u["dead"]
                nearby=[c for c in units if c["kind"]=="Champion" and not c["dead"] and dist(c["position"],u["position"])<1600]
                contested={100,200}<={c["team"] for c in nearby} and u["health"]<u["maxHealth"] and not u["dead"]
                record["contestedObserved"] |= contested
                if contested and any(c["netId"] in last_health and c["health"]<last_health[c["netId"]] for c in nearby):contested_fights+=1
                if contested:
                    damaged={c["netId"]:c for c in nearby if c["netId"] in last_health and c["health"]<last_health[c["netId"]]}
                    if any(c.get("targetNetId") in damaged and damaged[c["targetNetId"]]["team"]!=c["team"] for c in nearby):contested_pvp+=1
            if u["kind"] in ("LaneTurret","Inhibitor","Nexus"):
                record=evidence.structures.setdefault(key,dict(kind=u["kind"],team=u["team"],minimumHealth=u["health"],maximumHealth=u["maxHealth"],deadObserved=False))
                record["minimumHealth"]=min(record["minimumHealth"],u["health"]);record["deadObserved"] |= u["dead"]
        # Compare every champion with the PRIOR snapshot. Updating inside the
        # unit loop would compare a boss's nearby champions with this same tick.
        last_health={u["netId"]:u["health"] for u in units}
    death_list=list(deaths.values());dependencies=[]
    for nexus in (v for v in death_list if v["kind"]=="Nexus"):
        before=[v for v in death_list if v["team"]==nexus["team"] and v["timeMs"]<=nexus["timeMs"]]
        dependencies.append(dict(team=nexus["team"],nexusDeathMs=nexus["timeMs"],inhibitorDestroyedBefore=any(v["kind"]=="Inhibitor" for v in before),nexusTurretsDestroyedBefore=sum(v["turretType"]=="NEXUS_TURRET" for v in before)>=2,**nexus_states.get(nexus["netId"],{})))
    return dict(enabled=True,privileged=True,usedForDecisions=False,snapshots=snapshots,errors=errors,deaths=death_list,observedBuffSampleCounts=dict(buffs),nearbyChampionHealthLossProxySamples=contested_fights,contestedPvpTargetAndDamageProxySamples=contested_pvp,resolvedDamageEvents=resolved_events,resolvedPvpNearDamagedBossEvents=resolved_pvp,resolvedPvpNearDamagedBossSamples=resolved_pvp_samples,nexusDependencies=dependencies)

def run_episode(args,rotation,seed,name,port):
    out=args.output/name;out.mkdir(parents=True,exist_ok=False)
    before_content=content_identity();write(out/"content-before.json",before_content)
    authoritative_before=verify_authoritative(args.authoritative_content_manifest,before_content)
    if authoritative_before and not authoritative_before["matched"]:raise AssertionError("Content does not match the authoritative frozen identity before episode")
    (out/"driver.source.py").write_bytes(pathlib.Path(__file__).read_bytes())
    profile=out/"config.json"; config=make_profile(rotation,profile)
    evidence=Evidence();requests=collections.Counter();accepted=collections.Counter();changes=collections.Counter(); digest=hashlib.sha256(); errors=[];samples=[];step_latencies=[];steps=0;ticks=0
    started=time.perf_counter();status={};pid=None
    hashes={"worker":sha(args.dll),"engine":sha(args.dll.parent/"GameServerLib.dll"),"profile":sha(profile),"driver":sha(__file__),"catalog":sha(args.catalog) if args.catalog else None,"loadouts":sha(HERE.parent/"EnvironmentProfiles/loadouts-420.json")}
    assert hashes["worker"]==args.expected_worker_sha256.lower(),"Worker changed before episode"
    assert hashes["engine"]==args.expected_engine_sha256.lower(),"Engine changed before episode"
    purchase_catalog=args.purchase_catalog or args.catalog
    hashes["purchaseCatalog"]=sha(purchase_catalog) if purchase_catalog else None
    hashes["buildPlans"]=sha(args.build_plans) if args.build_plans else None
    item_ids=json.loads(purchase_catalog.read_text(encoding="utf-8-sig"))["itemIds"] if purchase_catalog else [int(p.name) for p in (REPO/"Content/LeagueSandbox-Default/Items").iterdir() if p.name.isdigit()]
    with (out/"commands.jsonl").open("w",encoding="utf-8") as commands,(out/"checkpoints.jsonl").open("w",encoding="utf-8") as checkpoints,(out/"action-context.jsonl").open("w",encoding="utf-8") as context:
        try:
            instance=AuditedClient(args,profile,seed,port,out) if args.audit_dll else client.WorkerClient(args.dotnet,args.dll,profile,seed=seed,port=port,fixed_step_ms=args.fixed_step_ms,episode_max_ms=args.duration_ms,timeout=args.timeout,log_path=out/"worker.stderr.log",item_catalog=args.catalog)
            with instance as worker:
                pid=worker.process.pid;monitor=Resources(worker.process)
                ready=worker.ready;write(out/"ready.json",ready)
                roster=ready["roster"]; policy=Policy(roster,item_ids,args.build_plans)
                response=worker.request("init",clientIds=list(range(10)));views=evidence.consume(response,[])
                worker.request("start",clientIds=list(range(10)))
                while True:
                    actions=[policy.next_action(obs) for obs in views]
                    for a in actions:
                        if "targetNetId" in a:
                            prior=next(o for o in views if o["clientId"]==a["clientId"])
                            assert a["targetNetId"] in {u["netId"] for u in prior["visibleUnits"]},"Driver used hidden target"
                    command=dict(op="step",ticks=args.decision_ms//args.fixed_step_ms,clientIds=list(range(10)),actions=actions)
                    action_context=[]
                    for a in actions:
                        own=next(v for v in views if v["clientId"]==a["clientId"])
                        if a["type"] in ("upgrade","cast"):
                            spell=next((s for s in own["self"]["spells"] if s["slot"]==a["slot"]),None)
                            action_context.append(dict(clientId=a["clientId"],type=a["type"],level=own["self"]["level"],skillPoints=own["self"]["skillPoints"],spell=spell))
                        if "targetNetId" in a:
                            target=next(u for u in own["visibleUnits"] if u["netId"]==a["targetNetId"])
                            action_context.append(dict(clientId=a["clientId"],target={k:target[k] for k in ("netId","model","kind","team","position","health")}))
                    context.write(json.dumps(dict(commandSequence=steps+1,gameTimeMs=views[0]["gameTimeMs"],actions=action_context),separators=(",",":"))+"\n")
                    commands.write(json.dumps(command,separators=(",",":"))+"\n")
                    step_started=time.perf_counter();response=worker.request(**command);step_latencies.append(time.perf_counter()-step_started)
                    steps+=1;ticks+=response.get("ticksAdvanced",0);status=response["status"]
                    if response["type"]=="error":errors.append(response);break
                    if abs(status["gameTimeMs"]-ticks*args.fixed_step_ms)>.01:raise AssertionError("Worker clock differs from continuous fixed tick count")
                    for observation in response["observations"]:
                        state=observation["self"]
                        if observation["gameTimeMs"]!=status["gameTimeMs"]:raise AssertionError("Actor observation clock differs")
                        if state["gold"]<-.01 or state["mana"]<-.01 or not 1<=state["level"]<=18:raise AssertionError("Invalid normal resource/level state")
                    for a in response["actions"]:
                        requests[a["type"]]+=1; accepted[a["type"]]+=int(a["handlerAccepted"]);changes[a["type"]]+=int(a["immediateStateChanged"])
                    views=evidence.consume(response,actions)
                    canonical=json.dumps(response,sort_keys=True,separators=(",",":"));digest.update(canonical.encode())
                    if steps%30==0 or status["terminated"] or status["truncated"] or status["invalid"]:
                        sample=dict(gameTimeMs=status["gameTimeMs"],wallSeconds=time.perf_counter()-started,**monitor.sample());samples.append(sample)
                        checkpoints.write(json.dumps(dict(status=status,resources=sample,responseDigest=digest.hexdigest(),actors=[dict(clientId=v["clientId"],**v["self"]) for v in views]),separators=(",",":"))+"\n");checkpoints.flush()
                    if status["terminated"] or status["truncated"] or status["invalid"]:break
                    if args.stop_file and args.stop_file.exists():
                        errors.append(dict(code="diagnostic_cancelled",message="External stop marker requested clean diagnostic shutdown; no victory claimed."));break
                    if time.perf_counter()-started>args.wall_limit_seconds:
                        errors.append(dict(code="validation_wall_limit",message="Continuous legal episode stopped at diagnostic wall budget; no victory claimed."));break
                last_sample=monitor.sample()
                if status.get("terminated"):
                    after=worker.request("step",clientIds=list(range(10)));write(out/"post-terminal.json",after)
                    if after.get("code")!="invalid_request":errors.append(dict(code="terminal_step_not_rejected"))
            exit_code=worker.process.poll()
        except Exception as exc:
            errors.append(dict(code="driver_exception",type=type(exc).__name__,message=str(exc)));exit_code=None;last_sample={}
    wall=time.perf_counter()-started
    audit=read_audit(out/"world.readonly.jsonl",evidence)
    after_content=content_identity();write(out/"content-after.json",{k:v for k,v in after_content.items() if k!="entries"})
    content_stable=before_content["sha256"]==after_content["sha256"]
    authoritative_after=verify_authoritative(args.authoritative_content_manifest,after_content)
    if authoritative_after and not authoritative_after["matched"]:errors.append(dict(code="authoritative_content_changed",details=authoritative_after))
    if audit.get("errors"):errors.append(dict(code="readonly_audit_errors",count=len(audit["errors"])))
    report=dict(schemaVersion=1,mode="diagnostic",scope="normal_from_spawn_continuous_legal_5v5",seed=seed,rotation=rotation,port=port,pid=pid,hashes=hashes,startedFromNormalSpawn=True,continuousLegalActions=True,statOrHealthEdits=False,directDeathCalls=False,timerSkips=False,artificialObjectiveExposure=False,privilegedStateUsedForDecisions=False,roster=[p["champion"] for p in config["players"]],status=status,workerExitCode=exit_code,errors=errors,validRun=not errors and not status.get("invalid",True) and exit_code==0,steps=steps,ticks=ticks,actions=dict(requests),handlerAccepted=dict(accepted),immediateStateChanges=dict(changes),responseDigest=digest.hexdigest(),audit=audit,performance=dict(wallSeconds=wall,simulatedSeconds=status.get("gameTimeMs",0)/1000,ticksPerWallSecond=ticks/wall,simulatedSecondsPerWallSecond=status.get("gameTimeMs",0)/1000/wall,cpuSeconds=last_sample.get("cpuSeconds"),peakWorkingSetBytes=last_sample.get("peakWorkingSetBytes"),samples=samples),**evidence.report(status))
    report.update(episode=name,resultPath=str(out/"result.json"),contentStableDuringEpisode=content_stable,authoritativeContentBefore=authoritative_before,authoritativeContentAfter=authoritative_after,contentBefore={k:v for k,v in before_content.items() if k!="entries"},contentAfter={k:v for k,v in after_content.items() if k!="entries"})
    report["requiredCoverage"]["structure_dependencies_before_nexus"]=any(v["inhibitorDestroyedBefore"] and v["nexusTurretsDestroyedBefore"] and v.get("inhibitorStillDestroyedAtNexusDeath") and v.get("bothNexusTurretsDeadAtNexusDeath") for v in audit.get("nexusDependencies",[]))
    report["requiredCoverage"]["contested_objective_fight"]=audit.get("resolvedPvpNearDamagedBossEvents",0)>0
    report["fullMatchAccepted"]=all(report["requiredCoverage"].values()) and report["validRun"] and content_stable
    report["legalNexusVictoryObserved"]=report["validRun"] and all(report["requiredCoverage"][k] for k in ("legal_nexus_destruction","authoritative_victory_terminal","structure_dependencies_before_nexus"))
    report["frozenLegalMatchAccepted"]=report["legalNexusVictoryObserved"] and content_stable
    report["performance"].update(fixedStepMs=args.fixed_step_ms,decisionPeriodMs=args.decision_ms,workingSetBytesEarly=samples[0].get("workingSetBytes") if samples else None,workingSetBytesLate=last_sample.get("workingSetBytes"),stepRequestLatencySeconds=dict(count=len(step_latencies),p50=percentile(step_latencies,.5),p95=percentile(step_latencies,.95),p99=percentile(step_latencies,.99),minimum=min(step_latencies) if step_latencies else None,maximum=max(step_latencies) if step_latencies else None,definition="Actual synchronous JSONL step request wall time: IPC, legal actions, configured simulation ticks, audit, fog-filtered observations and response parsing. Excludes policy decision time. Not model inference latency."))
    write(out/"step-latencies-seconds.json",step_latencies)
    write(out/"events.json",evidence.events);write(out/"result.json",report)
    print(json.dumps(dict(episode=name,validRun=report["validRun"],fullMatchAccepted=report["fullMatchAccepted"],gameTimeMs=status.get("gameTimeMs"),wallSeconds=wall,coverage=report["requiredCoverage"],errors=errors)),flush=True)
    return report

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet",type=pathlib.Path,required=True);parser.add_argument("--dll",type=pathlib.Path,required=True);parser.add_argument("--output",type=pathlib.Path,required=True);parser.add_argument("--catalog",type=pathlib.Path);parser.add_argument("--purchase-catalog",type=pathlib.Path,help="Restrict diagnostic purchases locally; does not assert runtime catalog acceptance.");parser.add_argument("--audit-dll",type=pathlib.Path);parser.add_argument("--build-plans",type=pathlib.Path,default=HERE.parent/"SharedContentTests/supported-builds-420-v2.json")
    parser.add_argument("--seed",type=int,default=420);parser.add_argument("--port",type=int,default=64700);parser.add_argument("--rotations",type=int,nargs="+",default=[0,1,2]);parser.add_argument("--repeats",type=int,default=1);parser.add_argument("--workers",type=int,default=1)
    parser.add_argument("--fixed-step-ms",type=int,default=50);parser.add_argument("--decision-ms",type=int,default=500);parser.add_argument("--duration-ms",type=int,default=2400000);parser.add_argument("--timeout",type=float,default=120);parser.add_argument("--wall-limit-seconds",type=float,default=900)
    parser.add_argument("--require-full-match",action="store_true",help="Nonzero exit if ANY required coverage gate is absent; truncation never counts as victory.")
    parser.add_argument("--expected-worker-sha256");parser.add_argument("--expected-engine-sha256")
    parser.add_argument("--stop-file",type=pathlib.Path,help="Cleanly stop/reap diagnostic workers if this marker appears; never counts as victory.")
    parser.add_argument("--authoritative-content-manifest",type=pathlib.Path)
    args=parser.parse_args();args.output=args.output.resolve();args.dll=args.dll.resolve()
    if args.catalog:args.catalog=args.catalog.resolve()
    args.expected_worker_sha256=args.expected_worker_sha256 or sha(args.dll)
    args.expected_engine_sha256=args.expected_engine_sha256 or sha(args.dll.parent/"GameServerLib.dll")
    assert 64700<=args.port<=64849 and args.port+args.workers-1<=64849
    assert args.workers>0 and args.repeats>0 and all(r in range(3) for r in args.rotations)
    assert 1<=args.fixed_step_ms<=250 and args.decision_ms%args.fixed_step_ms==0 and 1<=args.decision_ms//args.fixed_step_ms<=200
    assert args.duration_ms%args.fixed_step_ms==0
    args.output.mkdir(parents=True,exist_ok=False)
    jobs=[(r,k,f"rotation-{r}-repeat-{k}") for r in args.rotations for k in range(args.repeats)]
    # A worker slot owns its port for the whole queue. No two live episodes share
    # a port. WorkerClient reset/close reaps every old OS process.
    results=[]
    def run_slot(slot):
        return [run_episode(args,r,args.seed,name,args.port+slot) for r,k,name in jobs[slot::args.workers]]
    with concurrent.futures.ThreadPoolExecutor(max_workers=args.workers) as pool:
        for batch in pool.map(run_slot,range(args.workers)):results.extend(batch)
    results.sort(key=lambda r:(r["rotation"],r["pid"] or 0))
    repeats=[]
    for rotation in args.rotations:
        runs=[r for r in results if r["rotation"]==rotation]
        repeats.append(dict(rotation=rotation,processesDistinct=len({r["pid"] for r in runs})==len(runs),sameSeedActionObservationDigest=len({r["responseDigest"] for r in runs})==1,repeats=len(runs)))
    summary=dict(schemaVersion=1,mode="diagnostic",allRunsValid=all(r["validRun"] for r in results),allFullMatchesAccepted=all(r["fullMatchAccepted"] for r in results),repeatChecks=repeats,allFifteenOnBothSides=all({c for r in results for c in r["roster"][side:side+5]}==set(sum(COMPOSITIONS[0],[])+sum(COMPOSITIONS[1],[])+sum(COMPOSITIONS[2],[])) for side in (0,5)),episodes=[dict(rotation=r["rotation"],pid=r["pid"],validRun=r["validRun"],fullMatchAccepted=r["fullMatchAccepted"],requiredCoverage=r["requiredCoverage"],performance=r["performance"]) for r in results],limitations=["Deterministic diagnostic action driver; no trainer, model, reward, or claim of competitive policy quality.","Observed effects and coverage gates do not establish independently historical numerical fidelity.","No generic buff/cast-windup observation exists; dedicated interaction probes are separate evidence.","Structure deaths and objective kills must be directly observed; disappearance alone never counts as death.","Content can be concurrently edited in exploratory runs; freeze/hash a final content capsule before accepting final evidence."])
    write(args.output/"summary.json",summary)
    return 0 if summary["allRunsValid"] and (not args.require_full_match or summary["allFullMatchesAccepted"]) else 1

if __name__=="__main__":sys.exit(main())
