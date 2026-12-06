#requires -Version 7
param(
    [Parameter(Mandatory)][string]$ReferenceDirectory,
    [Parameter(Mandatory)][string]$WorkDirectory,
    [string]$RepositoryPath = (Join-Path $PSScriptRoot '../..')
)
$ErrorActionPreference='Stop'
$repo=(Resolve-Path -LiteralPath $RepositoryPath).Path
$work=[IO.Path]::GetFullPath($WorkDirectory)
$null=New-Item -ItemType Directory -Path $work -Force
$fixture=Join-Path $work 'fixture'
if(Test-Path -LiteralPath $fixture){throw 'Classification fixture directory must be new.'}
function Copy-FixtureFile([string]$relative){
    $target=Join-Path $fixture $relative
    $null=New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force
    Copy-Item -LiteralPath (Join-Path $repo $relative) -Destination $target
}
foreach($relative in @('GameServerLib/Inventory/ItemData.cs','Content/LeagueSandbox-Scripts/Items/Actives/YoumusBlade.cs','Content/LeagueSandbox-Scripts/Items/Passives/SharedStats420.cs','Content/LeagueSandbox-Default/Items/1036/1036.json','Content/LeagueSandbox-Default/Items/1042/1042.json','Content/LeagueSandbox-Default/Items/3142/3142.json','Content/LeagueSandbox-Default/Items/1080/1080.json','Content/LeagueSandbox-Default/Items/2037/2037.json','Content/LeagueSandbox-Default/Items/3005/3005.json','Content/LeagueSandbox-Default/Items/3599/3599.json','Content/LeagueSandbox-Default/Talents/4112/4112.json')){Copy-FixtureFile $relative}
foreach($entry in @(@('1036','BaseSpell'),@('1042','AtmasImpalerDummySpell'))){
    $path=Join-Path $fixture "Content/LeagueSandbox-Default/Items/$($entry[0])/$($entry[0]).json"
    $data=Get-Content -LiteralPath $path -Raw|ConvertFrom-Json -AsHashtable
    $data.Values.Data.SpellName=$entry[1]
    $data.Values.Data.UseEffect=0
    $data|ConvertTo-Json -Depth 30|Set-Content -LiteralPath $path -Encoding utf8NoBOM
}
$inventoryPath=Join-Path $work 'fixture-inventory.json'
& (Join-Path $PSScriptRoot 'Inventory-SharedContent.ps1') -RepositoryPath $fixture -ReferenceDirectory $ReferenceDirectory -OutputPath $inventoryPath
$inventory=Get-Content -LiteralPath $inventoryPath -Raw|ConvertFrom-Json
$checks=[Collections.Generic.List[object]]::new()
function Check([string]$name,[bool]$passed,$observed){$checks.Add([ordered]@{name=$name;passed=$passed;observed=$observed})}
$sword=$inventory.itemsAndRunes|Where-Object id -eq '1036'
$dagger=$inventory.itemsAndRunes|Where-Object id -eq '1042'
$youmuu=$inventory.itemsAndRunes|Where-Object id -eq '3142'
$spear=$inventory.itemsAndRunes|Where-Object id -eq '3599'
Check 'BaseSpell_fallback_is_not_active' ($sword.status -eq 'stats-data-only' -and -not$sword.activeRequired -and $sword.activeName -eq '') $sword
Check 'DummySpell_fallback_is_not_active' ($dagger.status -eq 'stats-data-only' -and -not$dagger.activeRequired -and $dagger.activeName -eq '') $dagger
Check 'literal_active_uses_description_and_data' ($youmuu.activeRequired -and $youmuu.descriptionDeclaresActive -and $youmuu.useEffectFlag -and $youmuu.spellRole -eq 'active-or-consumable') $youmuu
Check 'literal_active_has_effect_callback' ($youmuu.activeScript -like '*YoumusBlade.cs' -and $youmuu.status -eq 'script-present-unverified') $youmuu.activeScript
Check 'CDR_covered_by_ID_script_is_not_reported_missing' ($youmuu.effectiveUnmappedDataStats -notcontains 'PercentCooldownMod' -and $youmuu.scriptMappedDataStats -contains 'PercentCooldownMod') @{rawUnmapped=$youmuu.unmappedDataStats;scriptMapped=$youmuu.scriptMappedDataStats;effectiveUnmapped=$youmuu.effectiveUnmappedDataStats}
Check 'source_Longsword_not_modified' ((Get-Content -LiteralPath (Join-Path $repo 'Content/LeagueSandbox-Default/Items/1036/1036.json') -Raw|ConvertFrom-Json).Values.Data.SpellName -ne 'BaseSpell') 'Only fixture copy changed.'
$stone=$inventory.allLocalEntries.itemsAndRunes|Where-Object id -eq '1080'
$elixir=$inventory.allLocalEntries.itemsAndRunes|Where-Object id -eq '2037'
$atma=$inventory.allLocalEntries.itemsAndRunes|Where-Object id -eq '3005'
Check 'legacy_Stone_not_required_despite_store_flags' (-not$stone.requiredForScope -and $stone.scopeDecision -eq 'legacy-replaced' -and $stone.map11CandidateFromDataDragon -and $stone.historicalScopeEvidence.confidence -eq 'inferred-jungle-overhaul') $stone.historicalScopeEvidence
Check 'old_elixir_excluded_by_primary_family_replacement' (-not$elixir.requiredForScope -and $elixir.scopeDecision -eq 'retired-confirmed') $elixir.historicalScopeEvidence
Check 'Atma_excluded_by_explicit_patch_removal' (-not$atma.requiredForScope -and $atma.historicalScopeEvidence.confidence -eq 'explicit-primary-removal') $atma.historicalScopeEvidence
Check 'excluded_legacy_IDs_remain_auditable' (@($inventory.excludedFromScope.itemsAndRunes).Count -eq3 -and @($inventory.allLocalEntries.itemsAndRunes).Count -eq7) @{excluded=@($inventory.excludedFromScope.itemsAndRunes).Count;all=@($inventory.allLocalEntries.itemsAndRunes).Count}
Check 'Active_label_inside_passive_HTML_is_not_a_passive' ($spear.activeRequired -and $spear.gapCategories -notcontains 'missing-passive-script') $spear.gapCategories
$failures=@($checks|Where-Object {-not$_.passed})
[ordered]@{passed=$failures.Count -eq0;checks=@($checks);fixture=$fixture;inventory=$inventoryPath;note='Static classification regression; runtime stats and active effects are separately exercised by SharedContentTests.'}|ConvertTo-Json -Depth 40|Set-Content -LiteralPath (Join-Path $work 'results.json') -Encoding utf8NoBOM
foreach($check in $checks){Write-Output "CLASSIFICATION $($check.name): $($check.passed)"}
if($failures.Count){throw "$($failures.Count) classification checks failed."}
