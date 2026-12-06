# Turret and lane aggro, 4.20

Turret champion protection responds to resolved hostile damage, including damage absorbed by a shield. Merely choosing an attack target or casting a harmless ability does not issue a call for help. The core routes successful damage calls; AI scripts validate the resulting target. A turret keeps a valid champion target when another champion damages its defender. It releases targets that die, leave range, lose team visibility, become untargetable to the defending team, or gain protection.

A turret without a valid target chooses pets, siege/super minions, melee minions, caster minions, then champions; within a class it chooses the closest. Exact distance ties use position and model, a deterministic emulator convention rather than a claim about Riot's native final tie rule. Client IDs and insertion order do not decide normal acquisition. A valid target remains sticky when a closer target arrives.

Lane calls preserve the existing distress priority classes. Equal priority calls do not displace a valid target solely because the new attacker is closer. A call retains priority for the content `cfh_Stick` interval (seconds converted to the AI's millisecond clock). Range, team visibility, targetability, protection, the 250ms acquisition sweep, and the 4 second anti-kite behavior remain in force.

## Version boundaries

Ordinary spell damage, area damage and DOT do **not** make a lane minion defend an allied champion in 4.20. The lane responder accepts attack-source calls. Turrets accept damaging spell and DOT calls as well. Controlled pet aggression is attributed to its champion owner for turret champion protection; lane responders retain the actual attacker for their minion/champion distress classes.

The disabled first-wave fire-distribution code was **not a missing 4.20 feature**. Riot's 5.24 notes say that the special first-wave damage distribution shipped in 5.23. It is intentionally absent. Normal mirrored lane fixtures are checked for equal selection and damage under opposite object insertion orders; this does not assert the later first-wave special behavior.

## Evidence

Primary Riot notes are cached verbatim under `tools/TurretAggroTests/sources`, with original URL, archive URL and SHA256 in `provenance.json`:

- [Riot patch 8.2 notes, archived 2018-01-24](https://web.archive.org/web/20180124185244id_/https://na.leagueoflegends.com/en/news/game-updates/patch/patch-82-notes) describe the addition of minion aggro for targeted spells, and explicitly describe the preceding attack-only behavior.
- [Riot patch 5.24 notes, archived 2015-12-09](https://web.archive.org/web/20151209184235id_/http://na.leagueoflegends.com/en/news/game-updates/patch/patch-524-notes) date first-wave fire distribution to 5.23.
- The cached old client `DATA/Scripts/Turret.lua` uses a target-lost path, a find-enemies timer and a call-for-help callback; `DATA/Shared/Scripts/Minions.lua` uses call callbacks, a 0.25 second sweep and a 4 second anti-kite timer. The source reference is the existing local Chronobreak client cache, not the current implementation.
- Native help parameters are the existing content-loaded `cfh_Radius`, `cfh_Stick`, `cfh_MeleeRadius`, `cfh_RangedRadius`, and `cfh_TurretRadius`. The core applies the victim hearing radius and the responder's attack range plus its responder-type buffer. These defaults had previously been present but unused by help routing.

## Limits

The old client Lua delegates native target classification and help eligibility to engine functions. Exact native priority arbitration among simultaneous help events, exact geometric ties, champion-specific attack-like spell exceptions, and all pet ownership edge cases are not independently certified by these tests. The harness covers common attacks, ordinary Annie Q/E, several damage source classes, actual Pet ownership, shielded damage, and normal mirrored melee combat. It does not certify every historical champion spell or reproduce a complete untouched first-wave match.

## Acceptance on shared R2

Eight isolated cases passed, **82/82 checks**, with no runtime script errors and complete dynamic script compilation. Fixture build: zero warnings/errors. Loaded engine SHA256 in every case: `E63ED50F5F2C75997B5ADABB9A5D2EB6A428AD1FAD29C0816511D96F8602DE72`.

Evidence is in `tools/TurretAggroTests/results`. In the real dive case the defender's attacker lost 304 health to turret shots, the turret reacquired the minion on range exit, and no new shots damaged the departed diver after in-flight missiles drained. Mirrored melee fixtures retained matching health under opposite insertion order while **not** distributing damage evenly across all three targets, which is appropriate to the absence of the later first-wave special rule. Ordinary Annie Q hit through its real missile pipeline and triggered turret protection without drawing the lane guard; harmless Annie E left the turret target unchanged.

This records the coordinated R2 run. A later common runtime/content revision requires re-running these fixtures; the R2 result does not certify future changes or a complete continuous 5v5 match.

## Laser turret audio renewal

`SRU_Turret_Laser_Audio` uses `RENEW_EXISTING` with one stack. Its previous `STACKS_AND_RENEWS` declaration with `MaxStacks=1` was rejected by the core buff constructor on every real laser attack. This was a runtime error, not merely a missing sound.

The separate `laser_audio` scenario passes **13/13 checks** on the same R2 engine. Five applications spaced 200ms apart retain one buff instance and one stack, survive the original expiry, and expire after the final renewal. A real Order3 laser then fires for three seconds, deals 600 health damage, keeps at most one audio buff, releases its target and expires the buff after range exit. There are no runtime script errors and dynamic script compilation is complete. Evidence: `tools/TurretAggroTests/results-laser-audio/laser_audio.json` and its log. The earlier 8-case/82-check evidence remains unchanged.
