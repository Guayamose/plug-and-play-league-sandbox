#requires -Version 7.0
[CmdletBinding()]
param(
    [string]$RepositoryPath = (Join-Path $PSScriptRoot '../..'),
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory)][string]$EffectiveConfigPath,
    [ValidateSet('Normal', 'Diagnostic', 'Custom')][string]$Mode = 'Normal',
    [string]$RuntimeWorkingDirectory,
    [string]$DotnetPath = 'dotnet',
    [string[]]$RuntimeArtifactPath = @(),
    [string]$RunLabel = ''
)
. (Join-Path $PSScriptRoot 'Common.ps1')
$repo = (Resolve-Path -LiteralPath $RepositoryPath).Path
$output = [IO.Path]::GetFullPath($OutputDirectory)
if ($output.StartsWith($repo.TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or $output -eq $repo) { throw 'OutputDirectory must be outside the checkout.' }
if (Test-Path -LiteralPath $output) { throw 'OutputDirectory must be new; existing output is never overwritten.' }
Assert-NoManifestLink $repo
$configPath = (Resolve-Path -LiteralPath $EffectiveConfigPath).Path
Assert-NoManifestLink $configPath
$configInputHash = Get-ManifestHash $configPath
$config = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json -Depth 100
$content = [string]$config.gameInfo.CONTENT_PATH
if (-not [IO.Path]::IsPathRooted($content)) {
    if (-not $RuntimeWorkingDirectory) { throw 'Relative CONTENT_PATH requires RuntimeWorkingDirectory. Capture the resolved profile; fallback discovery is not inferred.' }
    $content = [IO.Path]::GetFullPath((Join-Path $RuntimeWorkingDirectory $content))
}
$content = (Resolve-Path -LiteralPath $content).Path
if ($content.TrimEnd('\', '/') -ne (Join-Path $repo 'Content').TrimEnd('\', '/')) { throw 'CONTENT_PATH must resolve to this checkout/Content; external content is not captured.' }
$contract = [ordered]@{ protocol = '4.20.0.315'; map = 11; gameMode = 'CLASSIC'; MANACOSTS_ENABLED = $true; COOLDOWNS_ENABLED = $true; MINION_SPAWNS_ENABLED = $true; CHEATS_ENABLED = $false }
$deviations = [Collections.Generic.List[string]]::new()
foreach ($flag in @('MANACOSTS_ENABLED', 'COOLDOWNS_ENABLED', 'MINION_SPAWNS_ENABLED', 'CHEATS_ENABLED')) {
    if ($config.gameInfo.$flag -isnot [bool] -or $config.gameInfo.$flag -ne $contract[$flag]) { $deviations.Add($flag) }
}
if ($config.game.map -ne 11) { $deviations.Add('map') }
if ($config.game.gameMode -cne 'CLASSIC') { $deviations.Add('gameMode') }
if ((Get-Content -LiteralPath (Join-Path $repo 'GameServerLib/Config.cs') -Raw) -notmatch 'Version 4\.20\.0\.315 \[PUBLIC\]') { $deviations.Add('protocol') }
if ($Mode -eq 'Normal' -and $deviations.Count) { throw "Normal contract violated: $($deviations -join ', ')" }
$null = New-Item -ItemType Directory -Path $output
Assert-NoManifestLink $output
$files = [Collections.Generic.List[object]]::new()
$repositories = [Collections.Generic.List[object]]::new()
$excluded = [Collections.Generic.List[object]]::new()
$missing = [Collections.Generic.List[string]]::new()
$sourceFiles = [Collections.Generic.List[object]]::new()

function Copy-Payload([string]$Source, [string]$Relative, [string]$Role) {
    Assert-NoManifestLink $Source
    $before = Get-ManifestHash $Source
    $target = Get-SafeManifestPath $output $Relative
    $null = New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force
    Copy-Item -LiteralPath $Source -Destination $target
    $hash = Get-ManifestHash $target
    if ($hash -ne $before -or (Get-ManifestHash $Source) -ne $hash) { throw "File changed while capturing: $Source. Retry with writers stopped." }
    $files.Add([ordered]@{ path = $Relative; role = $Role; bytes = (Get-Item -LiteralPath $target).Length; sha256 = $hash })
    $sourceFiles.Add([ordered]@{ path = $Source; sha256 = $hash })
}

function Capture-Repository([string]$Directory, [string]$Prefix, [string]$ParentGitlink) {
    $head = (Invoke-ManifestCommand git @('-C', $Directory, 'rev-parse', 'HEAD') $repo).Trim()
    $status = (Invoke-ManifestCommand git @('-C', $Directory, 'status', '--porcelain=v1', '--untracked-files=all') $repo).TrimEnd()
    $record = [ordered]@{ path = $(if ($Prefix) { $Prefix } else { '.' }); head = $head; parentIndexGitlink = $ParentGitlink; statusBefore = $status; statusAfter = $null }
    $repositories.Add($record)
    $stages = (Invoke-ManifestCommand git @('-C', $Directory, 'ls-files', '--stage', '-z') $repo).Split([char]0, [StringSplitOptions]::RemoveEmptyEntries)
    $links = @{}
    foreach ($stage in $stages) {
        if ($stage -match '^160000 ([0-9a-f]+) 0\t(.+)$') { $links[$Matches[2]] = $Matches[1] }
        elseif ($stage -notmatch '^\d+ [0-9a-f]+ 0\t') { throw "Unmerged index in $Directory" }
    }
    $paths = (Invoke-ManifestCommand git @('-C', $Directory, 'ls-files', '--cached', '--others', '--exclude-standard', '-z') $repo).Split([char]0, [StringSplitOptions]::RemoveEmptyEntries) | Sort-Object -Unique
    foreach ($path in $paths) {
        $relative = if ($Prefix) { "$Prefix/$path" } else { $path }
        if (Test-ManifestExcluded $relative) { $excluded.Add([ordered]@{ path = $relative; reason = 'build/cache/credential exclusion' }); continue }
        $source = Get-SafeManifestPath $Directory $path
        if ($links.ContainsKey($path)) {
            Assert-NoManifestLink $source
            if (-not (Test-Path -LiteralPath (Join-Path $source '.git'))) { throw "Uninitialized submodule: $relative" }
            Capture-Repository $source $relative $links[$path]
        }
        elseif (Test-Path -LiteralPath $source -PathType Leaf) { Copy-Payload $source "source/$relative" 'source-content' }
        elseif (-not (Test-Path -LiteralPath $source)) { $missing.Add($relative) }
        else { throw "Unexpected non-file Git entry: $relative" }
    }
    $record.statusAfter = (Invoke-ManifestCommand git @('-C', $Directory, 'status', '--porcelain=v1', '--untracked-files=all') $repo).TrimEnd()
    if ($record.statusAfter -ne $record.statusBefore -or (Invoke-ManifestCommand git @('-C', $Directory, 'rev-parse', 'HEAD') $repo).Trim() -ne $head) { throw "Repository changed while capturing: $Directory" }
}

Capture-Repository $repo '' ''
if ($Mode -eq 'Normal' -and (Get-Content -LiteralPath (Join-Path $output 'source/GameServerLib/Config.cs') -Raw) -notmatch 'Version 4\.20\.0\.315 \[PUBLIC\]') { throw 'Captured source violates the Normal protocol contract.' }
Copy-Payload $configPath 'configuration/effective-gameinfo.json' 'effective-config'
if ((Get-ManifestHash $configPath) -ne $configInputHash) { throw 'Effective config changed since parsing; retry capture.' }
$runtimeIndex = 0
foreach ($artifact in $RuntimeArtifactPath) {
    $runtimeIndex++
    $resolved = (Resolve-Path -LiteralPath $artifact).Path
    Copy-Payload $resolved ("runtime/{0:D3}/{1}" -f $runtimeIndex, [IO.Path]::GetFileName($resolved)) 'runtime-artifact'
}
$projects = [Collections.Generic.List[object]]::new()
foreach ($file in $files | Where-Object { $_.path.EndsWith('.csproj') }) {
    [xml]$projectXml = Get-Content -LiteralPath (Join-Path $output $file.path) -Raw
    $references = @($projectXml.SelectNodes('//PackageReference') | ForEach-Object { [ordered]@{ name = $_.GetAttribute('Include'); version = $_.GetAttribute('Version'); versionElement = $(if ($_.SelectSingleNode('Version')) { $_.SelectSingleNode('Version').InnerText } else { $null }) } })
    $projects.Add([ordered]@{ path = $file.path; targetFrameworks = @($projectXml.SelectNodes('//TargetFramework|//TargetFrameworks') | ForEach-Object InnerText); packageReferences = $references })
}
$dependencyAssets = [Collections.Generic.List[object]]::new()
foreach ($project in $projects) {
    $relativeProject = $project.path.Substring(7)
    $assetsPath = Join-Path (Split-Path -Parent (Join-Path $repo $relativeProject)) 'obj/project.assets.json'
    if (Test-Path -LiteralPath $assetsPath) {
        Assert-NoManifestLink $assetsPath
        $assets = Get-Content -LiteralPath $assetsPath -Raw | ConvertFrom-Json -Depth 100
        $libraries = @($assets.libraries.PSObject.Properties | ForEach-Object {
            [ordered]@{ identity = $_.Name; type = $_.Value.type; sha512 = $(if ($_.Value.PSObject.Properties['sha512']) { $_.Value.sha512 } else { $null }) }
        })
        $dependencyAssets.Add([ordered]@{ project = $project.path; assetsSha256 = Get-ManifestHash $assetsPath; libraries = $libraries; note = 'Observed existing restore metadata; may be stale. Package bytes are not archived.' })
    }
}
$dotnetInfo = $null
$dotnetFailure = $null
try { $dotnetInfo = Invoke-ManifestCommand $DotnetPath @('--info') $repo }
catch { $dotnetFailure = $_.Exception.Message }
foreach ($sourceFile in $sourceFiles) {
    if (-not (Test-Path -LiteralPath $sourceFile.path -PathType Leaf) -or (Get-ManifestHash $sourceFile.path) -ne $sourceFile.sha256) { throw "File changed before capture completed: $($sourceFile.path). Retry with writers stopped." }
}
$manifest = [ordered]@{
    schemaVersion = 1
    capturedAtUtc = [DateTime]::UtcNow.ToString('o')
    runLabel = $RunLabel
    captureKind = 'full-filtered-working-tree-source-capsule'
    repositoryPathAtCapture = $repo
    repositories = @($repositories)
    mode = $Mode
    normalContract = $contract
    contractDeviations = @($deviations)
    effectiveConfiguration = [ordered]@{ payload = 'configuration/effective-gameinfo.json'; inputPath = $configPath; sha256 = (Get-ManifestHash (Join-Path $output 'configuration/effective-gameinfo.json')); runtimeWorkingDirectory = $RuntimeWorkingDirectory; contentRoot = $content; map = $config.game.map; gameMode = $config.game.gameMode; dataPackage = $config.game.dataPackage; flags = $config.gameInfo; forcedStart = $config.forcedStart; playerCount = @($config.players).Count; claimedRuntimeInput = $true }
    toolchain = [ordered]@{ dotnetCommand = $DotnetPath; dotnetInfo = $dotnetInfo; dotnetFailure = $dotnetFailure; powershellVersion = $PSVersionTable.PSVersion.ToString(); os = [Runtime.InteropServices.RuntimeInformation]::OSDescription; architecture = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString(); gitVersion = (Invoke-ManifestCommand git @('--version') $repo).Trim() }
    projects = @($projects)
    observedRestoreMetadata = @($dependencyAssets)
    exclusions = @($excluded)
    trackedButAbsent = @($missing)
    files = @($files | Sort-Object path)
    limitations = @('Filtered source/content reconstruction, not a Git clone or offline dependency archive.', 'Config and mode are supplied claims, not proof that a process loaded them.', 'Capture is not atomic: per-file races and Git status/HEAD changes are checked; a coordinated writer can evade checks. Stop writers for a release capture.', 'Unknown secrets in ordinary source/config files cannot be detected automatically. Review before sharing.', 'Runtime identity is limited to explicitly supplied RuntimeArtifactPath files. No build or execution is performed.', 'No deterministic build, gameplay, network, client, or 5v5 correctness claim. Existing dependency assets may be stale.')
}
$manifest | ConvertTo-Json -Depth 100 | Set-Content -LiteralPath (Join-Path $output 'manifest.json') -Encoding utf8NoBOM
Get-ManifestHash (Join-Path $output 'manifest.json') | Set-Content -LiteralPath (Join-Path $output 'manifest.sha256') -Encoding ascii
$null = Read-VerifiedManifest $output
Write-Output "Captured $($files.Count) files from $($repositories.Count) repositories. Manifest: $(Join-Path $output 'manifest.json')"
