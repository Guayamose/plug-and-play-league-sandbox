param([Parameter(Mandatory = $true)][string]$ResultsDirectory)

$ErrorActionPreference = 'Stop'
$taskRepo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
New-Item -ItemType Directory -Path $ResultsDirectory -Force | Out-Null
$ResultsDirectory = (Resolve-Path -LiteralPath $ResultsDirectory).Path
foreach ($championName in @('Annie', 'Brand', 'Veigar')) {
    $players = foreach ($index in 1..4) {
        [ordered]@{
            playerId = $index
            blowfishKey = '17BLOhi6KZsTtldTsizvHg=='
            rank = 'DIAMOND'
            name = ('MID-' + $index)
            champion = $(if ($index -le 2) { $championName } else { 'Ryze' })
            team = $(if ($index -le 2) { 'BLUE' } else { 'PURPLE' })
            skin = 0
            summoner1 = 'SummonerHeal'
            summoner2 = 'SummonerFlash'
            ribbon = 0
            icon = 0
            runes = @{}
            talents = @{}
        }
    }
    $profile = [ordered]@{
        players = @($players)
        game = @{ map = 11; gameMode = 'CLASSIC'; dataPackage = 'LeagueSandbox-Scripts' }
        gameInfo = @{
            MANACOSTS_ENABLED = $true
            COOLDOWNS_ENABLED = $true
            CHEATS_ENABLED = $false
            MINION_SPAWNS_ENABLED = $false
            CONTENT_PATH = (Join-Path $taskRepo 'Content')
            IS_DAMAGE_TEXT_GLOBAL = $false
        }
        forcedStart = 0
    }
    $profile | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath (Join-Path $ResultsDirectory ($championName.ToLowerInvariant() + '.json')) -Encoding utf8
}
