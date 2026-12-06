# Worker integration validation

## Final R5 component acceptance

R5 passed **98/98 JSONL checks**, **12/12 active-actor movement/combat/respawn checks**, **16/16 terminal winner/stop checks**, **30/30 focused micro-observation/privacy checks**, **51/51 projectile/particle checks**, and **26/26 revision-2 catalog/profile delivery checks**. This component result does not replace the separate gameplay corpus and content-family acceptance.

- Worker SHA-256: `75511A166967CF319C087B6FDE28ED1AE9619D07A3E91C444151F88773EC7733`.
- Core SHA-256: `3AE91AEC584B9572AEAE43BFC5FC8DE091C05A6253AFD9CB8DC8AC012B9711AB`.
- Content identity: **6,304 exact paths**, fingerprint `ede06674083d8b4d2f62fae9977175a98b71a3050960ed02e1153d281a3ec101`.
- Accepted catalog: revision **2**, **74 IDs**, exact file SHA-256 `a63f985f860cd50f6e4068ca5c4e2d57a745fe14e66906d8d86400aeee19e59d`.

New evidence is under `work/league-sandbox/critical/final-r5/worker/`; its `acceptance-summary.json` links the exact runtime hashes, complete Content attestation and individual results. `micro-observations-01.json` checks the actual worker observation/protocol against real Annie E/Pyromania, Ashe toggle, basic-attack windup and damage, Incinerate, Recall, public Hemorrhage stacks, hidden/internal/deactivated buff filtering and hidden/null cast target identities. It also triggers the real Baron special cycle and verifies its warning in worker observations for both teams and its absence under fog/NearSighted. The existing effect probes were rerun under `critical/final-r5/visible-effects/`.

The micro audit found that aggregate stats and `moveOrder` could not identify an ongoing attack windup, queued target or public passive counter. The new projections expose those native public/self-known cues. Motion can be estimated from successive visible positions; current direction, resource/CC/shield state, targetability, projectiles and ground telegraphs are explicit. The private inter-attack recovery counter remains unexposed; raw spell phase is not an attack-readiness guarantee. Native public debuff icons do not disclose private per-caster ledgers. Sparse observation batches may miss a short cue, and no complete native event stream or Markov-state guarantee is claimed.

## Historical D2c acceptance

The real-process JSONL integration client passed **98/98 checks**. The worker terminal fixture passed **8/8 winner checks and 8/8 stop checks**; the active-actor combat/respawn fixture passed **12/12**, the actual 67-ID catalog/profile delivery probe **20/20**, and the visible-effect fixtures **30/30 projectiles plus 21/21 particles**. The worker and fixtures loaded this common `GameServerLib.dll` SHA-256:

`AB1F76A6DB45448873C71A93E64D79D1D1A72891D9D380375101E2AEA79B2DC6`

Worker DLL SHA-256: `228E3F3A0F7937D209CCC4C1F417EF0062810DD1908D93A39FAA55CF64A0FC85`.

Historical D2c evidence is under the task workspace `work/league-sandbox/resume/worker/D2c/final-observations/`: `integration/integration-result.json`, command/response traces, separated privileged snapshots, `active-actors.json`, terminal winner/stop results and `delivery/delivery-result.json`. The consolidated historical manifest is `work/league-sandbox/resume/worker/D2c/D2c-worker-acceptance.json`; its visible-effect evidence is under `resume/visible-effects/`. Earlier D2b runs, startup/compile failures and pre-fix AFK/navigation evidence are retained separately.

## Active actors, movement and actual damage

The fixture first stays at the fountain for a real fountain update, then moves all ten actors outside its radius, applies physical damage, applies lethal damage and advances the normal engine death/respawn timer. Before the active-actor fix, the network constructor's disconnected default granted armor 100,020.88 and magic resistance 100,029, reducing raw 100 physical damage to 0.09988. With active JSONL actors, the same test retains armor 21.88/MR 30 and applies 82.04791 damage (independent expectation 82.04792), including normal defenses after timed respawn. No fake network peer or new damage action is exposed.

The all-actor movement check also found one terrain-invalid map11 spawn: Annie at `(342,156)` could not move. The one-time radius-aware navigation correction moved that invalid spawn to `(344.5858,170.48528)`; the other nine positions stayed unchanged. All ten then left the fountain through real movement requests. This does not bypass terrain during play.

## Visible-effect observations

The fixtures observe real legal Ezreal Q flight, movement and impact/removal, and a real Brand W ground telegraph/expiry. They verify fog, NearSighted, private/team particles, hidden caster/target/bind redaction, visible attached-object movement and exclusion of pure server-only effects. Explicit public missile visuals remain visible even where this engine uses `IsServerOnly` as a construction detail. These are structured observations, not rendered-client equivalence. Precise cases and commands are in `tools/EnvironmentWorker/tests/VisibleEffects/README.md`.

## Real-process integration

The suite exercises real engine initialization, start and fixed `Game.Update` calls; a selected-roster ten-actor 5v5 config; independently filtered same-tick batched observations; real spell upgrade/cast, movement and shop handlers; invalid-request rejection without mutation; hidden/missing target equivalence; termination by simulation-time truncation; process close, fresh process reset and port rebinding. It also keeps two workers live together, demonstrates independent clocks/orders and seeded random generators, and confirms one keeps running after the other closes. Matching seed/action sequences produce equal exposed observations for these bounded runs.

The accepted-catalog mechanism pins exact bytes by SHA-256. A tiny diagnostic membership fixture verifies predispatch `unsupported_item` rejection. A strict fixture uses the actual engine `map11-shop-4.20-v1` contract and verifies Smite and level-nine prerequisites, a free trinket in its dedicated slot, rejection of a second trinket, and a five-potion carry limit without resource loss. It verifies own support-item script charges reach the actor's inventory observation. Missing or unknown strict contracts fail before engine initialization.

## Match terminal integration

The test-only `TerminalProbe` initializes and starts the actual worker. Before its next normal step it invokes the actual engine `TryEndMatch` or `Stop`. Both modes return `terminated=true`, distinct from truncation and invalidity; the winner is 200 after blue loss and null after stop. The worker ends the batch early, rejects subsequent steps, allows observation and closes cleanly. The fixture adds no external cheat or terminal action.

## Reproduce

From the repository root, build the common engine once, then the worker. Use distinct free ports for concurrent processes:

```powershell
dotnet build tools/EnvironmentWorker/EnvironmentWorker.csproj -c Release -m:1 -p:BuildProjectReferences=false
python tools/EnvironmentWorker/client.py --dotnet path/to/dotnet.exe --dll tools/EnvironmentWorker/bin/Release/net6.0/EnvironmentWorker.dll --output path/to/worker-evidence --port 62300 --timeout 90
dotnet build tools/EnvironmentWorker/tests/TerminalProbe.csproj -c Release -m:1 -p:BuildProjectReferences=false
dotnet tools/EnvironmentWorker/tests/bin/Release/net6.0/TerminalProbe.dll path/to/worker-evidence/diagnostic-1.json path/to/terminal-winner.json 62302 winner
dotnet tools/EnvironmentWorker/tests/bin/Release/net6.0/TerminalProbe.dll path/to/worker-evidence/diagnostic-1.json path/to/terminal-stop.json 62303 stop
```

`tests/delivery_probe.py` separately accepts a supplied ten-actor profile and accepted delivery catalog. It checks the exact catalog bytes/IDs/strict contract, starts two fresh processes, performs one real starter-boots purchase for every actor, returns ten same-tick views with fog preserved, and compares all views across the identical seeded runs. Its fixture scope is 100 simulated milliseconds; it does not independently certify every catalog item.

These are bounded integration checks. They do not prove a legal continuous full match, cross-platform or arbitrary-trajectory determinism, complete Riot fidelity, or a full native event stream. Privileged telemetry remains a separate sampled state/action file. The interface supplies state and outcomes; it contains no trainer, model, action-selection policy or reward formula.
