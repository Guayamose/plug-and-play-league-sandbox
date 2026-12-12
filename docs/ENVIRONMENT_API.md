# Diagnostic headless environment API

`tools/EnvironmentWorker` runs one LeagueSandbox 4.20 episode per OS process, with no League client and no network polling loop. It initializes the existing server, binds its UDP port, and calls the real request handlers and `Game.Update` synchronously. It is an experimental **diagnostic environment**: every handshake reports `mode="diagnostic"` and `contentValidated=false`. The worker protocol does not certify complete League fidelity. The generated integration profiles deliberately use empty rune/mastery pages; the separate recommended profile and versioned content catalog define the reviewed delivery scope.

## Build and launch

Use the repository's .NET 6 SDK, or the portable SDK prepared under the Codex workspace. Run from the repository root:

```powershell
dotnet build tools/EnvironmentWorker/EnvironmentWorker.csproj -c Release -m:1
dotnet tools/EnvironmentWorker/bin/Release/net6.0/EnvironmentWorker.dll `
  --config path/to/config.json --seed 123 --port 55140 `
  --fixed-step-ms 50 --episode-max-ms 1800000 --trace path/to/episode.trace.jsonl
```

The port must be free (1..65535). Step duration is finite, 1..250 ms; the episode limit is a whole number of ticks, at most 7,200,000 ms. Startup accepts 1..10 actors, at most five per team; ten actors must be 5v5. Config must use map 11, CLASSIC, mana costs/cooldowns/lane minions enabled and cheats disabled. The JSON template under `GameServerConsole/Settings` supplies other engine-required fields. `client.py` generates diagnostic profiles from that template, with absolute content path, empty runes/talents, and no forced start.

JSONL actors are marked active before the first simulation update, without creating network peers. This prevents the network client's default disconnected state from granting 99,999 armor/magic resistance at the fountain. Startup also corrects only a terrain-invalid spawn for that champion's pathfinding radius, using the existing navigation API and rejecting a correction beyond 1,000 units. Valid spawns stay unchanged; this is a one-time initialization correction.

stdout contains only JSONL. Console/script/logging output goes to stderr. The included log4net configuration enables WARN+; the attached appender keeps counters, stores no event collection, emits at most 100 diagnostic messages, and suppresses subsequent messages. An engine ERROR/FATAL invalidates the episode even when engine code caught the exception. The worker checks this after initialization, start, each action, and each tick. A long-running individual engine callback still requires the client's response timeout/process kill.

## Protocol

Startup emits `{"type":"ready","protocol":1,...}` after engine initialization. Send one JSON object per line. An optional string/number/null `id` is echoed. Each request is bounded to 65,536 characters and nesting depth 20. The supplied client assigns numeric request IDs, enforces a timeout for every response, and kills/reaps a timed-out process.

Before `ready`, the worker requires `Game.IsInitialized`. An initialization failure emits a single `fatal` response with `code="startup_failure"`, `initializationFailure` and `status.isInitialized=false`, then exits with code 2. It never presents an incomplete world as an episode or waits for the first step to discover that failure. The Python integration client exercises this failed-startup path separately from normal episode invalidation.

```json
{"op":"init","id":1,"clientId":0}
{"op":"start","id":2,"clientId":0}
{"op":"step","id":3,"clientId":0,"ticks":1,"actions":[{"clientId":0,"type":"move","position":{"x":1700,"y":1700}}]}
{"op":"observe","id":4,"clientId":0}
{"op":"close","id":5}
```

- `init` is a single handshake before `start`; it does not reset engine state.
- `start` is allowed exactly once after `init`, on a valid episode.
- `step` requires start, accepts 1..200 fixed ticks (default 1), and at most one action per actor. Missing actions means no new orders. Omitted actors retain their current engine orders. All actions are validated before any action/tick mutates the world.
- `observe` returns the requested actor's view without advancing time. The response actor is `clientId`, default 0. The worker supports centralized control, so a supervisor may request different actors' views; policy runners must give each policy only its assigned actor's view.
- `close` responds once and exits. EOF also exits. Normal close calls Stop but relies on **process exit** to release network/static resources. There is no in-process `reset`: destroy/reap this process and spawn another, with the desired config and seed. Never use `Game.Stop()` as an episode reset.
- `diagnostic_rng` accepts `count` 1..16 only before start. It explicitly consumes and returns draws from `Game.Random`, and is recorded in the optional trace. It is a diagnostic tool, not a policy action; do not include it in training rollouts. Observe/init/ready never draw random numbers.

`init`, `start`, `observe` and `step` also accept `clientIds:[0,1,...]` instead of `clientId`. They then return `observations:[...]` in that order, with every actor view independently filtered by fog of war at the same simulated time. IDs must be unique and valid; an invalid selection rejects a step before actions or ticks mutate the world. A single step can therefore apply actions for all ten actors and return all ten separate views in one round trip:

```json
{"op":"step","clientIds":[0,1,2,3,4,5,6,7,8,9],"ticks":1,"actions":[{"clientId":0,"type":"noop"},{"clientId":5,"type":"stop"}]}
```

The singular response field remains `observation`; selecting a batch uses `observations` instead. Successful steps include `stepSequence` and `ticksAdvanced`. Omitted actors receive no new order.

### Optional indexed transport for batches

A worker advertising `capabilities.indexedUnitsV1` accepts
`"unitEncoding":"index-v1"` alongside `clientIds`. For that response only, each
view's `visibleUnits` is an ordered list of zero-based indices into the sibling
top-level `unitTableV1`. No table persists across steps. A unit occupies
multiple rows if observer team, targetability or redacted cast differs.
The worker checks visibility for each player before assigning indices.
Projectiles, particles and self state remain per-observer projections.

The Python wrapper negotiates this only for multiple observers with compact
or disabled traces. It expands the table before returning and copies nested
mutable fields. The public Python dictionary layout stays unchanged. Never
pass the raw batch or table to a single player. Future observer-dependent
unit fields must join the row key and nested fields need independent copies.
The original transport remains available by omitting `unitEncoding`.

Invalid requests return `type="error", code="invalid_request"`; the episode and simulated time remain unchanged, and valid requests can continue. Engine exceptions return `engine_exception` and invalidate the episode; only observe/close should follow. Unknown operations (including `reset`), invalid clients, duplicate actor actions, nonfinite/out-of-range coordinates, slots and item IDs are rejected before dispatch.

## Actions

Every action includes the actor's zero-based `clientId` and `type`:

| type | additional fields | behavior |
|---|---|---|
| noop | none | retains current order |
| move | position `{x,y}` | world coordinates; real movement request |
| stop | none | real stop order |
| attack | targetNetId | real AttackTo order towards a visible target |
| cast | slot, position, optional endPosition, optional targetNetId | world-space spell positions; omitted end equals position; target 0 means none |
| upgrade | slot 0..3 | spends a point through the upgrade handler, subject to engine rank rules |
| buy | itemId | existing non-rune item type, real shop handler |
| sell | slot 0..6 | real shop handler |

Positions must be finite and within `[0,16000]` on each axis; the navigation/engine handler determines actual walkability and spell behavior. Cast slots are 0..13 and must exist in the actor's spell dictionary. Slots 4/5 are summoner book spells. Movement waypoints are translated to `(world - MiddleOfMap)/2` as required by `MovementRequest`; spell positions remain in world coordinates.

Explicit targets must be attackable units visible to that actor according to `PlayerHasVisionOn`, including individual NearSighted and private-object restrictions. Hidden and nonexistent target IDs return the same `Target unavailable.` error. Target validation does not promise the unit is currently in range, alive, damageable or appropriate for a particular spell; engine rules decide that. Target visibility may change after dispatch.

The explicit exception for a cast allowing `AffectDead|AffectTurrets` is that actor's own destroyed turret retained in the map's turret registry. This supports Teleport's allied turret anchor without adding a dead unit back to the world or admitting hidden enemy targets. The spell's normal type/side/untargetable flags and script validator still apply.

Action results report `dispatched`, `handlerAccepted`, `immediateStateChanged` and `outcome`. Handler bools are preserved without interpreting them as successful gameplay effects: move/shop handlers may return true without an effect; spell impacts can occur later. `immediateStateChanged` compares own mana/gold/points, order/path/target, spell ranks/states/cooldowns and inventory immediately around dispatch, before stepping; it does not claim to measure every internal or delayed effect. A repeated identical accepted move may show no immediate change. A syntactically valid but unavailable purchase/upgrade/cast can return no effect and still consume the requested simulation ticks.

## Observation and outcomes

Each actor receives complete exposed own state: position, health/mana, gold/XP/level/skill points, selected combat stats (including actual attack speed, critical chance and effective cooldown reduction), own status flags and active shield amounts/durations, inventory and spells 0..13 with state/rank/cooldowns and engine ammo counters. Ammo fields are the engine spell counters. Inventory entries also expose nullable `scriptCharges` for the reviewed Sightstone/Ruby and support-income scripts that explicitly provide their own public charge property; stack count, script charges and spell ammo are distinct. Other items report null for `scriptCharges`. Trinkets in this 4.20 implementation use their active spell cooldown. The static roster lists all configured client/player/net IDs, teams and champions. Dynamic units are restricted by that actor's `PlayerHasVisionOn` view, preserving normal allied visibility while respecting private objects, NearSighted and remote enemy turret information. Visible units expose type/model/team/position/health/mana/level/death, without gold, enemy cooldowns, enemy targets or paths. No raw engine objects, global events, enemy action masks, unfiltered buffs or last-known hidden enemy positions are serialized. Observations are snapshots, not a pixel/rendered client equivalence.

Own `self.counters` also exposes the engine's raw kills/deaths/assists, lane-minion and neutral-minion kills, turret/inhibitor and ward counters. These counters, resources, outcomes and action results carry no reward formula or weighting. The caller chooses how to interpret the raw environment data.

Responses include separate `status` fields:

- `terminated`: the engine reports match end, stop or exit while stepping. `winner` is the authoritative numeric `Game.WinningTeam` (100/200), otherwise null. A stop alone never invents a winner.
- `truncated`: configured simulated-time budget reached. No victory is inferred.
- `invalid`: engine exception or logged ERROR/FATAL. The reason and independent warning/error/exception counters are returned; this is not a valid loss or training terminal reward.

The worker stops advancing on any of these outcomes. A step can advance fewer ticks than requested. No reward is fabricated. Pause/chat/cheat/surrender/network client commands are not exposed. This avoids their real-time timers and asynchronous behaviors; the headless path uses only fixed simulated milliseconds. Static scripting APIs require isolation; concurrent episodes need separate processes and distinct ports.

## Visible projectiles, particles and unit state

Every observation includes `visibleProjectiles` and `visibleParticles`; the ready capabilities report both. `visibleUnits` also exposes each visible unit's raw three-dimensional direction, status flags and current universal/physical/magical shield amounts. Enemy cooldowns and unfiltered buffs remain absent.

Projectiles expose their current position, normalized horizontal heading, speed, collision radius, type, spell name and optional visual asset. Caster/target IDs are included only when known or visible to that actor; launch/destination positions and hidden target/caster state are omitted. Every projectile must pass `PlayerHasVisionOn`. Pure server-only missiles without a visual asset are excluded. This engine also marks actual networked visual missiles (including Ezreal Q) `IsServerOnly` when `MissileEffect` exists, so that flag alone is not a visibility rule; explicit public missile visuals remain observable through the same fog filter. Server-only spell sectors are not projected as visible effects.

Particles use the engine's existing per-player visibility contract, including private/team restrictions. They expose the visual name, current position, scale and orientation; a currently visible bind object supplies its current position/orientation. Hidden binds are never dereferenced for dynamic position or identity. Lifetimes, endpoints and hidden owner state are not serialized. These are structured simulation visuals, without a claim of rendered-client pixel parity.

The effect fixtures verify real loaded Ezreal Q flight, movement, impact/removal and Brand W telegraph/expiry, plus hidden, private, team, NearSighted and server-only cases. Run instructions and precise scope are in `tools/EnvironmentWorker/tests/VisibleEffects/README.md`.

## Public buffs and active combat cues

`self.buffs` and each visible unit's `buffs` expose active, non-hidden, non-`INTERNAL` native buff icons: name, type, stack count, remaining seconds and an infinite-duration flag. Hidden, internal and deactivated buffs are omitted. No caster identity, private script state or per-caster ledger is serialized. For example, Annie's public Pyromania counter and Darius's public Hemorrhage icon can be observed; the latter does not disclose Darius's private per-caster bleed accounting. The native buff packets already carry these icon fields; the adapter additionally applies actor fog of war.

`self.combat` exposes the currently visible target ID, `isAttacking`, and native attack/cast/channel phases with their slot/name/state and remaining windup/channel seconds. Own spell entries also include `toggle`. Basic attacks occupy native slots 64 onward, so their phase is separate from the existing 0..13 spell list. Attack-timed windups count elapsed time upward in this engine; the projection subtracts it from the native cast threshold. A spell's raw state is not a fabricated attack-readiness mask. The private inter-attack recovery counter is not exposed or approximated.

Each visible unit's nullable `cast` describes only an active attack/spell windup or channel that the native vision-filtered cast packet represents. It includes the visual spell name, attack flag, phase and remaining time; target identity is present only while visible to that observer. Enemy spell books, cooldowns, ranks, cast endpoints, hidden targets and private pending timers remain absent. Hidden units have no cast/buff row at all.

`tests/MicroObservation/MicroObservationProbe.csproj` checks actual loaded Annie E/Pyromania, Ashe Q toggle, autoattack windup and damage, Incinerate, Recall, public Hemorrhage, hidden/internal/expired buff redaction and hidden/null cast targets. It also triggers the actual Baron special cycle and verifies its warning in worker observations for both teams and its absence behind fog/NearSighted. Controlled test setup adds no policy operation. Observations remain snapshots: a large tick batch can skip a short cue, so callers choose the observation cadence needed for their control loop.

## Optional raw supervisor telemetry

`--telemetry path/to/world.raw.jsonl` opts into a separate privileged file. It is never embedded in any actor observation or stdout response. Its metadata, world snapshots and action-batch records are explicitly marked `privileged:true`. World snapshots are sampled after initialization/start, after each fixed tick, and at close; they include all current units, positions, resources, statuses, targets, champion counters and spell cooldowns. `stepSequence` and simulated milliseconds link them to command/response traces. These are sampled engine states, not an exhaustive native damage/death event stream or authoritative killer attribution.

This file can contain hidden enemies. Actor inputs use the filtered `observation(s)` fields; the separate file is for supervisor analysis. Diagnostic status/error counters and stderr also belong to the supervisor/control plane. The environment supplies raw data without computing rewards, selecting actions, fitting models or running a training loop.

## Minimal manual client

`manual_client.py` initializes/starts one worker and prints all configured actor views. It sends only the JSON requests typed by the user:

```powershell
python tools/EnvironmentWorker/manual_client.py --dotnet path/to/dotnet.exe `
  --dll tools/EnvironmentWorker/bin/Release/net6.0/EnvironmentWorker.dll `
  --config path/to/diagnostic-10.json --port 55201 --seed 123 `
  --log path/to/manual.stderr.log --trace path/to/manual.trace.jsonl
```

Enter a `step` or `observe` request as above. `{"op":"close"}` or EOF closes/reaps the process. Restarting the program creates the next episode. Optional `--privileged-telemetry-file` writes the separate raw file; `--fixed-step-ms` and `--episode-max-ms` configure simulation limits. The example does not decide actions automatically.

## Integration verification

The standard-library Python client runs real child processes and writes logs/traces/results to the chosen directory:

```powershell
python tools/EnvironmentWorker/client.py --dotnet path/to/dotnet.exe `
  --dll tools/EnvironmentWorker/bin/Release/net6.0/EnvironmentWorker.dll `
  --output path/to/worker-e2e --port 55140
```

It generates 1-actor and 10-actor 5v5 configs, compares the same seed/actions in two fresh processes, separately compares explicit engine RNG draws for equal/different seeds, exercises a real upgrade/cast, rejects invalid actions without mutation, verifies hidden/nonexistent targets are indistinguishable, checks team-specific observations, tests truncation, close/exit and port rebinding across processes. It also keeps two workers live on adjacent ports, proves stepping one leaves the other unchanged, compares matching seeded action sequences, and keeps one running after closing the other. The ten-actor fixture uses champions from the selected fifteen-champion roster. RNG tests establish the seeded engine generator changes, not that all champion mechanics are stochastic or faithful. Replay equality is limited to these bounded diagnostic sequences and the same runtime/content; arbitrary trajectories, cross-platform floating-point determinism, full matches and all 15 target champion kits remain unvalidated.

## Raw data and manual client

Protocol v1 is an environment interface: callers submit explicit actions and receive raw state plus termination/truncation flags. There is no action-selection policy, reward calculation, training loop or learning dependency in the worker/client. `manual_client.py` initializes the process, starts the episode and forwards only the JSON requests typed on stdin:

```powershell
python tools/EnvironmentWorker/manual_client.py --dotnet path/to/dotnet.exe `
  --dll tools/EnvironmentWorker/bin/Release/net6.0/EnvironmentWorker.dll `
  --config path/to/diagnostic-10.json --seed 123 --port 55140 `
  --log path/to/manual.stderr.log --trace path/to/manual.trace.jsonl
```

It prints the separate actor views in the batch handshake; entering `{"op":"step","clientIds":[0],"actions":[{"clientId":0,"type":"noop"}]}` advances one tick with the supplied action. Enter `{"op":"close"}` or EOF to stop. Restarting the client creates a new OS process for the next episode.

For supervisor analysis, optional `--telemetry path/to/raw.jsonl` writes privileged data to a separate file, never into actor observations or protocol action masks. The manual client exposes this as `--privileged-telemetry-file`. Every record is labeled `privileged:true`. It records static provenance, action-batch results and raw world snapshots at initialization/start, each fixed tick and closure, including all units' positions/resources and champion counters. A `stepSequence` links these records to step responses. This is sampled state data; it does not claim a complete native engine event stream or exact between-tick hit attribution. `--trace` independently records commands/responses. The caller supplies any scoring or reward interpretation. Diagnostic error counters and stderr are supervisor data; individual actor inputs are their selected `observation(s)`.

## Accepted item catalog

`--item-catalog path/to/catalog.json` loads an explicitly accepted, versioned map11/patch4.20.1 catalog. The loader checks `schemaVersion`, `status="accepted"`, `catalogVersion`, positive revision, unique non-rune `itemIds`, and `policy.onUnsupportedItem="reject"` / `errorCode="unsupported_item"`. The handshake reports the catalog version, exact file SHA-256 and IDs. Presence of a content JSON or script does not add an ID to this catalog.

An existing engine item outside the active catalog returns `unsupported_item` before dispatch, resources or simulation time change. Catalog membership is independent from the engine shop's normal cost/recipe/location rules. A membership-only catalog reports `constraintsEnforced=false`. A strict catalog sets `policy.requireInventoryConstraints=true` and `policy.inventoryConstraintContract="map11-shop-4.20-v1"`; the loader accepts only the contract declared by the linked engine shop and reports `constraintsEnforced=true`, that contract and `constraintEnforcementOwner="engine_shop"`. Unknown or missing strict contracts fail before engine initialization. This named contract covers six ordinary slots plus the dedicated trinket slot, data-defined stack/carry limits (including shared consumable groups), one Boots/GoldBase/JungleItems group after recipe consumption, trinket exclusivity, and data-defined required summoner spells/levels. These checks are the real shop preflight, not a second legality implementation in the worker. Arbitrary future restrictions in descriptive catalog fields are outside this contract; a new restriction requires a versioned engine contract. Normal gold, shop-location and recipe rules also remain active. The integration fixture proves real Smite/level-nine prerequisites, a free trinket purchase, rejection of a second trinket, and a five-potion carry limit without resource loss. With no catalog argument, the diagnostic handshake reports `itemCatalog:null` and makes no reviewed-catalog claim. The protocol integration suite uses a clearly named tiny diagnostic catalog fixture to test the restriction mechanism, not to certify the reviewed delivery catalog.

## Shared cast validation and charging

Ordinary `Spell.Cast` and the concrete cast request handler share validation before network-ID allocation, scripted precast callbacks, resource spending or spell-state changes. Main champion slots 0..3 require a learned rank. Rank-zero basic attacks, non-champion spells, items and auxiliary slots are not blocked by that champion-only rule. Finite coordinates, data-array rank bounds, owner status, readiness, ammo and enabled mana costs are checked. Unit-targeted spells apply `SpellData.IsValidTarget`, team targetability and self-target flags; self and location abilities use their flags for future hit victims rather than rejecting a self recast. A valid out-of-range order can still queue movement under existing engine rules.

Each `Spell` clones cached `SpellData` before script activation, including all twelve mutable primitive arrays. Changing a charging spell's mana, targeting mode or missile parameters affects that instance, while the package cache remains a template. Runtime launch state such as the cast position, actual spell rank, missiles and owner resources remains in the spell/cast objects rather than being copied into the template.

Turning an active `IsToggleSpell` toggle off costs zero mana even when the owner has no resource left; ordinary status/readiness checks still apply. Canceling an active channel clears the owner's channel, begins its normal cooldown and publishes cancellation after settling that state. Explicit script refunds can then override the cooldown. Repeated cancellation cannot restart its timer, and cancellation does not also publish normal channel completion.

The internal `Cast(CastInfo, cast:false)` path is a trusted script emission for auxiliary effects already paid for by their parent cast. It preserves that bypass of owner/readiness/mana checks, while validating owner/slot identity, finite positions and data rank bounds. It is not exposed by the worker or external request handlers.

Ability target flags require a positive permission for the target's category and side. `IgnoreAllyMinion`, `IgnoreEnemyMinion`, `IgnoreLaneMinion` and `IgnoreClones` only exclude targets; absence of an ignore flag never grants minion permission. Neutral monsters still require `AffectNeutral` plus their category permission. Wards are classified before their `Minion` base type and require `AffectWards`. `AffectAllUnitTypes` is a composite mask, not a shortcut around neutral/ignore/ward checks. Explicit dead/untargetable/useable exceptions remain supported; `AlwaysSelf` constrains a targeted cast rather than incorrectly excluding a location spell's eventual missile victims.

Actual basic attacks have separate target rules: a living, targetable enemy or neutral champion, minion/monster/ward or structure. Their data files sometimes omit normal attack categories (for example `MalphiteBasicAttack2` lacks `AffectHeroes`), so those incomplete ability masks do not forbid legitimate attacks. The same explicit attack context is snapshotted for targeted missile impacts; ordinary ability casts keep their category restrictions. The regression suite includes actual loaded Garen R, Veigar R and Janna E rejecting minions/wards before cost/cooldown, and an attack cast plus direct missile-impact delivery to a ward; this impact fixture does not test projectile flight.

`HandleSpellChargeUpdateReq` no longer broadcasts request coordinates. It rejects unknown peers, external slots beyond 13, nonfinite positions, dead owners, unlearned main abilities, and unsupported/noncharging spells. An optional `ISpellChargeScript` contract exposes `IsCharging` and `OnChargeUpdate(Spell, Vector2, bool release)`. The script owns charge initiation, time/range bounds, interruption and release accounting. A charge update does not implicitly cast, spend mana or start cooldown again. Ordinary two-cast charge/recast scripts need not implement this interface. The current worker exposes casts/recasts, without a separate charge-update policy action.

`tools/TestsCastValidation` is a separate real-server regression probe covering negative casts without mana/ammo/cooldown/order mutation, malformed external requests, targeted ally/dead/team-untargetable cases, manual cast-info bounds, unsupported charge updates, positive basic-attack/ability controls, per-instance data isolation, zero-resource toggle deactivation and channel cancellation. Run its compiled DLL with a working map11 config, result path and an unused port; it replaces the config's actors with a three-Annie diagnostic fixture. These generic controls exercise real server/Spell objects and the loaded Disintegrate script; the toggle/channel controls deliberately change that instance's data and do not claim to validate an entire champion kit.

## Disabled casts, recasts and immediate CC refresh

`CanCastWhileDisabled` permits an eligible spell such as Cleanse under ordinary CC while still consulting `OnCanCast` once per order. Suppression, death restrictions and explicit `StatusFlags.Stasis` still block it. Stasis is a server-only bit (31), never inferred from invulnerability combined with a concurrent stun. Basic attacks remain available under silence and remain blocked by their normal attack-disabling conditions. An instant disabled cast can coexist with a cast windup; preserving an uninterruptible channel additionally requires `DoesntBreakChannels`.

An optional `ISpellRecastScript` supplies the pure `CanRecast(Spell)` predicate and `OnRecast(Spell, target, start, end)` transition. The engine checks finite inputs, owner identity, owner safety and `OnCanCast` before invoking the transition, ahead of ordinary ready-state/target/resource checks. It preserves the original `CastInfo` and does not allocate a second cast or pay mana again. A false transition result can implement a recast lockout without falling through to an ordinary cast. Only scripts explicitly implementing this interface receive this path. Teleport uses it to cancel its live channel.

An optional pure `ISpellCastValidator.CanCast(Spell, target, start, end)` can further restrict an ordinary cast before cost or state mutation, for example allowing a destroyed allied turret while rejecting a destroyed minion. Cast-windup and channel target checks honor explicit dead/untargetable flags; the Teleport script separately cancels when a non-turret anchor dies.

`AttackableUnit.RefreshBuffStatusEffects()` reconstructs masks from the currently active buffs without running callbacks or advancing timers. Direct statuses, forced movement and airborne masks remain independent. Removing a buff through `RemoveBuff` refreshes immediately; removing one CC buff preserves another concurrent CC effect. Cleanse calls this API after its eligible removals, so relief does not wait for the next simulation tick and cannot erase an unrelated knockup.

`SetOverrideCastRange` stores the range even during `OnActivate`, before the champion joins the player manager. It sends the UI notification only after that exact champion has a matching registered `ClientInfo`, avoiding an activation-time null dereference.

## Worker terminal integration fixture

`tools/EnvironmentWorker/tests/TerminalProbe.csproj` exercises terminal responses using a real initialized and started worker, without extending the JSONL protocol. A test reader invokes the actual engine `TryEndMatch` or `Stop` immediately before a normal step. The fixture checks the authoritative winner (or null on stop), terminal flags, early end of the requested tick batch, rejection of further steps, continued observation, and clean close. This fixture does not establish a legal match trajectory to nexus destruction. Run each mode in a fresh process:

```powershell
dotnet build tools/EnvironmentWorker/tests/TerminalProbe.csproj -c Release -m:1 -p:BuildProjectReferences=false
dotnet tools/EnvironmentWorker/tests/bin/Release/net6.0/TerminalProbe.dll path/to/diagnostic-1.json path/to/terminal-winner.json 62302 winner
dotnet tools/EnvironmentWorker/tests/bin/Release/net6.0/TerminalProbe.dll path/to/diagnostic-1.json path/to/terminal-stop.json 62303 stop
```

The `BuildProjectReferences=false` switch is appropriate after the common engine and worker have already been built; it keeps coordinated validation pinned to the same engine binary.
