# Objective rules and evidence boundary

This implementation targets the advertised 4.20 rules, before the 4.21 changes.
It does not claim that all 4.20 epic-monster combat or historical bugs are reproduced.

## Version anchors

The primary authority is now [Riot's official4.20 notes captured November21,2014](https://web.archive.org/web/20141121185809/http://na.leagueoflegends.com:80/en/news/game-updates/patch/patch-420-notes), pinned locally as `work/league-sandbox/shared-content/patch-4.20-official-20141121.html`.
This supersedes the disputed [Surrender at20 transcription](https://www.surrenderat20.net/2014/11/patch-420-notes.html); the [Nerfplz contemporary transcription](https://www.nerfplz.com/2014/11/official-patch-420-notes-released.html) agrees with the primary Aspect multiplier. The [4.21 notes](https://www.nerfplz.com/2014/12/official-patch-421-notes-released.html)
identify the subsequent changes that must not be applied here.

| Component | Selected 4.20 values |
| --- | --- |
| Dragon stacks 1/2/3/4 | 8% total AD/AP; 15% minion/monster damage; 5% MS; 15% structure damage |
| Fifth/repeated dragon | Previous bonuses ×2, burn 150 true damage over 5 seconds, 180-second Aspect |
| Ancient Grudge | Per active stack: dragon damage +20%, incoming non-true damage −7% |
| Hand of Baron | 240 seconds; alive teammates; lost on death, no transfer |
| Recall | 4-second channel, 50% max HP/mana recovery, +50% MS for 8 seconds |
| Promote | Melee range +75, champion/minion damage ×.25, turret damage ×.7; caster AD +20/range +100/missile speed ×1.5; siege AD +50/range +600/AS ×.5/splash radius 200/turret damage ×2; super AS +25%; non-super area/periodic damage ×.25 |

The archived primary explicitly says Aspect doubles the prior bonuses. The former ×3 implementation and its earlier test artifacts are superseded; the regression now expects AD/AP16% and movement10% during Aspect. The transcription disagreement is therefore resolved for this official November21 revision. Exact historical server-build behavior still has not been captured.
Damage multipliers affect non-true damage. The two applicable melee/area defensive
multipliers multiply rather than discarding either applicable rule.

## Data and donor reconciliation

The local `LeagueSandbox-Default/Stats/SRU_Baron/SRU_Baron.json` supplies
300 global gold, 600 global XP, 25 last-hit gold, 800 local XP and a 2000-unit
XP radius. The monster base pipeline otherwise awards all local XP exclusively
to the killer, so the objective callback distributes this pool before clearing it.
Pet last hits normalize to their controlling champion. Dead allies receive global
rewards but no Hand of Baron. Epic last-hit gold is excluded from ordinary camp
gold growth.

[Baron's historical 5.1 changes](https://wiki.leagueoflegends.com/en-us/Monsters)
explicitly identify the prior values: 8800 base HP +140/minute (11600 at 20:00)
and 500 AD without minute growth. Those values replace ordinary camp level
multipliers for Baron. Current damage taken is preserved when maximum HP grows.

The donor Chronobreak formula `clamp(seconds / 30 - 15, 20, 40)` is reused only
for the champion combat bonus. Its endpoints agree with the older 25-at-20:00 and
40-at-27:30 values recorded in [Hand of Baron history](https://lol.fandom.com/wiki/Hand_of_Baron).
Donor health/mana regeneration is deliberately excluded because 4.20 removed it.
The exact interpolation and minute rounding still need a direct 4.20 capture.

## Explicit gaps

### Red/blue buff integration, D2

Real Map11 SRU_Blue and SRU_Red previously had no character reward scripts. They now attach the existing blue/red buff reward and grant120seconds on an actual camp kill; a PvP transfer refreshes120seconds, or144 with the receiver's Runic Affinity applied once. Reacquisition replaces the old buff and does not stack CDR.

Blue supplies10% ability CDR and5flat mana per second plus0.5% maximum mana per second, tracking maximum-mana changes. The latter corrects the previous10-fold multiplier; [Crest of Insight history](https://wiki.leagueoflegends.com/en-us/Crest_of_Insight) records the0.5% value before6.9, and the [contemporary jungle study](https://www.math.cmu.edu/users/math/math/af1p/Teaching/OR2/Projects/P36/LeagueofLegends.pdf) corroborates it. Energy-specific behavior is outside the chosen roster acceptance.

Red adds1% maximum health per5seconds. Its damage/slow proc now requires an actual landed basic-attack impact, and neutral red monsters do not inherit the champion proc. The extra legacy Slow application was removed. [Detailed4.20 Cinders history](https://lol.fandom.com/wiki/Crest_of_Cinders) corroborates the existing Burning slow curve: melee5/7.5/10%, ranged half, at levels1/6/11. The slow is a separate SLOW buff, so tenacity reduces its duration without shortening the true-damage burn. One-second burn ticks catch up in coarse updates to the primary5/56total damage endpoints at levels1/18. Same-owner refresh preserves the scheduled tick; the history does not prove exact original server tick phase.

Final D2 evidence: world regression42/42, objectives43/43, jungle ranged25/25 and melee25/25, all including captured script-error checks. Engine SHA256 `8638D00D55E4093D20A09D181C25D92AFD23F20B0B490E755241038D7E0CE917`. JSON/log artifacts live in `work/league-sandbox/world-rules/D2-*`; earlier failed fixtures and the actual red preimpact/coarse-tick failures remain preserved. These scripts and the mastery-rank content corrections do not require a core rebuild.

### Remaining historical limits

- Dragon XP is now restored from the official 3.14 level-dependent local pool,
  halved by official 4.20: 75–255 XP at levels 6–15, divided among living allied
  champions within 2000 units. Catch-up combines the 25%-per-team-level deficit
  and 15%-per-individual-level deficit squared, capped at +200%. The original
  notes do not disambiguate whether this cap includes the team component; the
  implementation caps the combined extra amount and documents that choice.
- The aura's spatial envelope uses the [documented present-day mechanism](https://wiki.leagueoflegends.com/en-us/Hand_of_Baron):
  detection at 600, promotion to 1450, retention to 1500 units. These numbers are
  **not yet verified for 4.20**. The 4.20 promote stats are separate from this gap.
  The movement floor resists slows without modifying shared spell data; its exact
  historical slow interaction also needs a 4.20 capture.
- Aspect eligibility while dead and loss on death follow the later documented
  Season 5 convention; a direct 4.20 lifecycle reference remains desirable.
- Minion size changes have no pinned 4.20 numeric value and remain unapplied.
- Execution persistence of red/blue buffs is not certified; PvP transfer, ordinary duration and receiver-affinity behavior are the accepted lifecycle cases.
- Epic monsters now use a separate combat/reset AI. Baron remains anchored,
  retargets the closest legal opponent, and has melee/rear/ranged attacks, a
  corruption pulse, armor/MR corrosion, tank damage reduction and delayed
  tentacle/acid/pool attacks. The primary 5.1 before-values pin the pre-nerf
  ratios and the 4-or-5-attack cadence. Alternating 4/5 attacks and rotating
  tentacle/shot/pool is a deterministic reconstruction; exact historical random
  sequencing and spell flat base damage remain unpinned. Public warning/pool
  assets are now attached to the existing simulation windups; exact original
  server cue timing remains unpinned.
  Corrosion durations, pulse radius, and pool/burn timing are functional
  reconstruction values rather than certified 4.20 server captures. Resistant
  Skin enforces crowd-control and SHRED-buff immunity only.
- Dragon has a dodgeable ground-aimed attack fireball (4.21 explicitly changed
  it to a tracking spell), continuous level/XP updates and takeoff. Client data
  pins a 0.6-second takeoff cast, 1-second channel and radius365; the implemented
  1-second knockup is tied to that channel as a bounded reconstruction, while
  original outward displacement remains unverified. Riot4.5 pins the current-HP
  attack bonus and post-level9 resistance growth; those retained rules are used.
  The earlier 20% outgoing-damage debuff lacks a pinned duration and is not
  guessed. The retained physical damage type and application of the map
  HP/AD multiplier table to Dragon still need a direct4.20 server capture.
  Both bosses recover gradually while resetting (the old client AI component
  specifies12.5% maxHP/sec), rather than instantly refilling health.
- The historical Dragon's Might bug corrected in 5.8 is not emulated; the
  advertised total-AD/AP bonus is applied. Burn uses simulated-time proportional
  damage, preserving 150 over five seconds; its historical tick schedule is not
  pinned, and it currently triggers from basic attack hits. Spell-trigger coverage
  needs a precise 4.20 reference. The current scope also follows advertised siege damage rather than the
  later-discovered old bonus-AD versus structures bug.

## Functional checks

Run the existing 41 checks without an extra argument. Run objective cases with:

```powershell
dotnet tools/WorldRulesTests/bin/Debug/net6.0/WorldRulesTests.dll config.json objective-results.json 55138 objectives
```

Objective scenes use real damage/death callbacks, real buff scripts and real
missiles/channel advancement where named. Camps are explicitly spawned between
cases and some buff timers are advanced directly to test boundaries; this is not
an uninterrupted natural match from 20 minutes to a final nexus.

## Epic combat implementation and new primary evidence

The new executable is `tools/EpicCombatTests`. It exercises actual basic-attack
impacts, damage mitigation, CC, reset state and real monster death/reward callbacks;
manual impact calls isolate attack rules and are not an end-to-end uninterrupted match.

New locally pinned primary sources in `work/league-sandbox/shared-content`:

- [Official3.14, November22 capture](https://web.archive.org/web/20131122223906/http://na.leagueoflegends.com/en/news/game-updates/patch/patch-314-notes): Dragon level6–15, localXP150–510, team and individual catch-up.
- [Official4.5, April4 capture](https://web.archive.org/web/20140404211326/http://na.leagueoflegends.com/en/news/game-updates/patch/patch-45-notes): Dragon current-HP attack bonus and armor/MR growth.
- [Official4.21, December10 capture](https://web.archive.org/web/20141210130212/http://na.leagueoflegends.com/en/news/game-updates/patch/patch-421-notes): fireball tracking and attack-to-spell changes are later behavior.
- [Official5.1, January15 capture](https://web.archive.org/web/20150115120011/http://na.leagueoflegends.com/en/news/game-updates/patch/patch-51-notes): prior Baron500AD,8800+140/minHP; melee130%AD/radius350; rear115%AD; four-or-five attacks per spell; spell AD ratios0.5shot,1.0burn,0.4pool,0.75tentacle; corruption aura AD ratio0 before5.1.

The donor client files are `DATA/Characters/SRU_Dragon/Spells/*.ini`,
`LEVELS/map11/MonsterDataTable1.ini` and
`DATA/Shared/Scripts/AIComponents/AIComponentOutOfCombatRegen.lua`. They supply
spell timings/radii and table data, but do not expose original server scripts.
No 5.1 ratios, later tracking fireballs or modern elemental dragon stats are imported.

Validated December2 on Release engine SHA256
`E63ED50F5F2C75997B5ADABB9A5D2EB6A428AD1FAD29C0816511D96F8602DE72`:
EpicCombatTests31/31 and existing objective reward regression43/43, both with
zero captured script errors. Artifacts: `work/league-sandbox/critical/epic/`
`results-final.json`, `final.log`, `objective-regression.json`, and
`objective-regression.log`. The unitemized level6 solo fixture dies while Dragon
survives; a separate ordinary50-armor target takes449raw/299.333mitigated damage
from a299AD fireball plus5% of3000currentHP, and moving after missile creation
avoids it. Direct attack impacts isolate Baron ratios; real updates cover Dragon
missiles, takeoff, CC and the solo encounter.

## Baron public special-attack cues

The later micro-cue review supersedes the earlier lack of warning particles.
`CharScriptSRU_Baron` now creates the original client tail ground warning, acid
shot warning with public orientation, acid-pool ground warnings, and active pool
visuals. Warning positions are the announced visible ground locations; the shot
cue reports its current orientation at the caster, not an extra hidden endpoint.
Warnings end at the existing impact time, pools expire with their simulated
hazard, and reset/death remove every outstanding effect and pending callback.

Each effect has a BLUE/PURPLE copy so a neutral caster does not use the core's
global neutral-particle visibility shortcut. A player sees exactly its team's
copy subject to normal sight, terrain and NearSight rules. No worker particle
schema, future impact timestamp, or hidden destination field was added.

`tools/BaronCueTests/references.json` pins the donor commit, original preload
associations, asset SHA256 values and the remaining reconstruction limits. The
focused probe links the actual worker `VisibleEffects.cs` projection and checks
public pre-impact cues, hidden-area/terrain/NearSight negatives, no duplicate
effects, oriented shot cue, three warnings/pools, expiry, reset and death.
This Content change invalidates the older R4 global fingerprint; those older
results remain historical evidence only until the replacement pin is accepted.
