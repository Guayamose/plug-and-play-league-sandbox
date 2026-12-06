# Xin Zhao 4.20: implementation, evidence and remaining fidelity checks

Current component acceptance2December2026:17 scenarios/136 checks pass on coordinated Release R2 `E63ED50F5F2C75997B5ADABB9A5D2EB6A428AD1FAD29C0816511D96F8602DE72`, with zero script/log errors and champion-owned scripts unchanged throughout. Detailed summary: `work/league-sandbox/kit-fidelity-R2-20261202/xin/summary.json`; portable overview: `validation-r2.json`. This is a champion component snapshot: other Content was concurrently being finalized, so it is not a global tree freeze or complete-match/historical-parity certification. The older twelve-scenario97-check D1 evidence below is retained as historical run evidence.

## Sources and provenance

- Server reference: 4.20.0.315. Read local CharData `Stats/XinZhao/XinZhao.json` and SpellData `XenZhaoComboTarget`, `XenZhaoBattleCry`, `XenZhaoSweep`, `XenZhaoParry` before implementation. Main spell cost, cooldown and effect values are retained. Effect arrays are not exposed by the runtime SpellData class, so rank formulas are encoded in champion-owned scripts.
- Riot Data Dragon 4.20.1: https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/champion/XinZhao.json . The verbatim JSON is saved here. It confirms W heal 26/32/38/44/50 + 70% AP, active AS 40/50/60/70/80%; E damage 70/105/140/175/210 + 60% AP, slow 25/30/35/40/45% for 2 seconds, range 650; R damage 75/175/275 + 100% bonus AD + 15% current health, nonchampion cap 600, and 15/20/25 armor/MR per champion hit for 6 seconds.
- Adapted structure and particle names from Jorge `74f9720dd1873385ecf3cf56cfaedad516b180f7`: `Characters/XinZhao/{CharScriptXinZhao.cs.cs,Q.cs,W.cs,E.cs,R.cs}` and `Buffs/XinZhao/{XenZhaoComboAutoFinish.cs,XenZhaoBattleCry.cs,XenZhaoBattleCryPassive.cs,XenZhaoPuncture.cs,XinEDebuff.cs}`. These files had no individual copyright headers to retain. Donor GameServerLib declares GPL-3.0-or-later; no independent license for its script package was located. This provenance limitation remains explicit.
- Inspected Chronobreak `6dcac298fb641547f69d4a9d8c5160165484e7a2` converted Xin inventory and Q/knockup scripts. Root declares AGPLv3 with component licenses. No converted-contract code is copied. Modern R projectile protection is absent.

## Kit inventory and behavior

| Component | Implemented behavior |
| --- | --- |
| Challenge | One source-specific challenged target, refreshed for 3 seconds by actual attacks or E impact. Armor reduction is 15%; duplicate Xin marks on one target share one armor modifier and transfer modifier ownership on expiry. Switching targets removes this source's prior mark. |
| Q: Three Talon Strike | Next three landed nonstructure attacks gain 15/30/45/60/75 + 20% total AD. Bonus does not crit; ordinary attack portion does. Each landed strike subtracts exactly 1 second from W/E/R remaining cooldown without reapplying CDR. Five-second empowerment refreshes per hit; third hit consumes it and calls real `ApplyKnockup(1, owner)`. Activation resets the attack timer. Ordinary cast cooldown is 9/8/7/6/5 seconds and active empowerment blocks recasting. |
| W: Battle Cry | Per-instance counter heals every third landed attack through TakeHeal. Active AS lasts 5 seconds and uses `AttackSpeed.PercentBaseBonus`, adding correctly to level growth and item AS. Removal restores the original stats. |
| E: Audacious Charge | Enemy targeted dash follows movement at speed 2200, with one success/failure listener pair per spell instance. Arrival applies Challenge and one magical damage/slow impact to enemies in the 250 area. Lost target, death and failed movement clean up. Follow timeout uses engine seconds: 1.5. The previous caller passed 1500 based on the earlier millisecond interpretation; corrected for the final D1 engine contract and verified at 1450/1500 ms with a moving target. |
| R: Crescent Sweep | Current-health physical damage, nonchampion damage cap, champion-counted armor/MR buff and radial knockback. Own challenged target is exempt from knockback. Uses real `ApplyKnockback(destination, .25f, owner, 80)`, moving 450 units. No later landing stun or modern R protection. |
| Auxiliary/attacks | CharData thrust spell IDs are loaded compatibility entry points. Actual Q damage executes once through ordinary server attack hits. Basic/critical attack variants use the engine attack path. |

Turrets inherit ObjAIBase: the enemy-effect helper explicitly excludes BaseTurret. E rejects turret casts before cost; R, Challenge and Q empowerment exclude turrets. Ordinary attacks still damage turrets. Death clears temporary buffs and counters; permanent character listeners remain per instance with explicit deactivation cleanup.

## Real server evidence

Run `XinTests <config> <results> <port> [core|rank5|dash|ultimate|expiry|instances|structures|negative]`. One fresh GameServerLauncher world is created per process. All time advances through Game.Update. Ability casts and attack orders execute normal server code. Each process captures log4net ERROR events and returns nonzero on failure. The supplied profile becomes two opposing Xin Zhao players.

| Scenario | Checks | Coverage |
| --- | ---: | --- |
| core | 16 | Q cost, damage, noncrit bonus, exactly three hits, CDR composition, knockup/expiry; W heal, AS and restoration |
| rank5 | 16 | Q/W rank-five values and the same lifecycle checks |
| dash | 8 | Moving target, arrival timing, AoE, slow, Challenge, cost and exactly one magical impact |
| ultimate | 9 | Current-health damage, bonus AD, cap 600, resist gain/expiry and challenged knockback exemption |
| expiry | 5 | Q timeout, Challenge expiry and repeated Q without multiplied effects |
| instances | 6 | Independent W counters, independent Q and armor restoration |
| structures | 5 | Real enemy outer turret: E rejection/no cost; no R damage/displacement; no Q bonus/Challenge/charge consumption |
| negative | 11 | Untrained, no mana, ally/null/dead targets, cooldown, silence, cancelled attack, death cleanup and dead caster |

Fixtures are explicit: 10000 HP/mana, 120 total AD (100 base + 20 bonus), 100 AP, zero armor/MR/regen/crit unless a case changes them. Guaranteed crit uses 100% critical chance. W composition tests add 50% growth AS and 25% item AS: 1.75 becomes 2.15 at rank one or 2.55 at rank five, then restores to 1.75. Dash records actual magical damage separately from its intended follow-up attack: 130 E damage plus a possible 120 ordinary attack. Ultimate/dash spawn real neutral Minions; structure tests use a real map turret. Direct TakeDamage only arranges death fixtures.

Latest evidence is under `results/{core,rank5,dash,ultimate,expiry,instances,structures,negative}.json`. Earlier provisional files retain failed script compilations and fixture diagnostics; they are not acceptance evidence.

## Historical fidelity and integration still pending

- Riot Q tooltip metadata says `attackdamage coeff 1.25`. Identical metadata persists in archives3.8.5,4.19.3,4.20.1,4.21.5,5.1.2,5.22.3 and6.3.1 (checked19November2026). Original Riot7.19 later explicitly records the predecessor ratio as20%totalAD; see the pinned primary source below and its temporal-inference limit. Jorge incorrectly uses bonusAD and doubles the Q bonus on crit. Retain20%totalAD; exact4.20 runtime comparison remains pending.
- Q cooldown now starts at combo end (third landed empowered strike, refreshed5s timeout, or death cleanup), reconciling the two server donors' seal/end lifecycle with primary4.20 rank values. The previous activation-anchored timer let time pass before the combo ended and was inconsistent with both donors. This is donor-reconciled, not an observed4.20 runtime trace. Q3 airtime remains open; current knockup1s is not promoted to historical certainty.
- E/R exact displacement, airtime and client presentation need client comparison. Per-hit Q attack animation overrides are not replicated.
- Armor modifier composition with other champions' percent shred, duplicate Xin marks on a shared victim, spell shields and CC immunity interactions need cross-effect tests. The real knockup/knockback primitives enforce engine displacement immunity; this suite does not itself exercise every immunity combination.
- E rank five and R higher-rank damage/resist values are encoded from pinned data; isolated runtime tests above exercise E/R rank one. Full compositions, network client behavior and complete matches remain integration work.

Final D1 supplements: e_range verifies deferred approach at 651 without cost, explicit queue cancellation between fixtures, acceptance at 650 and one 130-magic impact. e_timeout uses a target moving at 2800 units/s against the normal 2200-unit/s dash, asserts follow at1450ms and expiration at1500ms. e_ownerdeath/e_targetdeath assert movement cleanup and no late magic damage or slow. Each process records zero ERROR events. Prior evidence remains under the hash-tagged evidence directory and is not latest.

## Historical reconciliation2December2026

The [original Riot7.19 notes archived29September2017](https://web.archive.org/web/20170929081904id_/http://na.leagueoflegends.com/en/news/game-updates/patch/patch-719-notes) explicitly state Q's old ratio as0.2 total attack damage before changing it to0.4 bonus attack damage. This primary wording supports20%totalAD over the opaque DDragon1.25 metadata. It describes2017's predecessor state; applying it back to4.20 is a documented inference, not proof from an original4.20 server. The old converted donor omits this ratio entirely, another reason not to treat converted scripts as an exact4.20 oracle.

Pinned source hashes and per-claim limits are in `historical-evidence.json`. Independent `q_coefficient` expected damage135/255/255 varies base/bonus splits at constant totalAD; it distinguishes20%total from20%bonus and25%total. `q_timing1`, `q_timing5`, `q_timing_cdr`, `q_timeout_cdr` assert literal9/5/7.2s cooldowns at combo end and zero countdown during empowerment. Their timing expectations certify the donor-reconciled implementation decision. The owned harness's old negative20%CDR fixture was corrected to positive20% under the current engine contract.
