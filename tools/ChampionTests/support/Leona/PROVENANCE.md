# Leona 4.20 implementation and acceptance

Status: implemented, compiled and verified in eight independent real-server processes: q, passive, w, w_miss, e, r, death, overlap. All62checks passed with exit0 on2026-11-19. Final runtime GameServerLib.dll SHA-256 `D1E5240386C3D22DCD5E00BC7EE66DE362075496DDB60705F02750B9E00C9B16`, including the final common autoattack correction. Each case records its runtime hash captured before process launch. Do not equate focused test coverage with verified historical fidelity.

The E scenario exposed the common engine FollowTravelTime seconds/milliseconds defect. The engine owner corrected it; no duration or speed compensation was added to Leona. Before/after evidence and hashes are preserved under the workspace `work/league-sandbox/support-validation/leona`: `e-before-followtime.json/.log`, `runtime-before.json`, `runtime-latest.json`, `runs-latest.json` and one JSON/log pair per case. E verified speed2000, two100-damage pierced targets, root, endpoint70units before the last champion (combined path radii), and concurrent rank5/rank1 flights dealing260/60 with independent destinations.

The prior successful FB142E0A runtime manifest and all eight result/log pairs are archived in that evidence directory's `core-FB142E0A/` subdirectory. The final D1 run copied all five coherent runtime DLLs from the integrator's immutable `support-validation/core-D1E52403/` snapshot; no core rebuild or kit changes were made for that rerun.

## Sources and authorship

- Existing LeagueSandbox Q and Buffs/Leona/LeonaShieldOfDaybreak, matching Jorge fork `74f9720dd1873385ecf3cf56cfaedad516b180f7`, were adapted rather than discarded as independent original work. Jorge's GameServerLib declares GPL-3.0-or-later; an independent scripts-package license was not located.
- Chronobreak `6dcac298fb641547f69d4a9d8c5160165484e7a2` declares AGPL v3 at repository root. Adapted rules from `Content/CBProject-Converted/Characters/Leona/Scripts/CharScriptLeona.cs` and `Content/CBProject-Converted/Spells/LeonaShieldOfDaybreak{,Attack}.cs`, `LeonaSolarBarrier{,2}.cs`, `LeonaSunlight{,Passive}.cs`, `LeonaZenithBlade{,Missile,Root}.cs`, and `LeonaSolarFlare{,Slow}.cs`. Its Converted callbacks were explicitly replaced with this server's listeners and simulated updates.
- Data provenance is separate: `Content/LeagueSandbox-Default/Stats/Leona/Leona.json` and `Spells/Leona*/Leona*.json` supplied the local 4.20 data. [Riot Data Dragon 4.20.1 Leona](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/champion/Leona.json), retrieved 2026-11-19, independently confirms Q/W/E/R primary formulas. It does not specify every geometry or passive-damage rule.
- Official response preserved in `sources/Leona-4.20.1.json`; SHA-256 `F1D91C658ECDE8EDE0D7879EADB4C94FE511EB30094B458215F7ED93DC9F56D3`.

## Implemented rules

| Ability | Damage and timing | Runtime contract |
| --- | --- | --- |
| Sunlight | Mark 3.5 s; allied champion other than caster consumes once for 20/20/35/35/.../140/140 magic by caster level | Each mark owns OnTakeDamage listener; detaches before recursive proc; replacement and death cleanup. Passive tooltip persists through death. |
| Q | Next normal AA within 6 s adds 40/70/100/130/160 + .3 AP magic, stun 1.25 s, +30 range; reset AA; cooldown 11/10/9/8/7 starts at consumption/expiry | Actual normal-AA OnHitUnit; retains physical damage, crit and blind; armed Q rejects recast; no skip/replacement that could duplicate AD. Auxiliary Q is functional for trusted internal casts. |
| W | 20/30/40/50/60 + .2 bonus armor/MR; explode after 3 s in radius 450 for 60/110/160/210/260 + .4 AP; extend resists another 3 s only on enemy hit | Buff owns simulated timer, damage/mark once, no explosion on death/removal. Resistance ratio updates with current bonus resists, excluding its own contribution. |
| E | Piercing missile 900 units, speed 2000, local auxiliary width90; 60/100/140/180/220 + .4 AP once per unit; last champion rooted .5 s, dash speed1900 | Metadata spawns real missile; OnLaunchMissile stores per-flight damage/start; OnSpellHit deduplicates; OnSpellMissileEnd selects farthest hit champion; death removes active missiles. |
| R | Delay .5 s after cast completion, range1200; 150/250/350 + .8 AP in radius300; radius120 stun1.5 s, outer slow80%1.5 s | Per-instance pending-cast records and OnSpellHit listener; each target once; already launched cast resolves after caster death. Team vision region radius800 for3.5s with simulated expiry. |

Costs and cooldowns for W/E/R remain the local SpellData values, handled by the engine. All times use simulated millisecond updates or Buff.TimeElapsed. There is no mutable static gameplay state.

## Cases prepared

`LeonaTests <map11-config> <results> <port> <case>` starts one real GameServerLauncher per process. Cases: `q`, `passive`, `w`, `w_miss`, `e`, `r`, `death`, `overlap`. JSON includes named checks, observed values, failures and `passed_all`; failure exits nonzero. Prerequisites: map11 with at least two allied players and three enemies; tests replace champion selection with Leona and disable lane spawns. All ability setup and hits run through Spell.Cast, missiles/buffs and world updates; passive negative fixture damage uses the real damage pipeline.

Expected quantitative examples at 100 AP and zero victim resists: Q100AD+70magic=170, W100, E100 per pierced victim, R230. Sunlight level9 adds80 to allied100AD; second caster at level1 adds20. W with100 bonus armor/50 bonusMR grants40armor/30MR; dynamic armor200 becomes260total. Tests also inspect mana, cooldown, CC expiry, second attacks, mark expiration and independent casters, miss outside radius, last champion dash, two concurrent E instances/ranks with AP snapshot, death cleanup, Q/R CC overlap and R vision-region expiration.

## Material limits / historical discrepancies

- E local parent data has misleading range25000/speed1200 and auxiliary range900/speed2000. Riot display range is875, Converted code clamps700. Current implementation prioritizes local auxiliary900/speed2000 and documents rather than claims exact geometry fidelity.
- R local indicators are120/300 while Converted uses175/325; current120/300 is local-data interpretation, not independently proven historical server hit geometry.
- W base defense/damage match4.20 official data; Converted flat defenses30..70 were superseded.
- Passive sunglasses cosmetic minus1 interaction, spell-shield integration and Converted decorative animation overrides are not implemented. No empty auxiliary placeholder classes were introduced for those effects.
- E ends on the farthest hit living champion; wall navigation, moving targets, dash interruption and interactions with unrelated effects require the later cross-champion integration battery. Q bonus runs in the normal attack's pre-application OnHitUnit event.
- Full matches and every rank/tenacity/spell-shield interaction are not certified by these focused scenarios.
