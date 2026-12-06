param(
    [Parameter(Mandatory=$true)][string]$Dotnet,
    [Parameter(Mandatory=$true)][string]$OutputRoot,
    [Parameter(Mandatory=$true)][string]$ApprovedCoreSha256,
    [int]$FirstPort = 64000
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..')).Path
$out = [System.IO.Path]::GetFullPath($OutputRoot)
$runtime = Join-Path $out 'runtime'
New-Item -ItemType Directory -Force -Path $runtime | Out-Null
Push-Location -LiteralPath $repo
try {
    & $Dotnet build tools/SmiteCampTests/SmiteCampTests.csproj -c Release -p:BuildProjectReferences=false -o $runtime *> (Join-Path $out 'build.log')
    if ($LASTEXITCODE -ne 0) { throw 'Smite fixture build failed; see build.log' }
    Copy-Item -Path (Join-Path $repo 'GameServerLib\bin\Release\net6.0\*.dll') -Destination $runtime -Force
    $core = (Get-FileHash -LiteralPath (Join-Path $runtime 'GameServerLib.dll') -Algorithm SHA256).Hash
    if ($core -ne $ApprovedCoreSha256) { throw "Refusing unapproved core $core" }
    $scenarios = @('rewards','map','krug','gromp','raptor','raptorrange','wolf','death','champion')
    $rows = for ($index = 0; $index -lt $scenarios.Count; $index++) {
        $scenario = $scenarios[$index]
        $result = Join-Path $out "$scenario.json"
        & $Dotnet (Join-Path $runtime 'SmiteCampTests.dll') tools/SmiteCampTests/config.json $result ($FirstPort+$index) $scenario *> (Join-Path $out "$scenario.log")
        $code = $LASTEXITCODE
        if (!(Test-Path -LiteralPath $result)) { throw "$scenario did not write its result" }
        $data = Get-Content -LiteralPath $result -Raw | ConvertFrom-Json
        $passed = $code -eq 0 -and $data.passed_all -and $data.engineSha256 -eq $ApprovedCoreSha256
        [pscustomobject]@{ scenario=$scenario; passed=$passed; checks=@($data.checks.psobject.Properties).Count; result=$result; coreSha256=$data.engineSha256 }
    }
    $manifest = [ordered]@{
        coreSha256=$core
        passedAll=@($rows | Where-Object { !$_.passed }).Count -eq 0
        checks=($rows | Measure-Object checks -Sum).Sum
        scenarios=$rows
    }
    $manifest | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $out 'acceptance.json') -Encoding utf8
    $rows | Format-Table scenario,passed,checks -AutoSize
    if (!$manifest.passedAll) { throw 'Smite validation failed; see acceptance.json and scenario logs' }
}
finally { Pop-Location }
