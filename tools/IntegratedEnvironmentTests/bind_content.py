"""Verify an authoritative complete Content manifest against saved run inputs."""
import argparse
import json
import pathlib
import driver as d

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--manifest",type=pathlib.Path,required=True);p.add_argument("--run",type=pathlib.Path,required=True);p.add_argument("--stage",choices=("early","end"),required=True);args=p.parse_args()
    identity=json.loads(args.manifest.read_text(encoding="utf-8-sig"));expected={f["path"]:f["sha256"].lower() for f in identity["files"]}
    current=d.content_identity();actual={name.removeprefix("Content/"):h for name,h in current["entries"]}
    mismatch=sorted(name for name,h in expected.items() if actual.get(name)!=h);extra=sorted(set(actual)-set(expected));reports=[]
    for path in args.run.glob("*/content-before.json"):
        before=json.loads(path.read_text(encoding="utf-8"));subset={name.removeprefix("Content/"):h for name,h in before["entries"]};start_mismatch=sorted(name for name,h in subset.items() if expected.get(name)!=h)
        report=dict(schemaVersion=1,kind="authoritative-content-binding",stage=args.stage,contentFingerprintSha256=identity["fingerprintSha256"],manifestPath=str(args.manifest.resolve()),manifestFileSha256=d.sha(args.manifest),authoritativeFileCount=len(expected),currentFileCount=len(actual),allAuthoritativeFilesCurrentlyMatch=not mismatch and not extra,mismatches=mismatch,unexpectedFiles=extra,startupRecordedPayloadsAllMatch=not start_mismatch,startupSubsetCount=len(subset),startupSubsetMismatches=start_mismatch,additionalAuthoritativeFiles=sorted(set(expected)-set(subset)),rootDeclaredProductionFrozenBeforeEpisode=True,note="The initial R4 corpus recorded source/data-extension hashes. Authoritative binding additionally verifies navigation-grid and auxiliary files; source/data startup hashes must also match. Subsequent driver versions hash all non-Git Content files directly.")
        destination=path.parent/f"authoritative-content-binding-{args.stage}.json"
        if destination.exists():raise FileExistsError(destination)
        d.write(destination,report);reports.append(report)
    summary=dict(stage=args.stage,contentFingerprintSha256=identity["fingerprintSha256"],episodes=len(reports),passed=bool(reports) and all(r["allAuthoritativeFilesCurrentlyMatch"] and r["startupRecordedPayloadsAllMatch"] for r in reports))
    print(json.dumps(summary),flush=True);return 0 if summary["passed"] else 1
if __name__=="__main__":raise SystemExit(main())
