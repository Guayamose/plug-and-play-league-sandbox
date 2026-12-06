#requires -Version 7
[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$DotnetPath,
 [Parameter(Mandatory)][string]$HostDll,
 [Parameter(Mandatory)][string]$RunDirectory,
 [ValidateSet('Garen','Malphite','Darius','Amumu','Warwick','XinZhao','Annie','Brand','Veigar','Ezreal','Ashe','Tristana','Leona','Janna','Blitzcrank')][string]$Champion='Ezreal',
 [ValidateRange(63190,63199)][int]$Port=63190,
 [int]$Seed=420,
 [ValidateRange(0,86400)][int]$MaxWallSeconds=0,
 [string]$CatalogPath=(Join-Path $PSScriptRoot '../SharedContentTests/supported-catalog-420.json'),
 [switch]$LaunchClient,
 [string]$IsolatedClientRoot,
 [string]$ClientExe,
 [string]$ExpectedClientSha256,
 [string]$LowIntegrityHelperDll
)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Common-Isolation.ps1')
$dotnet=Assert-IsolatedPath $DotnetPath -MustExist;$hostDll=Assert-IsolatedPath $HostDll -MustExist;$run=Assert-IsolatedPath $RunDirectory;$catalog=Assert-IsolatedPath $CatalogPath -MustExist
if(Test-Path -LiteralPath $run){throw 'RunDirectory must be new.'}
$client=$null;$clientVersion=$null;$helper=$null;$helperProcess=$null
if($LaunchClient){
 if(-not$run.StartsWith('C:\Users\Rafa Pradillo\Desktop\lol_bots\ManualPlay-4.20\ServerRuns\',[StringComparison]::OrdinalIgnoreCase)){throw 'Client launch records must stay in the Medium-integrity manual ServerRuns directory.'}
 if(-not[IO.Path]::IsPathFullyQualified($ClientExe)-or[string]::IsNullOrWhiteSpace($IsolatedClientRoot)-or$ExpectedClientSha256-notmatch'^[0-9a-fA-F]{64}$'){throw 'Explicit absolute isolated client executable/root and pinned SHA256 are required.'}
 $client=Assert-Within $ClientExe $IsolatedClientRoot
 if((Assert-IsolatedPath $IsolatedClientRoot -MustExist)-ine'C:\Users\Rafa Pradillo\Desktop\lol_bots\Client-4.20'){throw 'Only the new isolated Client-4.20 root is allowed.'}
 $helper=Assert-IsolatedPath $LowIntegrityHelperDll -MustExist
 if([IO.Path]::GetFileName($helper)-ine'ManualLowIntegrity.dll'){throw 'The mandatory low-integrity helper is required; no normal-token fallback exists.'}
 if([IO.Path]::GetFileName($client)-ine'League of Legends.exe'){throw 'Only the explicitly pinned old game executable is allowed.'}
 if((Get-FileHash -LiteralPath $client).Hash-ne$ExpectedClientSha256){throw 'Isolated client executable hash mismatch.'}
 $clientVersion=[Diagnostics.FileVersionInfo]::GetVersionInfo($client).FileVersion
 if($clientVersion-and$clientVersion-notmatch'^4\.20(?:\.|\s|$)'){throw ('Expected4.20 client; isolated executable reports '+$clientVersion)}
}
$null=New-Item -ItemType Directory -Path $run
$profile=Join-Path $run 'gameinfo.json'
& (Join-Path $PSScriptRoot 'New-ManualProfile.ps1') -OutputPath $profile -Champion $Champion|Out-Null
Copy-Item -LiteralPath $catalog -Destination (Join-Path $run 'item-catalog.json')
$arguments=@($hostDll,'--config',$profile,'--item-catalog',(Join-Path $run 'item-catalog.json'),'--run-directory',$run,'--port',[string]$Port,'--seed',[string]$Seed,'--mode','serve','--max-wall-seconds',[string]$MaxWallSeconds)
$argumentText=($arguments|ForEach-Object {ConvertTo-NativeArgument $_})-join' '
$server=Start-Process -FilePath $dotnet -ArgumentList $argumentText -WorkingDirectory (Split-Path -Parent $hostDll) -RedirectStandardOutput (Join-Path $run 'host.stdout.log') -RedirectStandardError (Join-Path $run 'host.stderr.log') -WindowStyle Hidden -PassThru
$plan=[ordered]@{schemaVersion=1;autoStartClient=$false;clientExplicitlyRequested=[bool]$LaunchClient;dotnetPath=$dotnet;hostDll=$hostDll;hostSha256=(Get-FileHash -LiteralPath $hostDll).Hash;runDirectory=$run;port=$Port;bindAddress='127.0.0.1';hostProcessId=$server.Id;champion=$Champion;clientExe=$client;clientVersion=$clientVersion;clientProcessId=$null;lowIntegrityHelperProcessId=$null;lowIntegrityHelperDll=$helper;arguments=$arguments;createdUtc=[DateTime]::UtcNow}
$plan|ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $run 'launch.json') -Encoding utf8NoBOM
try{
 $deadline=[DateTime]::UtcNow.AddSeconds(90)
 while(-not(Test-Path -LiteralPath (Join-Path $run 'ready.json'))){
  if($server.HasExited){throw ('Manual host exited before ready; inspect '+$run)}
  if([DateTime]::UtcNow-gt$deadline){throw 'Manual host readiness timeout.'}
  Start-Sleep -Milliseconds 100
 }
 $ready=Get-Content -LiteralPath (Join-Path $run 'ready.json') -Raw|ConvertFrom-Json
 if(-not$ready.loopbackVerified-or$ready.bindAddress-ne'127.0.0.1'-or$ready.started-or$ready.humanReady){throw 'Expected isolated loopback host waiting for the real human client.'}
 if(Get-Command Get-NetUDPEndpoint -ErrorAction SilentlyContinue){
  $bound=@(Get-NetUDPEndpoint -OwningProcess $server.Id -ErrorAction Stop|Where-Object LocalPort -eq $Port)
  if($bound.Count-ne1-or$bound[0].LocalAddress-ne'127.0.0.1'){throw 'OS UDP binding verification failed.'}
 }
 if($LaunchClient){
  $sessionName=[IO.Path]::GetFileName($run)+'-'+[Guid]::NewGuid().ToString('N').Substring(0,8)
  $clientDataRoot=Assert-IsolatedPath (Join-Path 'C:\Users\Rafa Pradillo\Desktop\lol_bots\ManualPlay-4.20\ClientData' $sessionName)
  $profileRoot=Join-Path $clientDataRoot 'profile';$roaming=Join-Path $profileRoot 'AppData/Roaming';$local=Join-Path $profileRoot 'AppData/Local';$temp=Join-Path $clientDataRoot 'temp';$programData=Join-Path $clientDataRoot 'ProgramData'
  foreach($directory in @($roaming,$local,$temp,$programData)){$null=New-Item -ItemType Directory -Force -Path $directory}
  $environment=[ordered]@{APPDATA=$roaming;LOCALAPPDATA=$local;TEMP=$temp;TMP=$temp;USERPROFILE=$profileRoot;HOMEDRIVE=[IO.Path]::GetPathRoot($profileRoot).TrimEnd('\');HOMEPATH=$profileRoot.Substring(2);PROGRAMDATA=$programData;ALLUSERSPROFILE=$programData;SystemRoot='C:\Windows';windir='C:\Windows';PATH=((Split-Path -Parent $client)+';C:\Windows\System32;C:\Windows\SysWOW64')}
  $request=Join-Path $run 'client-launch-request.json';$state=Join-Path $run 'client-low-integrity.json'
  [ordered]@{clientRoot=$IsolatedClientRoot;exe=$client;cwd=(Split-Path -Parent $client);args=@($ready.clientArguments);environment=$environment;expectedSha256=$ExpectedClientSha256}|ConvertTo-Json -Depth 8|Set-Content -LiteralPath $request -Encoding utf8NoBOM
  $helperArguments=(@($helper,'launch','--request',$request,'--state',$state)|ForEach-Object {ConvertTo-NativeArgument $_})-join' '
  $helperProcess=Start-Process -FilePath $dotnet -ArgumentList $helperArguments -WorkingDirectory (Split-Path -Parent $helper) -RedirectStandardOutput (Join-Path $run 'low-integrity.stdout.log') -RedirectStandardError (Join-Path $run 'low-integrity.stderr.log') -WindowStyle Hidden -PassThru
  $plan.lowIntegrityHelperProcessId=$helperProcess.Id
  $deadline=[DateTime]::UtcNow.AddSeconds(30)
  while(-not(Test-Path -LiteralPath $state)){
   if($helperProcess.HasExited){throw 'Low-integrity helper exited before verified launch; no normal-token fallback.'}
   if([DateTime]::UtcNow-gt$deadline){throw 'Low-integrity verification timeout; no normal-token fallback.'}
   Start-Sleep -Milliseconds 100
  }
  $verified=Get-Content -LiteralPath $state -Raw|ConvertFrom-Json
  if(-not$verified.lowIntegrity-or$verified.integrityRid-ne4096-or-not$verified.childProcessRestricted-or$verified.helperProcessId-ne$helperProcess.Id){throw 'Low-integrity launch attestation failed.'}
  $plan.clientProcessId=$verified.childPid;$plan.clientSha256=(Get-FileHash -LiteralPath $client).Hash;$plan.lowIntegrityVerified=$true;$plan.clientDataRoot=$clientDataRoot
  $plan|ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $run 'launch.json') -Encoding utf8NoBOM
 }
 [pscustomobject]@{HostProcessId=$server.Id;ClientProcessId=$plan.clientProcessId;RunDirectory=$run;ReadyFile=(Join-Path $run 'ready.json');StatusFile=(Join-Path $run 'status.json');TelemetryFile=(Join-Path $run 'human-telemetry.jsonl');StartedClient=[bool]$LaunchClient}
}catch{
 if($helperProcess-and-not$helperProcess.HasExited){$helperProcess.Kill();$helperProcess.WaitForExit()}
 [IO.File]::WriteAllText((Join-Path $run 'stop.request'),'startup failure')
 if(-not$server.HasExited){$null=$server.WaitForExit(5000)}
 if(-not$server.HasExited){$server.Kill();$server.WaitForExit()}
 throw
}
