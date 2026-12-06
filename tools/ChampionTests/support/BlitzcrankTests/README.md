# Blitzcrank real-server probe

Build only in the integrator's coordinated window. From the repository root:
`dotnet build tools/ChampionTests/support/BlitzcrankTests/BlitzcrankTests.csproj`

Run one process per case:
`dotnet tools/ChampionTests/support/BlitzcrankTests/bin/Debug/net6.0/BlitzcrankTests.dll config.json result.json 55164 q`

Cases: q, q_rank5, w, w_rank5, e, r, r_rank3, passive, multi, death,
death_flight, negative_ally, negative, negative_unlearned,
negative_mana, negative_silence, negative_range. Config requires map11, at least
two allies in the first two roster positions and two enemy players. The probe
sets the first two champions to Blitzcrank. Normal mana/cooldown flags are required.
Each process owns a fresh world; the JSON contains quantitative checks and passed_all.
Positions, stats and ranks are test setup. Q/W/E/R enter through Spell.Cast; E
also launches a real basic attack Spell.Cast. Passive's provoking damage uses
the real damage pipeline. One later normal E hit is a direct AutoAttackHit
control, explicitly separate from the first real attack launch.

Implemented references: Jorge Characters/Blitzcrank/{Q,W,E,Passive}.cs and
Buffs/Blitzcrank/{Overdrive,RocketGrab,RocketGrab2,PowerFist}.cs; Chronobreak
CBProject-Converted/Spells/{RocketGrab,RocketGrabMissile,RocketGrab2,PowerFist,
PowerFistAttack,StaticField,ManaBarrierIcon,ManaBarrier}.cs and
Characters/Blitzcrank/Scripts/CharScriptBlitzcrank.cs. Local Default 4.20 JSONs
supply Q80+55/rank+1AP, W16–32%/30–62%, R100/rank+.2AP and250+125/rank+1AP.
CB older Q damage/cooldowns and .5s PowerFist CC are not used; E uses1s
ApplyKnockup, and W never adds the later-patch self-slow.

Remaining fidelity scope: no spell-shield integration exists in these scripts;
exact visual/animation parity and interactions with every ward type need separate
acceptance. Q's endpoint is925 by main spell display, despite auxiliary data1050.
R passive needs visibility and selects uniformly through the game's RNG.
ManaBarrier blocks only the portion of the triggering hit beyond20% health,
then grants the unspent half-current-mana pool as a real shield for10s; cooldown90s.
Native ManaBarrier and BlitzcrankManaBarrierCD provide the shield/cooldown buff IDs;
the cooldown persists through death.
Validation 2026-11-19:17 fresh server processes,69 checks passed using the
coordinated Release core. JSON/log/exit evidence is in work/league-sandbox/
support-validation/blitzcrank; initial E/R harness timing failures are retained
as *.attempt1.*. The final harness checks consumed E through Buff.Elapsed(),
waits for real R impact after its local cast windup, and records XY fields.
This validates the named cases; spell shields and full client visual parity remain pending.
