param(
    [string]$DotnetPath = 'dotnet',
    [string]$Configuration = 'Release',
    [string]$ResultsDirectory = (Join-Path $PSScriptRoot 'work'),
    [ValidateRange(1024, 65000)][int]$BasePort = 55350,
    [string[]]$Cases = @()
)

$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'New-MidProfiles.ps1') -ResultsDirectory $ResultsDirectory
$ResultsDirectory = (Resolve-Path -LiteralPath $ResultsDirectory).Path
$taskProgram = Join-Path $PSScriptRoot ('bin/' + $Configuration + '/net6.0/MidChampionTests.dll')
if (-not (Test-Path -LiteralPath $taskProgram)) {
    throw 'Compile MidChampionTests.csproj in the coordinated build window first.'
}
$summaries = @()
$taskPort = $BasePort
$caseNames = @($Cases)
if ($caseNames.Count -eq 0) {
    foreach ($championName in @('annie', 'brand', 'veigar')) {
        $listFile = Join-Path $ResultsDirectory ($championName + '.cases.json')
        & $DotnetPath $taskProgram (Join-Path $ResultsDirectory ($championName + '.json')) $listFile $taskPort 'list' *> (Join-Path $ResultsDirectory ($championName + '.list.log'))
        $taskPort++
        if ($LASTEXITCODE -ne 0) { throw ('Case discovery failed: ' + $listFile) }
        $caseNames += @((Get-Content -LiteralPath $listFile -Raw | ConvertFrom-Json).cases)
    }
}
foreach ($caseName in $caseNames) {
    if ($caseName -notmatch '^(annie|brand|veigar)\.[a-z0-9_.-]+$') { throw ('Invalid case: ' + $caseName) }
    $championName = $Matches[1]
    $caseFile = Join-Path $ResultsDirectory ($caseName + '.result.json')
    $logFile = Join-Path $ResultsDirectory ($caseName + '.log')
    & $DotnetPath $taskProgram (Join-Path $ResultsDirectory ($championName + '.json')) $caseFile $taskPort $caseName *> $logFile
    $taskExitCode = $LASTEXITCODE
    $taskPort++
    $observed = Get-Content -LiteralPath $caseFile -Raw | ConvertFrom-Json
    $ok = $taskExitCode -eq 0 -and $observed.passed_all -eq $true
    $summaries += [PSCustomObject]@{ case = $caseName; passed = $ok; result = $caseFile; log = $logFile; failed = $observed.failed_checks }
    Write-Host ($caseName + ': ' + $(if ($ok) { 'PASS' } else { 'FAIL' }))
}
$summaryPath = Join-Path $ResultsDirectory 'summary.json'
$summaries | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $summaryPath -Encoding utf8
if (@($summaries | Where-Object { -not $_.passed }).Count -gt 0) { throw ('MID acceptance failures; inspect ' + $summaryPath) }
Write-Output ('MID cases passed: ' + $summaries.Count + '; ' + $summaryPath)
