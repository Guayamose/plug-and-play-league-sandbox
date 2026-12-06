param(
    [string]$OutputPath = (Join-Path $PSScriptRoot 'work/champion-coverage.json')
)

$ErrorActionPreference = 'Stop'
$taskRepo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$taskScripts = Join-Path $taskRepo 'Content/LeagueSandbox-Scripts'
$taskStats = Join-Path $taskRepo 'Content/LeagueSandbox-Default/Stats'
$taskSpellClasses = @{}
$taskCharacterClasses = @{}

# This indexes source declarations, not behavior. Human review and runtime
# tests are required before treating a spell or champion as implemented.
foreach ($taskFile in Get-ChildItem -LiteralPath $taskScripts -Recurse -Filter '*.cs' -File) {
    if ($taskFile.FullName -match '[\\/](bin|obj)[\\/]') { continue }
    $taskText = Get-Content -LiteralPath $taskFile.FullName -Raw
    $taskRelative = $taskFile.FullName.Substring($taskRepo.Length + 1).Replace('\', '/')
    foreach ($taskMatch in [regex]::Matches($taskText, '\bclass\s+([A-Za-z_][A-Za-z0-9_]*)')) {
        $taskName = $taskMatch.Groups[1].Value
        if ($taskText -match '\bnamespace\s+Spells\b') {
            $taskSpellClasses[$taskName] = @($taskSpellClasses[$taskName]) + $taskRelative
        }
        if ($taskText -match '\bnamespace\s+CharScripts\b') {
            $taskCharacterClasses[$taskName] = @($taskCharacterClasses[$taskName]) + $taskRelative
        }
    }
}

$taskModels = foreach ($taskDir in Get-ChildItem -LiteralPath $taskStats -Directory) {
    $taskJson = Join-Path $taskDir.FullName ($taskDir.Name + '.json')
    if (-not (Test-Path -LiteralPath $taskJson)) { continue }
    $taskData = (Get-Content -LiteralPath $taskJson -Raw | ConvertFrom-Json).Values.Data
    if ($taskData.UnitTags -ne 'Champion' -or -not ($taskData.championId -gt 0)) { continue }
    # These two alternate models have distinct IDs in the extracted data.
    if ($taskDir.Name -in @('QuinnValor', 'OriannaNoBall')) { continue }
    [pscustomobject]@{ name = $taskDir.Name; data = $taskData }
}

# Other forms share a champion ID; the shortest base model name removes
# EliseSpider, SwainRaven, NasusUlt and similar duplicate model records.
$taskBaseModels = $taskModels | Group-Object { $_.data.championId } | ForEach-Object {
    $_.Group | Sort-Object { $_.name.Length } | Select-Object -First 1
}
$taskChampions = foreach ($taskModel in $taskBaseModels | Sort-Object name) {
    $taskSlots = [ordered]@{}
    for ($taskSlot = 1; $taskSlot -le 4; $taskSlot++) {
        $taskSpellName = $taskModel.data.('Spell' + $taskSlot)
        $taskSlotLabel = @('Q', 'W', 'E', 'R')[$taskSlot - 1]
        $taskSlots[$taskSlotLabel] = [ordered]@{
            expected_class = $taskSpellName
            source_files = @($taskSpellClasses[$taskSpellName] | Where-Object { $_ })
        }
    }
    [pscustomobject]@{
        champion = $taskModel.name
        id = $taskModel.data.championId
        data_file = ('Content/LeagueSandbox-Default/Stats/{0}/{0}.json' -f $taskModel.name)
        has_character_directory = Test-Path -LiteralPath (Join-Path $taskScripts ('Characters/' + $taskModel.name))
        slots = $taskSlots
        char_script_files = @($taskCharacterClasses['CharScript' + $taskModel.name] | Where-Object { $_ })
        status = 'No validado como completo'
    }
}
$taskWithClasses = @($taskChampions | Where-Object {
    @($_.slots.Values | Where-Object { $_.source_files.Count -gt 0 }).Count -gt 0
}).Count
$taskReport = [ordered]@{
    source_commit = (& git -C $taskRepo rev-parse HEAD)
    working_tree_status = @(& git -C $taskRepo status --porcelain --untracked-files=all)
    submodules = @(foreach ($taskSubmodule in @('Content/LeagueSandbox-Default','LeaguePackets')) {
        [ordered]@{
            path = $taskSubmodule
            commit = (& git -C (Join-Path $taskRepo $taskSubmodule) rev-parse HEAD)
            working_tree_status = @(& git -C (Join-Path $taskRepo $taskSubmodule) status --porcelain --untracked-files=all)
        }
    })
    target_version = '4.20.0.315'
    methodology = 'Inventario estatico de clases por nombre de hechizo de los datos; excluye formas alternativas; no certifica funcionalidad ni fidelidad.'
    counts = [ordered]@{
        base_champions_in_data = @($taskChampions).Count
        with_character_directory = @($taskChampions | Where-Object has_character_directory).Count
        with_matched_primary_spell_class = $taskWithClasses
        validated_complete = 0
    }
    champions = @($taskChampions)
}
$taskOutputDir = Split-Path -Parent $OutputPath
if ($taskOutputDir) { New-Item -ItemType Directory -Path $taskOutputDir -Force | Out-Null }
$taskReport | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $OutputPath -Encoding utf8
$taskReport.counts | ConvertTo-Json
Write-Output ('Coverage inventory: ' + [System.IO.Path]::GetFullPath($OutputPath))
