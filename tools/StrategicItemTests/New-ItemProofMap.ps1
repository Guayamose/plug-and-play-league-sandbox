[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$AttackDirectory,
 [Parameter(Mandatory)][string]$TankDirectory,
 [Parameter(Mandatory)][string]$UtilityDirectory,
 [Parameter(Mandatory)][string]$MageDirectory,
 [Parameter(Mandatory)][string]$ExpectedEngineSha256,
 [Parameter(Mandatory)][string]$OutputPath
)
$ErrorActionPreference='Stop'
$tankMap=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Tank/check-id-map.json') -Raw|ConvertFrom-Json
$visageChecks=@($tankMap.items.'3065'.checkNames)
function Proof([string]$Directory,[string]$Name,[string[]]$Names=@()) {
 $path=[IO.Path]::GetFullPath((Join-Path $Directory "$Name.json"))
 $result=Get-Content -LiteralPath $path -Raw|ConvertFrom-Json
 if(-not$result.passed_all-or$result.engineSha256-ne$ExpectedEngineSha256){throw "Unaccepted result: $path"}
 if($Names.Count-eq0){$Names=@($result.checks.PSObject.Properties.Name)}
 if($Names.Count-eq0){throw "No checks in result: $path"}
 foreach($name in $Names){if(-not$result.checks.PSObject.Properties[$name]-or-not$result.checks.$name.passed){throw "Missing or failing check $name in $path"}}
 return [ordered]@{resultPath=$path;checkNames=$Names}
}
$items=[ordered]@{
 '3078'=[ordered]@{claim='Trinity Force: real shop, ordinary stats, Spellblade priority/shared cooldown, Ezreal Q, physical Warwick R on-hit and melee/ranged Rage.';checks=@(
  (Proof $AttackDirectory 'trinity'),(Proof $AttackDirectory 'q'),(Proof $AttackDirectory 'rage'),(Proof $AttackDirectory 'priority'),
  (Proof $AttackDirectory 'ww' @('warwick_trinity_single_physical_spellblade','no_script_errors'))
 )}
 '3153'=[ordered]@{claim='Blade of the Ruined King: real shop, current-health physical on-hit, minion cap, lifesteal, targeted drain/speed steal and unique active cooldown.';checks=@(
  (Proof $AttackDirectory 'botrk'),(Proof $AttackDirectory 'ww' @('warwick_r_five_physical_onhits','no_script_errors'))
 )}
 '3143'=[ordered]@{claim='Randuin: real shop, HP/armor, Cold Steel, multiplicative Frozen Heart interaction, real attack cadence and area slow active.';checks=@((Proof $TankDirectory 'randuin'))}
 '3065'=[ordered]@{claim='Spirit Visage 4.20: real shop, HP/MR/base regeneration, ordinary CDR, unique self-healing amplification including regeneration/lifesteal/vamp and source cleanup. Excludes the separate3072 diagnostics from this item proof.';checks=@((Proof $TankDirectory 'visage' $visageChecks))}
 '3157'=[ordered]@{claim='Zhonya: real shop, AP/armor, damage immunity/untargetability/action denial during stasis, recovery and unique active cooldown.';checks=@((Proof $UtilityDirectory 'zhonya'))}
 '3190'=[ordered]@{claim='Locket: real shop, HP/MR/ordinary CDR, unique Legion aura, real damage-absorbing timed ally shields and lifecycle cleanup; historical radius/level inference limits are explicit.';checks=@((Proof $UtilityDirectory 'locket'))}
 '3165'=[ordered]@{claim='Morellonomicon 4.20: real shop, AP/base mana regeneration/ordinary CDR, real Annie Q threshold, 50% wounds for four seconds, native healing and Spirit Visage interaction.';checks=@((Proof $MageDirectory 'morello'))}
}
$output=[IO.Path]::GetFullPath($OutputPath)
if(Test-Path -LiteralPath $output){throw 'Item proof output must be new.'}
$null=New-Item -ItemType Directory -Force -Path (Split-Path -Parent $output)
[ordered]@{schemaVersion=1;items=$items}|ConvertTo-Json -Depth 20|Set-Content -LiteralPath $output -Encoding utf8NoBOM
Write-Output $output
