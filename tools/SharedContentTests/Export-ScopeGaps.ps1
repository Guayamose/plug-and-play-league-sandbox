#requires -Version 7
param(
    [string]$InventoryPath=(Join-Path $PSScriptRoot 'shared-content-inventory.json'),
    [string]$OutputPath=(Join-Path $PSScriptRoot 'scope-gaps.json')
)
$ErrorActionPreference='Stop'
$inventory=Get-Content -LiteralPath $InventoryPath -Raw|ConvertFrom-Json -Depth 50
$items=@($inventory.itemsAndRunes|Where-Object {$_.kind -eq 'item' -and $_.gapCategories.Count -gt0})
$categoryCounts=@{}
foreach($item in $items){foreach($category in $item.gapCategories){if(-not$categoryCounts.ContainsKey($category)){$categoryCounts[$category]=0};$categoryCounts[$category]++}}
$gaps=[ordered]@{
    schemaVersion=2
    capturedAtUtc=[DateTime]::UtcNow.ToString('o')
    scope=$inventory.scope
    counts=$inventory.counts
    knownGapItemsCount=$items.Count
    categoryCounts=$categoryCounts
    categoryCountsOverlap=$true
    sourcePresenceDoesNotCertifyRuntime=$true
    items=$items
    runes=@($inventory.itemsAndRunes|Where-Object {$_.kind -eq 'rune' -and $_.effectiveUnmappedDataStats.Count -gt0})
    masteries=@($inventory.talents|Where-Object status -eq 'EmptyTalentScript-no-effect')
    summoners=@($inventory.summoners|Where-Object status -eq 'missing-spell-script')
    historicalScopeReview=$inventory.historicalScopeReview
    retiredConfirmedAudit=@($inventory.allLocalEntries.itemsAndRunes|Where-Object scopeDecision -eq 'retired-confirmed')
    excludedFromRequiredCounts=$inventory.excludedFromScope
    additionalIntegrationGaps=@('Historical store flags contradict patch retirement; raw InStore alone is insufficient.','Active slot/duplicate/cooldown integration is tracked by its dedicated owner and needs its own acceptance.','Named UNIQUE effects across IDs and full rune/mastery account/prerequisite validation need separate acceptance.','Class presence for newly delegated masteries/summoners is not proof that their functional harness passed.')
}
$null=New-Item -ItemType Directory -Path (Split-Path -Parent ([IO.Path]::GetFullPath($OutputPath))) -Force
$gaps|ConvertTo-Json -Depth 50|Set-Content -LiteralPath $OutputPath -Encoding utf8NoBOM
Write-Output "Required-item IDs with known categories: $($items.Count); historical review IDs: $(@($gaps.historicalScopeReview).Count)."
