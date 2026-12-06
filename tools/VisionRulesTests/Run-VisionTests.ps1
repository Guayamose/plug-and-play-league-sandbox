param(
    [Parameter(Mandatory = $true)][string]$Config,
    [string]$DotnetPath = 'dotnet',
    [string]$ResultsDirectory = (Join-Path $PSScriptRoot 'work'),
    [ValidateRange(1024, 65535)][int]$Port = 55138,
    [switch]$NoBuild
)
$ErrorActionPreference = 'Stop'
$taskProject = Join-Path $PSScriptRoot 'VisionRulesTests.csproj'
$taskProgram = Join-Path $PSScriptRoot 'bin/Release/net6.0/VisionRulesTests.dll'
$taskLibrary = Join-Path $PSScriptRoot 'bin/Release/net6.0/GameServerLib.dll'
$taskConfigPath = (Resolve-Path -LiteralPath $Config).Path
New-Item -ItemType Directory -Force -Path $ResultsDirectory | Out-Null
$taskResultsPath = (Resolve-Path -LiteralPath $ResultsDirectory).Path
if (-not $NoBuild) {
    & $DotnetPath build $taskProject --configuration Release --nologo --verbosity minimal
    if ($LASTEXITCODE -ne 0) { throw "Vision probe build failed: $LASTEXITCODE" }
}
$taskCases = @('range', 'teams', 'wall', 'brush', 'brush_boundary', 'brush_across', 'separate_brush', 'ward', 'stealth', 'reveal', 'specific', 'specific_zero', 'follow', 'expiration', 'removed', 'team_change', 'near_sighted', 'private', 'particles', 'turret', 'bounds')
$taskRuns = @()
Push-Location $PSScriptRoot
try {
    foreach ($taskCase in $taskCases) {
        $taskOutputPath = Join-Path $taskResultsPath ($taskCase + '.json')
        & $DotnetPath $taskProgram $taskConfigPath $taskOutputPath $taskCase $Port *> (Join-Path $taskResultsPath ($taskCase + '.log'))
        $taskExitCode = $LASTEXITCODE
        $taskResult = Get-Content -LiteralPath $taskOutputPath -Raw | ConvertFrom-Json
        $taskChecks = @($taskResult.PSObject.Properties | Where-Object { $_.Value -and $_.Value.PSObject.Properties.Name -contains 'passed' })
        $taskRuns += [ordered]@{ case = $taskCase; exitCode = $taskExitCode; passed = [bool]$taskResult.passed_all; checks = $taskChecks.Count }
        Write-Output ($taskCase + ': ' + $taskResult.passed_all)
    }
}
finally { Pop-Location }
$taskSummary = [ordered]@{
    librarySha256 = (Get-FileHash -LiteralPath $taskLibrary -Algorithm SHA256).Hash
    configSha256 = (Get-FileHash -LiteralPath $taskConfigPath -Algorithm SHA256).Hash
    processes = $taskRuns.Count
    checks = ($taskRuns | ForEach-Object { $_['checks'] } | Measure-Object -Sum).Sum
    passed_all = @($taskRuns | Where-Object { -not $_.passed -or $_.exitCode -ne 0 }).Count -eq 0
    cases = $taskRuns
}
$taskSummary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $taskResultsPath 'summary.json') -Encoding utf8
if (-not $taskSummary.passed_all) { throw "Vision regression failed; see $taskResultsPath" }
