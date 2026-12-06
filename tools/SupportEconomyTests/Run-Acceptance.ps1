param(
    [Parameter(Mandatory=$true)][string]$Dotnet,
    [Parameter(Mandatory=$true)][string]$Config,
    [Parameter(Mandatory=$true)][string]$EvidenceDirectory,
    [Parameter(Mandatory=$true)][string]$ApprovedEngineSha256,
    [int]$Port = 62100
)
$ErrorActionPreference = 'Stop'
if ($Port -lt 62100 -or $Port -gt 62199) { throw 'Support acceptance port must be in 62100..62199.' }
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$coreOutput = Join-Path $repoRoot 'GameServerLib\bin\Release\net6.0'
$corePath = Join-Path $coreOutput 'GameServerLib.dll'
$actualHash = (Get-FileHash -LiteralPath $corePath -Algorithm SHA256).Hash
if ($actualHash -ne $ApprovedEngineSha256) { throw "Approved engine mismatch: expected $ApprovedEngineSha256, found $actualHash" }
New-Item -ItemType Directory -Force -Path $EvidenceDirectory | Out-Null
$evidencePath = (Resolve-Path -LiteralPath $EvidenceDirectory).Path
$sourceFiles = @(
    'Content\LeagueSandbox-Scripts\Items\Passives\SupportEconomy420.cs',
    'Content\LeagueSandbox-Scripts\Items\Actives\SupportEconomy420.cs',
    'Content\LeagueSandbox-Scripts\Buffs\SupportEconomy420.cs',
    'tools\SupportEconomyTests\Program.cs',
    'tools\SupportEconomyTests\Run-Acceptance.ps1'
)
$sourceManifest = @($sourceFiles | ForEach-Object {
    [pscustomobject]@{ path = $_; sha256 = (Get-FileHash -LiteralPath (Join-Path $repoRoot $_) -Algorithm SHA256).Hash }
})
$sourceManifest | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $evidencePath 'source-manifest.json') -Encoding UTF8
& $Dotnet build (Join-Path $PSScriptRoot 'SupportEconomyTests.csproj') -c Release --no-dependencies --no-restore *> (Join-Path $evidencePath 'build.log')
if ($LASTEXITCODE -ne 0) { throw "Harness build failed; see $evidencePath\build.log" }
$probeOutput = Join-Path $PSScriptRoot 'bin\Release\net6.0'
Get-ChildItem -LiteralPath $coreOutput -Filter '*.dll' | Copy-Item -Destination $probeOutput -Force
$copiedHash = (Get-FileHash -LiteralPath (Join-Path $probeOutput 'GameServerLib.dll') -Algorithm SHA256).Hash
if ($copiedHash -ne $ApprovedEngineSha256) { throw 'Copied engine did not match approved SHA-256.' }
Push-Location -LiteralPath $repoRoot
try {
    & $Dotnet (Join-Path $probeOutput 'SupportEconomyTests.dll') $Config (Join-Path $evidencePath 'results.json') $Port *> (Join-Path $evidencePath 'runtime.log')
    $probeExitCode = $LASTEXITCODE
} finally { Pop-Location }
if ($probeExitCode -ne 0) { throw "Support acceptance failed; see $evidencePath\results.json and runtime.log" }
$result = Get-Content -Raw -LiteralPath (Join-Path $evidencePath 'results.json') | ConvertFrom-Json
Write-Output "Support acceptance: $(@($result.checks.PSObject.Properties).Count) checks; passed_all=$($result.passed_all); engine=$($result.engine.sha256); results=$evidencePath\results.json"
