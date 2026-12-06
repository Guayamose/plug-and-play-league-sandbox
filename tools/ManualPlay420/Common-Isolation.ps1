# Only the explicitly authorized sandbox checkout and Codex taskwork are allowed.
$ManualAllowedRoots=@('C:\Users\Rafa Pradillo\Desktop\lol_bots','C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una')
function Assert-IsolatedPath([string]$Path,[switch]$MustExist){
 if([string]::IsNullOrWhiteSpace($Path)-or$Path.Contains('"')-or$Path-match'[\x00-\x1f]'){throw 'Invalid isolated path.'}
 $full=[IO.Path]::GetFullPath($Path)
 $allowed=@($ManualAllowedRoots|Where-Object {$full.Equals($_,[StringComparison]::OrdinalIgnoreCase)-or$full.StartsWith($_+'\',[StringComparison]::OrdinalIgnoreCase)})
 if($allowed.Count-eq0){throw 'Path is outside the authorized isolated work roots.'}
 $root=$allowed[0];$current=$root
 foreach($part in [IO.Path]::GetRelativePath($root,$full).Split([IO.Path]::DirectorySeparatorChar)){
  if($part-eq'.'){continue};$current=Join-Path $current $part
  if(Test-Path -LiteralPath $current){$item=Get-Item -LiteralPath $current -Force;if($item.Attributes-band[IO.FileAttributes]::ReparsePoint){throw ('Links/junctions are forbidden in isolated paths: '+$current)}}
 }
 if($MustExist-and-not(Test-Path -LiteralPath $full)){throw ('Missing isolated path: '+$full)}
 return $full
}
function Assert-Within([string]$Path,[string]$Root){
 $full=Assert-IsolatedPath $Path -MustExist;$base=Assert-IsolatedPath $Root -MustExist
 if(-not$full.StartsWith($base.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Client executable is outside the explicitly selected isolated client root.'}
 return $full
}
function ConvertTo-NativeArgument([string]$Value){
 if($Value.Contains('"')-or$Value-match'[\x00-\x1f]'){throw 'Unsafe process argument.'}
 return '"'+$Value+'"'
}
