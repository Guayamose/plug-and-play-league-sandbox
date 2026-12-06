# World rules regression probe

Run from the repository root using a Map 11 `CLASSIC` configuration with players
on both teams, lane minions enabled, and the local content path configured:

```powershell
dotnet build tools/WorldRulesTests/WorldRulesTests.csproj
dotnet tools/WorldRulesTests/bin/Debug/net6.0/WorldRulesTests.dll config.json results.json 55135
```

Use a fresh process per run. The current API/script context contains static game
references. The JSON records each observed result and failed check; inspect it
and the server log rather than accepting compilation or an exit code alone.

The optional `objectives` argument runs an independent objective scenario. See
[objective rules and evidence boundary](OBJECTIVES_4_20.md) for the selected
values, checks, resolved primary-source Aspect multiplier, and remaining implementation gaps.
Both scenarios must pass after world-script changes; they are not substitutes
for the long-match criteria below.

`jungle-buffs` runs the real red/blue camp reward, transfer, expiration and red attack-effect checks. Final D2 acceptance also captures ERROR-level script logs; compilation and process exit alone do not count as acceptance.

## What this probe demonstrates

- Actual creation of the first three waves across six barracks at 90/120/150
  seconds: 36/36/42 minions, with six siege minions in the third wave.
- Sixteen distinct jungle camp definitions, a live blue buff camp, last-monster
  death, no respawn before its 300-second countdown, and full live respawn.
- Local turret gold with one nearby attacker and one nearby defender.
- Protection dependencies after ordered scripted structure deaths; inhibitor
  countdown state at 285 seconds, animation at 290, full health at 300, and
  renewed nexus protection when inhibitors recover.
- Actual single/double super minion creation and return to normal waves after
  inhibitor recovery, using explicit wave spawning rather than time passage.
- The existing map's 15-second pre-respawn cutoff for supers is preserved while
  the inhibitor stays dead. This inherited cutoff is not yet verified for 4.20.
- Delayed game stop following the actual Map 11 nexus death callback.

Structure/monster deaths are deliberately scripted through real `Die` callbacks,
with `IsDead`/health set as the damage pipeline would before those callbacks.
They therefore test rewards, events and dependency changes, not attacks, turret
damage, targeting, legality checks or the full damage pipeline. The first 155
seconds use `Game.Update(100ms)`; subsequent large direct map/camp updates isolate
countdown boundaries and do not constitute a continuous long match. The test
configuration currently uses ten Ezreals with empty runes/talents to isolate the
world systems. It is not a no-duplicate champion roster validation.

## Acceptance criteria for a long 5v5 match (still pending)

Run uninterrupted fixed-step simulations from a fresh process with ten distinct
supported champions, normal mana/cooldowns/vision and a reproducible action trace.
Cover both sides and multiple compositions. Preserve manifests, seed, actions,
periodic world states, errors, objective events and the winning/losing team.

1. Check waves and lane arrivals for at least 40 simulated minutes, including
   cannon frequency boundaries, inhibitor destruction/recovery, supers and the
   disappearance of supers from later waves. Check minion combat/rewards.
2. Clear and revisit every ordinary camp. Check partial clears, leash/reset,
   health restoration, spawn/respawn timing, rewards and team visibility.
3. Kill dragon and Baron using legal combat and verify the versioned team
   rewards, buff effects, duration/death persistence and respawn. Their script
   presence is not evidence that these rules are complete for 4.20.
4. Destroy structures through legal targeting and damage. Check tower target
   acquisition/change, health/damage progression, protection reactivation,
   multi-attacker local gold and global gold/experience.
5. Include champion deaths, respawns, shopping and re-entry into combat; confirm
   resources, position, buffs and vision after each transition.
6. Destroy a legally exposed nexus, record the losing and winning team, stop
   simulation on its scheduled boundary, and confirm no further reward/actions
   can advance the terminated episode. Start another fresh process and compare
   its state to a clean initial state.

Successful scripted checks close only their named regressions. Historical
fidelity of jungle AI, major objectives, every wave transition and natural
end-to-end 5v5 play requires the separate evidence above.
