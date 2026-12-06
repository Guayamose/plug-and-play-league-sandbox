#requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory)][string]$CapsuleDirectory)
. (Join-Path $PSScriptRoot 'Common.ps1')
$manifest = Read-VerifiedManifest ([IO.Path]::GetFullPath($CapsuleDirectory))
Write-Output "Verified $(@($manifest.files).Count) payload files and manifest checksum. This checks integrity, not authenticity or runtime use."
