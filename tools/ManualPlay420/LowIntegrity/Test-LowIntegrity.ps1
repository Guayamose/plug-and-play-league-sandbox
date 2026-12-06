#requires -Version 7
[CmdletBinding()]
param(
 [string]$DotnetPath='C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una\work\league-sandbox\dotnet-sdk\dotnet.exe',
 [string]$Artifacts='C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una\work\manual-play420\low-integrity'
)
$ErrorActionPreference='Stop'
$work='C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una\work\manual-play420'
if(-not[IO.Path]::GetFullPath($Artifacts).StartsWith($work+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Probe artifacts must stay under authorized owned work.'}
$env:DOTNET_CLI_HOME='C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una\work\league-sandbox\dotnet-home'
$env:NUGET_PACKAGES='C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una\work\league-sandbox\nuget'
& $DotnetPath build (Join-Path $PSScriptRoot 'LowIntegrity.csproj') -c Release -o (Join-Path $Artifacts 'helper') --nologo
if($LASTEXITCODE){throw 'Helper build failed.'}
& $DotnetPath build (Join-Path $PSScriptRoot 'Probe/Probe.csproj') -c Release -o (Join-Path $Artifacts 'probe-bin') --nologo
if($LASTEXITCODE){throw 'Probe build failed.'}
$test=Join-Path $Artifacts ('test-'+[DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfff'))
$low=Join-Path $test 'Low';$medium=Join-Path $test 'Medium'
$null=New-Item -ItemType Directory -Path $low,$medium
# Label exactly the new owned dummy directories; never an ancestor or existing user installation.
& icacls.exe $low /setintegritylevel '(OI)(CI)L'
if($LASTEXITCODE){throw 'Low dummy label failed.'}
& icacls.exe $medium /setintegritylevel '(OI)(CI)M'
if($LASTEXITCODE){throw 'Medium dummy label failed.'}
$exe=Join-Path $Artifacts 'probe-bin/ManualLowIntegrityProbe.exe'
$envBlock=[ordered]@{APPDATA=$low;LOCALAPPDATA=$low;TEMP=$low;TMP=$low;USERPROFILE=$low;PROGRAMDATA=$low;ALLUSERSPROFILE=$low;SystemRoot='C:\Windows';WINDIR='C:\Windows';PATH='C:\Windows\System32';DOTNET_ROOT=(Split-Path -Parent $DotnetPath);DOTNET_EnableDiagnostics='0';DOTNET_CLI_HOME=$low;DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1'}
$request=[ordered]@{clientRoot=(Split-Path -Parent $exe);exe=$exe;cwd=(Split-Path -Parent $exe);args=@($low,$medium);environment=$envBlock;expectedSha256=(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash}
$requestFile=Join-Path $test 'request.json';$state=Join-Path $test 'state.json'
$request|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $requestFile -Encoding utf8NoBOM
& $DotnetPath (Join-Path $Artifacts 'helper/ManualLowIntegrity.dll') probe --request $requestFile --state $state
$exit=$LASTEXITCODE
if($exit){throw ('Low integrity probe failed with exit '+$exit+'; inspect '+$test)}
$result=Get-Content -LiteralPath (Join-Path $low 'probe-result.json') -Raw|ConvertFrom-Json
if(-not$result.mediumWriteDenied-or-not$result.lowWriteSucceeded-or-not$result.childCreationDenied-or-not$result.win32WindowCreated-or(Test-Path -LiteralPath (Join-Path $medium 'must-not-exist.txt'))){throw 'Probe evidence failed.'}
[pscustomobject]@{passed=$true;testDirectory=$test;result=$result;state=(Get-Content -LiteralPath $state -Raw|ConvertFrom-Json)}
