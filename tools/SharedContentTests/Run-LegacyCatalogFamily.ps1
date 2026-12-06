#requires -Version 7
[CmdletBinding()]
param(
 [Parameter(Mandatory)][ValidateSet('base','vision','jungle','support')][string]$Family,
 [Parameter(Mandatory)][string]$DotnetPath,
 [Parameter(Mandatory)][string]$ConfigPath,
 [Parameter(Mandatory)][string]$ReferenceItemsPath,
 [Parameter(Mandatory)][string]$ContentIdentityPath,
 [Parameter(Mandatory)][string]$ExpectedEngineSha256,
 [Parameter(Mandatory)][string]$OutputDirectory,
 [int]$StartPort=64500,
 [switch]$ProbeOnly
)
$ErrorActionPreference='Stop'
$repo=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$output=[IO.Path]::GetFullPath($OutputDirectory)
$engine=Join-Path $repo 'GameServerLib/bin/Release/net6.0/GameServerLib.dll'
if((Get-FileHash -LiteralPath $engine -Algorithm SHA256).Hash-ne$ExpectedEngineSha256){throw 'Common Release engine differs from approved runtime.'}
$project=switch($Family){base{'tools/SharedContentTests/BaseItems/BaseItems.csproj'};vision{'tools/VisionItemTests/VisionItemTests.csproj'};jungle{'tools/JungleItemTests/JungleItemTests.csproj'};support{'tools/SupportEconomyTests/SupportEconomyTests.csproj'}}
$dll=switch($Family){base{'tools/SharedContentTests/BaseItems/bin/Release/net6.0/BaseItems.dll'};vision{'tools/VisionItemTests/bin/Release/net6.0/VisionItemTests.dll'};jungle{'tools/JungleItemTests/bin/Release/net6.0/JungleItemTests.dll'};support{'tools/SupportEconomyTests/bin/Release/net6.0/SupportEconomyTests.dll'}}
$cases=switch($Family){
 base{@{name='base-items';arguments=@()}}
 vision{foreach($name in @('green','pink','limits','ruby','expiry','yellow','yellow9','greatergreen','greaterpink','sweep','oracle','orb','farsight','ordered_attack','inventory','sale_lock','upgrade','players','overlap','sweep9','orb9')){@{name=$name;arguments=@($name)}}}
 jungle{foreach($champion in @('Amumu','Warwick','XinZhao')){foreach($name in @('buy','machete','blue','devourer','stats','smite','respawn','upgrade')){@{name="$champion-$name";arguments=@($name,$champion)}}}}
 support{@{name='support';arguments=@()}}
}
$cases=@($cases);$results=@($cases|ForEach-Object {Join-Path $output ($_.name+'.json')})
Push-Location $repo
try {
 if($ProbeOnly){
  for($index=0;$index-lt$cases.Count;$index++){
   $case=$cases[$index];$result=$results[$index];if(Test-Path -LiteralPath $result){throw "Results must be new: $result"}
   $arguments=switch($Family){
    base{@($dll,$ConfigPath,(Join-Path $output 'base-candidate.json'),$result,[string]($StartPort+$index))}
    vision{@($dll,$ConfigPath,$result,$case.arguments[0],[string]($StartPort+$index))}
    default{@($dll,$ConfigPath,$result,[string]($StartPort+$index))+$case.arguments}
   }
   & $DotnetPath @arguments *> (Join-Path $output ($case.name+'.log'))
   if($LASTEXITCODE-ne0){throw "Real probe failed: $($case.name). Preserved $result"}
   $r=Get-Content -LiteralPath $result -Raw|ConvertFrom-Json -AsHashtable
   $reported=if($r.engineSha256){$r.engineSha256}elseif($r.librarySha256){$r.librarySha256}else{$r.engine.sha256}
   if($reported-ne$ExpectedEngineSha256-or-not($r.passed_all-or$r.passed)-or($r.failures-and@($r.failures).Count)-or($r.scriptErrors-and@($r.scriptErrors).Count)){throw "Unaccepted result: $result"}
  }
  exit 0
 }
 if(Test-Path -LiteralPath $output){throw 'Family evidence directory must be new.'}
 $null=New-Item -ItemType Directory -Path $output
 $profile=Join-Path $output 'input-profile.json';Copy-Item -LiteralPath $ConfigPath -Destination $profile
 & $DotnetPath build $project -c Release -p:BuildProjectReferences=false *> (Join-Path $output 'build.log')
 if($LASTEXITCODE-ne0){throw 'Isolated family fixture build failed.'}
 $copiedEngine=Join-Path (Split-Path -Parent $dll) 'GameServerLib.dll'
 if((Get-FileHash -LiteralPath $copiedEngine -Algorithm SHA256).Hash-ne$ExpectedEngineSha256){throw 'Fixture loaded a different common runtime.'}
 if($Family-eq'base'){& (Join-Path $PSScriptRoot 'New-SupportedCatalog.ps1') -ReferenceItemsPath $ReferenceItemsPath -OutputPath (Join-Path $output 'base-candidate.json')}
 $attestation=Join-Path $output 'content-run.json'
 & (Join-Path $PSScriptRoot 'Invoke-ContentBoundProbe.ps1') -ContentPath (Join-Path $repo 'Content') -Executable (Get-Command pwsh).Source -ArgumentList @(
  '-NoProfile','-File',$PSCommandPath,'-Family',$Family,'-DotnetPath',$DotnetPath,'-ConfigPath',$profile,'-ReferenceItemsPath',$ReferenceItemsPath,'-ContentIdentityPath',$ContentIdentityPath,'-ExpectedEngineSha256',$ExpectedEngineSha256,'-OutputDirectory',$output,'-StartPort',[string]$StartPort,'-ProbeOnly'
 ) -ResultPath $results -OutputPath $attestation
 $identity=Get-Content -LiteralPath $ContentIdentityPath -Raw|ConvertFrom-Json -AsHashtable
 $run=Get-Content -LiteralPath $attestation -Raw|ConvertFrom-Json -AsHashtable
 if($run.contentBeforeSha256-ne$identity.fingerprintSha256-or$run.contentAfterSha256-ne$identity.fingerprintSha256){throw 'Family ran on content different from the final declared identity.'}
 $acceptance=$null
 if($Family-ne'base'){
  $ids=switch($Family){vision{@(2043,2044,2045,2049,3340,3341,3342,3361,3362,3363,3364)};jungle{@(1039,3706,3707,3709,3710)};support{@(3069,3096,3097,3098,3301,3302,3303)}}
  $acceptance=Join-Path $output 'family-acceptance.json'
  $limits=@('Reviewed original bounded family scope, freshly rerun on final content/runtime; not complete match or universal historical fidelity.')
  if($Family-eq'support'){$limits+=@('Support fixture includes diagnostics for excluded3401/3092; those IDs are not admitted by this acceptance.')}
  & (Join-Path $PSScriptRoot 'New-CatalogFamilyAcceptance.ps1') -Family $Family -ValidatedItemIds $ids -ResultPath $results -EnginePath $engine -OutputPath $acceptance -ReferencePath @($ReferenceItemsPath) -ContentIdentityPath $ContentIdentityPath -ContentAttestationPath @($attestation) -Limitations $limits
 }
 $total=0
 foreach($path in $results){$r=Get-Content -LiteralPath $path -Raw|ConvertFrom-Json -AsHashtable;if($Family-eq'base'){foreach($item in $r.items.Values){$total+=$item.checks.Count}}else{$total+=$r.checks.Count}}
 [ordered]@{schemaVersion=1;family=$Family;passed=$true;engineSha256=$ExpectedEngineSha256;processes=$cases.Count;checks=$total;results=$results;contentAttestation=$attestation;contentIdentityPath=$ContentIdentityPath;profilePath=$profile;profileSha256=(Get-FileHash -LiteralPath $profile -Algorithm SHA256).Hash.ToLowerInvariant();fixtureAssemblyPath=[IO.Path]::GetFullPath($dll);fixtureAssemblySha256=(Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash.ToLowerInvariant();familyAcceptance=$acceptance}|ConvertTo-Json -Depth 15|Set-Content -LiteralPath (Join-Path $output 'summary.json') -Encoding utf8NoBOM
 Write-Output "$Family accepted: $total checks in $($cases.Count) processes."
} finally {Pop-Location}
