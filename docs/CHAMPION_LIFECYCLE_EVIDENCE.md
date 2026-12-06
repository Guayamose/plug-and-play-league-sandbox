# Champion lifecycle: evidence and implementation limits

This change connects assists, death cleanup, execution attribution and respawn to simulation time. It does not certify all historical reward rules or every champion's death behavior.

## Pinned local inputs

- `Content/LeagueSandbox-Default/Maps/Map11/Constants.json`: `events_TimerForAssist = 10` seconds. Assist eligibility is inclusive at that deadline. This is a local data pin, not an independently reproduced Riot server observation.
- `Content/LeagueSandbox-Default/Maps/Map11/DeathTimes.json`: level-one base death time 7.5 seconds, level eighteen 50 seconds; scaling starts at 2100 seconds, increments every 30 seconds by 0.02, cap 1.5. `Package.GetMapData` now loads this existing scaling section. DeathTimes is indexed from level one at index zero.
- `Content/LeagueSandbox-Default/Maps/Map11/ExpCurve.json`: level-two threshold 280, champion-death multiplier 0.55, level-difference multiplier 0.08 capped at 0.15. The existing champion XP formula is retained and distributed among killer plus eligible assistants, as in the local Chronobreak donor's `ChampionDeathManager.ProcessKillRewards`.
- Donor inspected: Chronobreak commit `6dcac298fb641547f69d4a9d8c5160165484e7a2`, `GameServerLib/Managers/ChampionDeathManager.cs` and `GameObjects/AttackableUnit/AI/Champion.cs`. Donor code provides implementation evidence, not proof of exact Riot 4.20 behavior.

## Historical reward schedule

The [4.20 notes transcription](https://wiki.leagueoflegends.com/en-us/V4.20) reports removal of early kill-gold reduction and an early assist pool growing from 25% to 50% between 90 and 300 seconds. The [contemporary 3.14 notes reproduction](https://www.surrenderat20.net/2013/11/314-patch-notes.html) records a later assist-pool increase from 50% at twenty minutes to 80% at thirty-five minutes, and individual assist bonuses of 30/45/60 gold when assists exceed kills by 2/3/4 or more. The implementation uses those schedules and caps each assistant's total at the victim's bounty. First-blood's extra 100 goes only to the killer.

The original Riot 4.20 URL and its archived copy could not be retrieved during this work. The early schedule is therefore supported by a secondary transcription; a complete intervening-patch audit of the late assist schedule and bonus remains outstanding. These values are explicit and covered by numerical fixtures, rather than presented as fully verified historical fidelity.

## Behavior

Actual hostile champion damage, including damage absorbed by a shield, records contribution. Zero damage, immunity and hits on an already dead target do not. A hostile CC buff records contribution through the combat hook. Effective allied healing records support; shield and utility scripts call `beneficiary.RecordSupportContribution(caster)` explicitly. Support chains are deduplicated and cycle-safe. Pet-owner attribution and every non-buff CC route are not implemented by this change.

`ApiEventManager.OnAssist` has the same dispatcher shape as `OnKill`: `DataOnlyDispatcher<AttackableUnit, DeathData>`, published with the assistant as source and the attributed champion killer in DeathData. Assists, rewards and events are credited once. An execution can credit the last enemy champion who actually damaged the victim within the existing fifteen-second attribution window. Environmental hits cannot replace that champion. The fifteen-second value is inherited behavior awaiting separate historical verification.

Nested publishes now save and restore dispatcher source/data and nesting state. Damage caused by a proc, reflection or area splash therefore cannot replace the outer damage event's arguments for later listeners. This applies to source-only, data-only, source-plus-data and conditional dispatchers; it preserves their existing callback order.

Every death, including an unattributed execution, clears shields and targeting and deactivates buff instances whose `BuffScriptMetaData.PersistsThroughDeath` is false. Buff scripts requiring persistence must declare it explicitly; indefinite duration alone does not imply persistence. Deactivation immediately removes modifiers/listeners; the normal buff update subsequently removes expired entries from collections. Zombie/revive passives require their own explicit lifecycle implementation.

Respawn restores maximum health and the existing resource policy (mana/energy/wind full; other resource types zero), moves to the team's fountain, and publishes OnResurrect after restoring state. The original resource policy is retained; unusual resources outside the selected roster remain unverified. Cooldowns are preserved. The death-processing tick is not deducted twice from the respawn countdown.

## Verification

`GameServerLibTests/Tests/ChampionLifecycleTests.cs` covers assist boundaries/deduplication/support cycles, assist pool numerical schedules and death-time indexing/scaling. `tools/ChampionLifecycleTests` exercises the real initialized map and production damage/death paths for assist and kill rewards/events, shared local XP, repeated death calls, early assists, first blood, respawn, and persistent versus temporary buffs. Its config requires at least three blue champions and one purple champion. Builds and test results are reported by the coordinated validation run.

Validated: all 15 lifecycle unit fixtures, all four event-reentrancy fixtures and all 22 functional lifecycle checks pass. The functional harness builds without warnings/errors. The coordinated full unit run passed 138 of 139 tests; the remaining `ExistingContentAndMisspelledNamesUseTheCombatResolver` test reported `SomeCompiled` while champion scripts were being edited. This does not represent a fully green content-integrity acceptance. Logs, TRX and the functional result JSON are in the task workspace `work/league-sandbox/lifecycle`.
