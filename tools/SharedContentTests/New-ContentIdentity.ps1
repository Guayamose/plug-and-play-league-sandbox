#requires -Version 7
[CmdletBinding()]
param([Parameter(Mandatory)][string]$ContentPath,[Parameter(Mandatory)][string]$OutputPath)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Common-ContentIdentity.ps1')
$full=[IO.Path]::GetFullPath($OutputPath)
$root=(Resolve-Path -LiteralPath $ContentPath).Path.TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar
if($full.StartsWith($root,[StringComparison]::OrdinalIgnoreCase)){throw 'Identity output must be outside runtime Content.'}
if(Test-Path -LiteralPath $full){throw 'Content identity output must be new.'}
$before=Get-CatalogContentIdentity $ContentPath
$after=Get-CatalogContentIdentity $ContentPath
if($before.fingerprintSha256-ne$after.fingerprintSha256){throw 'Content changed during identity capture. Stop writers and retry.'}
$null=New-Item -ItemType Directory -Path (Split-Path -Parent $full) -Force
$before|ConvertTo-Json -Depth 10|Set-Content -LiteralPath $full -Encoding utf8NoBOM
Write-Output "Content identity: $($before.fileCount) files, $($before.fingerprintSha256)."
