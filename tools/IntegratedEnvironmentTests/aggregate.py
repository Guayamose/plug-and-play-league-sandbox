"""Seal corpus-level evidence; never infer a win or damage from a proxy."""
import argparse
import json
import pathlib
import re
import driver as d

def load(path):return json.loads(path.read_text(encoding="utf-8-sig"))
def artifact(path):return dict(path=str(path.resolve()),sha256=d.sha(path),bytes=path.stat().st_size)
def warning_classes(path):
    groups={};unknown=[]
    for line in path.read_text(encoding="utf-8",errors="replace").splitlines():
        if not line.startswith("WARN:"):continue
        if "CharScripts.CharScriptSRUAP_Turret_" in line:kind="optional_turret_character_script"
        elif "Could not find script: AIScripts." in line and not line.split("AIScripts.",1)[1].strip():kind="empty_optional_ai_script"
        elif re.search(r"ItemPassives\.ItemID_150[0-4](\s|$)",line):kind="native_turret_item_without_optional_passive_script"
        else:kind="other_warning";unknown.append(line)
        groups[kind]=groups.get(kind,0)+1
    return dict(emittedWarningClasses=groups,otherEmittedWarnings=sorted(set(unknown)),scope="Only emitted bounded diagnostics are classified; total/suppressed warning counters are preserved separately. No stubs or suppression changes were introduced.")
def prefix_check(full,prefix):
    def rows(path):return {r["status"]["gameTimeMs"]:r["responseDigest"] for r in (json.loads(line) for line in path.open(encoding="utf-8"))}
    left=rows(full/"rotation-0-repeat-0/checkpoints.jsonl");right=rows(prefix/"rotation-0-repeat-0/checkpoints.jsonl")
    common=sorted(set(left)&set(right)-{600000})
    return dict(checkedTimesMs=common,throughGameTimeMs=max(common,default=0),allPrefixResponseDigestsEqual=bool(common) and all(left[t]==right[t] for t in common),note="Response hashes include all prior actions/observations/status. Exclude the prefix run's final truncation response, which legitimately differs from the longer episode.")

def main():
    p=argparse.ArgumentParser(description=__doc__)
    for name in ("corpus","prefix","matrix","isolation","output","content-manifest"):p.add_argument("--"+name,type=pathlib.Path,required=True)
    args=p.parse_args();args.output=args.output.resolve()
    if args.output.exists():raise FileExistsError("Use a new immutable aggregate output directory")
    paths=sorted(args.corpus.glob("rotation-*/result.json"));runs=[load(path) for path in paths]
    if len(runs)!=3:raise AssertionError("Final aggregation requires all three episode reports, including honestly stopped/truncated ones")
    prefix=load(args.prefix/"rotation-0-repeat-0/result.json");matrix=load(args.matrix/"summary.json");isolation=load(args.isolation/"summary.json");identity=load(args.content_manifest)
    def engine_integrity(run):
        status=run["status"];stats=status["errorStats"]
        return not status["invalid"] and stats["errors"]==0 and stats["exceptions"]==0 and run["workerExitCode"]==0 and all(e.get("code") in ("diagnostic_cancelled","validation_wall_limit") for e in run["errors"])
    def bound(run):
        before=run.get("authoritativeContentBefore") or {};after=run.get("authoritativeContentAfter") or {}
        return run["contentStableDuringEpisode"] and before.get("matched") and after.get("matched") and before.get("fingerprintSha256")==identity["fingerprintSha256"]==after.get("fingerprintSha256") and before.get("fileCount")==identity["fileCount"]==after.get("fileCount")
    expected=set(sum((a+b for a,b in d.COMPOSITIONS),[]));covered=[{champ for run in runs for champ in run["roster"][side:side+5]} for side in (0,5)]
    coverage={key:any(run["requiredCoverage"].get(key,False) for run in runs if engine_integrity(run)) for key in runs[0]["requiredCoverage"]}
    seeded=prefix_check(args.corpus,args.prefix)
    core_hashes={r["hashes"]["engine"] for r in runs+[prefix]};worker_hashes={r["hashes"]["worker"] for r in runs+[prefix]}
    checks=dict(all_three_rosters_exercised=len(runs)==3,all_fifteen_on_each_side=all(s==expected for s in covered),all_episode_engines_valid=all(engine_integrity(run) for run in runs),all_6304_authoritative_files_bound_before_and_after=all(bound(run) for run in runs+[prefix]),one_runtime_and_core=len(core_hashes)==len(worker_hashes)==1 and isolation["hashes"]["worker"] in worker_hashes and isolation["hashes"]["engine"] in core_hashes,at_least_one_frozen_legal_nexus_victory=any(run["frozenLegalMatchAccepted"] for run in runs),actual_objective_kill=coverage["objective_kill"],actual_resolved_pvp_damage_near_damaged_live_objective=any(run["audit"].get("resolvedPvpNearDamagedBossEvents",0)>0 for run in runs),all_required_features_across_corpus=all(coverage.values()),no_direct_deaths_stats_health_gold_xp_or_timer_writes=all(run["startedFromNormalSpawn"] and run["continuousLegalActions"] and not any(run[k] for k in ("statOrHealthEdits","directDeathCalls","timerSkips","artificialObjectiveExposure","privilegedStateUsedForDecisions")) for run in runs),normal_fog_only_policy_inputs=all(not run["privilegedStateUsedForDecisions"] for run in runs),same_seed_prefix_585_seconds=prefix["validRun"] and bound(prefix) and seeded["throughGameTimeMs"]>=585000 and seeded["allPrefixResponseDigestsEqual"],reset_and_worker_isolation=isolation["passed"],targeted_seeded_interactions=matrix["passed"])
    args.output.mkdir(parents=True)
    episodes=[];latencies=[]
    for path,run in zip(paths,runs):
        episode=path.parent;late=run["performance"];latencies.extend(load(episode/"step-latencies-seconds.json"))
        outcome="nexus_victory" if run["legalNexusVictoryObserved"] else "episode_limit_truncation" if run["status"]["truncated"] else "diagnostic_stopped" if any(e.get("code")=="diagnostic_cancelled" for e in run["errors"]) else "other"
        episodes.append(dict(episode=run["episode"],outcome=outcome,fullMatchAccepted=run["fullMatchAccepted"],frozenLegalMatchAccepted=run["frozenLegalMatchAccepted"],status=run["status"],engineIntegrity=engine_integrity(run),requiredCoverage=run["requiredCoverage"],resolvedPvpNearDamagedBossEvents=run["audit"].get("resolvedPvpNearDamagedBossEvents",0),nexusDependencies=run["audit"].get("nexusDependencies",[]),objectives=run["objectives"],performance=late,warnings=warning_classes(episode/"worker.stderr.log"),result=artifact(path),launch=artifact(episode/"launch-provenance.json"),rawAudit=artifact(episode/"world.readonly.jsonl"),commands=artifact(episode/"commands.jsonl"),source=artifact(episode/"driver.source.py")))
    aggregate=dict(schemaVersion=1,scope="integrated representative legal 5v5 corpus; coverage across episodes, not every objective in every match",passed=all(checks.values()),checks=checks,coverageAcrossCorpus=coverage,contentIdentity=artifact(args.content_manifest),contentFingerprintSha256=identity["fingerprintSha256"],workerSha256=next(iter(worker_hashes)),engineSha256=next(iter(core_hashes)),episodes=episodes,seedPrefix=seeded,isolation=artifact(args.isolation/"summary.json"),targetedMatrix=artifact(args.matrix/"summary.json"),stepRequestLatencySeconds=dict(count=len(latencies),p50=d.percentile(latencies,.5),p95=d.percentile(latencies,.95),p99=d.percentile(latencies,.99),definition="Environment JSONL request wall latency: configured legal actions, 10x50ms simulation ticks, read-only audit, fog-filtered observation and IPC/parsing. Includes contention from concurrent validation. No model inference ran."),limitations=["Diagnostic controller only; no trainer, model or reward. No claim of competitive policy quality.","Each stopped/truncated episode retains its actual state and never counts as a Nexus win.","Only native post-resolution attributed damage closes PvP coverage; earlier target/health proxies do not.","Targeted cases and completed matches do not establish exhaustive historical 4.20 fidelity or all item/champion permutations.","Known optional missing-script warnings remain; total and suppressed counters are preserved. No claim of zero logs.","Actual model inference latency is unmeasured; 50ms physics resolution and 500ms diagnostic decisions are configuration, not latency achievements."])
    d.write(args.output/"acceptance.json",aggregate)
    lines=["# Integrated R5 corpus evidence","",f"Corpus criteria: {'PASS' if aggregate['passed'] else 'NOT COMPLETE'}. Coverage is assessed across the selected episodes; each outcome remains explicit.","","## Legal 5v5 episodes","","| Episode | Outcome | Simulation seconds | Wall seconds | Sim/wall | CPU seconds | Early / late / peak MB |", "|---|---|---:|---:|---:|---:|---:|"]
    for row in episodes:
        q=row["performance"];mb=lambda n:f"{n/1e6:.1f}" if n is not None else "unmeasured"
        lines.append(f"| {row['episode']} | {row['outcome']} | {q['simulatedSeconds']:.2f} | {q['wallSeconds']:.2f} | {q['simulatedSecondsPerWallSecond']:.2f} | {q['cpuSeconds']:.2f} | {mb(q.get('workingSetBytesEarly'))} / {mb(q.get('workingSetBytesLate'))} / {mb(q.get('peakWorkingSetBytes'))} |")
    latency=aggregate["stepRequestLatencySeconds"]
    lines += ["","## Environment request latency","",f"p50 {latency['p50']*1000:.2f} ms; p95 {latency['p95']*1000:.2f} ms; p99 {latency['p99']*1000:.2f} ms. This includes ten 50ms simulation ticks per request and observer/IPC/FOW output. No model inference was measured.","","## Reset, isolation and same-seed replay","",f"Isolation: {'PASS' if isolation['passed'] else 'FAIL'}. Same-seed complete response prefix agrees through {seeded['throughGameTimeMs']/1000:.0f} simulated seconds in separate concurrent processes.","","## Targeted seeded interaction checks","",f"Matrix: {'PASS' if matrix['passed'] else 'FAIL'} ({len(matrix['checks'])} checks). Initial placement is an explicit scenario fixture; this is separate from matches from spawn.","","## Frozen content and diagnostics","",f"All {identity['fileCount']} Content files bind to `{identity['fingerprintSha256']}` before and after each selected episode. Privileged audits are read only after worker shutdown; policy decisions use each actor's own fog-filtered observation.","","Warnings are retained, including known optional turret character/empty AI/native turret item script warnings. These are separate from engine ERROR/exception counters. Raw evidence, launch commands, hashes, per-episode outcomes and remaining limits are in acceptance.json."]
    (args.output/"ACCEPTANCE.md").write_text("\n".join(lines)+"\n",encoding="utf-8")
    print(json.dumps(dict(output=str(args.output),passed=aggregate["passed"],checks=checks)),flush=True)
    return 0 if aggregate["passed"] else 1
if __name__=="__main__":raise SystemExit(main())
