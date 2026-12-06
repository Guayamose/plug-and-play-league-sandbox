[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$DotnetPath,
 [Parameter(Mandatory)][string]$OutputDirectory,
 [int]$StartPort=64470,
 [string]$ExpectedEngineSha256='E63ED50F5F2C75997B5ADABB9A5D2EB6A428AD1FAD29C0816511D96F8602DE72'
)
$ErrorActionPreference='Stop'
$repo=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
$destination=[IO.Path]::GetFullPath($OutputDirectory)
$null=New-Item -ItemType Directory -Force -Path $destination
Push-Location $repo
try {
 & $DotnetPath build tools/StrategicItemTests/Mage/StrategicMageItemTests.csproj -c Release -p:BuildProjectReferences=false *> (Join-Path $destination 'build.log')
 if($LASTEXITCODE-ne0){throw 'Mage fixture build failed; see build.log.'}
 $actual=(Get-FileHash -LiteralPath 'tools/StrategicItemTests/Mage/bin/Release/net6.0/GameServerLib.dll' -Algorithm SHA256).Hash
 if($actual-ne$ExpectedEngineSha256){throw "Mage fixture engine mismatch: $actual"}
 $result=Join-Path $destination 'morello.json'
 if(Test-Path -LiteralPath $result){throw 'Mage results must use a new path.'}
 & $DotnetPath tools/StrategicItemTests/Mage/bin/Release/net6.0/StrategicMageItemTests.dll tools/FinishedAttackItemTests/config.json $result $StartPort *> (Join-Path $destination 'morello.log')
 if($LASTEXITCODE-ne0){throw 'Mage scenario failed; see morello.log.'}
 $data=Get-Content -LiteralPath $result -Raw|ConvertFrom-Json
 if(-not$data.passed_all-or$data.engineSha256-ne$ExpectedEngineSha256){throw 'Mage result acceptance failed.'}
 Write-Output "Morellonomicon: $(@($data.checks.PSObject.Properties).Count) checks passed; engine $actual"
} finally { Pop-Location }
