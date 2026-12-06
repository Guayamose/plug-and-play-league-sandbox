# Integrated environment validation

This is a deterministic **diagnostic action driver**, not a trainer, model, reward,
competitive bot, or production champion AI. It finds integration failures that
isolated spell and world fixtures cannot establish. A valid truncated simulation
is not a full-match pass.

## Continuous legal 5v5 episodes

`driver.py` creates normal map11 CLASSIC 5v5 profiles with legal selected rune and
mastery pages, normal 475 starting resources, mana costs, cooldowns and minion
spawns. Every action is `move`, `attack`, `cast`, `upgrade`, `buy` or `noop` through
the unchanged EnvironmentWorker handlers. Recall uses ordinary spell slot13.
All game updates use 50 ms ticks. The final driver also issues ordinary Smite,
health-potion and trinket actions, respecting the reported item/spell cooldowns.
Completed-build active items use their real inventory spell slots. There are no direct deaths, damage/health/stat
writes, XP/gold grants, spawn skips, cooldown resets, or objective exposure.

Each decision receives only its actor's fog-filtered observation. It can use known
map geometry and its own previous orders, but never other actors' private state
or raw telemetry. Orders persist normally between decisions. The driver farms,
shops, learns spells, retreats/recalls, returns after timed respawns, contests
Dragon at 8 minutes and Baron after 20 minutes, and pushes through normal
structure dependencies. The phase schedule is a test policy, not evidence that
the resulting strategy is strong or competitive.

Visible structures use the worker's `targetableToObserver` cue when available.
No protection flag is changed by the driver. Lane targets use the actual
`LaneMinion` type; lane last-hit evidence subtracts neutral kills from the
engine's combined `MinionsKilled` counter.

Three compositions place all fifteen selected champions on both sides across
the corpus. Repeated runs with the same seed compare the complete response
digest, not just outcome or final scores. `--workers N` runs separate OS
processes on distinct ports and reaps each process before reusing a slot.

The optional `ReadOnlyAudit` executable loads an **already built** worker. It has
no project/engine references and cannot rebuild core. It samples retained
champion/structure/boss references after requests, storing privileged evidence in
`world.readonly.jsonl`. It also registers void post-resolution damage observers
that append the actual attacker, target, resolved health/shield damage and boss
distances. Those callbacks never modify damage data or gameplay state. The policy cannot access that data: the driver reads it
only after the worker process has ended. Retained references allow actual death
to be distinguished from fog/disappearance. Its compiled normal path performs
no gameplay setters, damage calls, actions or timer changes.

`--require-full-match` fails unless every acceptance gate is observed: actual
lane last hits, XP/levels, purchases, champion kill/death/timed respawn, neutral
last hits, boss damage/death, contested objective fight, destroyed structures,
dead Nexus after inhibitor and both Nexus turrets, and an authoritative victory
terminal. Content must remain identical during that episode. A missing gate is
reported false, never inferred from an accepted handler or disappeared object.

## Targeted seeded interaction matrix

`cross_matrix.py` uses a separate `SeededLayoutAudit` executable with one explicit
fixture mutation: champion placement **before start**, checked against actual
terrain and actor radius. All subsequent actions use normal handlers; stats,
health, mana, gold, XP, ranks and cooldowns keep their normal values. Reports say
`startedFromNormalSpawn:false`; these cases cannot close full-match gates.

The small matrix compares:

* Leona Q's real auto-attack stun with and without Garen W's 30% duration reduction.
* Annie Q's actual health loss with and without Janna E's shield.
* Legal Summoner Heal after actual spell damage.
* Normal Darius attack versus W's empowered on-hit through the attack pipeline.
* Xin E's real dash into Janna Q, observing airborne interruption before arrival damage.

These are targeted level-one interactions. Finished-item on-hit, Mercury/Garen
composition and historical numerical fidelity still require their focused
family tests. Fog/hidden targets are covered by the isolation check below;
existing vision/terrain probes remain separate evidence.

## Worker isolation

`isolation.py` keeps two normal 5v5 workers alive simultaneously. It checks same
seed initial state, legal learning/movement replay equality, unchanged clocks
and observations when only the other worker advances, hidden-target rejection
without mutation, independent shutdown, and a reset with a third OS process
whose initial resources/fog match the first. This is bounded protocol evidence,
not a completed match.

## Throughput and memory

Each legal episode reports fixed tick count versus actual game time, wall time,
worker CPU seconds, ticks per wall second, simulation speed, and sampled/peak
working set from Windows process counters. New runs also record actual synchronous
JSONL step-request p50/p95/p99 wall latency, including configured simulation ticks,
IPC, observer and fog-filtered output. This is not model inference latency; neither
the 50 ms physics tick nor the 500 ms diagnostic decision interval measures inference.
Samples remain in `checkpoints.jsonl`
and `result.json`. Wall time includes startup and the read-only observer when
enabled. A short plateau is not a proof of absence of memory leaks. Compare
several long episodes on the same frozen build before extrapolating capacity.

`content-before.json` records source/data hashes; `content-after.json` checks the
aggregate identity after the episode. An exploratory run during source edits
cannot become final acceptance evidence merely because it finished.

## Replay of real integration failures

`replay.py --source-episode <episode>` submits the exact saved `commands.jsonl`
against a supplied common worker build. It preserves the failure in the source
episode and writes a new result for the fix. Replay adds no fixture operations.
`action-context.jsonl` additionally records each actor's own spell/rank context
and visible target descriptors before dispatch, so a later network-ID allocation
change can be distinguished from an engine failure.

`review_audit.py` can write a new assessment from a saved raw audit after an
evidence-parser correction. It hashes the original report/raw file, preserves
the original report, and cannot turn an invalid or content-unstable run into a
pass. It never changes or reissues gameplay actions.

The first R2 optimized continuous run exposed an actual engine exception at
91,300 ms when a target disappeared during missile creation. Exact legal replay
reproduced it at command183. This is why prior bounded fixture passes are not
treated as full-match evidence. See the run evidence for its eventual resolution.

## Running

PowerShell7 example (use a new run directory and an approved common worker):

```powershell
./tools/IntegratedEnvironmentTests/Run-IntegratedValidation.ps1 `
  -DotnetPath 'C:/path/to/dotnet.exe' `
  -RunDirectory 'C:/validation/new-smoke' -Mode Smoke `
  -WorkerPath 'C:/approved/EnvironmentWorker.dll' `
  -PurchaseCatalogPath 'C:/candidate/supported-catalog.json'
```

`-Mode Full` runs the three compositions and requires every full-match gate.
`-Mode CrossMatrix` runs the seeded interactions. `-Mode Isolation` checks
concurrent workers and reset. The script builds only the standalone observer.
The caller controls the common engine/worker build.

`-CatalogPath` is passed to the actual worker and must satisfy its accepted
runtime-catalog contract. `-PurchaseCatalogPath` merely restricts this diagnostic
policy's purchase choices; it does not pretend a candidate catalog is accepted.
Do not edit candidate status to circumvent the worker's catalog validation.

`aggregate.py` assesses representative coverage across the final corpus. It
requires a genuine frozen Nexus victory, actual objective death and attributed
PvP damage near a damaged live boss, all fifteen champions on both sides, a
same-seed response prefix, isolation/reset and the targeted matrix. Other
episodes can stop after those representative criteria are met; their reports
remain explicitly stopped and never become wins.

When gameplay began before catalog admission, `bind_catalog.py` can verify every
actual buy-request ID, recorded inventory constraints and the exact build-plan
hash against the final accepted catalog. This is post-hoc binding, and cannot
claim that the worker's whitelist was active during a raw-mode episode.

All tools use ports64700–64849. Keep simultaneously running suites on disjoint
ports. Evidence directories are never overwritten.
