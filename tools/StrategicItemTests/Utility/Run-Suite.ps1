param(
    [Parameter(Mandatory = $true)][string]$DotnetPath,
    [Parameter(Mandatory = $true)][string]$OutputDirectory,
    [string]$ConfigPath = (Join-Path $PSScriptRoot 'config.json'),
    [int]$StartPort = 64420,
    [string]$ExpectedEngineSha256 = '',
    [switch]$SkipBuild
)
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$ConfigPath = [IO.Path]::GetFullPath($ConfigPath)
$DotnetPath = [IO.Path]::GetFullPath($DotnetPath)
if ($StartPort -lt 64420 -or $StartPort -gt 64468) { throw 'Utility ports must stay within64420..64469.' }
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
foreach ($name in @('zhonya.json', 'locket.json', 'suite-results.json')) {
    if (Test-Path -LiteralPath (Join-Path $OutputDirectory $name)) { throw "Use a fresh output directory; result already exists: $name" }
}
Push-Location $repoRoot
try {
    if (!$SkipBuild) {
        & $DotnetPath build tools/StrategicItemTests/Utility/UtilityTests.csproj -c Release -p:BuildProjectReferences=false -v:q
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }
    $dll = Join-Path $PSScriptRoot 'bin/Release/net6.0/UtilityTests.dll'
    $engine = Join-Path $PSScriptRoot 'bin/Release/net6.0/GameServerLib.dll'
    $engineSha256 = (Get-FileHash -LiteralPath $engine -Algorithm SHA256).Hash.ToLowerInvariant()
    $rootEngine = Join-Path $repoRoot 'GameServerLib/bin/Release/net6.0/GameServerLib.dll'
    $rootEngineSha256 = (Get-FileHash -LiteralPath $rootEngine -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($engineSha256 -ne $rootEngineSha256) { throw 'Copied fixture engine differs from common Release engine.' }
    if ($ExpectedEngineSha256 -and $engineSha256 -ne $ExpectedEngineSha256.ToLowerInvariant()) { throw 'Unexpected engine hash.' }
    $results = @()
    $index = 0
    foreach ($scenario in @('zhonya', 'locket')) {
        $resultPath = Join-Path $OutputDirectory ($scenario + '.json')
        $logPath = Join-Path $OutputDirectory ($scenario + '.log')
        & $DotnetPath $dll $ConfigPath $resultPath ($StartPort + $index) $scenario *> $logPath
        $exitCode = $LASTEXITCODE
        $index++
        $proof = if (Test-Path -LiteralPath $resultPath) { Get-Content -LiteralPath $resultPath -Raw | ConvertFrom-Json } else { $null }
        $passed = $exitCode -eq 0 -and $null -ne $proof -and $proof.passed_all -and $proof.engineSha256 -eq $engineSha256
        $resultSha = if ($null -ne $proof) { (Get-FileHash -LiteralPath $resultPath -Algorithm SHA256).Hash.ToLowerInvariant() } else { $null }
        $results += [ordered]@{ scenario = $scenario; path = $resultPath; logPath = $logPath; sha256 = $resultSha; passed = $passed; exitCode = $exitCode; checkCount = if ($proof) { @($proof.checks.PSObject.Properties).Count } else { 0 } }
        Write-Output ("UTILITY-SUITE {0}: {1}" -f $scenario, $passed)
    }
    $allPassed = @($results | Where-Object { !$_.passed }).Count -eq 0
    [ordered]@{ schemaVersion = 1; family = 'strategic-utility-420'; passed_all = $allPassed; engineAssemblyPath = $engine; engineSha256 = $engineSha256; results = $results } | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $OutputDirectory 'suite-results.json')
    if (!$allPassed) { exit 1 }
} finally { Pop-Location }
