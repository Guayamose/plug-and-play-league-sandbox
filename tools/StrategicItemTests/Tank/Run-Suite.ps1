param(
    [Parameter(Mandatory=$true)][Alias('DotnetPath')][string]$Dotnet,
    [Parameter(Mandatory=$true)][string]$OutputDirectory,
    [ValidateRange(64370,64418)][int]$StartPort = 64370,
    [string]$Config = (Join-Path $PSScriptRoot 'config.json'),
    [string]$ExpectedEngineSha256 = ''
)
$ErrorActionPreference = 'Stop'
$tankRepository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
$tankDll = Join-Path $PSScriptRoot 'bin/Release/net6.0/Tank.dll'
$tankDotnet = (Resolve-Path -LiteralPath $Dotnet).Path
$tankConfig = (Resolve-Path -LiteralPath $Config).Path
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$tankOutput = (Resolve-Path -LiteralPath $OutputDirectory).Path
foreach ($tankResultName in @('randuin.json','visage.json','suite.json')) {
    $tankTarget = Join-Path $tankOutput $tankResultName
    if (Test-Path -LiteralPath $tankTarget) { throw "Refusing to overwrite existing evidence: $tankTarget" }
}
$tankFailures = @()
$tankSummaries = @()
Push-Location -LiteralPath $tankRepository
try {
    & $tankDotnet build (Join-Path $PSScriptRoot 'Tank.csproj') -c Release -p:BuildProjectReferences=false *> (Join-Path $tankOutput 'build.log')
    if ($LASTEXITCODE -ne 0) { throw 'Tank fixture build failed; see build.log.' }
    $tankSourceEngine = Join-Path $tankRepository 'GameServerLib/bin/Release/net6.0/GameServerLib.dll'
    $tankCopiedEngine = Join-Path $PSScriptRoot 'bin/Release/net6.0/GameServerLib.dll'
    $tankSourceHash = (Get-FileHash -LiteralPath $tankSourceEngine -Algorithm SHA256).Hash
    $tankCopiedHash = (Get-FileHash -LiteralPath $tankCopiedEngine -Algorithm SHA256).Hash
    if ($tankSourceHash -ne $tankCopiedHash) { throw 'Tank fixture copied a different engine DLL.' }
    if ($ExpectedEngineSha256 -and $tankCopiedHash -ne $ExpectedEngineSha256) { throw "Unexpected engine SHA256: $tankCopiedHash" }
    $tankOffset = 0
    foreach ($tankScenario in @('randuin','visage')) {
        $tankResult = Join-Path $tankOutput "$tankScenario.json"
        $tankLog = Join-Path $tankOutput "$tankScenario.log"
        & $tankDotnet $tankDll $tankConfig $tankResult ($StartPort + $tankOffset) $tankScenario *> $tankLog
        $tankExit = $LASTEXITCODE
        $tankEvidence = Get-Content -LiteralPath $tankResult -Raw | ConvertFrom-Json
        $tankPassed = $tankExit -eq 0 -and $tankEvidence.passed_all -eq $true
        if ($ExpectedEngineSha256 -and $tankEvidence.engineSha256 -ne $ExpectedEngineSha256) { $tankPassed = $false }
        if (-not $tankPassed) { $tankFailures += $tankScenario }
        $tankSummaries += @{ scenario=$tankScenario; result=$tankResult; log=$tankLog; passed=$tankPassed; checks=@($tankEvidence.checks.PSObject.Properties).Count; engineSha256=$tankEvidence.engineSha256 }
        $tankOffset++
    }
} finally { Pop-Location }
@{passed_all=$tankFailures.Count -eq 0; failures=$tankFailures; results=$tankSummaries} | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $tankOutput 'suite.json')
$tankSummaries | ConvertTo-Json -Depth 10
if ($tankFailures.Count) { exit 1 }
exit 0
