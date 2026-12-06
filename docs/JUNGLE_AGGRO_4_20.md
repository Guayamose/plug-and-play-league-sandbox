# Jungle acquisition, leash and return, 4.20

The ordinary jungle AI follows the historical `Leashed.lua` shipped in the donor's 4.20 client data. It does not use the 12.22 soft-reset/patience system. Dragon and Baron select their separate epic AI.

## Evidence

Pinned donor: [Shadoukita/Chronobreak](https://github.com/Shadoukita/Chronobreak/tree/6dcac298fb641547f69d4a9d8c5160165484e7a2), commit `6dcac298fb641547f69d4a9d8c5160165484e7a2`. Its README explicitly targets the 4.20 client (RADS game client release 0.0.1.68). The evidence is the original client Lua under `Content/GameClient/DATA`, not the donor's C# conversion, whose helper functions contain unverified adaptations. Local copies are in `tools/JungleAggroTests/reference`.

| Client script fact | Port |
| --- | --- |
| Leash radius 850; protection/inner releash radius 750; outer releash radius 1150 | Each monster keeps its own initial position, rather than a single camp-center 800 circle |
| Retreat timer 0.5 seconds | Leash/return evaluated every 500 ms of simulated time |
| Nearest candidate must be more than 25 units closer to change an existing target on damage/call for help | Stable target within that margin; latest hitter has no special ownership |
| Leash counter threshold 10 | Damage-triggered switch increments counter; Lua compares the old counter `>10`, so the twelfth switch retreats; returning calls require counter `<10` |
| `OutOfCombatRegen` = 0.125 maximum HP, 1-second repeating timer | Discrete 12.5% max-health heals after a return starts; no instant refill; persists at home until re-engaged |
| Target loss searches for a new target near the anchor; pet owner may replace lost pet | Legal alive, targetable, visible actor selected; dead/invisible/untargetable actors do not retain aggro |
| Returning call-for-help may re-engage within 850, or 1150 if the monster is within 750 of its anchor | Reacquisition uses that spatial/counter gate; exhausted return completes before re-engagement |
| Stopped return within 100 completes, restoring initial facing and clearing counter | Native pathing may stop short without completing its waypoint; the adaptation settles within that historical 100-unit envelope and stops movement |

SHA256 of copied `Leashed.lua`: `1EA42961A66EBBBE76EB21345B277F938D6212A0D0E6E58C3387919EE6633D98`.
SHA256 of copied regen component: `EDAA9639D3BCA141FC1B7BF5FF7E300270CD4B0FAFD861D22900757EDC529A61`.

## Adaptation and confidence boundary

The Lua contains calls into original Riot server helpers whose implementation is unavailable here. Closest legal target is selected by center distance to the monster, with NetId used only to break exact distance ties deterministically. This tie policy is an engine convention, not a historically certified Riot rule. The donor C# helper is not used as authority: it selects by an engine-specific priority function and has apparent translation errors in return distance and attacker fallback.

Camp calls are delivered only to surviving members of the damaged monster's own camp. Each member selects its own target and keeps its own counter/anchor; a member leaving range does not refill the whole camp. Exact original call dispatch range and packet timing are not independently captured. Ordinary camps remain inactive until positive damage from a legal actor; no proximity auto-pull. Current engine protection, collision, attack windup, attack cooldown, pathing and movement controls apply. Acquisition uses the monster's own live line-of-sight query, avoiding stale end-of-frame or shared-neutral-team visibility. Direct damage while already returning is not itself a call-for-help in the client Lua; a surviving camp mate can interrupt an unexhausted return. Once home, another hit re-engages normally and stops out-of-combat regeneration.

The 500 ms leash timer uses simulation steps, not a modern several-second patience depletion. A transient crossing can survive until the next historical retreat sweep. CC handling stays in the shared engine; this port does not assert exact old fear/taunt/flee component sequencing. Killing a camp member is permanent until the ordinary camp respawn; returning survivors neither revive it nor start the respawn timer early.

## Functional fixtures

`tools/JungleAggroTests` creates a real map11 world and four champions in a clean process for each named case. Synthetic camp placement in a walkable arena isolates target decisions from natural camp geometry. Monsters use real loaded SRU character stats/scripts, attacks, damage/death and pathing. Attack and kite orders go through the ordinary movement packet handler. Boundary damage/teleport/status stimuli are explicitly controlled fixture setup, not claimed as uninterrupted play.

Cases: `aggro` (real attack acquisition, nearest actor tanking, multi-actor target switching, invisible/untargetable/dead targets), `leash` (target loss, discrete healing, return, legal re-pull), `partial` (same after one small monster dies), `switches` (historical counter edge), `kite` (real move order, actual chase, return without instant health), `reacquire` (camp call interrupts an unexhausted return and stops regeneration). Build after the shared engine build with `dotnet build tools/JungleAggroTests -c Release -p:BuildProjectReferences=false`; run with `dotnet tools/JungleAggroTests/bin/Release/net6.0/JungleAggroTests.dll tools/JungleAggroTests/config.json result.json 64080 aggro`.

Passing these bounded fixtures establishes the named behaviors. It does not certify every natural camp route or original Riot server helper semantics.

## Nonphysical camp markers

`MonsterCamp` originally inherited the default collision registration despite being a zero-radius logical marker. The collision resolver still treated its point as an obstacle: a monster at the anchor was pushed 51 units away and could not chase through that point. The R2 real-kiting fixture exposed this; it is not a fixture-only workaround. `MonsterCamp.OnAdded/OnRemoved` now preserve symmetric vision-provider registration without entering the collision index. Map registration, minimap/FoW state, deaths and respawns still use ObjectManager. No general zero-radius collision rule changed.

On R3, the same packet-issued ranged kite moves the monster about795units and triggers the historical750protection-band target search; it retains1958.33/2000HP on return and physically reaches its anchor envelope. The prior blocked trace moved only51units. A regression also checks that the marker is present in ObjectManager and absent from collision queries.

## Rift Scuttler

The original Map11 `NeutralMinionSpawn.lua` selects `RiverCrab.lua` for camps15/16. The port uses its actual `RiverRegions.lua` waypoints and piecewise-linear top/bottom borders for each half of the river. `SkittishMonster` retains recent attackers for5seconds, reevaluates every500ms and flees600units from the earliest retained attacker. `WanderAlongPath` checks every250ms and advances within300units of a waypoint. The crab never retaliates, including while externally targeted. Original base stats remain750HP,60armor/MR,255movement speed and35gold/XP; later Scuttler stat/scaling changes were not imported.

When a proposed escape needs more than one river-border clamp, the old `RiverCornered` callback casts a dash towards the river center. The port likewise uses native collision-crossing movement, so a champion cannot permanently trap it by body-blocking. **Original server dash speed is absent from the extracted spell bodies.** The port uses its extracted base movement speed255 for this dash; this is a timing approximation, not a historically verified dash speed. Its own escape is not counted as hostile CC and does not break its shell.

The actual kill creates a shrine at the camp's initial pit-side position. A persistent hidden buff on the capturing champion carries the stationary shrine even across that champion's death; two captures can coexist. It creates75seconds of normal sight for the capturing team,30%movement speed for allied champions crossing a500-unit circle, and a2-second speed buff after exit. Enemy champions receive no speed. Own/enemy particles show the corresponding green/red ring when visible. It is not true sight.

Evidence for shrine parameters:

- [Riot4.20 notes, original November21 capture](https://web.archive.org/web/20141121185809/http://na.leagueoflegends.com:80/en/news/game-updates/patch/patch-420-notes):75-second shrine and180-second respawn.
- Original `Sru_CrabShrineStats.ini`:Effect1=75,Effect2=.3,Effect3=2, independently confirming duration/multiplier/linger.
- [Riot5.6 notes, original March25 capture](https://web.archive.org/web/20150325123537/http://na.leagueoflegends.com/en/news/game-updates/patch/patch-56-notes): fixes the former1350vision radius to525. The port preserves1350for4.20; it does not apply the later bugfix. Cached primary HTML is `work/league-sandbox/shared-content/patch-5.6-official-20150325.html`.
- The500speed radius follows the historical shrine convention; the client spell does not expose the original server area query. Its exact center-versus-hitbox edge semantics remain unverified.

The [original Riot jungle preview, captured November3,2014](https://web.archive.org/web/20141103190646/http://na.leagueoflegends.com:80/en/news/game-updates/gameplay/preseason-2015-new-jungle) calls the reward out-of-combat movement speed. Its primary HTML is cached as `work/league-sandbox/shared-content/preseason-2015-new-jungle-official-20141103.html`. The port therefore revokes speed on damage dealt or taken and requires5seconds without damage before regranting. **The5-second numeric window is a backward historical reconstruction, not an extracted4.20server parameter.** Per-champion damage tracking starts when the first actual Scuttler spawns, conservatively requiring an initial5quietseconds because earlier combat history is unavailable to this script. Speed eligibility is sampled every100ms. The later5.5extension to pets and the later1.5-second speed duration are not applied.

### Crowd-control reconstruction

Scuttler's hidden server passive is not present in the extracted `CharScriptSru_Crab.lua` or `Sru_CrabNimbleness.lua` bodies. These reconstructed rules therefore have lower historical confidence than the literal Lua AI constants:

- First hard immobilization removes50armor/MR once per spawn. While movement-impaired, damage is increased25%, including true damage; the amplification ends when impairment ends. Soft slow increases damage but does not permanently break the shell.
- Tenacity-affected CC buff durations are doubled. Native airborne remains exempt from tenacity and is not doubled.
- Native airborne/root/knockback and accepted hard-CC buffs are recognized. Own escape movement is excluded. LeonaQcan apply its stun after the enclosing attack's damage data was prepared; this character resolves that physical hit against its now-broken shell before applying the25%factor.
- Charm,taunt,fear and flee do not receive the later weakness expansion: [Riot5.14 notes, original August27 capture](https://web.archive.org/web/20150827071010/http://na.leagueoflegends.com:80/en/news/game-updates/patch/patch-514-notes) explicitly introduce those fixes and confirm that the preexisting hard-CC resistance mechanic existed then. Local primary HTML is `work/league-sandbox/shared-content/patch-5.14-official-20150827.html`.
- [Riot10.23 notes](https://www.leagueoflegends.com/en-us/news/game-updates/patch-10-23-notes/) explicitly remove the old50resistance/25%damage mechanic. Using those quantities for4.20is a backward inference corroborated by the historical model, not proof from an original4.20server capture. The double-duration convention similarly lacks a pinned contemporary primary numeric capture. No modern60%shield is added.

`crab` checks actual camp binding, free wandering, a real attack followed by flight, river bounds, corner escape, lack of retaliation, CC boundaries, shrine speed/vision/combat/expiry, capturing-champion death and180-second respawn. `crab-native` uses `crab-native-config.json`: real packet casts of LeonaQ/attack and JannaQcharge/release produce actual stun/native airborne, followed by physical damage and real Smite. The latter confirms390→487.5true damage during impairment and immediate shell removal for the enclosing LeonaQattack. These tests establish implemented interactions; they do not upgrade the reconstruction to direct4.20capture evidence.

## Accepted component run

R3,2026-12-02: **8/8fresh processes,99/99checks,all exit0,zero script errors**. Engine SHA256 `78B4965EBB50DA0EA6535BA7B476849A2553E6122F00583C9205813E1D3A7993` was verified in the independently built fixture. Counts: ordinarycamp56,Scuttler28,nativecrosskit15. Five production source hashes were identical before/after this run.

Evidence: `work/league-sandbox/critical420/aggro/acceptance-summary.json`, with per-process `R3-final-*.json`/`.log`, source hashes and reference hashes. Earlier failed fixtures are retained, including the marker collision and same-frame LeonaQmitigation failures that led to corrections. This is component evidence on the named runtime/content state; final integrated acceptance belongs to the coordinating full-environment run.


