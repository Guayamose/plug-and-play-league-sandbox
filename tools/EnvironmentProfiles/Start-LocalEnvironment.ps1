#requires -Version 7
[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$DotnetPath,
 [Parameter(Mandatory)][string]$RunDirectory,
 [int]$Seed=420,
 [ValidateRange(1,65535)][int]$Port=55240,
 [ValidateRange(50,7200000)][int]$EpisodeMaxMs=3600000,
 [string]$PythonPath='python',
 [string]$ConfigPath,
 [string]$CatalogPath=(Join-Path $PSScriptRoot '../SharedContentTests/supported-catalog-420.json'),
 [string]$WorkerPath=(Join-Path $PSScriptRoot '../EnvironmentWorker/bin/Release/net6.0/EnvironmentWorker.dll'),
 [switch]$PrivilegedTelemetry
)
$ErrorActionPreference='Stop'
if($EpisodeMaxMs%50-ne0){throw 'EpisodeMaxMs must be a multiple of the fixed50ms step.'}
$repo=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$run=[IO.Path]::GetFullPath($RunDirectory)
if(Test-Path -LiteralPath $run){throw 'RunDirectory must be new; each episode preserves its own inputs and logs.'}
$worker=(Resolve-Path -LiteralPath $WorkerPath).Path
$catalog=(Resolve-Path -LiteralPath $CatalogPath).Path
$c=Get-Content -LiteralPath $catalog -Raw|ConvertFrom-Json
if($c.status-ne'accepted'-or-not$c.policy.requireInventoryConstraints-or$c.policy.inventoryConstraintContract-ne'map11-shop-4.20-v1'){throw 'Recommended launch requires the accepted strict map11 catalog.'}
$engineHash=(Get-FileHash -LiteralPath (Join-Path (Split-Path -Parent $worker) 'GameServerLib.dll') -Algorithm SHA256).Hash
if($c.validation.engineSha256-ne$engineHash){throw 'Catalog acceptance and actual worker engine hashes differ. Revalidate this runtime before recommended launch.'}
if($c.revision-ge2){
 . (Join-Path $PSScriptRoot '../SharedContentTests/Common-ContentIdentity.ps1')
 $identity=Get-CatalogContentIdentity (Join-Path $repo 'Content')
 if($c.validation.contentIdentity.kind-ne$identity.kind-or$c.validation.contentIdentity.fingerprintSha256-ne$identity.fingerprintSha256-or$c.validation.contentIdentity.fileCount-ne$identity.fileCount){throw 'Catalog acceptance and current runtime Content hashes differ. Revalidate script/data changes before recommended launch.'}
}
$null=New-Item -ItemType Directory -Path $run
$effective=Join-Path $run 'effective-gameinfo.json'
if($ConfigPath){Copy-Item -LiteralPath (Resolve-Path -LiteralPath $ConfigPath).Path -Destination $effective}else{& (Join-Path $PSScriptRoot 'New-LocalProfile.ps1') -OutputPath $effective|Out-Null}
$cfg=Get-Content -LiteralPath $effective -Raw|ConvertFrom-Json
. (Join-Path $PSScriptRoot 'Common-Profile.ps1')
$profileMap=Get-Content -LiteralPath $effective -Raw|ConvertFrom-Json -AsHashtable
$reviewedRoster=@('Garen','Malphite','Darius','Amumu','Warwick','XinZhao','Annie','Brand','Veigar','Ezreal','Ashe','Tristana','Leona','Janna','Blitzcrank')
foreach($actor in $profileMap.players){if($actor.champion-cnotin$reviewedRoster){throw ('Unreviewed champion: '+$actor.champion)};Assert-Page $actor ('actor'+$actor.playerId)}
foreach($flag in @('MANACOSTS_ENABLED','COOLDOWNS_ENABLED','MINION_SPAWNS_ENABLED')){if($cfg.gameInfo.$flag-isnot[bool]-or-not$cfg.gameInfo.$flag){throw "Normal profile needs $flag=true."}}
if($cfg.gameInfo.CHEATS_ENABLED-isnot[bool]-or$cfg.gameInfo.CHEATS_ENABLED-or$cfg.game.map-ne11-or$cfg.game.gameMode-cne'CLASSIC'-or$cfg.game.dataPackage-cne'LeagueSandbox-Scripts'-or$cfg.players.Count-ne10){throw 'Expected normal10actor map11 CLASSIC profile.'}
if((Resolve-Path -LiteralPath $cfg.gameInfo.CONTENT_PATH).Path-ne(Join-Path $repo 'Content')){throw 'CONTENT_PATH must identify this checkout Content.'}
Copy-Item -LiteralPath $catalog -Destination (Join-Path $run 'item-catalog.json')
$arguments=@((Join-Path $repo 'tools/EnvironmentWorker/manual_client.py'),'--dotnet',$DotnetPath,'--dll',$worker,'--config',$effective,'--seed',[string]$Seed,'--port',[string]$Port,'--fixed-step-ms','50','--episode-max-ms',[string]$EpisodeMaxMs,'--item-catalog',(Join-Path $run 'item-catalog.json'),'--log',(Join-Path $run 'worker.stderr.log'),'--trace',(Join-Path $run 'commands-responses.jsonl'))
if($PrivilegedTelemetry){$arguments+=@('--privileged-telemetry-file',(Join-Path $run 'world.privileged.jsonl'))}
[ordered]@{schemaVersion=1;seed=$Seed;port=$Port;fixedStepMs=50;episodeMaxMs=$EpisodeMaxMs;python=$PythonPath;arguments=$arguments;workingDirectory=$repo;profileSha256=(Get-FileHash -LiteralPath $effective -Algorithm SHA256).Hash;catalogSha256=(Get-FileHash -LiteralPath $catalog -Algorithm SHA256).Hash;workerSha256=(Get-FileHash -LiteralPath $worker -Algorithm SHA256).Hash;engineSha256=(Get-FileHash -LiteralPath (Join-Path (Split-Path -Parent $worker) 'GameServerLib.dll') -Algorithm SHA256).Hash;contentIdentity=$c.validation.contentIdentity}|ConvertTo-Json -Depth 12|Set-Content -LiteralPath (Join-Path $run 'launch.json') -Encoding utf8NoBOM
Push-Location $repo
try{& $PythonPath @arguments;if($LASTEXITCODE-ne0){throw "Manual worker client failed ($LASTEXITCODE)."}}finally{Pop-Location}
