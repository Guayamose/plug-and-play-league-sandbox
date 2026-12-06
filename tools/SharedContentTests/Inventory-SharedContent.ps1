#requires -Version 7
param(
    [string]$RepositoryPath = (Join-Path $PSScriptRoot '../..'),
    [Parameter(Mandatory)][string]$OutputPath,
    [string]$ReferenceDirectory,
    [string]$ScopeOverridesPath = (Join-Path $PSScriptRoot 'scope-overrides-420.json')
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath $RepositoryPath).Path
$scopeOverrides = Get-Content -LiteralPath $ScopeOverridesPath -Raw | ConvertFrom-Json -AsHashtable
$scopeById = @{}
foreach($scopeOverride in $scopeOverrides.overrides){$scopeById[[string]$scopeOverride.id]=$scopeOverride}
$scripts = Join-Path $repo 'Content/LeagueSandbox-Scripts'
$source = Get-Content -LiteralPath (Join-Path $repo 'GameServerLib/Inventory/ItemData.cs') -Raw
$mapped = @([regex]::Matches($source, '(?:GetFloat\("Data",\s*|Growth\()"([^"]+)"') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
$passives = @{}
$actives = @{}
$spellBehaviors = @{}
$talents = @{}
foreach ($file in Get-ChildItem -LiteralPath $scripts -Filter *.cs -Recurse) {
    $text = Get-Content -LiteralPath $file.FullName -Raw
    $relative = [IO.Path]::GetRelativePath($repo, $file.FullName).Replace('\','/')
    foreach ($match in [regex]::Matches($text, 'class\s+ItemID_(\d+)\b')) { $passives[$match.Groups[1].Value] = $relative }
    foreach ($match in [regex]::Matches($text, 'class\s+Talent_(\w+)\b')) { $talents[$match.Groups[1].Value] = $relative }
    if ($text -match 'namespace\s+(Spells|ItemSpells)\b') {
        foreach ($match in [regex]::Matches($text, 'class\s+(\w+)\s*:\s*ISpellScript')) {
            $name = $match.Groups[1].Value
            $actives[$name] = $relative
            $spellBehaviors[$name] = $text -match '\bvoid\s+On(Activate|SpellPreCast|SpellCast|SpellPostCast|Update)\s*\('
        }
    }
}
$referenceItems = $null
$referenceSummoners = $null
$referenceRunes = $null
$referenceMasteries = $null
$referenceBasicMaps = $null
if ($ReferenceDirectory) {
    $itemReferenceDocument = Get-Content -LiteralPath (Join-Path $ReferenceDirectory 'item-4.20.1.json') -Raw | ConvertFrom-Json -AsHashtable
    $referenceItems = $itemReferenceDocument.data
    $referenceBasicMaps = $itemReferenceDocument.basic.maps
    $referenceSummoners = (Get-Content -LiteralPath (Join-Path $ReferenceDirectory 'summoner-4.20.1.json') -Raw | ConvertFrom-Json -AsHashtable).data
    $referenceRunes = (Get-Content -LiteralPath (Join-Path $ReferenceDirectory 'rune-4.20.1.json') -Raw | ConvertFrom-Json -AsHashtable).data
    $referenceMasteries = (Get-Content -LiteralPath (Join-Path $ReferenceDirectory 'mastery-4.20.1.json') -Raw | ConvertFrom-Json -AsHashtable).data
}
$partial = @('1054','3110','3174','3165','3115','3178')
$entries = foreach ($file in Get-ChildItem -LiteralPath (Join-Path $repo 'Content/LeagueSandbox-Default/Items') -Filter *.json -Recurse | Sort-Object FullName) {
    $data = Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json -AsHashtable
    $id = [string]$data.MetaData.Id
    $stats = [ordered]@{}
    foreach ($key in @($data.Values.Data.Keys | Sort-Object)) {
        if ($key -match '^(r?(Flat|Percent)|PercentBase)' -and [double]::TryParse([string]$data.Values.Data[$key], [Globalization.NumberStyles]::Float, [Globalization.CultureInfo]::InvariantCulture, [ref]([double]$null)) -and [double]$data.Values.Data[$key] -ne 0) { $stats[$key] = $data.Values.Data[$key] }
    }
    $unmapped = @($stats.Keys | Where-Object { $_ -notin $mapped })
    $scriptMapped = @()
    if($id -eq '3142' -and $passives.ContainsKey($id)){$scriptMapped=@('PercentCooldownMod')}
    if($id -eq '3111' -and $passives.ContainsKey($id)){$scriptMapped=@('PercentTenacityItemMod')}
    $effectiveUnmapped = @($unmapped | Where-Object {$_ -notin $scriptMapped})
    $spellName = [string]$data.Values.Data.SpellName
    $reference = if ($referenceItems -and $referenceItems.ContainsKey($id)) { $referenceItems[$id] } else { $null }
    if ([int]$id -ge 5000 -and $referenceRunes -and $referenceRunes.ContainsKey($id)) { $reference = $referenceRunes[$id] }
    $description = if($reference){[string]$reference.description}else{''}
    $descriptionActive = $description -match '(?i)(<active>|UNIQUE\s+Toggle|(?:UNIQUE\s+)?Active\s*:|Click\s+to\s+Consume|<consumable>)'
    $useEffect = [string]$data.Values.Data.UseEffect -match '^[1-9][0-9]*$'
    $isPlaceholder = [string]::IsNullOrWhiteSpace($spellName) -or $spellName -match '(?i)^(BaseSpell|None|null)$|DummySpell$'
    $requiresActive = $descriptionActive -or $useEffect
    $active = if($requiresActive){$spellName}else{''}
    $activeExists = $requiresActive -and -not $isPlaceholder -and $actives.ContainsKey($spellName) -and $spellBehaviors[$spellName]
    $requiresPassive = $description -match '(?i)(<passive>(?!\s*(?:UNIQUE\s+)?Active\s*:)|<aura>|<unique>\s*(?:UNIQUE\s+)?Passive|UNIQUE\s+Passive\s*:)'
    $passiveHookExists = -not $requiresActive -and -not $isPlaceholder -and $actives.ContainsKey($spellName) -and $spellBehaviors[$spellName]
    $passiveExists = $passives.ContainsKey($id) -or $passiveHookExists
    $dataOnlyPassive = $id -in @('1001','3006')
    $gapCategories = [Collections.Generic.List[string]]::new()
    if($requiresActive -and -not $activeExists){$gapCategories.Add($(if($isPlaceholder){'missing-active-binding'}else{'missing-active-script'}))}
    if($requiresPassive -and -not $passiveExists -and -not $dataOnlyPassive){$gapCategories.Add('missing-passive-script')}
    if($effectiveUnmapped.Count){$gapCategories.Add('unmapped-data-stat')}
    if($id -in $partial){$gapCategories.Add('partial-effect')}
    $status = if ([int]$id -ge 5000) { if ($unmapped.Count) { 'rune-data-partial' } else { 'rune-data-mapped-unverified' } }
        elseif ($dataOnlyPassive) { 'stats-data-only' }
        elseif ($id -in $partial) { 'script-partial' }
        elseif ($requiresActive -and -not $activeExists) { 'missing-active' }
        elseif ($requiresPassive -and -not $passiveExists) { 'ItemScriptEmpty-required-effect-gap' }
        elseif ($passiveExists -or $activeExists) { 'script-present-unverified' }
        elseif ($reference -and -not $requiresPassive -and -not $requiresActive) { 'stats-data-only' }
        else { 'ItemScriptEmpty-effect-audit-needed' }
    $map11Eligible = $false
    if ($reference -and [int]$id -lt 5000) {
        $map11Eligible = [bool]$referenceBasicMaps['1']
        if ($reference.maps -and $reference.maps.ContainsKey('1')) { $map11Eligible = [bool]$reference.maps['1'] }
    }
    $required = if ([int]$id -ge 5000) { [bool]$reference } else { $map11Eligible }
    $override = if($scopeById.ContainsKey($id)){$scopeById[$id]}else{$null}
    $scopeDecision = if($override){$required=$false;$override.decision}elseif($required){'required'}elseif($reference){'other-map'}else{'unreferenced-local'}
    $gap = switch ($id) {
        '1054' { 'Single-target classification depends on each damage source; not certified across all kits.' }
        '3110' { 'Enemy attack-speed aura missing.' }
        '3174' { 'Mana Font and kill/assist mana restoration missing.' }
        '3165' { 'Grievous Wounds passive missing.' }
        '3115' { 'Nashor on-hit lifecycle and interactions require validation.' }
        default { if($status -match 'missing-active') { "Official/data active is missing a functional binding/script: $spellName" } elseif($status -match 'required-effect-gap') { 'Official passive/aura effect has no ItemID or functional passive-hook script.' } elseif($effectiveUnmapped.Count) { 'Unmapped fields: ' + ($effectiveUnmapped -join ', ') } else { 'Behavioral acceptance not established for this ID by static inventory.' } }
    }
    [ordered]@{ id = $id; name = $data.MetaData.Name; kind = $(if ([int]$id -ge 5000) { 'rune' } else { 'item' }); requiredForScope=$required; map11CandidateFromDataDragon=$map11Eligible; scopeDecision=$scopeDecision; historicalScopeEvidence=$override; localStoreSignals=@($data.Values.Data.GetEnumerator()|Where-Object {$_.Key -match '(?i)(InStore|HideFromAll|RequiredMap|MapId|RequiredChampion|RequiredSpellName)'}|ForEach-Object {@{field=$_.Key;value=$_.Value}}); dataDragonStoreSignals=$(if($reference){@{inStore=$reference.inStore;hideFromAll=$reference.hideFromAll;requiredChampion=$reference.requiredChampion;maps=$reference.maps}}else{$null}); shopPurchasable=$(if($reference -and $reference.gold){[bool]$reference.gold.purchasable}else{$false}); status = $status; gapCategories=@($gapCategories); effectGap=$gap; referenceDescription=$(if($reference){$reference.description}else{$null}); passiveScript = $passives[$id]; spellName=$spellName; spellRole=$(if($requiresActive){'active-or-consumable'}elseif($isPlaceholder){'none-or-placeholder'}else{'passive-hook'}); descriptionDeclaresActive=$descriptionActive; useEffectFlag=$useEffect; activeRequired=$requiresActive; activeName = $active; activeScript = $(if($activeExists){$actives[$active]}else{$null}); nonzeroDataStats = $stats; unmappedDataStats = $unmapped; scriptMappedDataStats=$scriptMapped; effectiveUnmappedDataStats=$effectiveUnmapped; official420Reference = [bool]$reference; dataPath = [IO.Path]::GetRelativePath($repo, $file.FullName).Replace('\','/') }
}
$talentEntries = foreach ($file in Get-ChildItem -LiteralPath (Join-Path $repo 'Content/LeagueSandbox-Default/Talents') -Filter *.json -Recurse | Sort-Object FullName) {
    $data = Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json -AsHashtable
    $id = [string]$data.MetaData.Id
    $reference = if ($referenceMasteries -and $referenceMasteries.ContainsKey($id)) { $referenceMasteries[$id] } else { $null }
    [ordered]@{ id=$id; name=$(if($reference){$reference.name}else{$data.MetaData.Name}); maxRank=$data.Values.SpellData.Ranks; requiredForScope=[bool]$reference; official420Reference=[bool]$reference; requiredEffects=$(if($reference){$reference.description}else{$null}); status=$(if($talents.ContainsKey($id)){'script-present-unverified'}else{'EmptyTalentScript-no-effect'}); script=$talents[$id] }
}
$summonerEntries = if ($referenceSummoners) { foreach ($entry in $referenceSummoners.GetEnumerator() | Sort-Object Name) {
    [ordered]@{ id=$entry.Value.key; internalName=$entry.Key; requiredForScope=($entry.Value.modes -contains 'CLASSIC'); officialModes=$entry.Value.modes; requiredEffects=$entry.Value.description; status=$(if($actives.ContainsKey($entry.Key)){'script-present-unverified'}else{'missing-spell-script'}); script=$actives[$entry.Key] }
} }
$report = [ordered]@{ schemaVersion=1; patch='4.20.1'; capturedAtUtc=[DateTime]::UtcNow.ToString('o'); sources=@('https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/item.json','https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/summoner.json','https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/mastery.json','https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/rune.json'); limitations=@('Static inventory: script presence and mapped data do not prove functional coverage.','Every local item/rune/talent is retained, including legacy IDs absent from official 4.20.1 reference.','Named UNIQUE effects across different item IDs, cast validation and full mastery prerequisite validation require separate behavioral tests.'); mappedDataKeys=$mapped; counts=@{itemsAndRunes=@($entries).Count;talents=@($talentEntries).Count;summoners=@($summonerEntries).Count}; itemsAndRunes=@($entries); talents=@($talentEntries); summoners=@($summonerEntries) }
$report.schemaVersion = 4
$report['scope'] = [ordered]@{ serverMap=11; mode='CLASSIC'; dataDragonPatch='4.20.1'; dataDragonMapKey='1'; mapInterpretation='Legacy Data Dragon key 1 denotes Summoners Rift; basic.maps is merged with per-item overrides. Runtime-only/transformed items remain included even when gold.purchasable=false.'; noReferenceBehavior='Without references, required arrays are empty; all local entries remain in allLocalEntries for audit.' }
$report.scope.mapInterpretation='Legacy Data Dragon map1 plus inherited defaults produces candidates only. Historical overrides remove retired items and explicitly quarantine uncertain acquisitions; runtime-only valid transformations remain included even when non-purchasable.'
$report.scope['catalogCompletenessClaim']=$false
$report.scope['historicalReviewRequiredBeforeCallingCatalogComplete']=$true
$report['allLocalEntries'] = [ordered]@{ itemsAndRunes=@($entries); talents=@($talentEntries); summoners=@($summonerEntries) }
$report['historicalScopePolicy']=$scopeOverrides
$report['historicalScopeReview']=@($entries|Where-Object {$_.scopeDecision -in @('legacy-replaced','scope-uncertain')})
$report.itemsAndRunes = @($entries | Where-Object requiredForScope)
$report.talents = @($talentEntries | Where-Object requiredForScope)
$report.summoners = @($summonerEntries | Where-Object requiredForScope)
$report['excludedFromScope'] = [ordered]@{ itemsAndRunes=@($entries | Where-Object {-not $_.requiredForScope}); talents=@($talentEntries | Where-Object {-not $_.requiredForScope}); summoners=@($summonerEntries | Where-Object {-not $_.requiredForScope}) }
$report.counts = [ordered]@{ localItemsAndRunes=@($entries).Count; localTalentEntries=@($talentEntries).Count; requiredMap11Items=@($report.itemsAndRunes | Where-Object kind -eq item).Count; requiredOfficialRunes=@($report.itemsAndRunes | Where-Object kind -eq rune).Count; requiredOfficialMasteries=@($report.talents).Count; missingOfficialMasteries=@($report.talents | Where-Object status -eq 'EmptyTalentScript-no-effect').Count; requiredClassicSummoners=@($report.summoners).Count }
$report.counts['dataDragonMap1CandidateItems']=@($entries|Where-Object {$_.kind -eq 'item' -and $_.map11CandidateFromDataDragon}).Count
$report.counts['retiredConfirmedLocalEntries']=@($entries|Where-Object scopeDecision -eq 'retired-confirmed').Count
$report.counts['legacyReplacedPendingHistoricalConfirmation']=@($entries|Where-Object scopeDecision -eq 'legacy-replaced').Count
$report.counts['scopeUncertainAcquisition']=@($entries|Where-Object scopeDecision -eq 'scope-uncertain').Count
$parent = Split-Path -Parent ([IO.Path]::GetFullPath($OutputPath))
$null = New-Item -ItemType Directory -Path $parent -Force
$report | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $OutputPath -Encoding utf8NoBOM
$report.counts | ConvertTo-Json -Compress
