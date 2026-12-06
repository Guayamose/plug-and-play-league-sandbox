#requires -Version 7
[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$ContentPath,
 [Parameter(Mandatory)][string]$Executable,
 [string[]]$ArgumentList=@(),
 [Parameter(Mandatory)][string[]]$ResultPath,
 [Parameter(Mandatory)][string]$OutputPath
)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Common-ContentIdentity.ps1')
$output=[IO.Path]::GetFullPath($OutputPath)
if(Test-Path -LiteralPath $output){throw 'Attestation output must be new.'}
foreach($path in $ResultPath){if(Test-Path -LiteralPath $path){throw "Results must be new to prevent stale evidence: $path"}}
$before=Get-CatalogContentIdentity $ContentPath
$global:LASTEXITCODE=0;$failure=$null
try{& $Executable @ArgumentList;$exitCode=$LASTEXITCODE}catch{$exitCode=1;$failure=$_.Exception.Message}
$after=Get-CatalogContentIdentity $ContentPath
$artifacts=foreach($path in $ResultPath){if(Test-Path -LiteralPath $path -PathType Leaf){$full=(Resolve-Path -LiteralPath $path).Path;[ordered]@{path=$full;sha256=(Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash.ToLowerInvariant()}}}
$passed=$exitCode-eq0-and$before.fingerprintSha256-eq$after.fingerprintSha256-and@($artifacts).Count-eq$ResultPath.Count
$null=New-Item -ItemType Directory -Path (Split-Path -Parent $output) -Force
[ordered]@{schemaVersion=1;kind='content-stable-probe-run-v1';passed=$passed;exitCode=$exitCode;failure=$failure;contentBeforeSha256=$before.fingerprintSha256;contentAfterSha256=$after.fingerprintSha256;contentFileCount=$before.fileCount;executable=$Executable;arguments=$ArgumentList;workingDirectory=(Get-Location).Path;results=@($artifacts);note='This wrapper ran the declared command with new result paths and checked the full content path/hash set before and after. Gameplay assertions remain in the bound results.'}|ConvertTo-Json -Depth 15|Set-Content -LiteralPath $output -Encoding utf8NoBOM
if(-not$passed){throw "Content-bound run failed; preserved attestation: $output"}
Write-Output $output
