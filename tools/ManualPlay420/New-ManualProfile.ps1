#requires -Version 7
[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$OutputPath,
 [ValidateSet('Garen','Malphite','Darius','Amumu','Warwick','XinZhao','Annie','Brand','Veigar','Ezreal','Ashe','Tristana','Leona','Janna','Blitzcrank')][string]$Champion='Ezreal'
)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Common-Isolation.ps1')
$repo=Assert-IsolatedPath (Join-Path $PSScriptRoot '../..') -MustExist
$full=Assert-IsolatedPath $OutputPath
if(Test-Path -LiteralPath $full){throw 'Profile destination must be new.'}
$pages=(Get-Content -LiteralPath (Join-Path $repo 'tools/EnvironmentProfiles/loadouts-420.json') -Raw|ConvertFrom-Json -AsHashtable).pages
. (Join-Path $repo 'tools/EnvironmentProfiles/Common-Profile.ps1')
$page=if($Champion-in@('Garen','Darius','Warwick','XinZhao','Ezreal','Ashe','Tristana')){'physical'}elseif($Champion-in@('Malphite','Amumu','Leona','Blitzcrank')){'tank'}elseif($Champion-eq'Janna'){'utility'}else{'magic'}
Assert-Page $pages[$page] $page
$spell=if($Champion-in@('Amumu','Warwick','XinZhao')){'SummonerSmite'}elseif($Champion-in@('Leona','Janna','Blitzcrank')){'SummonerExhaust'}elseif($Champion-in@('Garen','Malphite','Darius')){'SummonerTeleport'}elseif($Champion-in@('Annie','Brand','Veigar')){'SummonerDot'}else{'SummonerHeal'}
$key=[Convert]::ToBase64String([Guid]::NewGuid().ToByteArray())
$player=[ordered]@{playerId=1;blowfishKey=$key;rank='DIAMOND';name='Manual420';champion=$Champion;team='BLUE';skin=0;summoner1=$spell;summoner2='SummonerFlash';ribbon=0;icon=0;runes=$pages[$page].runes;talents=$pages[$page].talents}
$profile=[ordered]@{players=@($player);game=@{map=11;gameMode='CLASSIC';dataPackage='LeagueSandbox-Scripts'};gameInfo=@{MANACOSTS_ENABLED=$true;COOLDOWNS_ENABLED=$true;CHEATS_ENABLED=$false;MINION_SPAWNS_ENABLED=$true;CONTENT_PATH=(Join-Path $repo 'Content');IS_DAMAGE_TEXT_GLOBAL=$false};forcedStart=0}
$null=New-Item -ItemType Directory -Force -Path (Split-Path -Parent $full)
$profile|ConvertTo-Json -Depth 30|Set-Content -LiteralPath $full -Encoding utf8NoBOM
[ordered]@{profile=$full;profileSha256=(Get-FileHash -LiteralPath $full).Hash;champion=$Champion;page=$page;humanActors=1;autoStartClient=$false;forcedStart=0}|ConvertTo-Json|Set-Content -LiteralPath ($full+'.selection.json') -Encoding utf8NoBOM
Write-Output $full
