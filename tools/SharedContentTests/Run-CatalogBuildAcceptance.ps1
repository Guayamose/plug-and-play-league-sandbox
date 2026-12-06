#requires -Version 7
[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$DotnetPath,
 [Parameter(Mandatory)][string]$CatalogPath,
 [Parameter(Mandatory)][string]$ProfileDirectory,
 [Parameter(Mandatory)][string]$ContentIdentityPath,
 [Parameter(Mandatory)][string]$ExpectedEngineSha256,
 [Parameter(Mandatory)][string]$OutputDirectory,
 [int]$StartPort=64600,
 [switch]$ProbeOnly
)
$ErrorActionPreference='Stop'
$repo=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'));$output=[IO.Path]::GetFullPath($OutputDirectory)
$profiles=@('primary','alternate-blue','alternate-purple')
$dll=Join-Path $PSScriptRoot 'CatalogBuilds/bin/Release/net6.0/CatalogBuilds.dll'
$results=@($profiles|ForEach-Object {Join-Path $output ($_.ToString()+'.json')})
Push-Location $repo
try {
 if($ProbeOnly){
  for($index=0;$index-lt$profiles.Count;$index++){
   & $DotnetPath $dll (Join-Path $ProfileDirectory ($profiles[$index]+'.json')) $CatalogPath $results[$index] ($StartPort+$index) *> (Join-Path $output ($profiles[$index]+'.log'))
   if($LASTEXITCODE-ne0){throw "Real-shop profile failed: $($profiles[$index])"}
  }
  exit 0
 }
 if(Test-Path -LiteralPath $output){throw 'Build acceptance output must be new.'}
 $null=New-Item -ItemType Directory -Path $output
 $candidate=Get-Content -LiteralPath $CatalogPath -Raw|ConvertFrom-Json -AsHashtable
 if($candidate.revision-lt2-or$candidate.validation.buildPlanSha256-notmatch'^[0-9a-f]{64}$'){throw 'Expected revision2 candidate with a pinned build plan.'}
 & $DotnetPath build (Join-Path $PSScriptRoot 'CatalogBuilds/CatalogBuilds.csproj') -c Release -p:BuildProjectReferences=false *> (Join-Path $output 'build.log')
 if($LASTEXITCODE-ne0-or(Get-FileHash -LiteralPath (Join-Path (Split-Path -Parent $dll) 'GameServerLib.dll')).Hash-ne$ExpectedEngineSha256){throw 'Build fixture did not compile against the approved runtime.'}
 $attestation=Join-Path $output 'content-run.json'
 & (Join-Path $PSScriptRoot 'Invoke-ContentBoundProbe.ps1') -ContentPath (Join-Path $repo 'Content') -Executable (Get-Command pwsh).Source -ArgumentList @(
  '-NoProfile','-File',$PSCommandPath,'-DotnetPath',$DotnetPath,'-CatalogPath',$CatalogPath,'-ProfileDirectory',$ProfileDirectory,'-ContentIdentityPath',$ContentIdentityPath,'-ExpectedEngineSha256',$ExpectedEngineSha256,'-OutputDirectory',$output,'-StartPort',[string]$StartPort,'-ProbeOnly'
 ) -ResultPath $results -OutputPath $attestation
 $identity=Get-Content -LiteralPath $ContentIdentityPath -Raw|ConvertFrom-Json -AsHashtable
 $run=Get-Content -LiteralPath $attestation -Raw|ConvertFrom-Json -AsHashtable
 if($run.contentBeforeSha256-ne$identity.fingerprintSha256-or$run.contentAfterSha256-ne$identity.fingerprintSha256){throw 'Builds ran on content different from the declared final identity.'}
 $entries=foreach($path in $results){
  $result=Get-Content -LiteralPath $path -Raw|ConvertFrom-Json -AsHashtable
  if(-not$result.passed_all-or$result.engineSha256-ne$ExpectedEngineSha256-or$result.buildPlanSha256-ne$candidate.validation.buildPlanSha256-or@($result.scriptErrors).Count){throw "Unaccepted build result $path"}
  [ordered]@{path=$path;sha256=(Get-FileHash -LiteralPath $path).Hash.ToLowerInvariant()}
 }
 [ordered]@{schemaVersion=1;kind='role-build-real-shop-v1';passed=$true;engineSha256=$ExpectedEngineSha256;contentFingerprintSha256=$identity.fingerprintSha256;buildPlanSha256=$candidate.validation.buildPlanSha256;results=@($entries);contentAttestation=@{path=$attestation;sha256=(Get-FileHash -LiteralPath $attestation).Hash.ToLowerInvariant()};scope='Actual diagnostic shop purchases for completed primary/counterbuild inventories. Acceptance is not a continuous legal match proof.'}|ConvertTo-Json -Depth 15|Set-Content -LiteralPath (Join-Path $output 'build-acceptance.json') -Encoding utf8NoBOM
 Write-Output (Join-Path $output 'build-acceptance.json')
} finally {Pop-Location}
