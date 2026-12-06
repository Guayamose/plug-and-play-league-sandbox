param(
    [string]$DotnetPath = 'dotnet',
    [string]$Config,
    [string]$ResultsDirectory = (Join-Path $PSScriptRoot 'work'),
    [ValidateRange(1024, 65535)][int]$Port = 55120
)

$ErrorActionPreference = 'Stop'
$taskRepo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
if (-not $Config) { $Config = Join-Path $taskRepo 'GameServerConsole/Settings/GameInfo.json.template' }
$taskConfig = Get-Content -LiteralPath $Config -Raw | ConvertFrom-Json
$taskConfig.gameInfo.CONTENT_PATH = Join-Path $taskRepo 'Content'
$taskConfig.forcedStart = 0
New-Item -ItemType Directory -Path $ResultsDirectory -Force | Out-Null
$ResultsDirectory = (Resolve-Path -LiteralPath $ResultsDirectory).Path
$taskProfile = Join-Path $ResultsDirectory 'profile.json'
$taskResult = Join-Path $ResultsDirectory 'result.json'
$taskConfig | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $taskProfile -Encoding utf8
$taskProject = Join-Path $PSScriptRoot 'GameplayProbe.csproj'
$taskProgram = Join-Path $PSScriptRoot 'bin/Release/net6.0/GameplayProbe.dll'

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
Push-Location $PSScriptRoot
try {
    & $DotnetPath build $taskProject --configuration Release --nologo --verbosity minimal
    if ($LASTEXITCODE -ne 0) { throw "Probe build failed: $LASTEXITCODE" }
    & $DotnetPath $taskProgram $taskProfile $taskResult $Port
    if ($LASTEXITCODE -ne 0) { throw "Probe failed: $LASTEXITCODE. See $taskResult" }
    Write-Output "Gameplay probe passed. Results: $taskResult"
}
finally {
    Pop-Location
}
