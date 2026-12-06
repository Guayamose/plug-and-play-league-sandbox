#requires -Version 7
[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$ReferenceItemsPath,
 [Parameter(Mandatory)][string]$OutputPath,
 [string]$EvidencePath,
 [string[]]$FamilyAcceptancePath=@(),
 [int]$Revision=1,
 [int[]]$CandidateItemIds=@(),
 [string]$BuildPlanPath,
 [string]$ContentIdentityPath,
 [string]$BaseContentAttestationPath,
 [string]$BuildAcceptancePath,
 [string]$ContentPath=(Join-Path $PSScriptRoot '../../Content')
)
$ErrorActionPreference='Stop'
$reference=Get-Content -LiteralPath $ReferenceItemsPath -Raw|ConvertFrom-Json -AsHashtable
$candidateIds=@(1001,1004,1006,1011,1018,1026,1027,1028,1029,1031,1033,1036,1037,1038,1042,1043,1051,1052,1053,1055,1056,1058,2003,2004,3006,3020,3024,3031,3035,3067,3086,3089,3101,3108,3111,3134,3135,3136,3142,3158,3801)
$paths=@{FlatPhysicalDamageMod='AttackDamage.FlatBonus';FlatMagicDamageMod='AbilityPower.FlatBonus';FlatHPPoolMod='HealthPoints.FlatBonus';FlatMPPoolMod='ManaPoints.FlatBonus';FlatArmorMod='Armor.FlatBonus';FlatSpellBlockMod='MagicResist.FlatBonus';PercentAttackSpeedMod='AttackSpeedMultiplier.FlatBonus';FlatCritChanceMod='CriticalChance.FlatBonus';PercentLifeStealMod='LifeSteal.FlatBonus';FlatMovementSpeedMod='MoveSpeed.FlatBonus';PercentMovementSpeedMod='MoveSpeed.PercentBonus';PercentHPPoolMod='HealthPoints.PercentBonus';PercentMPPoolMod='ManaPoints.PercentBonus';FlatHPRegenMod='HealthRegeneration.FlatBonus';FlatMPRegenMod='ManaRegeneration.FlatBonus'}
$extra=@{1004=@{'ManaRegeneration.PercentBaseBonus'=.25};1006=@{'HealthRegeneration.PercentBaseBonus'=.5};1056=@{'ManaRegeneration.FlatBonus'=.6};3020=@{'MagicPenetration.FlatBonus'=15};3024=@{'CooldownReduction.Total'=.1};3031=@{'CriticalDamage.FlatBonus'=.5};3035=@{'ArmorPenetration.PercentBonus'=.35};3067=@{'CooldownReduction.Total'=.1};3089=@{'AbilityPower.PercentBonus'=.3};3101=@{'CooldownReduction.Total'=.1};3108=@{'CooldownReduction.Total'=.1};3111=@{'Tenacity.FlatBonus'=.35};3134=@{'ArmorPenetration.FlatBonus'=10;'CooldownReduction.Total'=.1};3135=@{'MagicPenetration.PercentBonus'=.35};3136=@{'MagicPenetration.FlatBonus'=15};3142=@{'ArmorPenetration.FlatBonus'=20;'CooldownReduction.Total'=.1};3158=@{'CooldownReduction.Total'=.15};3801=@{'HealthRegeneration.PercentBaseBonus'=.5}}
function Hash([string]$path){(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()}
$extra[3065]=@{'HealthRegeneration.PercentBaseBonus'=1;'CooldownReduction.Total'=.1}
$extra[3190]=@{'CooldownReduction.Total'=.1}
$extra[3165]=@{'ManaRegeneration.PercentBaseBonus'=1;'CooldownReduction.Total'=.2}
$evidence=$null;$engine=$null;$evidenceEntries=@();$families=@();$extraIds=@()
$contentIdentity=$null
if($Revision-ge2-and$EvidencePath){
 if(-not$ContentIdentityPath){throw 'Accepted revision2 requires a final runtime content identity.'}
 . (Join-Path $PSScriptRoot 'Common-ContentIdentity.ps1')
 $identity=Get-Content -LiteralPath $ContentIdentityPath -Raw|ConvertFrom-Json -AsHashtable
 $actual=Get-CatalogContentIdentity $ContentPath
 if($identity.schemaVersion-ne1-or$identity.kind-ne$actual.kind-or$identity.fingerprintSha256-ne$actual.fingerprintSha256-or$identity.fileCount-ne$actual.fileCount){throw 'Final catalog content differs from the declared identity.'}
 $contentIdentity=[ordered]@{kind=$actual.kind;fingerprintSha256=$actual.fingerprintSha256;fileCount=$actual.fileCount;manifestPath=(Resolve-Path -LiteralPath $ContentIdentityPath).Path;manifestSha256=(Hash $ContentIdentityPath)}
}
if($EvidencePath-and$CandidateItemIds.Count){throw 'Candidate-only IDs cannot be promoted by an accepted evidence run.'}
if(-not$EvidencePath){$extraIds+=@($CandidateItemIds)}
if($EvidencePath){
 $evidence=Get-Content -LiteralPath $EvidencePath -Raw|ConvertFrom-Json -AsHashtable
 if(-not$evidence.completed-or-not$evidence.passed-or@($evidence.scriptErrors).Count){throw 'Base evidence must complete and pass with zero script errors.'}
 $engine=$evidence.engineSha256.ToLowerInvariant()
 foreach($id in $candidateIds){if(-not$evidence.items[[string]$id].passed){throw "Base candidate $id is not accepted. Fix or explicitly revise source candidates before publishing."}}
 $baseEntry=@{kind='base-items';path=[IO.Path]::GetFullPath($EvidencePath);sha256=(Hash $EvidencePath);engineSha256=$engine}
 if($Revision-ge2){
  if(-not$BaseContentAttestationPath){throw 'Revision2 base items require a final stable-content run attestation.'}
  $run=Get-Content -LiteralPath $BaseContentAttestationPath -Raw|ConvertFrom-Json -AsHashtable
  if(-not$run.passed-or$run.exitCode-ne0-or$run.contentBeforeSha256-ne$contentIdentity.fingerprintSha256-or$run.contentAfterSha256-ne$contentIdentity.fingerprintSha256-or-not@($run.results|Where-Object {$_.path-eq$baseEntry.path-and$_.sha256-eq$baseEntry.sha256}).Count){throw 'Base item result lacks final stable-content provenance.'}
  $baseEntry.contentAttestation=@{path=[IO.Path]::GetFullPath($BaseContentAttestationPath);sha256=(Hash $BaseContentAttestationPath)}
 }
 $evidenceEntries+=$baseEntry
}
foreach($familyPath in $FamilyAcceptancePath){
 if(-not$evidence){throw 'Families require accepted base evidence on the same engine.'}
 $family=Get-Content -LiteralPath $familyPath -Raw|ConvertFrom-Json -AsHashtable
 if($family.schemaVersion-ne1-or-not$family.passed-or$family.engineSha256.ToLowerInvariant()-ne$engine-or-not$family.validatedItemIds.Count-or-not$family.results.Count){throw "Invalid family acceptance $familyPath."}
 foreach($input in $family.results){
  if((Hash $input.path)-ne$input.sha256.ToLowerInvariant()){throw "Changed family result $($input.path)."}
  $r=Get-Content -LiteralPath $input.path -Raw|ConvertFrom-Json -AsHashtable
  if(-not($r.passed_all-or$r.passed)-or@($r.failures).Count-or-not$r.checks.Count){throw "Failed or empty family result $($input.path)."}
  foreach($check in $r.checks.Values){if($check.passed-isnot[bool]-or-not$check.passed){throw "Family contains failed check: $($input.path)."}}
  $reported=if($r.engineSha256){$r.engineSha256}elseif($r.librarySha256){$r.librarySha256}elseif($r.engine.sha256){$r.engine.sha256}else{$null}
  if($reported-and$reported.ToLowerInvariant()-ne$engine){throw "Family result reports another engine: $($input.path)."}
 }
 foreach($source in $family.expectationSources){if((Hash $source.path)-ne$source.sha256.ToLowerInvariant()){throw "Changed independent expectation source $($source.path)."}}
 if($Revision-ge2){
  if($family.contentIdentity.fingerprintSha256-ne$contentIdentity.fingerprintSha256-or-not$family.contentAttestations.Count){throw "Revision2 family $($family.family) lacks final stable-content evidence."}
  foreach($entry in $family.contentAttestations){
   if((Hash $entry.path)-ne$entry.sha256){throw "Changed content attestation $($entry.path)."}
   $run=Get-Content -LiteralPath $entry.path -Raw|ConvertFrom-Json -AsHashtable
   if(-not$run.passed-or$run.exitCode-ne0-or$run.contentBeforeSha256-ne$contentIdentity.fingerprintSha256-or$run.contentAfterSha256-ne$contentIdentity.fingerprintSha256){throw "Failed content-bound run $($entry.path)."}
  }
  foreach($result in $family.results){if(-not@($family.contentAttestations.results|Where-Object {$_.path-eq$result.path-and$_.sha256-eq$result.sha256}).Count){throw "Family result lacks stable-content provenance: $($result.path)"}}
  foreach($id in @($family.validatedItemIds|Where-Object {$_-in@(3078,3153,3143,3065,3157,3190,3165)})){
   $proof=$family.itemProofs[[string]$id]
   if(-not$proof.claim-or-not$proof.checks.Count-or-not$family.expectationSources.Count){throw "Revision2 item $id requires named independent proof, not an aggregate check count."}
   foreach($binding in $proof.checks){
    $bound=@($family.results|Where-Object {$_.path-eq$binding.resultPath-and$_.sha256-eq$binding.resultSha256})
    if($bound.Count-ne1-or-not$bound[0].resultReportsEngineHash-or-not$binding.checkNames.Count){throw "Revision2 item $id proof lacks a final-engine result binding."}
    $result=Get-Content -LiteralPath $binding.resultPath -Raw|ConvertFrom-Json -AsHashtable
    foreach($name in $binding.checkNames){if(-not$result.checks.ContainsKey($name)-or-not$result.checks[$name].passed){throw "Revision2 item $id missing passing check $name."}}
   }
  }
 }
 $extraIds+=@($family.validatedItemIds|ForEach-Object {[int]$_});$families+=@($family)
 $evidenceEntries+=@{kind=$family.family;path=[IO.Path]::GetFullPath($familyPath);sha256=(Hash $familyPath);engineSha256=$engine;results=$family.results}
}
$allIds=@(($candidateIds+$extraIds)|Sort-Object -Unique)
$items=foreach($id in $allIds){
 $data=$reference.data[[string]$id];if(-not$data){throw "Candidate absent from official reference: $id"}
 $expected=@{};$unknown=@()
 foreach($field in $data.stats.Keys){if([double]$data.stats[$field]-eq0){continue};if($paths.ContainsKey($field)){$expected[$paths[$field]]=[double]$data.stats[$field]}else{$unknown+=$field}}
 if($extra.ContainsKey($id)){foreach($field in $extra[$id].Keys){$expected[$field]=[double]$extra[$id][$field]}}
 if($unknown.Count-and$id-in$candidateIds){throw "Unmapped base reference stats for $id : $unknown"}
 if($evidence-and$id-in$candidateIds){
  $tested=$evidence.items[[string]$id].testedItem
  if(-not$tested-or$tested.officialGold-ne[int]$data.gold.total-or$tested.officialSellGold-ne[int]$data.gold.sell-or$tested.expectedStatDelta.Count-ne$expected.Count){throw "Base evidence expectations changed for $id."}
  foreach($field in $expected.Keys){if(-not$tested.expectedStatDelta.ContainsKey($field)-or[Math]::Abs($tested.expectedStatDelta[$field]-$expected[$field])-gt.00001){throw "Base stat expectations changed for $id : $field"}}
 }
 $itemValidation=if($id-in$candidateIds-and$evidence){$evidence.items[[string]$id]}elseif($evidence){@($families|Where-Object {$id-in$_.validatedItemIds}|ForEach-Object {@{family=$_.family;engineSha256=$_.engineSha256;proof=$(if($_.itemProofs){$_.itemProofs[[string]$id]}else{$null});results=$_.results;expectationSources=$_.expectationSources}})}else{$null}
 [ordered]@{id=$id;name=$data.name;status=$(if($evidence){'validated'}else{'candidate'});expectedStatDelta=$expected;unmappedReferenceStats=$unknown;officialGold=[int]$data.gold.total;officialSellGold=[int]$data.gold.sell;referenceDescription=$data.description;validation=$itemValidation}
}
# Staged inventories are alternatives, each at most six regular slots plus a trinket.
# Purchases are examples for the caller; this file never chooses or dispatches actions.
$plans=@(
 @{role='TOP_BRUISER';champions=@('Garen','Darius');start=@(1036,2003,3340);mid=@(3111,3134,1011,1031,2044);late=@(3111,3142,3035,3067,3110,1037)},
 @{role='TOP_TANK';champions=@('Malphite');start=@(1028,2003,3340);mid=@(3111,3067,1031,2044);late=@(3111,3110,3067,3136,1011,1033)},
 @{role='JUNGLE_TANK';champions=@('Amumu');start=@(1039,2003,3340);mid=@(3706,1001,3067,2044);late=@(3709,3111,3110,3067,3136,1026)},
 @{role='JUNGLE_ONHIT';champions=@('Warwick');start=@(1039,2003,3340);mid=@(3706,3006,1042,2044);late=@(3710,3006,1053,3067,3110,3035)},
 @{role='JUNGLE_FIGHTER';champions=@('XinZhao');start=@(1039,2003,3340);mid=@(3706,1001,3134,2044);late=@(3707,3111,3142,1053,3067,3035)},
 @{role='MID_MAGE';champions=@('Annie','Brand','Veigar');start=@(1056,2003,3340);mid=@(3020,1056,3108,1026,2044);late=@(3020,3089,3135,3136,3108,1027)},
 @{role='ADC_CRIT';champions=@('Ashe','Tristana');start=@(1055,2003,3340);mid=@(3006,1038,3086,1053,2044);late=@(3006,3031,3046,3035,1053,1055)},
 @{role='ADC_CASTER';champions=@('Ezreal');start=@(1055,2003,3340);mid=@(3158,3057,1053,1037,2044);late=@(3158,3057,3035,1053,3142,1055)},
 @{role='SUPPORT_FRONTLINE';champions=@('Leona','Blitzcrank');start=@(3302,2003,3340);mid=@(3097,1001,2049,3067,2043);late=@(3097,3111,2045,3110,3067,1033)},
 @{role='SUPPORT_ENCHANTER';champions=@('Janna');start=@(3301,2003,3340);mid=@(3096,1001,2049,1004,2043);late=@(3069,3158,2045,3108,1027,1033)}
)
if($Revision-ge2){
 if(-not$BuildPlanPath){$BuildPlanPath=Join-Path $PSScriptRoot 'supported-builds-420-v2.json'}
 $buildPlan=Get-Content -LiteralPath $BuildPlanPath -Raw|ConvertFrom-Json -AsHashtable
 if($buildPlan.schemaVersion-ne1-or$buildPlan.patch-ne'4.20.1'-or$buildPlan.plans.Count-ne10){throw 'Expected ten explicit reviewed role plans for revision2.'}
 $plans=@($buildPlan.plans)
}
$builds=foreach($plan in $plans){
 $branchIds=@($plan.counterbuilds|ForEach-Object {$_.inventoryIds})
 $missing=@(($plan.start+$plan.mid+$plan.late+$branchIds)|Where-Object {$_-notin$allIds}|Sort-Object -Unique)
 if($plan.mid.Count-gt6-or$plan.late.Count-gt6-or@($plan.counterbuilds|Where-Object {$_.inventoryIds.Count-gt6}).Count){throw "Too many inventory slots for $($plan.role)."}
 if($Revision-ge2-and($plan.late.Count-ne6-or-not$plan.counterbuilds.Count)){throw "Revision2 requires six finished slots and a tactical counterbuild for $($plan.role)."}
 $build=[ordered]@{role=$plan.role;champions=$plan.champions;startingPurchaseIds=@($plan.start|Where-Object {$_-in$allIds});midgameInventoryIds=@($plan.mid|Where-Object {$_-in$allIds});lategameInventoryIds=@($plan.late|Where-Object {$_-in$allIds});trinketId=3340;missingPlannedIds=$missing;claim=$(if($Revision-ge2){'Bounded completed-item examples with explicit tactical alternatives; not optimal meta builds or a complete historical item space.'}else{'Bounded role-relevant example inventories, not optimal Riot meta builds; components remain where unsupported alternatives are excluded.'})}
 if($Revision-ge2){
  $startingCost=0;foreach($id in $plan.start){$startingCost+=[int]$reference.data[[string]$id].gold.total}
  if($plan.startingGoldBudget-ne475-or$startingCost-gt$plan.startingGoldBudget-or$startingCost-ne$plan.startingGoldCost){throw "Starting gold contract changed for $($plan.role)."}
  $lateCost=0;foreach($id in $plan.late){$lateCost+=[int]$reference.data[[string]$id].gold.total}
  if($lateCost-ne$plan.lategameGoldBudget){throw "Late inventory budget changed for $($plan.role)."}
  foreach($branch in $plan.counterbuilds){$cost=0;foreach($id in $branch.inventoryIds){$cost+=[int]$reference.data[[string]$id].gold.total};if($cost-ne$branch.goldBudget){throw "Counterbuild budget changed for $($plan.role)."}}
  $build.counterbuilds=$plan.counterbuilds;$build.purchaseTransitionNotes=$plan.purchaseTransitionNotes
  $build.startingGoldBudget=$plan.startingGoldBudget;$build.startingGoldCost=$startingCost;$build.lategameGoldBudget=$lateCost
 }
 $build
}
if($evidence-and@($builds|Where-Object {$_.missingPlannedIds.Count}).Count){throw 'Recommended catalog lacks planned role items. Merge all reviewed family acceptance before publication.'}
$buildPlanSha256=if($Revision-ge2){Hash $BuildPlanPath}else{$null}
$buildEvidence=$null
if($evidence-and$Revision-ge2){
 if(-not$BuildAcceptancePath){throw 'Accepted revision2 requires real-shop primary and counterbuild proofs.'}
 $proof=Get-Content -LiteralPath $BuildAcceptancePath -Raw|ConvertFrom-Json -AsHashtable
 if($proof.schemaVersion-ne1-or$proof.kind-ne'role-build-real-shop-v1'-or-not$proof.passed-or$proof.engineSha256-ne$engine-or$proof.contentFingerprintSha256-ne$contentIdentity.fingerprintSha256-or$proof.buildPlanSha256-ne$buildPlanSha256-or-not$proof.results.Count){throw 'Invalid final role-build acceptance.'}
 if((Hash $proof.contentAttestation.path)-ne$proof.contentAttestation.sha256){throw 'Changed role-build content attestation.'}
 $run=Get-Content -LiteralPath $proof.contentAttestation.path -Raw|ConvertFrom-Json -AsHashtable
 if(-not$run.passed-or$run.exitCode-ne0-or$run.contentBeforeSha256-ne$contentIdentity.fingerprintSha256-or$run.contentAfterSha256-ne$contentIdentity.fingerprintSha256){throw 'Role builds lack stable final-content provenance.'}
 $actors=@()
 foreach($entry in $proof.results){
  if((Hash $entry.path)-ne$entry.sha256-or-not@($run.results|Where-Object {$_.path-eq$entry.path-and$_.sha256-eq$entry.sha256}).Count){throw "Unbound role-build result: $($entry.path)"}
  $result=Get-Content -LiteralPath $entry.path -Raw|ConvertFrom-Json -AsHashtable
  if(-not$result.passed_all-or-not$result.completed-or@($result.failures).Count-or@($result.scriptErrors).Count-or$result.engineSha256-ne$engine-or$result.buildPlanSha256-ne$buildPlanSha256-or-not$result.actors.Count){throw "Failed role-build result: $($entry.path)"}
  if((Hash $result.profilePath)-ne$result.profileSha256-or(Hash $result.catalogPath)-ne$result.catalogSha256){throw 'Role-build input bytes changed.'}
  foreach($check in $result.checks.Values){if($check.passed-isnot[bool]-or-not$check.passed){throw 'Role-build result includes a failed check.'}}
  foreach($actor in $result.actors){
   $plan=@($builds|Where-Object {$actor.champion-in$_.champions});if($plan.Count-ne1){throw "Unreviewed build actor $($actor.champion)"}
   $prefix='{0}_{1}'-f$actor.champion,$actor.clientId
   foreach($label in @('start','late')+@($plan[0].counterbuilds|ForEach-Object name)){
    foreach($suffix in @('real_shop','budget','slots')){$name=$prefix+'_'+$label+'_'+$suffix;if(-not$result.checks.ContainsKey($name)-or-not$result.checks[$name].passed){throw "Missing named build proof $name"}}
    if($label-ne'start'){$name=$prefix+'_'+$label+'_second_boots_rejected_with_free_slot';if(-not$result.checks.ContainsKey($name)-or-not$result.checks[$name].passed){throw "Missing named boots-group proof $name"}}
   }
   $groupChecks=@('smite_gate','second_support_group_rejected');if($plan[0].role-like'JUNGLE_*'){$groupChecks+=@('one_jungle_upgrade','second_jungle_group_rejected')}
   foreach($suffix in $groupChecks){$name=$prefix+'_'+$suffix;if(-not$result.checks.ContainsKey($name)-or-not$result.checks[$name].passed){throw "Missing named group proof $name"}}
  }
  $actors+=@($result.actors)
 }
 foreach($champion in @($builds.champions|Sort-Object -Unique)){foreach($team in @(100,200)){if(-not@($actors|Where-Object {$_.champion-eq$champion-and$_.team-eq$team}).Count){throw "Build purchase coverage missing for $champion team $team"}}}
 $buildEvidence=@{path=[IO.Path]::GetFullPath($BuildAcceptancePath);sha256=(Hash $BuildAcceptancePath);engineSha256=$engine;contentFingerprintSha256=$contentIdentity.fingerprintSha256;buildPlanSha256=$buildPlanSha256}
}
$catalog=[ordered]@{
 schemaVersion=1;catalogVersion='league-sandbox-4.20-supported-items/v1';revision=$Revision;status=$(if($evidence){'accepted'}else{'candidate'});patch='4.20.1';protocolVersion='4.20.0.315';mapId=11
 itemIds=$allIds;policy=@{onUnsupportedItem='reject';errorCode='unsupported_item';requireInventoryConstraints=$true;inventoryConstraintContract='map11-shop-4.20-v1'}
 validation=@{kind='Real server inventory/stat/effect probes; bounded independently specified expectations';sourceUrl='https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/item.json';sourceSha256=(Hash $ReferenceItemsPath);engineSha256=$engine;contentIdentity=$contentIdentity;buildPlanSha256=$buildPlanSha256;buildEvidence=$buildEvidence;evidence=$evidenceEntries;full5v5Ready=$false}
 items=@($items);championBuilds=@($builds)
 inventoryConstraints=@{contract='map11-shop-4.20-v1';owner='Engine shop preflight, accepted by worker only with this named contract';bootsMaxCount=1;goldBaseMaxCount=1;jungleItemsMaxCount=1;relicBaseMaxCount=1;regularSlots=6;trinketSlots=1;consumeRecipesBeforeExclusiveGroups=$true;requiredSpellAndLevel=$true;dataMaxStacksAndConsumableGroups=$true}
 excludedFamilies=@(
  @{ids=@(3401,3092);reason='Final support active geometry/behavior not independently accepted.'},
  @{ids=@(@(3068,3143,3075,3065,3083)|Where-Object {$_-notin$allIds});reason='Tank reactive/aura/active/healing behavior outside the accepted bounded selection.'},
  @{ids=@(@(3157,3040)|Where-Object {$_-notin$allIds});reason='Stasis/Seraph/mana charge behavior outside accepted selection.'},
  @{ids=@(@(3153,3091,3115,3087,3072,3078,3042)|Where-Object {$_-notin$allIds});reason='Other on-hit, energized, Trinity and mana stacking/toggle behavior outside accepted selection.'}
 )
 limitations=@('A catalog is a delivery boundary; existence of other content JSON/scripts does not grant support.','Only the listed IDs are valid worker purchase actions. Non-purchasable internal transformations may generate other items under validated mastery effects.','Historical geometry, source attribution and exact initial/recharge semantics retain family-specific confidence limits.',$(if($Revision-ge2){'Completed primary inventories and tactical counterbuild branches define a bounded strategic pool, not all historical choices or optimal play.'}else{'Role example inventories are not evidence of full-match fidelity, completed six-legendary options or optimal play.'}),'A revised family or runtime Content tree requires fresh acceptance and a new pinned catalog hash.')
}
$parent=Split-Path -Parent ([IO.Path]::GetFullPath($OutputPath));$null=New-Item -ItemType Directory -Path $parent -Force
if($contentIdentity-and(Get-CatalogContentIdentity $ContentPath).fingerprintSha256-ne$contentIdentity.fingerprintSha256){throw 'Content changed during catalog validation. Retry with writers stopped.'}
$catalog|ConvertTo-Json -Depth 50|Set-Content -LiteralPath $OutputPath -Encoding utf8NoBOM
Write-Output "Catalog $($catalog.status), revision $Revision, $($catalog.itemIds.Count) IDs."



