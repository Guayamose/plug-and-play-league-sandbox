#requires -Version 7
[CmdletBinding()]
param([Parameter(Mandatory)][string]$DotnetPath,[Parameter(Mandatory)][string]$OutputDirectory,
 [string]$RuntimeDirectory=(Join-Path $PSScriptRoot '../EnvironmentWorker/bin/Release/net6.0'))
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Common-Isolation.ps1')
$dotnet=Assert-IsolatedPath $DotnetPath -MustExist;$output=Assert-IsolatedPath $OutputDirectory;$runtime=Assert-IsolatedPath $RuntimeDirectory -MustExist
if(Test-Path -LiteralPath $output){throw 'OutputDirectory must be new; no existing runtime is overwritten.'}
$core=Join-Path $runtime 'GameServerLib.dll'
if((Get-FileHash -LiteralPath $core).Hash-ne'3AE91AEC584B9572AEAE43BFC5FC8DE091C05A6253AFD9CB8DC8AC012B9711AB'){throw 'Expected exact validated core.'}
$null=New-Item -ItemType Directory -Path $output
$start=[Diagnostics.ProcessStartInfo]::new($dotnet);$start.UseShellExecute=$false;$start.CreateNoWindow=$true;$start.RedirectStandardOutput=$true;$start.RedirectStandardError=$true
foreach($arg in @('build',(Join-Path $PSScriptRoot 'ManualPlay420.csproj'),'-c','Release','-m:1','-p:BuildProjectReferences=false',('-p:ValidatedRuntimeDir='+$runtime),'-o',$output)){$start.ArgumentList.Add($arg)}
$start.Environment['DOTNET_CLI_HOME']=Join-Path $output '.dotnet-home'
$start.Environment['NUGET_PACKAGES']=Join-Path $ManualAllowedRoots[1] 'work/league-sandbox/nuget'
$start.Environment['DOTNET_SKIP_FIRST_TIME_EXPERIENCE']='1'
$process=[Diagnostics.Process]::Start($start);$stdout=$process.StandardOutput.ReadToEndAsync();$stderr=$process.StandardError.ReadToEndAsync();$process.WaitForExit()
[IO.File]::WriteAllText((Join-Path $output 'build.log'),($stdout.GetAwaiter().GetResult()+$stderr.GetAwaiter().GetResult()))
if($process.ExitCode-ne0){Get-Content -LiteralPath (Join-Path $output 'build.log') -Tail 30;throw 'Manual host build failed.'}
foreach($dll in Get-ChildItem -LiteralPath $runtime -Filter '*.dll' -File){if($dll.Name-eq'EnvironmentWorker.dll'){continue};Copy-Item -LiteralPath $dll.FullName -Destination (Join-Path $output $dll.Name)}
if((Get-FileHash -LiteralPath (Join-Path $output 'GameServerLib.dll')).Hash-ne(Get-FileHash -LiteralPath $core).Hash){throw 'Copied core differs.'}
[ordered]@{schemaVersion=1;host=(Join-Path $output 'ManualPlay420.dll');hostSha256=(Get-FileHash -LiteralPath (Join-Path $output 'ManualPlay420.dll')).Hash;engineSha256=(Get-FileHash -LiteralPath $core).Hash;sourceRuntime=$runtime;buildProjectReferences=$false;dependencies=@(Get-ChildItem -LiteralPath $output -Filter '*.dll' -File|ForEach-Object {@{name=$_.Name;sha256=(Get-FileHash -LiteralPath $_.FullName).Hash}})}|ConvertTo-Json -Depth 8|Set-Content -LiteralPath (Join-Path $output 'manual-host-build.json') -Encoding utf8NoBOM
Write-Output (Join-Path $output 'ManualPlay420.dll')
