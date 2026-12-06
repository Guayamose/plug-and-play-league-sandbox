[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$DotnetPath,
 [Parameter(Mandatory)][string]$OutputDirectory,
 [Parameter(Mandatory)][ValidateSet('attack','tank')][string]$Family,
 [Parameter(Mandatory)][string]$ExpectedEngineSha256,
 [int]$StartPort=64490
)
$ErrorActionPreference='Stop'
$repo=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
$destination=[IO.Path]::GetFullPath($OutputDirectory)
$null=New-Item -ItemType Directory -Force -Path $destination
if($Family-eq'attack'){
 $project='tools/FinishedAttackItemTests/FinishedAttackItemTests.csproj'
 $dll='tools/FinishedAttackItemTests/bin/Release/net6.0/FinishedAttackItemTests.dll'
 $config='tools/FinishedAttackItemTests/config.json';$cases=@('pd','sheen','q')
}else{
 $project='tools/FinishedTankItemTests/FinishedTankItemTests.csproj'
 $dll='tools/FinishedTankItemTests/bin/Release/net6.0/FinishedTankItemTests.dll'
 $config='tools/JungleItemTests/config.json';$cases=@('frozen-heart')
}
Push-Location $repo
try {
 & $DotnetPath build $project -c Release -p:BuildProjectReferences=false *> (Join-Path $destination 'build.log')
 if($LASTEXITCODE-ne0){throw "Legacy $Family fixture build failed."}
 $copiedEngine=Join-Path (Split-Path -Parent $dll) 'GameServerLib.dll'
 if((Get-FileHash -LiteralPath $copiedEngine -Algorithm SHA256).Hash-ne$ExpectedEngineSha256){throw "Legacy $Family fixture engine mismatch."}
 $summary=@();$total=0
 for($i=0;$i-lt$cases.Count;$i++){
  $scenario=$cases[$i];$result=Join-Path $destination "$scenario.json"
  if(Test-Path -LiteralPath $result){throw "Legacy result must be new: $result"}
  $arguments=@($dll,$config,$result,($StartPort+$i))
  if($Family-eq'attack'){$arguments+=@($scenario)}
  & $DotnetPath @arguments *> (Join-Path $destination "$scenario.log")
  $exitCode=$LASTEXITCODE;$data=Get-Content -LiteralPath $result -Raw|ConvertFrom-Json
  $reported=if($data.engineSha256){$data.engineSha256}else{$data.librarySha256}
  if($exitCode-ne0-or-not$data.passed_all-or$reported-ne$ExpectedEngineSha256){throw "Legacy scenario failed: $scenario"}
  $count=@($data.checks.PSObject.Properties).Count;$total+=$count
  $summary+=@([ordered]@{scenario=$scenario;resultPath=$result;checks=$count;engineSha256=$reported})
 }
 [ordered]@{passed=$true;family=$Family;checks=$total;results=$summary}|ConvertTo-Json -Depth 10|Set-Content -LiteralPath (Join-Path $destination 'suite.json') -Encoding utf8NoBOM
 Write-Output "Legacy $Family`: $total checks passed."
} finally {Pop-Location}
