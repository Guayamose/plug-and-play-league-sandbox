# Runtime content identity. Git metadata is not executable game content.
function Get-CatalogContentIdentity([string]$ContentPath) {
 $root=(Resolve-Path -LiteralPath $ContentPath).Path
 if((Get-Item -LiteralPath $root -Force).Attributes-band[IO.FileAttributes]::ReparsePoint){throw 'Content root cannot be a link.'}
 $index=@{}
 foreach($entry in Get-ChildItem -LiteralPath $root -Recurse -Force){
  $relative=[IO.Path]::GetRelativePath($root,$entry.FullName).Replace('\','/')
  if($relative-match'(?i)(^|/)(\.git|bin|obj)(/|$)'){continue}
  if($entry.Attributes-band[IO.FileAttributes]::ReparsePoint){throw "Content identity rejects links: $relative"}
  if(-not$entry.PSIsContainer){$index[$relative]=(Get-FileHash -LiteralPath $entry.FullName -Algorithm SHA256).Hash.ToLowerInvariant()}
 }
 [string[]]$paths=@($index.Keys);[Array]::Sort($paths,[StringComparer]::Ordinal)
 $canonical=[Text.StringBuilder]::new()
 $files=foreach($path in $paths){$null=$canonical.Append($path).Append([char]0).Append($index[$path]).Append("`n");[ordered]@{path=$path;sha256=$index[$path]}}
 $bytes=[Text.Encoding]::UTF8.GetBytes($canonical.ToString())
 [ordered]@{schemaVersion=1;kind='content-path-sha256-v1';fingerprintSha256=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)).ToLowerInvariant();fileCount=@($files).Count;files=@($files)}
}
