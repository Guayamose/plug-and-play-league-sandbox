# Garen quantitative server cases

Run one case per fresh process. Do not create multiple Game instances in one process: the engine has process-wide scripting services.

```
dotnet GarenTests.dll <config.json> <results.json> <unique-port> <case>
```

The harness launches GameServerLauncher with the real data package, casts through Spell.Cast and advances Game.Update in25ms steps. The Q assertions issue an actual attack order, wait for impact and stop the next attack. Damage calls in W/passive/death cases are explicit fixtures that stimulate mitigation, healing or death; they do not claim to validate an opponent's ability.

`cases.json` inventories23 cases: every Q/W/E rank and every R rank; two instances' passive timing; cancellation; death; unlearned/ally/targetless rejection. JSON records each check's observation, passed_all, and failures. An Error+ log appender also gates success, so a partial content compilation cannot silently pass the kit checks.

Preparation sets ranks, positions and numerical stats, disables ambient AI and waves, and clears natural regeneration. It is not evidence of legitimate level progression or a complete match. Each process has two allied Garen and two enemy Ezreal.

Build against the coordinated common Release snapshot using `-c Release --no-dependencies`. Runtime scripts compile from Content in memory. Use different ports per process and preserve raw JSON/logs. Historical or cross-system limits are in `docs/champions/top.md`; passing these cases does not establish client visuals, collision parity, E's critical formula, spell shields or item/ability tenacity composition.

Acceptance:23/23 cases,146/146 checks, zero captured Error+ messages. Summary: summary.json. The additional ecrit case verifies six critical ticks at405 total raw damage for100AD/rank1. Historical multiplier parity remains separately qualified in the champion sheet.
