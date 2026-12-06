param(
    [string]$DotnetPath = 'dotnet',
    [int]$FirstPort = 59000,
    [string]$ExpectedServerHash,
    [switch]$IncludeXinDashLifecycle
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
$cases = [ordered]@{
    amumu = @('q','qmiss','passive','w','e','r','rank5','negative','death','structures')
    warwick = @('q','passive','w','e','r','r2','r3','r_interrupt','r_death','r_targetdeath','negative')
    xin = @('core','dash','ultimate','expiry','instances','rank5','negative','structures')
}
$assemblies = @{ amumu = 'AmumuTests'; warwick = 'WarwickTests'; xin = 'XinTests' }
if ($IncludeXinDashLifecycle) { $cases.xin += @('e_range','e_timeout','e_ownerdeath','e_targetdeath') }
$summary = @()
Push-Location $repo
try {
    foreach ($champion in $cases.Keys) {
        $folder = Join-Path $PSScriptRoot $champion
        $binary = Join-Path $folder "bin/Release/net6.0/$($assemblies[$champion]).dll"
        if (-not (Test-Path -LiteralPath $binary)) { throw "Build the harness in a coordinated window first: $binary" }
        $serverHash = (Get-FileHash -LiteralPath (Join-Path $folder 'bin/Release/net6.0/GameServerLib.dll') -Algorithm SHA256).Hash
        if ($ExpectedServerHash -and $serverHash -ne $ExpectedServerHash) { throw "Unexpected GameServerLib snapshot for ${champion}: $serverHash" }
        $inputConfig = Get-Content -LiteralPath (Join-Path $folder 'config.json') -Raw | ConvertFrom-Json
        $inputConfig.gameInfo.CONTENT_PATH = Join-Path $repo 'Content'
        $inputConfig.gameInfo.MINION_SPAWNS_ENABLED = $false
        $resultsDir = Join-Path $folder 'results'
        New-Item -ItemType Directory -Path $resultsDir -Force | Out-Null
        Get-ChildItem -LiteralPath (Join-Path $folder 'bin/Release/net6.0') -Filter '*.dll' -File | Get-FileHash -Algorithm SHA256 | Select-Object @{n='file';e={Split-Path -Leaf $_.Path}}, Hash | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $resultsDir 'assembly-snapshot.json') -Encoding utf8
        $resolvedConfig = Join-Path $resultsDir 'resolved-config.json'
        $inputConfig | ConvertTo-Json -Depth 50 | Set-Content -LiteralPath $resolvedConfig -Encoding utf8
        foreach ($case in $cases[$champion]) {
            $resultFile = Join-Path $resultsDir "$case.json"
            $logFile = Join-Path $resultsDir "$case.log"
            & $DotnetPath $binary $resolvedConfig $resultFile $FirstPort $case *> $logFile
            $processCode = $LASTEXITCODE
            $result = Get-Content -LiteralPath $resultFile -Raw | ConvertFrom-Json
            $assertions = @($result.checks.PSObject.Properties)
            $failures = @($assertions | Where-Object { -not $_.Value.passed } | ForEach-Object Name)
            $summary += [pscustomobject]@{ champion = $champion; scenario = $case; server_sha256 = $serverHash; passed_all = $result.passed_all; exit_code = $processCode; assertions = $assertions.Count; failures = $failures }
            Write-Output "$champion/$case : $($result.passed_all) ($($assertions.Count) assertions)"
            $FirstPort++
        }
    }
}
finally { Pop-Location }
$summary | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'summary.json') -Encoding utf8
if (@($summary | Where-Object { -not $_.passed_all -or $_.exit_code -ne 0 }).Count) { exit 1 }
exit 0
