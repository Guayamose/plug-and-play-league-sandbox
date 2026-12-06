#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$CapsuleDirectory,
    [Parameter(Mandatory)][string]$DestinationDirectory
)
. (Join-Path $PSScriptRoot 'Common.ps1')
$capsule = (Resolve-Path -LiteralPath $CapsuleDirectory).Path
$manifest = Read-VerifiedManifest $capsule
$destination = [IO.Path]::GetFullPath($DestinationDirectory)
if (Test-Path -LiteralPath $destination) { throw 'DestinationDirectory must be new; restore never overwrites or deletes files.' }
$null = New-Item -ItemType Directory -Path $destination
Assert-NoManifestLink $destination
foreach ($entry in $manifest.files) {
    $target = Get-SafeManifestPath $destination $entry.path
    $null = New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force
    Copy-Item -LiteralPath (Get-SafeManifestPath $capsule $entry.path) -Destination $target
}
foreach ($name in @('manifest.json', 'manifest.sha256')) { Copy-Item -LiteralPath (Join-Path $capsule $name) -Destination (Join-Path $destination $name) }
$null = Read-VerifiedManifest $destination
Write-Output "Restored and verified $(@($manifest.files).Count) files. Source: $(Join-Path $destination 'source'). Relocate CONTENT_PATH before running and capture a new manifest."
