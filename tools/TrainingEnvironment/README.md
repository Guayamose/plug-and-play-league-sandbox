# Local Python environment

`LocalEnvironment` is a synchronous Python API over the real
`EnvironmentWorker` JSONL process. The default client uses only the standard
library. Python 3.9+, PowerShell 7 and the matching .NET runtime are required.
The [20 Hz latency probes](../../docs/DECISION_LATENCY.md) use an optional
untrained network for timing. No learning or reward design is included.

From the repository root:

```python
from tools.TrainingEnvironment import LocalEnvironment

with LocalEnvironment(
    runtime_dir="artifacts/training-runtime",
    dotnet=r"C:\path\to\dotnet.exe",  # optional when dotnet is on PATH
    pwsh="pwsh",                     # optional when pwsh is on PATH
    run_root="artifacts/training-runs",
) as env:
    response = env.reset(seed=420)
    views = response["observations"]  # clientId 0..9, each actor's own fog
    response = env.step([
        {"clientId": 0, "type": "move", "position": {"x": 3500, "y": 3500}},
        {"clientId": 5, "type": "noop"},
    ], ticks=20)
    current = env.observe()           # no simulation advance
```

Construction validates the runtime and starts no process. Every `reset()` closes
and reaps the previous owned worker, creates a new unique episode directory,
generates a legal profile using `tools/EnvironmentProfiles/New-LocalProfile.ps1`,
starts a new worker process, checks its strict ready handshake, then sends real
`init` and `start` operations. The returned reset response is `type="started"`.
There is no in-process reset or process reuse. `close()` is idempotent and only
acts on the child process owned by that environment. Keep the environment in a
context manager or explicitly close it; methods are single-owner, not thread-safe.

The constructor accepts keyword arguments `runtime_dir` (required), `dotnet`,
`pwsh`, `run_root`, `repository_path`, `episode_max_ms`, `timeout`, `port`,
`trace_mode`, `observer_ids` and `decoder`.
Executable defaults use `shutil.which`; no machine-specific path is assumed.
`repository_path` defaults to this API's checkout and determines the explicit
`CONTENT_PATH`. An omitted port is selected from a free local UDP port; an
explicit port must be 1..65535. Port binding failures fail real startup.

`reset(seed=420, blue_roster=None, purple_roster=None)` accepts exactly five
champion names per team from these 15: Garen, Malphite, Darius, Amumu, Warwick,
XinZhao, Annie, Brand, Veigar, Ezreal, Ashe, Tristana, Leona, Janna, Blitzcrank.
Defaults are `Garen/Amumu/Annie/Ashe/Leona` and
`Malphite/Warwick/Brand/Ezreal/Janna`. Normal mana, cooldowns and minion spawns
are enabled; cheats are disabled. The existing profile generator validates the
reviewed 30-rune/30-mastery loadouts and selects legal summoner spells.

The episode limit defaults explicitly to **3,600,000 ms (60 simulated minutes)**.
It must be finite, 50..7,200,000 ms and a multiple of the fixed 50 ms tick.
Diagnostic durations require an explicit override. `step(actions=(), ticks=1)`
accepts 1..200 ticks. Simulation advances only on `step`, independently of wall
clock. An episode can terminate earlier through the engine's winning condition.

Responses retain the worker's dictionary, including `type`, `id`, `status`,
`actions`/`ticksAdvanced` when present, and actor-specific `observations`. The API
also copies these three **separate** booleans from `status` to the top level:

| Flag | Meaning |
| --- | --- |
| `terminated` | Engine reports a completed game/winning team. |
| `truncated` | Configured simulated time limit was reached. |
| `invalid` | Engine/runtime failure invalidated this episode. |

A rejected request returns the worker's `type="error"`, `code` and `message`.
For example `invalid_request` or `unsupported_item` does not itself imply
`status.invalid=true`. The wrapper does not invent a reward, winner or terminal
transition. NaN/Infinity actions and out-of-range ticks are rejected locally
before transport; process/protocol/timeouts raise exceptions and reap the child.
Stop stepping when any terminal flag is true, or handle a returned request error.

Actions are the native protocol dictionaries. Common examples are
`{"clientId": 0, "type": "noop"}`,
`{"clientId": 0, "type": "buy", "itemId": 1001}`,
`{"clientId": 0, "type": "upgrade", "slot": 0}` and
`{"clientId": 0, "type": "cast", "slot": 0, "position": {"x": 3500, "y": 3500}}`.
The worker validates the whole action batch and dispatches to real engine
handlers. Item membership is restricted to the accepted 74-item catalog; the
engine owns inventory, gold, level, spell and exclusive-group constraints.

`observe`, `step` and `reset` request all ten client IDs by default.
Set `observer_ids=[3]` for one view, `observer_ids=range(5)` for Blue or
`observer_ids=range(5, 10)` for Purple. Any ordered, nonempty sequence of
distinct integer IDs in 0..9 is allowed. The worker filters before serialization.
The roster, team vision rules and ten-player action interface stay intact.
A selected view does not automatically control any player. Actors without
orders retain their previous commands. Request every view needed by the
controllers you run, including opponents. Feed each player only their own
view. The full response can include private information from both teams.

`ready` retains the worker's original startup metadata:
`mode="diagnostic"` and `contentValidated=false` are preserved labels, while
`ready["itemCatalog"]["runtimeIdentityVerified"]` must be true. Catalog acceptance
is a bounded delivery contract, not evidence that every game behavior is complete.

The runtime root must contain `runtime-manifest.json` with `schemaVersion: 1`,
relative `workerFile`, `catalogFile`, optional `engineFile` (default
`GameServerLib.dll`), `workerSha256`, `engineSha256`, `catalogSha256` and
`contentIdentity: {kind, fingerprintSha256, fileCount}`, plus a nonempty `files`
inventory with each relative `path`, `sha256` and `sizeBytes`. Paths must be
unique after resolution and may not escape the runtime directory. The API checks
every inventoried file, including dependency DLLs and runtime configuration;
the inventory must cover all runtime files except PDB symbols and the manifest
itself. Added, missing, resized or changed runtime files fail validation. It also checks the strict accepted
revision2 15-champion/74-item catalog, its engine/Content identity and the worker's
actual startup attestation. The worker recomputes Content identity against the
generated profile's explicit checkout path before emitting ready. Missing or
mismatched artifacts fail closed; the diagnostic catalog is never a fallback.

The public `pid` is the current child PID or `None` after close. The most recently
reaped child is recorded as `last_closed_pid` and `last_returncode` (normally 0).
`run_directory` identifies the retained episode inputs and logs:
`effective-gameinfo.json`, its `.selection.json`, `item-catalog.json`, `launch.json`,
`profile-input.json`, `create-profile.ps1`, `profile.stdout.log`,
`profile.stderr.log` and `worker.stderr.log`.

### Storage and replay

| Trace mode | Step file | Typical use |
| --- | --- | --- |
| `full` (default) | `commands-responses.jsonl` | Full diagnostic requests and responses including every selected view |
| `actions` | `actions.jsonl` | Compact ordered step inputs, including attempts the worker rejected |
| `none` | No step file | In-memory collection with a separate bounded rollout buffer |

All modes retain launch metadata, the generated profile, content and runtime
references, the pinned item catalog and diagnostic logs. The modes do not
change simulation ticks. The actions file is buffered. Close gracefully to
flush it. A hard interruption can lose the tail or leave an attempted step
whose outcome is unknown. This file is a replay input, not a learning dataset.
Never infer a reward, rejection or terminal result from an order alone.

For a replay, use matching runtime hashes, roster, seed and episode limit from
the saved episode. After reset, send each row's `actions` and `ticks` in order
and inspect the actual response. Standalone `observe` calls are omitted. They
do not change the world but can shift response sequence IDs. The full response
digest comparison below covers a fixed request schedule.

### Comparing two builds

Set `ticks=1` for one decision every 50 ms of simulated time. Both comparison
commands below default to the older four-tick workload. Pass `--ticks 1`
explicitly for the [20 Hz results](../../docs/DECISION_LATENCY.md).
The default JSON decoder is `stdlib`. Install the optional `msgspec` package
and select `decoder="msgspec"` or `--decoder msgspec` to use its UTF-8 reader.
The selection is recorded in `launch.json`. Both modes retain the JSONL
protocol, trace options and independent player views.

See [headless 5v5 measurements](../../docs/HEADLESS_PERFORMANCE.md) for a
reference workload digest, runtime identities and local CPU scaling results.

Keep the original runtime. Build the candidate in a fresh directory using
the same Content and SDK. From the repository root, with the .NET SDK and
PowerShell on PATH, run the following commands.

```powershell
./tools/Release/Build-TrainingRuntime.ps1 -OutputDirectory artifacts/training-runtime-fast
python -m tools.TrainingEnvironment.benchmark --baseline artifacts/training-runtime --candidate artifacts/training-runtime-fast
python -m tools.TrainingEnvironment.parallel_benchmark --runtime-dir artifacts/training-runtime-fast --workers 3
```

The paired benchmark runs three rosters with ten views, scripted decisions
every four 50 ms ticks and fixed 160 s prefixes. It hashes reset and every
step response, verifies the compact action log, and fails on unexpected
stops or divergent responses. Set `--baseline-mode actions --candidate-mode
actions` to isolate the runtime from logging. `stepSeconds` excludes the
controller, hashing and startup. `lifecycleSeconds` includes those costs.
The parallel test runs independent processes. Select `--workers 1` for the
sequential reference or 2 through 16 for a scaling test. Set `--episodes`
to at least the number of workers. It defaults to the larger of three and the
worker count. Keep the episode count fixed across runs for a fair comparison.
Each worker holds its controller locally. Only hashes and small summaries cross
process boundaries. More than three episodes repeat the same lineup/seed pairs
to measure performance under load. This does not create independent data.

`aggregateSpeed` divides total simulated time by actual wall time including
startup, controller, hashing and cleanup. `workloadSetSha256` ignores repeated
copies of the same workload. The benchmark fails if their responses differ.
Pass `--expect-workload-sha256` with a previous `workloadSetSha256` to check a
new build against that run. Use the same tick interval, prefix length and
set of rotations. A different number of repetitions is fine. A mismatch
returns a nonzero exit code even if every repeat in the new run agrees.
Use `--no-hash` for timing only after validating the exact run with hashes.
This skips the extra Python response serialization used for verification.
It does not change policy inputs or simulation. A timing-only run provides
no equivalence evidence. Worker-second rates describe per-worker cost and
must not be interpreted as aggregate throughput.
Both benchmarks use temporary episode directories and print results to stdout.
Neither benchmark performs inference or model training.

Headless example (no GUI):

```powershell
python tools/TrainingEnvironment/run.py --runtime-dir artifacts/training-runtime `
  --dotnet C:\path\to\dotnet.exe --pwsh pwsh --run-root artifacts/training-runs `
  --seed 420 --steps 10 --ticks 20
```

The summary reports PID, run directory, actor view count, elapsed simulation
status, configured episode maximum and process closure. Use
`--episode-max-ms 1000` only when intentionally requesting a short diagnostic run.
The example's no-op actions are a transport demonstration, not a training policy.

Run the API contract checks from the repository root:

```powershell
python -m unittest discover -s tools/TrainingEnvironment/tests -v
```

These tests use real separate Python child processes with a tiny JSONL stand-in
to verify ownership, two-reset isolation, startup rejection, strict manifest and
catalog validation, finite limits, independent views and timeout cleanup. They
do not establish engine/content correctness. The separate TrainingValidation
harness exercises the prepared .NET runtime and records episode/benchmark evidence.
