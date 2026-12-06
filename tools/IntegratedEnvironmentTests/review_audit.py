"""Reassess saved read-only proof without changing an original run or actions.

Useful when correcting an evidence parser. This does not repair invalid runs,
unstable content, missing gameplay, or missing terminal victories.
"""
import argparse
import json
import pathlib
import driver as d

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--episode",type=pathlib.Path,required=True);p.add_argument("--output",type=pathlib.Path,required=True);args=p.parse_args()
    source=args.episode.resolve();destination=args.output.resolve()
    if destination.exists():raise FileExistsError("Review output must be new; original evidence is never overwritten.")
    original=json.loads((source/"result.json").read_text(encoding="utf-8"));e=d.Evidence();audit=d.read_audit(source/"world.readonly.jsonl",e)
    report=dict(original);report["audit"]=audit;report["objectives"]=e.objectives;report["structures"]=e.structures
    coverage=dict(original["requiredCoverage"])
    coverage["contested_objective_fight"]=audit.get("resolvedPvpNearDamagedBossEvents",0)>0
    coverage["structure_dependencies_before_nexus"]=any(v["inhibitorDestroyedBefore"] and v["nexusTurretsDestroyedBefore"] and v.get("inhibitorStillDestroyedAtNexusDeath") and v.get("bothNexusTurretsDeadAtNexusDeath") for v in audit.get("nexusDependencies",[]))
    report.update(requiredCoverage=coverage,fullMatchAccepted=all(coverage.values()) and original["validRun"] and original.get("contentStableDuringEpisode",False) and not audit.get("errors"),review=dict(originalResultPath=str(source/"result.json"),originalResultSha256=d.sha(source/"result.json"),rawAuditSha256=d.sha(source/"world.readonly.jsonl"),reviewScriptSha256=d.sha(__file__),auditParserSha256=d.sha(d.__file__),actionsUnchanged=True,originalResultUnchanged=True,reason="Recompute contested-fight comparison against the prior complete snapshot, using the saved actual engine state."))
    d.write(destination,report);print(json.dumps(dict(output=str(destination),validRun=report["validRun"],fullMatchAccepted=report["fullMatchAccepted"],requiredCoverage=coverage)),flush=True)
    return 0 if report["validRun"] else 1
if __name__=="__main__":raise SystemExit(main())
