#requires -Version 7
[CmdletBinding()]
param(
 [ValidateSet('Garen','Malphite','Darius','Amumu','Warwick','XinZhao','Annie','Brand','Veigar','Ezreal','Ashe','Tristana','Leona','Janna','Blitzcrank')]
 [string]$Champion='Ezreal',
 [switch]$ValidateOnly
)
$ErrorActionPreference='Stop'
$nativeRoot=$PSScriptRoot
$manualRoot=Split-Path -Parent $nativeRoot
$projectRoot=Split-Path -Parent $manualRoot
$toolsRoot=Join-Path $projectRoot 'GameServer\tools\ManualPlay420'
. (Join-Path $toolsRoot 'Common-Isolation.ps1')
$dotnet=Assert-IsolatedPath 'C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una\work\league-sandbox\dotnet-sdk\dotnet.exe' -MustExist
$hostDll=Assert-IsolatedPath (Join-Path $manualRoot 'Runtime\host\ManualPlay420.dll') -MustExist
$guiDll=Join-Path $nativeRoot 'Launcher\NativeProgress.dll'
$clientRoot=Join-Path $nativeRoot 'Client-4.20'
$clientExe=Join-Path $clientRoot 'RADS\solutions\lol_game_client_sln\releases\0.0.1.68\deploy\League of Legends.exe'
$catalog=Join-Path $projectRoot 'GameServer\tools\SharedContentTests\supported-catalog-420.json'
$mutex=$null;$mutexOwned=$false;$run=$null;$gui=$null;$server=$null;$client=$null;$receipt=$null;$failure=$null;$matchReady=$false

function Start-ProgressGui([string[]]$Arguments){
 $info=[Diagnostics.ProcessStartInfo]::new()
 $info.FileName=$dotnet;$info.UseShellExecute=$false;$info.CreateNoWindow=$true
 foreach($argument in @($guiDll)+$Arguments){[void]$info.ArgumentList.Add($argument)}
 $info.Environment['DOTNET_ROOT']=Split-Path -Parent $dotnet
 $info.Environment['DOTNET_ROOT_X64']=Split-Path -Parent $dotnet
 $info.Environment['DOTNET_MULTILEVEL_LOOKUP']='0'
 return [Diagnostics.Process]::Start($info)
}
function Save-Json([string]$Path,$Value){
 $json=$Value|ConvertTo-Json -Depth 10
 [IO.File]::WriteAllText($Path+'.tmp',$json,[Text.UTF8Encoding]::new($false))
 [IO.File]::Move($Path+'.tmp',$Path,$true)
}
function Save-Receipt{
 if(!$receipt){return}
 $receipt.updatedUtc=[DateTime]::UtcNow.ToString('o')
 Save-Json (Join-Path $run 'native-session.json') $receipt
 Save-Json (Join-Path $manualRoot 'NativeSessions\current-native-session.json') $receipt
}
function Progress([string]$Stage,[string]$Message){
 Save-Json (Join-Path $run 'progress.json') ([ordered]@{stage=$Stage;message=$Message})
 $receipt.progressStage=$Stage;Save-Receipt
}
function Read-Json([string]$Path){
 $stream=[IO.FileStream]::new($Path,[IO.FileMode]::Open,[IO.FileAccess]::Read,([IO.FileShare]::ReadWrite-bor[IO.FileShare]::Delete))
 $reader=[IO.StreamReader]::new($stream)
 try{return ($reader.ReadToEnd()|ConvertFrom-Json)}finally{$reader.Dispose()}
}
function Check-Startup{
 if($gui.HasExited){throw [OperationCanceledException]::new('Se ha cancelado el inicio.')}
 if($server -and $server.HasExited){throw 'El servidor de esta partida ha terminado. Consulta los registros de la sesión.'}
 if($client -and $client.HasExited){throw ('El cliente antiguo terminó durante la carga (código '+$client.ExitCode+').')}
}
try{
 $pins=Read-Json (Assert-IsolatedPath (Join-Path $nativeRoot 'native-pins.json') -MustExist)
 $checks=@(
  @($hostDll,$pins.hostSha256),
  @((Join-Path (Split-Path -Parent $hostDll) 'GameServerLib.dll'),$pins.engineSha256),
  @($guiDll,$pins.progressGuiSha256),@($clientExe,$pins.clientSha256),@($catalog,$pins.catalogSha256),
  @((Join-Path (Split-Path -Parent $clientExe) 'd3dx9_39.dll'),$pins.d3dxSha256)
 )
 foreach($check in $checks){$path=Assert-IsolatedPath $check[0] -MustExist;if((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash-ne$check[1]){throw ('La versión preparada no coincide: '+[IO.Path]::GetFileName($path))}}
 if((Get-AuthenticodeSignature -LiteralPath $clientExe).Status-ne'Valid'){throw 'La firma del cliente antiguo no es válida.'}
 if(([Diagnostics.FileVersionInfo]::GetVersionInfo($clientExe).FileVersion)-notmatch'^4\.20\.'){throw 'El ejecutable no es el cliente4.20 preparado.'}
 if($ValidateOnly){[pscustomobject]@{validated=$true;mode='native-normal-user';client=$clientExe;hostSha256=$pins.hostSha256;processesStarted=0;currentLoLModified=$false}|ConvertTo-Json -Compress;return}
 $principal=[Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
 if($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Abre este acceso con permisos normales, sin Ejecutar como administrador.'}
 $sid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
 $mutex=[Threading.Mutex]::new($false,('Local\LoL420Native-'+$sid))
 try{$mutexOwned=$mutex.WaitOne(0)}catch [Threading.AbandonedMutexException]{$mutexOwned=$true}
 if(!$mutexOwned){$notice=Start-ProgressGui -Arguments @('--notice','LoL4.20 nativo ya se está iniciando o está abierto. Usa su ventana.');$notice.WaitForExit();return}
 # Do not stop or reuse a League process belonging to another session.
 $running=@(Get-Process -Name 'League of Legends' -ErrorAction SilentlyContinue)
 if($running.Count){throw 'Ya hay un cliente de partida de League abierto en tu Windows. Ciérralo antes de iniciar esta copia.'}
 $sessionId=[Guid]::NewGuid().ToString('D')
 $run=Assert-IsolatedPath (Join-Path $manualRoot ('NativeSessions\'+$sessionId))
 if(Test-Path -LiteralPath $run){throw 'El directorio de sesión debe ser nuevo.'}
 [void][IO.Directory]::CreateDirectory($run)
 $receipt=[ordered]@{schema=1;sessionId=$sessionId;mode='native-normal-user';createdUtc=[DateTime]::UtcNow.ToString('o');updatedUtc='';state='preparing';progressStage='server';champion=$Champion;clientExe=$clientExe;clientSha256=$pins.clientSha256;hostSha256=$pins.hostSha256;engineSha256=$pins.engineSha256;runDirectory=$run;port=$null;serverPid=$null;clientPid=$null;readyUtc=$null;clientExitCode=$null;serverExitCode=$null;failure=$null;currentLoLModified=$false;usesVirtualMachine=$false}
 Progress 'server' 'Iniciando el servidor local de LoL4.20. La partida se abrirá automáticamente…'
 $gui=Start-ProgressGui -Arguments @('--progress-file',(Join-Path $run 'progress.json'))
 $profile=Join-Path $run 'gameinfo.json'
 & (Join-Path $toolsRoot 'New-ManualProfile.ps1') -OutputPath $profile -Champion $Champion|Out-Null
 $runCatalog=Join-Path $run 'item-catalog.json';Copy-Item -LiteralPath $catalog -Destination $runCatalog
 $used=@([Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveUdpListeners()|ForEach-Object Port)
 $port=63190..63199|Where-Object {$_-notin$used}|Select-Object -First 1
 if(!$port){throw 'Los puertos del entorno manual están ocupados.'}
 $receipt.port=$port
 $serverArguments=@($hostDll,'--config',$profile,'--item-catalog',$runCatalog,'--run-directory',$run,'--port',[string]$port,'--seed','420','--mode','serve','--max-wall-seconds','0')
 $argumentText=($serverArguments|ForEach-Object {ConvertTo-NativeArgument $_})-join' '
 $server=Start-Process -FilePath $dotnet -ArgumentList $argumentText -WorkingDirectory (Split-Path -Parent $hostDll) -RedirectStandardOutput (Join-Path $run 'host.stdout.log') -RedirectStandardError (Join-Path $run 'host.stderr.log') -WindowStyle Hidden -PassThru
 $receipt.serverPid=$server.Id;Save-Receipt
 $deadline=[DateTime]::UtcNow.AddSeconds(90)
 while(!(Test-Path -LiteralPath (Join-Path $run 'ready.json'))){Check-Startup;if([DateTime]::UtcNow-gt$deadline){throw 'El servidor no terminó de prepararse.'};Start-Sleep -Milliseconds 100}
 $ready=Read-Json (Join-Path $run 'ready.json')
 if($ready.processId-ne$server.Id-or$ready.port-ne$port-or!$ready.loopbackVerified-or$ready.bindAddress-ne'127.0.0.1'-or$ready.started-or$ready.humanReady-or$ready.hostSha256-ne$pins.hostSha256-or$ready.engineSha256-ne$pins.engineSha256-or$ready.catalogSha256-ne$pins.catalogSha256-or$ready.profileSha256-ne(Get-FileHash -LiteralPath $profile -Algorithm SHA256).Hash){throw 'La identidad o conexión del servidor no coincide con esta sesión.'}
 $bound=@(Get-NetUDPEndpoint -OwningProcess $server.Id -ErrorAction Stop|Where-Object LocalPort -eq $port)
 if($bound.Count-ne1-or$bound[0].LocalAddress-ne'127.0.0.1'){throw 'El servidor debe escuchar solo en127.0.0.1.'}
 $connectionArgs=@($ready.clientArguments)
 if($connectionArgs.Count-ne4-or$connectionArgs[0]-ne''-or$connectionArgs[1]-ne''-or$connectionArgs[2]-ne''-or$connectionArgs[3]-notmatch('^127\.0\.0\.1 '+$port+' [A-Za-z0-9+/=]+ 1$')){throw 'Los argumentos del cliente no son los de esta partida local.'}
 Progress 'client' 'Servidor preparado. Abriendo el cliente4.20 en tu Windows…'
 $data=Join-Path $run 'ClientData';$profileRoot=Join-Path $data 'profile'
 $roaming=Join-Path $profileRoot 'AppData\Roaming';$local=Join-Path $profileRoot 'AppData\Local';$temp=Join-Path $data 'temp';$programData=Join-Path $data 'ProgramData'
 foreach($directory in @($roaming,$local,$temp,$programData)){[void][IO.Directory]::CreateDirectory($directory)}
 $info=[Diagnostics.ProcessStartInfo]::new()
 $info.FileName=$clientExe;$info.WorkingDirectory=Split-Path -Parent $clientExe;$info.UseShellExecute=$false
 foreach($argument in $connectionArgs){[void]$info.ArgumentList.Add([string]$argument)}
 $info.Environment.Clear()
 $environment=@{APPDATA=$roaming;LOCALAPPDATA=$local;TEMP=$temp;TMP=$temp;USERPROFILE=$profileRoot;HOMEDRIVE=[IO.Path]::GetPathRoot($profileRoot).TrimEnd('\');HOMEPATH=$profileRoot.Substring(2);PROGRAMDATA=$programData;ALLUSERSPROFILE=$programData;SystemRoot='C:\Windows';windir='C:\Windows';PATH=($info.WorkingDirectory+';C:\Windows\System32;C:\Windows\SysWOW64')}
 foreach($key in $environment.Keys){$info.Environment[$key]=$environment[$key]}
 # The 2014 executable has no DPI-aware manifest. Without this child-only
 # compatibility layer Windows scales its resolution and mouse coordinates,
 # which pushes a borderless 4K window outside a high-DPI desktop.
 $info.Environment['__COMPAT_LAYER']='HIGHDPIAWARE'
 $client=[Diagnostics.Process]::Start($info)
 $receipt.clientPid=$client.Id;$receipt.state='loading';Save-Receipt
 $deadline=[DateTime]::UtcNow.AddMinutes(3)
 while(!$matchReady){
  Check-Startup
  if(Test-Path -LiteralPath (Join-Path $run 'status.json')){try{$status=Read-Json (Join-Path $run 'status.json');$matchReady=$status.started-and$status.clientHandshakeReceived-and$status.humanReady}catch [IO.IOException]{}}
  if(!$matchReady-and[DateTime]::UtcNow-gt$deadline){throw 'El cliente no confirmó la carga de la partida. Consulta los registros de esta sesión.'}
  if(!$matchReady){Start-Sleep -Milliseconds 200}
 }
 $receipt.state='running';$receipt.readyUtc=[DateTime]::UtcNow.ToString('o')
 Progress 'ready' 'Partida preparada.'
 [void]$gui.WaitForExit(3000)
 # The native game window is the user's interface. Only these owned process
 # objects are monitored or stopped; never act on a process name or Riot service.
 while(!$client.WaitForExit(1000)){if($server.HasExited){throw 'El servidor local terminó durante la partida.'}}
 $receipt.clientExitCode=$client.ExitCode;$receipt.state='client-closed';Save-Receipt
 if($client.ExitCode-ne0){throw ('El cliente terminó con código '+$client.ExitCode+'. Los registros están en la carpeta de esta sesión.')}
}catch{
 $failure=$_.Exception.Message
 if($receipt){$receipt.state='failed';$receipt.failure=$failure;try{Progress 'error' $failure;if($matchReady-and$gui.HasExited){$gui.Dispose();$gui=Start-ProgressGui -Arguments @('--progress-file',(Join-Path $run 'progress.json'))}}catch{}}
 elseif(Test-Path -LiteralPath $guiDll){$notice=Start-ProgressGui -Arguments @('--notice',$failure);$notice.WaitForExit()}
}finally{
 if($client){try{if(!$client.HasExited){$client.Kill();[void]$client.WaitForExit(5000)}}catch [InvalidOperationException]{} }
 if($server){
  if($run){[IO.File]::WriteAllText((Join-Path $run 'stop.request'),'Native client session ended')}
  try{if(!$server.HasExited-and!$server.WaitForExit(5000)){$server.Kill();[void]$server.WaitForExit(5000)}}catch [InvalidOperationException]{}
  if($server.HasExited-and$receipt){$receipt.serverExitCode=$server.ExitCode}
 }
 if($receipt){if(!$failure){$receipt.state='stopped'};Save-Receipt}
 if($gui-and!$gui.HasExited){if($failure){$gui.WaitForExit()}else{Progress 'closed' 'Sesión terminada.';[void]$gui.WaitForExit(3000)}}
 if($client){$client.Dispose()};if($server){$server.Dispose()};if($gui){$gui.Dispose()}
 if($mutexOwned){$mutex.ReleaseMutex()};if($mutex){$mutex.Dispose()}
}
if($failure){exit 1}
