param(
    [Parameter(Mandatory = $true)][string]$DotnetPath,
    [Parameter(Mandatory = $true)][string]$OutputDirectory,
    [string]$ContentPath = (Join-Path $PSScriptRoot '../../Content'),
    [string]$AssemblyPath = (Join-Path $PSScriptRoot 'bin/Release/net6.0/ChampionReferenceStats.dll'),
    [ValidateRange(64650,64697)][int]$FirstPort = 64650
)
$ErrorActionPreference = 'Stop'
$assembly = (Resolve-Path -LiteralPath $AssemblyPath).Path
$content = (Resolve-Path -LiteralPath $ContentPath).Path
$destination = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $destination | Out-Null
$groups = @()
$failed = @()
Push-Location (Join-Path $PSScriptRoot '../..')
try {
    foreach ($group in 0..2) {
        $resultPath = Join-Path $destination "group-$group.json"
        $logPath = Join-Path $destination "group-$group.log"
        & $DotnetPath $assembly $content $resultPath ($FirstPort + $group) $group *> $logPath
        $exitCode = $LASTEXITCODE
        if (-not (Test-Path -LiteralPath $resultPath)) { throw "Group $group produced no result; see $logPath" }
        $result = Get-Content -LiteralPath $resultPath -Raw | ConvertFrom-Json
        $groups += [ordered]@{ group = $group; exit_code = $exitCode; passed_all = $result.passed_all; check_count = $result.check_count; roster = $result.scope.roster; result_path = $resultPath; log_path = $logPath; failed_checks = $result.failed_checks }
        if ($exitCode -ne 0 -or -not $result.passed_all) { $failed += $group }
    }
} finally { Pop-Location }
$expected = @('Garen','Malphite','Darius','Amumu','Warwick','XinZhao','Annie','Brand','Veigar','Ezreal','Ashe','Tristana','Leona','Janna','Blitzcrank')
$actual = @($groups | ForEach-Object { $_.roster })
$complete = $actual.Count -eq 15 -and @(Compare-Object $actual $expected).Count -eq 0
$checkCount = ($groups | ForEach-Object { [int]$_.check_count } | Measure-Object -Sum).Sum
$summary = [ordered]@{
    schema_version = 1; patch = '4.20.1'; levels = @(1,6,11,18)
    selected_champions = $actual; covered_all_15 = $complete
    passed_all = ($failed.Count -eq 0 -and $complete -and $checkCount -eq 831); failed_groups = $failed
    check_count = $checkCount
    groups = $groups
}
$summaryPath = Join-Path $destination 'summary.json'
$summary | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $summaryPath -Encoding utf8
Write-Output "$($summary.check_count) checks; all 15 covered: $complete; passed: $($summary.passed_all). Results: $summaryPath"
if (-not $summary.passed_all) { exit 1 }
