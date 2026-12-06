#requires -Version 7
[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$OutputPath,
 [string[]]$BlueRoster=@('Garen','Amumu','Annie','Ashe','Leona'),
 [string[]]$PurpleRoster=@('Malphite','Warwick','Brand','Ezreal','Janna'),
 [string]$LoadoutPath=(Join-Path $PSScriptRoot 'loadouts-420.json'),
 [hashtable]$PageByChampion=@{},
 [string]$RepositoryPath=(Join-Path $PSScriptRoot '../..')
)
$ErrorActionPreference='Stop'
$repo=(Resolve-Path -LiteralPath $RepositoryPath).Path
$roster=@('Garen','Malphite','Darius','Amumu','Warwick','XinZhao','Annie','Brand','Veigar','Ezreal','Ashe','Tristana','Leona','Janna','Blitzcrank')
if($BlueRoster.Count-ne5-or$PurpleRoster.Count-ne5){throw 'Select exactly five actors per team.'}
$pages=(Get-Content -LiteralPath $LoadoutPath -Raw|ConvertFrom-Json -AsHashtable).pages
. (Join-Path $PSScriptRoot 'Common-Profile.ps1')
$players=@();$selected=@{}
foreach($team in @('BLUE','PURPLE')){
 $teamRoster=if($team-eq'BLUE'){$BlueRoster}else{$PurpleRoster}
 foreach($champion in $teamRoster){
  if($champion-cnotin$roster){throw "Unsupported champion '$champion'. Select from: $($roster-join ', ')."}
  $page=if($PageByChampion.ContainsKey($champion)){$PageByChampion[$champion]}elseif($champion-in@('Garen','Darius','Warwick','XinZhao','Ezreal','Ashe','Tristana')){'physical'}elseif($champion-in@('Malphite','Amumu','Leona','Blitzcrank')){'tank'}elseif($champion-eq'Janna'){'utility'}else{'magic'}
  if(-not$pages.ContainsKey($page)){throw "Unknown page '$page'."};Assert-Page $pages[$page] $page
  $playerId=$players.Count+1
  $spell=if($champion-in@('Amumu','Warwick','XinZhao')){'SummonerSmite'}elseif($champion-in@('Leona','Janna','Blitzcrank')){'SummonerExhaust'}elseif($champion-in@('Garen','Malphite','Darius')){'SummonerTeleport'}elseif($champion-in@('Annie','Brand','Veigar')){'SummonerDot'}else{'SummonerHeal'}
  $players+= [ordered]@{playerId=$playerId;blowfishKey='17BLOhi6KZsTtldTsizvHg==';rank='DIAMOND';name="Local-$playerId";champion=$champion;team=$team;skin=0;summoner1=$spell;summoner2='SummonerFlash';ribbon=0;icon=0;runes=$pages[$page].runes;talents=$pages[$page].talents}
  $selected[[string]$playerId]=@{champion=$champion;page=$page}
 }
}
$profile=[ordered]@{players=$players;game=@{map=11;gameMode='CLASSIC';dataPackage='LeagueSandbox-Scripts'};gameInfo=@{MANACOSTS_ENABLED=$true;COOLDOWNS_ENABLED=$true;CHEATS_ENABLED=$false;MINION_SPAWNS_ENABLED=$true;CONTENT_PATH=(Join-Path $repo 'Content');IS_DAMAGE_TEXT_GLOBAL=$false};forcedStart=0}
$full=[IO.Path]::GetFullPath($OutputPath);$null=New-Item -ItemType Directory -Path (Split-Path -Parent $full) -Force
$profile|ConvertTo-Json -Depth 30|Set-Content -LiteralPath $full -Encoding utf8NoBOM
[ordered]@{profile=$full;profileSha256=(Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash;loadoutsSha256=(Get-FileHash -LiteralPath $LoadoutPath -Algorithm SHA256).Hash;players=$selected}|ConvertTo-Json -Depth 12|Set-Content -LiteralPath ($full+'.selection.json') -Encoding utf8NoBOM
Write-Output $full
