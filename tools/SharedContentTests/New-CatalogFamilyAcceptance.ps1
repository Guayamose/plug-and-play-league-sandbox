#requires -Version 7
[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$Family,
 [Parameter(Mandatory)][int[]]$ValidatedItemIds,
 [Parameter(Mandatory)][string[]]$ResultPath,
 [Parameter(Mandatory)][string]$EnginePath,
 [Parameter(Mandatory)][string]$OutputPath,
 [string[]]$Limitations=@(),
 [string[]]$ReferencePath=@(),
 [string]$ItemProofPath,
 [string]$ContentIdentityPath,
 [string[]]$ContentAttestationPath=@()
)
$ErrorActionPreference='Stop'
$engine=(Get-FileHash -LiteralPath $EnginePath -Algorithm SHA256).Hash.ToLowerInvariant()
$results=foreach($path in $ResultPath){
 $full=(Resolve-Path -LiteralPath $path).Path
 $r=Get-Content -LiteralPath $full -Raw|ConvertFrom-Json -AsHashtable
 if(-not($r.passed_all-or$r.passed)-or($r.failures-and@($r.failures).Count)-or($r.scriptErrors-and@($r.scriptErrors).Count)-or-not$r.checks.Count){throw "Failed or empty result: $full"}
 foreach($check in $r.checks.Values){if($check.passed-isnot[bool]-or-not$check.passed){throw "Failed check in $full"}}
 $reported=if($r.engineSha256){$r.engineSha256}elseif($r.librarySha256){$r.librarySha256}elseif($r.engine.sha256){$r.engine.sha256}else{$null}
 if($reported-and$reported.ToLowerInvariant()-ne$engine){throw "Result engine does not match $full"}
 [ordered]@{path=$full;sha256=(Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash.ToLowerInvariant();checks=$r.checks.Count;resultReportsEngineHash=[bool]$reported}
}
$contentIdentity=$null;$attestations=@()
if($ContentIdentityPath-or$ContentAttestationPath.Count){
 if(-not$ContentIdentityPath-or-not$ContentAttestationPath.Count){throw 'Content identity and stable-run attestations are required together.'}
 $identity=Get-Content -LiteralPath $ContentIdentityPath -Raw|ConvertFrom-Json -AsHashtable
 if($identity.schemaVersion-ne1-or$identity.kind-ne'content-path-sha256-v1'-or$identity.fingerprintSha256-notmatch'^[0-9a-f]{64}$'-or-not$identity.fileCount){throw 'Invalid content identity.'}
 foreach($path in $ContentAttestationPath){
  $full=(Resolve-Path -LiteralPath $path).Path;$run=Get-Content -LiteralPath $full -Raw|ConvertFrom-Json -AsHashtable
  if($run.schemaVersion-ne1-or$run.kind-ne'content-stable-probe-run-v1'-or-not$run.passed-or$run.exitCode-ne0-or$run.contentBeforeSha256-ne$identity.fingerprintSha256-or$run.contentAfterSha256-ne$identity.fingerprintSha256){throw "Unstable or mismatched content run: $full"}
  $attestations+=@([ordered]@{path=$full;sha256=(Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash.ToLowerInvariant();results=$run.results})
 }
 foreach($result in $results){if(-not@($attestations.results|Where-Object {$_.path-eq$result.path-and$_.sha256-eq$result.sha256}).Count){throw "Result not produced by a content-bound run: $($result.path)"}}
 $contentIdentity=[ordered]@{kind=$identity.kind;fingerprintSha256=$identity.fingerprintSha256;fileCount=$identity.fileCount;manifestPath=(Resolve-Path -LiteralPath $ContentIdentityPath).Path;manifestSha256=(Get-FileHash -LiteralPath $ContentIdentityPath -Algorithm SHA256).Hash.ToLowerInvariant()}
}
$sources=foreach($path in $ReferencePath){$full=(Resolve-Path -LiteralPath $path).Path;[ordered]@{path=$full;sha256=(Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash.ToLowerInvariant()}}
$proofs=@{}
if($ItemProofPath){
 $proofInput=Get-Content -LiteralPath $ItemProofPath -Raw|ConvertFrom-Json -AsHashtable
 if($proofInput.schemaVersion-ne1-or-not$sources.Count){throw 'Item proofs require schemaVersion1 and independent reference snapshots.'}
 foreach($id in $ValidatedItemIds){
  $proof=$proofInput.items[[string]$id]
  if(-not$proof.claim-or-not$proof.checks.Count){throw "Missing explicit item proof for $id."}
  $bindings=foreach($binding in $proof.checks){
   $full=(Resolve-Path -LiteralPath $binding.resultPath).Path
   $bound=@($results|Where-Object {$_.path-eq$full})
   if($bound.Count-ne1-or-not$bound[0].resultReportsEngineHash-or-not$binding.checkNames.Count){throw "Unbound item proof for $id : $full"}
   $result=Get-Content -LiteralPath $full -Raw|ConvertFrom-Json -AsHashtable
   foreach($name in $binding.checkNames){if(-not$result.checks.ContainsKey($name)-or-not$result.checks[$name].passed){throw "Missing passing named check for $id : $name"}}
   [ordered]@{resultPath=$full;resultSha256=$bound[0].sha256;checkNames=@($binding.checkNames)}
  }
  $proofs[[string]$id]=[ordered]@{claim=$proof.claim;checks=@($bindings)}
 }
}
[ordered]@{schemaVersion=1;family=$Family;passed=$true;validatedItemIds=@($ValidatedItemIds|Sort-Object -Unique);enginePath=(Resolve-Path -LiteralPath $EnginePath).Path;engineSha256=$engine;results=@($results);expectationSources=@($sources);itemProofs=$proofs;contentIdentity=$contentIdentity;contentAttestations=$attestations;limitations=$Limitations;note='Selected IDs are the reviewed scope of these real-server results. Named checks bind each item claim to passing final-engine evidence and independent source snapshots when itemProofs are supplied; historical fidelity remains bounded by each family document.'}|ConvertTo-Json -Depth 30|Set-Content -LiteralPath $OutputPath -Encoding utf8NoBOM
Write-Output $OutputPath
