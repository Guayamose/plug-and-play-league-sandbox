#requires -Version 7
[CmdletBinding()]
param([Parameter(Mandatory)][string]$RunDirectory)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Common-Isolation.ps1')
$run=Assert-IsolatedPath $RunDirectory -MustExist
if(-not(Test-Path -LiteralPath (Join-Path $run 'launch.json'))){throw 'Not a recorded manual session.'}
[IO.File]::WriteAllText((Join-Path $run 'stop.request'),'stop requested '+[DateTime]::UtcNow.ToString('O'))
Write-Output 'Stop requested for this manual host only; close its isolated game window normally.'
