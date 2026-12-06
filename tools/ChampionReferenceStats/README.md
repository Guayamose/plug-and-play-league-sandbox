# Champion reference statistics, patch 4.20.1

This separate integration executable checks all 15 selected champions at levels 1, 6, 11 and 18 against a cached, SHA-256-pinned official Riot Data Dragon 4.20.1 champion JSON. The other pinned source is Riot's original 4.20 patch notes, preserved in an existing archive cache. `source-manifest.json` identifies both sources, their provenance, and the formula and units.

The three groups cover Garen, Malphite, Darius, Amumu, Warwick; Xin Zhao, Annie, Brand, Veigar, Ezreal; and Ashe, Tristana, Leona, Janna, Blitzcrank. Each group uses a separate process and a normal Map 11 `GameServerLauncher`, content package, player creation and match start. Player pages contain no runes or masteries and their item inventories and Q/W/E/R ranks remain empty. The harness never supplies a `Stats` fixture, normalizes stats, assigns a level or resource, suppresses a passive, or substitutes champion content.

Progression awards the map's actual cumulative XP threshold through `Champion.AddExperience`. Every intermediate level therefore uses production stat growth, skill points and level events. Tests assert those events and skill points as well as the requested level. Health and mana remain full through normal level growth, so Veigar's missing-mana passive does not boost regeneration. No simulation time advances and no abilities or combat occur.

## Independent expected values

Riot's original patch notes specify a per-level increment of `growth * (0.65 + 0.035 * newLevel)`, beginning at new level 2. The test uses its independent closed form:

`base + growth * (7*level^2 + 267*level - 274)/400`

The growth factors at levels 1, 6, 11 and 18 are 0, 3.95, 8.775 and 17. Expected values do not call the runtime growth helper or read a runtime base-stat fixture.

Checks include HP, MP, attack damage, armor, magic resistance, health regeneration, mana regeneration and attack speed, plus each of their growth coefficients. Regeneration is normalized from Data Dragon's per-five-second units into runtime per-second units. Attack speed is derived as `0.625/(1+attackspeedoffset) * (1 + attackspeedperlevel/100 * growthFactor)`.

Absolute numeric tolerances are:

| Stat/check | Tolerance | Reason |
| --- | ---: | --- |
| HP and MP totals; full resources | 0.005 | Float accumulation over 17 production level-ups |
| AD, armor, MR totals | 0.0002 | Float accumulation, substantially below a gameplay stat increment |
| Regen totals, per second | 0.0011 | Legacy Data Dragon omits fine precision below 0.005 per five seconds; runtime data preserves it |
| Growth coefficients | 0.00002 | Float conversion of JSON coefficients; no growth precision override |
| Base attack speed | 0.000002 | Float division of the attack delay offset |
| Total attack speed | 0.000003 | Float accumulation and multiplication |

For example, Data Dragon lists Malphite's HP regeneration as 8.37 per five seconds, or 1.674 per second. Normal content preserves 1.6748 per second. The 0.0008 difference is a published reference precision difference, not a basis for changing champion content. Every actual/expected difference and tolerance is recorded in results. There are no reference overrides.

## Build and run

Wait for the coordinated shared runtime build. Build this executable with `--no-dependencies`, using the same configuration as that runtime. The runner itself never builds anything.

```powershell
& $dotnet build tools/ChampionReferenceStats/ChampionReferenceStats.csproj -c Release --no-dependencies
& tools/ChampionReferenceStats/Run-All.ps1 -DotnetPath $dotnet -OutputDirectory $results
```

The runner uses ports 64650-64652 by default, starts one process per group, and writes individual JSON reports, full logs and `summary.json`. A missing group, wrong roster, failed stat check or logged script error fails the run. `-ContentPath` may point to a normal runtime content root. Run against the normal content rather than any test tree that boosts champion statistics.

## Recorded R2 validation

`validation-r2.json` records the successful coordinated Release run: 831 checks in three worlds, all 15 champions at every requested level, zero failed checks and zero logged script errors. The largest regeneration reference difference was 0.0008004151 per second, within the documented legacy Data Dragon precision allowance. No material base-stat or growth discrepancy required a runtime/content change. The loaded shared runtime SHA-256 is recorded in every detailed world report; this evidence applies to the tested champion/runtime components and does not claim that the entire concurrently edited content tree was frozen.
