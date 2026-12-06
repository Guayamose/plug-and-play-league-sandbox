# Malphite server probe

Historical recheck2-Dec-2026: `sources/historical-evidence.json` separates official
4.20.1 formula evidence from season-one donor geometry. W front/200/325 tests,
R270landing radius and All-immunity tests describe the current implementation;
they do not independently establish those historical4.20 rules. No new expected
geometry was invented to settle the conflict. See `docs/champions/top-malphite.md`.

R2 acceptance:23processes/129checks passed, zero captured script errors;
`results/R2/summary.json` pins bundle hashes and unchanged champion scripts.
Core SHA256 E63ED50F5F2C75997B5ADABB9A5D2EB6A428AD1FAD29C0816511D96F8602DE72.
This is a component snapshot; unrelated Content was still being finalized.

Launch one process per case. Compile only during the integrator-approved build window.

```
dotnet run --no-build --project tools/ChampionTests/top/MalphiteTests -- cases/config.json result.json 55143 q
```

Supply absolute config/result paths when launching outside this folder. Cases: `passive`, `q`, `q5`, `q_overlap`, `w`, `w5`, `w_launch`, `w_launch5`, `e`, `e5`, `r`, `r3`, `death`, `q_ownerdeath`, `r_ownerdeath`, `negative_mana`, `negative_unlearned`, `negative_ally`, `negative_targetless`, `negative_dead`, `negative_range`, `negative_r_root`; `all` runs the basic kit sequentially in one fresh world. Distinct processes prevent static dispatcher/game state leaking across worlds. JSON contains `passed_all`, per-check observations and failures. Nonzero exit denotes failure or zero checks.

The world loads real content/scripts and updates simulation in25ms increments. Setup modifies positions/stats/ranks directly. Q/W/E/R use `Spell.Cast`; passive damage preparation uses `TakeDamage`; W numeric cases enter the real `AutoAttackHit` resolver directly; additional w_launch/w_launch5 cases order real normal/critical attacks through PauseAI(false), SetTargetUnit and AttackTo, then stop after impact. They verify OnLaunchAttack and425ms windup as well as both damage applications. Long terrain pathing is not covered. Full client particles, vertical R motion and immunity/CC interactions require explicit integration checks. Configuration includes two Malphites, separate allies and three enemy targets on map11. This is not a legal full match or bot AI acceptance test.



Final acceptance:23fresh processes,129checks, all passed, zero captured log4net ERROR events. Summary and per-case observations are in results/. JSON includes no_script_runtime_errors so a partial global script compile cannot pass solely on numeric kit effects.
The final sweep used the coordinated common motorD1E5240386C3D22DCD5E00BC7EE66DE362075496DDB60705F02750B9E00C9B16 and unique ports60100..60122. It also covers Qprojectiles after ownerdeath and death during Rdash with cleanup and no landing damage. Prior UDP port collisions are retained separately under results/infrastructure-failures; they are not silently counted as passing.
