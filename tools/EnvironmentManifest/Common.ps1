# Requires PowerShell 7. Does not build, restore packages, or modify the checkout.
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Invoke-ManifestCommand([string]$Executable, [string[]]$Arguments, [string]$Directory) {
    $info = [Diagnostics.ProcessStartInfo]::new()
    $info.FileName = $Executable
    $info.WorkingDirectory = $Directory
    $info.UseShellExecute = $false
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $info.StandardOutputEncoding = [Text.UTF8Encoding]::new($false)
    $info.Environment['GIT_OPTIONAL_LOCKS'] = '0'
    foreach ($argument in $Arguments) { $info.ArgumentList.Add($argument) }
    $process = [Diagnostics.Process]::Start($info)
    $outTask = $process.StandardOutput.ReadToEndAsync()
    $errTask = $process.StandardError.ReadToEndAsync()
    $process.WaitForExit()
    $stdout = $outTask.GetAwaiter().GetResult()
    $stderr = $errTask.GetAwaiter().GetResult()
    $exitCode = $process.ExitCode
    $process.Dispose()
    if ($exitCode -ne 0) { throw "$Executable failed ($exitCode): $stderr" }
    return $stdout
}

function Get-ManifestHash([string]$Path) { (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() }

function Get-SafeManifestPath([string]$Root, [string]$Relative) {
    if ([string]::IsNullOrWhiteSpace($Relative) -or $Relative.Contains('\') -or
        [IO.Path]::IsPathRooted($Relative) -or $Relative -match '(^|/)(\.|\.\.)(/|$)' -or $Relative.Contains(':')) {
        throw "Unsafe payload path: $Relative"
    }
    $rootFull = [IO.Path]::GetFullPath($Root).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    $full = [IO.Path]::GetFullPath((Join-Path $Root $Relative))
    if (-not $full.StartsWith($rootFull, [StringComparison]::OrdinalIgnoreCase)) { throw "Path escapes payload: $Relative" }
    return $full
}

$script:ManifestCheckedDirectories = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
function Assert-NoManifestLink([string]$Path) {
    $item = Get-Item -LiteralPath $Path -Force
    while ($null -ne $item) {
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Links/reparse points are unsupported: $($item.FullName)" }
        if ($item -is [IO.DirectoryInfo]) {
            if (-not $script:ManifestCheckedDirectories.Add($item.FullName)) { break }
        }
        $item = if ($item -is [IO.DirectoryInfo]) { $item.Parent } else { $item.Directory }
    }
}

function Test-ManifestExcluded([string]$Path) {
    # Never copy build/cache directories or conventional credential files, even if tracked.
    return $Path -match '(?i)(^|/)(\.git|bin|obj|node_modules|packages|\.vs|\.idea|artifacts|TestResults|logs?|work)(/|$)' -or
        $Path -match '(?i)(^|/)(\.env($|\.)|secrets?($|\.)|credentials?($|\.)|id_(rsa|ed25519)($|\.))' -or
        $Path -match '(?i)\.(pfx|p12|pem|key|user|suo|nupkg|log|tmp)$'
}

function Read-VerifiedManifest([string]$CapsuleDirectory) {
    Assert-NoManifestLink $CapsuleDirectory
    $manifestPath = Join-Path $CapsuleDirectory 'manifest.json'
    $checksumPath = Join-Path $CapsuleDirectory 'manifest.sha256'
    Assert-NoManifestLink $manifestPath
    Assert-NoManifestLink $checksumPath
    $expected = (Get-Content -LiteralPath $checksumPath -Raw).Trim()
    if ($expected -notmatch '^[0-9a-f]{64}$' -or (Get-ManifestHash $manifestPath) -ne $expected) { throw 'Manifest checksum mismatch.' }
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json -Depth 100
    if ($manifest.schemaVersion -ne 1) { throw 'Unsupported manifest schema.' }
    $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($entry in $manifest.files) {
        if (-not $seen.Add($entry.path) -or $entry.path -notmatch '^(source|configuration|runtime)/') { throw "Invalid/duplicate payload path: $($entry.path)" }
        $path = Get-SafeManifestPath $CapsuleDirectory $entry.path
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing payload: $($entry.path)" }
        Assert-NoManifestLink $path
        if ((Get-Item -LiteralPath $path).Length -ne $entry.bytes -or (Get-ManifestHash $path) -ne $entry.sha256) { throw "Payload mismatch: $($entry.path)" }
    }
    foreach ($directory in @('source', 'configuration', 'runtime')) {
        $path = Join-Path $CapsuleDirectory $directory
        if (Test-Path -LiteralPath $path) {
            foreach ($item in Get-ChildItem -LiteralPath $path -Recurse -Force) {
                Assert-NoManifestLink $item.FullName
                if (-not $item.PSIsContainer) {
                    $relative = [IO.Path]::GetRelativePath($CapsuleDirectory, $item.FullName).Replace('\', '/')
                    if (-not $seen.Contains($relative)) { throw "Unlisted payload: $relative" }
                }
            }
        }
    }
    return $manifest
}
