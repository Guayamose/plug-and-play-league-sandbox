#requires -Version 7
[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$DotnetPath,
 [Parameter(Mandatory)][string]$OutputDirectory,
 [Parameter(Mandatory)][string]$ExpectedEngineSha256,
 [Parameter(Mandatory)][string]$ContentIdentityPath,
 [switch]$IncludeLegacy
)
$ErrorActionPreference='Stop'
$repo=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$destination=[IO.Path]::GetFullPath($OutputDirectory)
$engine=Join-Path $repo 'GameServerLib/bin/Release/net6.0/GameServerLib.dll'
if((Get-FileHash -LiteralPath $engine -Algorithm SHA256).Hash-ne$ExpectedEngineSha256){throw 'Common Release engine does not match the approved hash.'}
if(Test-Path -LiteralPath $destination){throw 'Content-bound acceptance output directory must be new.'}
$null=New-Item -ItemType Directory -Force -Path $destination
$powerShell=(Get-Command pwsh).Source
$families=@(
 @{name='Attack';port=64340;cases=@('trinity','q','botrk','rage','ww','priority')},
 @{name='Tank';port=64380;cases=@('randuin','visage')},
 @{name='Utility';port=64420;cases=@('zhonya','locket')},
 @{name='Mage';port=64470;cases=@('morello')}
)
$allResults=@();$attestations=@()
Push-Location $repo
try {
 foreach($family in $families){
  $directory=Join-Path $destination $family.name
  $resultPaths=@($family.cases|ForEach-Object {Join-Path $directory "$_.json"})
  $attestation=Join-Path $destination ($family.name.ToLowerInvariant()+'-content-run.json')
  $runner=Join-Path $PSScriptRoot ($family.name+'/Run-Suite.ps1')
  & tools/SharedContentTests/Invoke-ContentBoundProbe.ps1 -ContentPath (Join-Path $repo 'Content') -Executable $powerShell -ArgumentList @(
   '-NoProfile','-File',$runner,'-DotnetPath',$DotnetPath,'-OutputDirectory',$directory,'-StartPort',[string]$family.port,'-ExpectedEngineSha256',$ExpectedEngineSha256
  ) -ResultPath $resultPaths -OutputPath $attestation
  $allResults+=$resultPaths;$attestations+=$attestation
 }
 $proof=Join-Path $destination 'item-proofs.json'
 & tools/StrategicItemTests/New-ItemProofMap.ps1 -AttackDirectory (Join-Path $destination 'Attack') -TankDirectory (Join-Path $destination 'Tank') -UtilityDirectory (Join-Path $destination 'Utility') -MageDirectory (Join-Path $destination 'Mage') -ExpectedEngineSha256 $ExpectedEngineSha256 -OutputPath $proof
 $references=@(
  'tools/StrategicItemTests/Attack/sources/riot-items-4.20.1-selected.json',
  'tools/StrategicItemTests/Tank/sources/riot-selected-4.20.1.json',
  'tools/StrategicItemTests/Tank/sources/riot-items-3.10.2.json',
  'tools/StrategicItemTests/Tank/sources/riot-items-5.12.1.json',
  'tools/StrategicItemTests/Tank/sources/riot-items-5.13.1.json',
  'tools/StrategicItemTests/Utility/sources/riot-items-4.20.1-selected.json',
  'tools/StrategicItemTests/Mage/sources/riot-3165-4.20.1.json'
 )
 $acceptance=Join-Path $destination 'family-acceptance.json'
 & tools/SharedContentTests/New-CatalogFamilyAcceptance.ps1 -Family 'strategic-finished' -ValidatedItemIds @(3078,3153,3143,3065,3157,3190,3165) -ResultPath $allResults -EnginePath $engine -OutputPath $acceptance -ReferencePath $references -ItemProofPath $proof -ContentIdentityPath $ContentIdentityPath -ContentAttestationPath $attestations -Limitations @(
  'Bounded seven-item strategic space; no full 5v5 or universal historical fidelity claim.',
  'Cold Steel one-second duration is an explicit continuity inference from pinned older Riot Data Dragon; 4.20 omits duration.',
  'Locket active600 radius and max(caster,recipient)level lack complete independent primary4.20 corroboration; special legacy aura-holder interactions remain unvalidated.',
  'Active cooldown sale/rebuy retention is not established by the retained historical sources; Bloodthirster3072 remains excluded. Six retained Bloodthirster integration diagnostics are omitted from the3065 item proof.'
 )
 $legacyAcceptances=@()
 if($IncludeLegacy){
  foreach($legacy in @(@{name='attack';port=64490;cases=@('pd','sheen','q');ids=@(3046,3057)},@{name='tank';port=64493;cases=@('frozen-heart');ids=@(3110)})){
   $directory=Join-Path $destination ('Legacy-'+$legacy.name)
   $resultPaths=@($legacy.cases|ForEach-Object {Join-Path $directory "$_.json"})
   $attestation=Join-Path $destination ('legacy-'+$legacy.name+'-content-run.json')
   & tools/SharedContentTests/Invoke-ContentBoundProbe.ps1 -ContentPath (Join-Path $repo 'Content') -Executable $powerShell -ArgumentList @(
    '-NoProfile','-File',(Join-Path $PSScriptRoot 'Legacy/Run-Suite.ps1'),'-DotnetPath',$DotnetPath,'-OutputDirectory',$directory,'-Family',$legacy.name,'-StartPort',[string]$legacy.port,'-ExpectedEngineSha256',$ExpectedEngineSha256
   ) -ResultPath $resultPaths -OutputPath $attestation
   $legacyOutput=Join-Path $destination ('legacy-'+$legacy.name+'-family-acceptance.json')
   & tools/SharedContentTests/New-CatalogFamilyAcceptance.ps1 -Family ('finished-'+$legacy.name) -ValidatedItemIds $legacy.ids -ResultPath $resultPaths -EnginePath $engine -OutputPath $legacyOutput -ReferencePath 'tools/StrategicItemTests/Tank/sources/riot-items-4.20.1.json' -ContentIdentityPath $ContentIdentityPath -ContentAttestationPath @($attestation) -Limitations @('Bounded regression of previously accepted IDs; Bloodthirster3072 remains excluded.')
   $legacyAcceptances+=@($legacyOutput)
  }
 }
 $total=0
 foreach($resultPath in $allResults){$result=Get-Content -LiteralPath $resultPath -Raw|ConvertFrom-Json;$total+=@($result.checks.PSObject.Properties).Count}
 [ordered]@{passed=$true;engineSha256=$ExpectedEngineSha256;checks=$total;acceptedScopeChecks=($total-6);diagnosticChecks=6;diagnosticExcludedItemIds=@(3072);results=$allResults;contentAttestations=$attestations;familyAcceptance=$acceptance;itemProofs=$proof;legacyFamilyAcceptances=$legacyAcceptances}|ConvertTo-Json -Depth 10|Set-Content -LiteralPath (Join-Path $destination 'summary.json') -Encoding utf8NoBOM
 Write-Output "Strategic item acceptance: $total checks passed; $acceptance"
} finally {Pop-Location}
