#requires -Version 7
[CmdletBinding()]
param(
    [string]$DotnetPath,
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '../../artifacts/training-runtime'),
    [string]$PackageCache
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$output = [IO.Path]::GetFullPath($OutputDirectory)
$timestamp = '2026-12-06T00:00:00Z'
$requiredSdk = '6.0.428'
$sourceEngine = '3ae91aec584b9572aeae43bfc5fc8de091c05a6253afd9cb8dc8ac012b9711ab'
$sourceCatalogHash = 'a63f985f860cd50f6e4068ca5c4e2d57a745fe14e66906d8d86400aeee19e59d'
$expectedFingerprint = 'ede06674083d8b4d2f62fae9977175a98b71a3050960ed02e1153d281a3ec101'

function Get-Sha256([string]$Path) {
    (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}
function Invoke-Dotnet([string[]]$Arguments) {
    & $script:dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed with exit code $LASTEXITCODE." }
}
function Write-Json([string]$Path, $Value) {
    $Value | ConvertTo-Json -Depth 100 | Set-Content -LiteralPath $Path -Encoding utf8NoBOM
}

if (Test-Path -LiteralPath $output) { throw 'OutputDirectory must be new; existing runtime outputs are never overwritten.' }
if ([string]::IsNullOrWhiteSpace($DotnetPath)) {
    $DotnetPath = (Get-Command dotnet -CommandType Application -ErrorAction Stop).Source
}
$dotnet = (Resolve-Path -LiteralPath $DotnetPath).Path
if ($PackageCache) { $PackageCache = [IO.Path]::GetFullPath($PackageCache) }
$packageCacheUsed = if ($PackageCache) { $PackageCache } elseif ($env:NUGET_PACKAGES) { [IO.Path]::GetFullPath($env:NUGET_PACKAGES) } else { $null }

Push-Location -LiteralPath $repo
try {
    $sdk = (& $dotnet --version | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or $sdk -ne $requiredSdk) { throw "SDK $requiredSdk required; selected dotnet reports '$sdk'." }
    $gitRevision = (& git -C $repo rev-parse HEAD | Out-String).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Cannot identify source Git revision.' }
    $sourceDirty = -not [string]::IsNullOrWhiteSpace((& git -C $repo status --porcelain --untracked-files=normal | Out-String))
    if ($LASTEXITCODE -ne 0) { throw 'Cannot inspect source Git state.' }

    $sourceCatalog = Join-Path $repo 'tools/SharedContentTests/supported-catalog-420.json'
    if ((Get-Sha256 $sourceCatalog) -ne $sourceCatalogHash) { throw 'Historical accepted R5 source catalog hash differs.' }
    $catalog = Get-Content -LiteralPath $sourceCatalog -Raw | ConvertFrom-Json -AsHashtable
    if ($catalog.status -ne 'accepted' -or $catalog.revision -ne 2 -or @($catalog.itemIds).Count -ne 74) { throw 'Expected the accepted revision2 74-ID source catalog.' }
    if ($catalog.validation.engineSha256 -ne $sourceEngine) { throw 'Historical source engine identity differs.' }
    . (Join-Path $repo 'tools/SharedContentTests/Common-ContentIdentity.ps1')
    Write-Host 'Checking the accepted 6304-file Content identity...'
    $identity = Get-CatalogContentIdentity (Join-Path $repo 'Content')
    if ($identity.kind -ne 'content-path-sha256-v1' -or $identity.fileCount -ne 6304 -or $identity.fingerprintSha256 -ne $expectedFingerprint) {
        throw 'Content differs from the accepted 6304-file R5 identity; no data is changed or rebound.'
    }
    $sourceIdentity = $catalog.validation.contentIdentity
    if ($sourceIdentity.kind -ne $identity.kind -or $sourceIdentity.fileCount -ne $identity.fileCount -or $sourceIdentity.fingerprintSha256 -ne $identity.fingerprintSha256) {
        throw 'Source catalog Content binding differs.'
    }

    $null = New-Item -ItemType Directory -Path $output
    $project = Join-Path $repo 'tools/EnvironmentWorker/EnvironmentWorker.csproj'
    $properties = @(
        '-p:Deterministic=true',
        '-p:ContinuousIntegrationBuild=true',
        '-p:IncludeSourceRevisionInInformationalVersion=false',
        "-p:PathMap=$repo=/_/pnp",
        "-p:GameServerBuildTimestamp=$timestamp"
    )
    $restore = @('restore', $project, '--nologo') + $properties
    if ($PackageCache) { $restore += @('--packages', $PackageCache) }
    Invoke-Dotnet $restore
    # Build every project reference from source. Rebuild prevents an older bin/obj
    # assembly from being treated as the output of this invocation.
    Invoke-Dotnet (@('build', $project, '-c', 'Release', '-o', $output, '--no-restore', '--nologo', '-t:Rebuild') + $properties)

    $engineHash = Get-Sha256 (Join-Path $output 'GameServerLib.dll')
    $workerHash = Get-Sha256 (Join-Path $output 'EnvironmentWorker.dll')
    Copy-Item -LiteralPath $sourceCatalog -Destination (Join-Path $output 'supported-catalog-420.source-r5.json')
    $catalog.validation.engineSha256 = $engineHash
    $catalog.validation.rebinding = [ordered]@{
        scope = 'fresh source build; runtime verification performed separately'
        sourceEngineSha256 = $sourceEngine
        sourceCatalogSha256 = $sourceCatalogHash
        sourceCatalogFile = 'supported-catalog-420.source-r5.json'
        buildTimestamp = $timestamp
        sourceRevision = $gitRevision
        sourceWorkingTreeDirty = $sourceDirty
        historicalEvidence = 'Other R5 validation evidence is retained as historical context. It does not certify this newly built runtime.'
    }
    $catalogPath = Join-Path $output 'supported-catalog-420.json'
    Write-Json $catalogPath $catalog
    $catalogHash = Get-Sha256 $catalogPath
    $flags = [ordered]@{
        configuration = 'Release'
        deterministic = $true
        continuousIntegrationBuild = $true
        includeSourceRevisionInInformationalVersion = $false
        pathMap = '/_/pnp'
        projectReferencesBuilt = $true
        target = 'Rebuild'
    }
    $runtimeFiles = @(Get-ChildItem -LiteralPath $output -Recurse -File | Where-Object Extension -ne '.pdb' | ForEach-Object {
        [ordered]@{ path = [IO.Path]::GetRelativePath($output, $_.FullName).Replace('\', '/'); sha256 = Get-Sha256 $_.FullName; sizeBytes = $_.Length }
    } | Sort-Object { $_.path })
    $manifest = [ordered]@{
        schemaVersion = 1
        status = 'built_content_bound_pending_validation'
        workerFile = 'EnvironmentWorker.dll'
        engineFile = 'GameServerLib.dll'
        catalogFile = 'supported-catalog-420.json'
        engineSha256 = $engineHash
        workerSha256 = $workerHash
        catalogSha256 = $catalogHash
        contentIdentity = [ordered]@{ kind = $identity.kind; fingerprintSha256 = $identity.fingerprintSha256; fileCount = $identity.fileCount }
        build = [ordered]@{
            sdkVersion = $sdk
            timestamp = $timestamp
            flags = $flags
            sourceGit = [ordered]@{ revision = $gitRevision; workingTreeDirty = $sourceDirty }
            packageCache = $packageCacheUsed
            restore = 'dotnet restore was executed; existing package caches may be reused. No claim of an empty cache or offline fetch.'
        }
        sourceCatalogSha256 = $sourceCatalogHash
        sourceEngineSha256 = $sourceEngine
        files = $runtimeFiles
        fileHashScope = 'All output files except PDB symbols and this manifest. Runtime verification is separate.'
    }
    Write-Json (Join-Path $output 'runtime-manifest.json') $manifest
    [pscustomobject]@{ OutputDirectory = $output; EngineSha256 = $engineHash; WorkerSha256 = $workerHash; CatalogSha256 = $catalogHash; Status = $manifest.status }
}
finally { Pop-Location }
