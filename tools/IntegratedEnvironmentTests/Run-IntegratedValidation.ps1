#requires -Version 7
[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$DotnetPath,
 [Parameter(Mandatory)][string]$RunDirectory,
 [string]$WorkerPath=(Join-Path $PSScriptRoot '../EnvironmentWorker/bin/Release/net6.0/EnvironmentWorker.dll'),
 [ValidateSet('Smoke','Full','CrossMatrix','Isolation')][string]$Mode='Smoke',
 [string]$PythonPath='python',
 [string]$CatalogPath,
 [string]$PurchaseCatalogPath,
 [int]$Seed=420,
 [ValidateRange(64700,64840)][int]$Port=64700,
 [string]$ExpectedEngineSha256,
 [int]$Workers=1,
 [int]$Repeats=1
)
$ErrorActionPreference='Stop'
$repo=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$worker=(Resolve-Path -LiteralPath $WorkerPath).Path
$run=[IO.Path]::GetFullPath($RunDirectory)
if(Test-Path -LiteralPath $run){throw 'Use a new RunDirectory; prior evidence is immutable.'}
$engineHash=(Get-FileHash -LiteralPath (Join-Path (Split-Path -Parent $worker) 'GameServerLib.dll') -Algorithm SHA256).Hash
if($ExpectedEngineSha256-and$engineHash-ne$ExpectedEngineSha256){throw 'Supplied worker does not contain the expected common engine.'}
$null=New-Item -ItemType Directory -Path $run
$baseArguments=@('--dotnet',$DotnetPath,'--dll',$worker,'--output',(Join-Path $run 'results'),'--seed',[string]$Seed,'--port',[string]$Port)
if($CatalogPath){$baseArguments+=@('--catalog',(Resolve-Path -LiteralPath $CatalogPath).Path)}
Push-Location $repo
try{
 if($Mode-in@('Smoke','Full','CrossMatrix')){
  $project=if($Mode-eq'CrossMatrix'){'SeededLayoutAudit'}else{'ReadOnlyAudit'}
  $wrapper=Join-Path $run 'wrapper'
  & $DotnetPath build (Join-Path $PSScriptRoot "$project/$project.csproj") -c Release -o $wrapper
  if($LASTEXITCODE-ne0){throw 'Standalone diagnostic wrapper build failed; engine/core is never rebuilt by this script.'}
  $baseArguments+=@('--audit-dll',(Join-Path $wrapper "$project.dll"))
 }
 $script=if($Mode-eq'CrossMatrix'){'cross_matrix.py'}elseif($Mode-eq'Isolation'){'isolation.py'}else{'driver.py'}
 if($Mode-in@('Smoke','Full')){
  $baseArguments+=@('--workers',[string]$Workers,'--repeats',[string]$Repeats)
  if($PurchaseCatalogPath){$baseArguments+=@('--purchase-catalog',(Resolve-Path -LiteralPath $PurchaseCatalogPath).Path)}
  if($Mode-eq'Smoke'){$baseArguments+=@('--rotations','0','--duration-ms','600000','--wall-limit-seconds','300')}
  else{$baseArguments+=@('--duration-ms','2400000','--wall-limit-seconds','1200','--require-full-match')}
 }
 [ordered]@{mode=$Mode;engineSha256=$engineHash;workerSha256=(Get-FileHash -LiteralPath $worker -Algorithm SHA256).Hash;arguments=$baseArguments;script=$script;scriptSha256=(Get-FileHash -LiteralPath (Join-Path $PSScriptRoot $script) -Algorithm SHA256).Hash}|ConvertTo-Json -Depth 10|Set-Content -LiteralPath (Join-Path $run 'launch.json') -Encoding utf8NoBOM
 & $PythonPath (Join-Path $PSScriptRoot $script) @baseArguments
 if($LASTEXITCODE-ne0){throw "Integrated validation reported failed/missing gates; inspect $run/results. No full-match pass is implied."}
}finally{Pop-Location}
