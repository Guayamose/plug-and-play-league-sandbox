param(
    [string]$Dotnet = 'dotnet',
    [string]$Config = (Join-Path $PSScriptRoot 'config.json'),
    [string]$ResultsDirectory = (Join-Path $PSScriptRoot 'results'),
    [ValidateRange(64240,64310)][int]$BasePort = 64240,
    [string]$ApprovedEngineSha256 = ''
)
$ErrorActionPreference = 'Stop'
$program = Join-Path $PSScriptRoot 'bin/Release/net6.0/TurretAggroTests.dll'
$engine = Join-Path $PSScriptRoot 'bin/Release/net6.0/GameServerLib.dll'
if (-not (Test-Path -LiteralPath $program)) { throw 'Build only the harness after the coordinated common engine build.' }
$hash = (Get-FileHash -LiteralPath $engine -Algorithm SHA256).Hash
if ($ApprovedEngineSha256 -and $hash -ne $ApprovedEngineSha256) { throw 'Harness engine differs from the approved shared engine.' }
New-Item -ItemType Directory -Path $ResultsDirectory -Force | Out-Null
$ResultsDirectory = (Resolve-Path -LiteralPath $ResultsDirectory).Path
$summary = @(); $index = 0
foreach ($case in @('priority','champion_order','harass','dive','sources','lane','lane_mirror','spell','laser_audio')) {
    $result = Join-Path $ResultsDirectory ($case + '.json')
    & $Dotnet $program $Config $result $case ($BasePort + $index) *> (Join-Path $ResultsDirectory ($case + '.log'))
    $code = $LASTEXITCODE; $index++
    $observed = Get-Content -LiteralPath $result -Raw | ConvertFrom-Json
    $summary += [PSCustomObject]@{ case = $case; passed = $code -eq 0 -and $observed.passed_all; failures = $observed.failures; engine_sha256 = $observed.engine_sha256 }
    Write-Output ($case + ': ' + $summary[-1].passed)
}
$summary | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath (Join-Path $ResultsDirectory 'summary.json')
if (@($summary | Where-Object { -not $_.passed }).Count -gt 0) { throw 'Aggro acceptance failed; inspect results.' }
