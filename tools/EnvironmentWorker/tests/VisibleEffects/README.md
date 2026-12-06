# Visible effect observation probes

These are in-process integration fixtures around the actual `Worker.Run`
JSONL loop. They reflect only the worker's private game handle to arrange
bounded test positions, learned ranks, visibility providers and private
effects. They add no fixture actions to the public protocol. Both real casts
go through the worker's `cast` handler; movement, impact, delayed damage and
effect expiry advance through its ordinary fixed ticks.

Build the worker in the coordinated build window first, then build each probe
in Release with `-p:BuildProjectReferences=false`. Do not rebuild engine code
to run these probes. Example, from the GameServer checkout:

```powershell
& $dotnet build tools/EnvironmentWorker/tests/VisibleEffects/VisibleEffectsProbe.csproj -c Release -p:BuildProjectReferences=false
& $dotnet build tools/EnvironmentWorker/tests/VisibleEffects/VisibleParticlesProbe.csproj -c Release -p:BuildProjectReferences=false
& $dotnet tools/EnvironmentWorker/tests/VisibleEffects/bin/Release/net6.0/VisibleEffectsProbe.dll $projectilesConfig $projectilesResults 63202
& $dotnet tools/EnvironmentWorker/tests/VisibleEffects/bin/Release/net6.0/VisibleParticlesProbe.dll $particlesConfig $particlesResults 63203
```

The projectile profile has two allied Ezreals and two enemy Ezreals. The
particle profile uses Brand for actor zero and keeps the remaining actors.
Both profiles must satisfy the worker's diagnostic validation, including
normal mana costs/cooldowns, minion spawns enabled, and cheats disabled. The
result files include all protocol responses and the loaded engine/worker DLL
paths and SHA256 hashes. Source files use `.cs.test` with explicit compilation
so parent test projects do not accidentally compile their top-level programs.

## Projectile checks

An actual Ezreal Q is observed during flight by its caster and an enemy. Its
position advances and it disappears after actual impact/damage. The pinned
engine sets `IsServerOnly` when a spell declares `MissileEffect`, including
Ezreal Q's `Ezreal_mysticshot_mis.troy`. Such an explicit public visual is
projected with mandatory per-observer vision; pure server-only missiles
without an explicit visual asset remain excluded. This distinction follows
the implementation rather than assuming the flag means every such missile
is an invisible hitbox.

Controlled real missile objects check public flight/impact, hidden enemies,
pure server-only exclusion, normalized heading, hidden caster/target IDs,
known IDs, immediate removal and observer-specific nearsight. An exact schema
allowlist rejects destinations, launch points, cast internals and hidden unit
state.

## Particle checks

An actual Brand W charge telegraph is observed by caster and enemy before its
delayed damage, then disappears after the engine expires it. Controlled
particles check owner-only and team-only visibility, hidden attachments,
hidden caster IDs and immediate removal. A visible attachment contributes
its current position and orientation; a hidden attachment contributes neither
its ID nor its current coordinates, even for an owner-private particle.

This is a structured public visual projection, not full game-client rendering
parity. No server `SpellSector` geometry, arbitrary cast endpoints, hidden
caster state, hidden target state, or enemy cooldowns are exported.
