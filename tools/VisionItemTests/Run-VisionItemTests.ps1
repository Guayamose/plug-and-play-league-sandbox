param(
    [Parameter(Mandatory = $true)][string]$Config,
    [Parameter(Mandatory = $true)][string]$ResultsDirectory,
    [string]$DotnetPath = 'dotnet',
    [int]$Port = 55490,
    [switch]$NoBuild
)
$ErrorActionPreference = 'Stop'
$taskProject = Join-Path $PSScriptRoot 'VisionItemTests.csproj'
if (-not $NoBuild) {
    & $DotnetPath build $taskProject -c Release --no-dependencies --nologo -v minimal
    if ($LASTEXITCODE -ne 0) { throw 'VisionItemTests build failed' }
}
New-Item -ItemType Directory -Force -Path $ResultsDirectory | Out-Null
$taskRuntime = Join-Path $PSScriptRoot 'bin/Release/net6.0/VisionItemTests.dll'
$taskCases = @('green','pink','limits','ruby','expiry','yellow','yellow9','greatergreen','greaterpink','sweep','oracle','orb','farsight','ordered_attack','inventory','sale_lock','upgrade','players','overlap','sweep9','orb9')
$taskRuns = @()
foreach ($taskCase in $taskCases) {
    $taskResult = Join-Path $ResultsDirectory ($taskCase + '.json')
    & $DotnetPath $taskRuntime $Config $taskResult $taskCase $Port *> (Join-Path $ResultsDirectory ($taskCase + '.log'))
    $taskExit = $LASTEXITCODE
    $taskData = Get-Content -LiteralPath $taskResult -Raw | ConvertFrom-Json
    $taskRuns += [ordered]@{case=$taskCase; exitCode=$taskExit; passed_all=$taskData.passed_all; checks=@($taskData.checks.PSObject.Properties | Where-Object {$_.Value.PSObject.Properties.Name -contains 'passed'}).Count; failures=$taskData.failures; librarySha256=$taskData.librarySha256}
    Write-Output ($taskCase + ': ' + $taskData.passed_all)
}
$taskSummary = [ordered]@{passed_all=@($taskRuns|Where-Object {-not $_.passed_all -or $_.exitCode -ne 0}).Count -eq 0; processes=$taskRuns.Count; checks=($taskRuns|ForEach-Object {$_['checks']}|Measure-Object -Sum).Sum; cases=$taskRuns}
$taskSummary | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $ResultsDirectory 'summary.json') -Encoding utf8
if (-not $taskSummary.passed_all) { throw 'Vision item regression failed; inspect retained JSON/logs' }
