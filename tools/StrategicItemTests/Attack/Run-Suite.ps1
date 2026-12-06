param(
    [Parameter(Mandatory=$true)][string]$DotnetPath,
    [Parameter(Mandatory=$true)][string]$OutputDirectory,
    [int]$StartPort = 64340,
    [string]$ExpectedEngineSha256 = 'E63ED50F5F2C75997B5ADABB9A5D2EB6A428AD1FAD29C0816511D96F8602DE72'
)
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$destination = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $destination | Out-Null
$cases = @(@('trinity','Ezreal'), @('q','Ezreal'), @('botrk','Ezreal'), @('rage','Garen'), @('ww','Warwick'), @('priority','Ezreal'))
$entries = @()
Push-Location $repoRoot
try {
    & $DotnetPath build (Join-Path $PSScriptRoot 'Attack.csproj') -c Release -p:BuildProjectReferences=false --nologo -v:q *> (Join-Path $destination 'fixture-build.log')
    if ($LASTEXITCODE -ne 0) { throw 'Attack fixture compilation failed' }
    for ($i=0; $i -lt $cases.Count; $i++) {
        $scenario = $cases[$i][0]
        $champion = $cases[$i][1]
        $resultPath = Join-Path $destination "$scenario.json"
        & $DotnetPath (Join-Path $PSScriptRoot 'bin/Release/net6.0/Attack.dll') (Join-Path $PSScriptRoot 'config.json') $resultPath ($StartPort+$i) $scenario $champion *> (Join-Path $destination "$scenario.log")
        $processExit = $LASTEXITCODE
        $result = Get-Content -LiteralPath $resultPath -Raw | ConvertFrom-Json
        $valid = $processExit -eq 0 -and $result.passed_all -and $result.engineSha256 -eq $ExpectedEngineSha256
        $entries += [ordered]@{ scenario=$scenario; champion=$champion; passed=$valid; processExit=$processExit; resultPath=$resultPath; resultSha256=(Get-FileHash -LiteralPath $resultPath -Algorithm SHA256).Hash; checks=@($result.checks.PSObject.Properties).Count; engineSha256=$result.engineSha256 }
        Write-Output "$scenario passed=$valid checks=$(@($result.checks.PSObject.Properties).Count)"
    }
    $accepted = @($entries | Where-Object { -not $_.passed }).Count -eq 0
    [ordered]@{ passed_all=$accepted; engineSha256=$ExpectedEngineSha256; itemIds=@(3078,3153); results=$entries } | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $destination 'suite.json')
    if (-not $accepted) { exit 1 }
} finally { Pop-Location }

