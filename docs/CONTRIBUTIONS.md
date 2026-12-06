# Contributions in Plug & Play League Sandbox

This fork by Guayamose expands and corrects League Sandbox to provide more complete gameplay and greater fidelity to LoL 4.20 within its defined scope: fifteen kits, ten actors, repaired shared rules, and a headless Python API.
The work combines inherited code, adaptations from other projects, local implementation, and tests tied to recorded artifact identities.
The data reference is 4.20.1, with protocol 4.20.0.315 and map 11 CLASSIC.

## Inherited foundation and local contributions

The base is [LeagueSandbox/GameServer](https://github.com/LeagueSandbox/GameServer/tree/b37c75483abf66048af7c914e7fab700efaa5e21), revision `b37c75483abf66048af7c914e7fab700efaa5e21`.
It supplies the server architecture, protocol, data and script loading, simulation, navigation, and many rules and content components.
This fork preserves its history, credits, and [AGPL v3 license](../LICENSE), together with component licenses and notices.
The quantitative comparison in this document ends at `v0.1.0`, revision `7930ef16b071d3933ce627105d27b9e9a997e436`; it excludes this later documentation.

Local contributions complete and correct the selected roster, integrate its interactions with the engine, define the accepted item scope, and provide execution, testing, and reproduction from source.
The fork does not claim authorship of the entire server or all incorporated code.

## Fifteen kits, three per role

Passive abilities and Q/W/E/R are implemented for the fifteen champions in scope, with regression checks for resources, hits, effects, and lifecycle behavior.
Roles organize roster diversity; they do not enforce positions in the API.

| Role | Champions | Examples of covered mechanics | Details |
| --- | --- | --- | --- |
| Top | Garen, Malphite, Darius | Empowered attacks, spinning, shields, displacement, bleeding, and execution | [Garen](champions/top.md), [Malphite](champions/top-malphite.md), [Darius](champions/top-darius.md) |
| Jungle | Amumu, Warwick, Xin Zhao | Projectile and dash, aura, channeling, attack sequences, and healing | [Jungle kits](champions/jungle.md) |
| Mid | Annie, Brand, Veigar | Stun passive, Tibbers, burning and bounces, cage, and AP growth | [Mid kits](champions/mid.md) |
| Marksman | Ezreal, Ashe, Tristana | Projectiles, short blink, Frost Shot, vision, and jump resets | [Ezreal](champions/adc.md), [Ashe](champions/adc-ashe.md), [Tristana](champions/adc-tristana.md) |
| Support | Leona, Janna, Blitzcrank | Damage marks, shields, charging and channeling, pulls, and knockups | [Support kits](champions/support.md), [Janna](champions/support-janna.md) |

These are historical versions: pre-rework Warwick, Veigar with a targeted Q, Ashe with Frost Shot, and Tristana with her old damage-over-time E.
The detailed documents distinguish verified formulas, adaptations, and provisional parameters; they do not certify full equivalence to Riot's original server.

## Adaptation provenance

Components were researched and adapted from [Jorge / LeagueServer](https://github.com/jorge990125/LeagueServer/tree/74f9720dd1873385ecf3cf56cfaedad516b180f7), revision `74f9720dd1873385ecf3cf56cfaedad516b180f7`, and [Chronobreak](https://github.com/Shadoukita/Chronobreak/tree/6dcac298fb641547f69d4a9d8c5160165484e7a2), revision `6dcac298fb641547f69d4a9d8c5160165484e7a2`.
Their use is documented by champion and file: it includes adapted logic, behavioral references, and locally implemented parts for this engine's contract.
Version differences, formulas, and events required correction; copying a class with the expected name was insufficient to produce a working ability.

The [roster selection](ROSTER_SELECTION.md#api-fidelidad-y-procedencia), champion documents, and adapted files retain provenance and notices for the components used.
Riot data and historical references are identified separately from server code.

## Shared gameplay repairs

- **Combat:** damage and hit resolution, mitigation, shields, and crowd control, with effect and listener cleanup. Nested events were corrected so that a secondary effect cannot replace the outer event's data. See [combat](testing/COMBAT_RULES_VALIDATION.md) and [champion lifecycle](CHAMPION_LIFECYCLE_EVIDENCE.md).
- **Assists and progression:** contribution tracking, rewards, shared experience, death, and respawn using simulated time; validation of skill upgrades and legal rune and mastery pages. See [lifecycle](CHAMPION_LIFECYCLE_EVIDENCE.md), [shared content](SHARED_CONTENT.md), and [profiles](LOCAL_ENVIRONMENT_420.md#elegir-actores-y-páginas).
- **Shop:** location, recipes, inventory, exclusive groups, trinkets, and requirements checked before resources are spent. The circular fountain region remains an explicit historical approximation. See [shop access](SHOP_ACCESS_EVIDENCE.md) and the [catalog](LOCAL_ENVIRONMENT_420.md#catálogo-y-equipamiento).
- **Vision:** individual queries account for team vision, terrain, brush, stealth, reveals, providers, and NearSighted. Live state for hidden enemies, including buildings, is filtered; geometric and historical limits are recorded in the [vision evidence](VISION_RULES_EVIDENCE.md).

## Jungle, objectives, and turrets

Jungle behavior includes target acquisition, help within a camp, pursuit, return, and regeneration driven by simulated time.
Historical leash rules and Rift Scuttler behavior are adapted with the approximations documented in [jungle AI](JUNGLE_AGGRO_4_20.md).
Smite and [jungle items](jungle-items-420.md) have checks for damage, requirements, rewards, upgrades, and cooldown preservation; the two-charge system from a later version is not introduced.

Dragon and Baron have combat behavior and observable cues subject to the worker's vision restrictions, with focused objective tests.
Turrets respond to actual hostile damage, including shield-absorbed damage, and retain or release targets according to validity, range, and vision.
The [turret and minion evidence](turret-lane-aggro-420.md) separates 4.20 rules from later changes, such as minion aggro from targeted spells.

## An accepted catalog of 74 items

The 74 IDs identify existing items accepted through testing; this does not mean that 74 new items were created.
They include components, consumables, and item families with reviewed effects, plus purchase plans for all fifteen champions.
The strict catalog rejects purchases outside the accepted scope before changing gold, inventory, or time.
Starting, final, and alternative inventories were checked through actual purchases with controlled budgets and requirements.

The [catalog guide](LOCAL_ENVIRONMENT_420.md) explains exclusions, tolerances, and acceptance by family.
The historical 219-item audit is a research inventory; it does not expand the 74 supported IDs.

## Headless execution and Python API

The [Python API](../tools/TrainingEnvironment/README.md) exposes `reset`, `step`, `observe`, and `close` over the real engine without a graphical client.
It controls ten actors on two teams with a fixed 50 ms tick; each `step` accepts between 1 and 200 ticks.
`observe` does not advance the clock, and each actor retains its own view filtered by vision without merging private knowledge.
`terminated`, `truncated`, and `invalid` distinguish an engine ending, a time limit, and an invalidating failure.
Each `reset` closes and reaps the previous process and creates a fresh worker; distinct processes and ports isolate simultaneous episodes.
Prefix repetition and isolation tests provide bounded evidence, not a determinism guarantee for every possible match.

Effective profiles, seeds, commands, responses, logs, and hashes of the engine, worker, catalog, and Content are retained.
The release prepares the environment; the researcher supplies the model, algorithm, policy, and reward.

## Code changes

The comparison fixes the two revisions listed above and separates gameplay content from support code and stored results.
The methodology and machine-readable breakdown are recorded in [contribution-stats-420.json](baseline/contribution-stats-420.json).

| C# scope | Changed files (new / modified) | Lines added / removed | Net change | Physical lines, original → v0.1.0 | Growth |
| --- | ---: | ---: | ---: | ---: | ---: |
| Content scripts | 191 (135 / 56) | +9,639 / −1,312 | +8,327 | 16,543 → 24,870 | +50.335% |
| Engine | 58 (8 / 50) | +2,759 / −951 | +1,808 | 39,780 → 41,588 | +4.545% |
| Both scopes | 249 (143 / 106) | +12,398 / −2,263 | +10,135 | 56,323 → 66,458 | +17.994% |

These are physical lines, including comments, blank lines, and adapted code; they do not measure originality, playability, or functional fidelity.
Added and removed lines describe the diff; growth compares the final physical total with the original total.
The API, worker, profiles, build tooling, manual utilities, and tests are additional support work, separate from this table.
The full repository changes 1,143 files with +325,495/−2,273 lines; 262,561 added lines are JSON.
That volume includes references and evidence, so it does not represent an amount of new gameplay logic either.

## Historical R5 evidence and source-build validation

The [historical R5 identity record](baseline/runtime-r5.json) retains 223 core tests, 1,980 kit checks across 170 worlds, 233 worker checks, and 522 actual-purchase checks.
The integrated corpus contains **one legal match ending at the nexus**, at 998,750 simulated ms (16:38.75), and two stopped diagnostic episodes.
These are not three complete matches. The completed match killed Dragon and ended before Baron spawned; Baron's combat and cues have separate focused acceptance.
The corpus used raw workers with a restricted purchase plan: catalog membership was audited afterward, while strict enforcement was tested separately.
The summaries pin hashes and local provenance; the repository does not distribute the entire log corpus.

The public release adds a [source build](baseline/source-build-420.json) with SDK 6.0.428, a fixed build date, hashes, and a manifest.
Two independent builds reproduced engine and worker hashes; a [clean public clone](baseline/public-clone-420.json) reproduced them again and retained the same identity for 6,304 Content files.
The freshly compiled engine has a different identity from the historical R5 binary; unchanged Content does not automatically transfer that binary's acceptance.
The new validation passed 223 core tests, 23 API contract tests, six harness unit tests, and six 30-second episodes, with two additional repetition prefixes.
The public clone repeated the six episodes and two prefixes. These are brief tests; missing-hook warnings and their scope are recorded in the [release results](training-release-420.md#registro-de-resultados).
The [release guide](training-release-420.md) explains how to build and repeat validation; [reproducibility](REPRODUCIBILITY.md) explains how to preserve and verify sources, configuration, and artifacts.

## Comparison and limits

The [research into other environments](REUSE_RESEARCH.md) is a historical audit of fixed revisions, not an exhaustive catalog or a check of their latest state.
Some reviewed projects contain many more ability classes; structural coverage alone does not establish that more kits execute correctly.
Public precedents also exist for RL interfaces and 5v5 experiments; this fork does not claim to be the only environment of its kind.
Its demonstrated contribution is the bounded integration of fifteen kits, repaired rules, an accepted catalog, and reproducible execution with identified evidence.
Limits remain in historical accuracy, geometry, and interactions; the project does not claim complete Riot parity, coverage of all LoL content, competitive strength, or indefinite training stability.
