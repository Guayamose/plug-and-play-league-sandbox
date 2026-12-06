# Finite headless validation

This standard-library Python harness exercises `TrainingEnvironment.LocalEnvironment`.
It performs no model inference, learning, reward computation, GUI interaction, or
engine-state mutation. The fixed legal test script submits upgrade, buy, movement,
stop, and noop orders using each actor's own fog-filtered observation. Handler
acceptance is reported separately from action dispatch.

Build the fresh runtime with `tools/Release/Build-TrainingRuntime.ps1` first.
Do not point this harness at an old binary directory: the API verifies its manifest,
engine/worker/catalog hashes and strict accepted catalog on reset.

```powershell
python tools/TrainingValidation/run_validation.py `
  --dotnet C:/path/to/dotnet.exe --pwsh C:/path/to/pwsh.exe `
  --runtime-dir artifacts/training-runtime `
  --run-root artifacts/training-validation/runs `
  --output artifacts/training-validation/summary.json
```

The default workload is **six 30-second simulated episodes**, not three total:
three compositions once with one worker, then the same three with two independent
Python processes, each owning its own environment/engine process. A separate pair
of fresh resets repeats a 20-tick same-seed prefix. No match is run to Nexus.
`--duration-ms` also accepts 45000 or 60000; ticks are fixed at 50 ms.
The batch size must leave six complete action calls: `--ticks-per-step` is at
most 100 for 30 seconds, 150 for 45 seconds, or 200 for 60 seconds.

Each team receives all 15 champions across the three compositions. Roster order
is top, jungle, mid, adc, support:

| Set | Top | Jungle | Mid | ADC | Support |
| --- | --- | --- | --- | --- | --- |
| A | Garen | Amumu | Annie | Ashe | Leona |
| B | Malphite | Warwick | Brand | Ezreal | Janna |
| C | Darius | XinZhao | Veigar | Tristana | Blitzcrank |

The compositions are A/B, C/A, and B/C, with seeds 420, 421, and 422 by default.
The reproducibility prefix repeats A/B with seed 420 and compares complete
fog-filtered responses and test actions (no privileged telemetry).

The JSON summary records versions, exact ready/catalog identities, rosters,
seeds, actual steps/ticks, flags, engine error counters, PIDs, reap exit codes,
wall time, and Windows working-set counters. All checks are explicit booleans;
environment exceptions appear separately in `environmentErrors`. Exit code 0
means checks passed; 1 means a failed check or environment error. Performance is
reported without an invented speed or RAM threshold.

Per-episode throughput excludes reset/close; group throughput includes worker
startup, reset, stepping and close. A step is one API call; a tick is one 50 ms
engine update. RAM uses read-only `OpenProcess`/`GetProcessMemoryInfo`, with null
when unavailable. The observed group peak is a sampled sum of live engine RSS,
not an estimate of GPU memory or total training memory. Python/model memory is
not included. Aggregate sampling starts when reset returns, so it can miss
startup peaks; each episode's OS peak working set includes startup. Short workloads are startup-heavy and do not establish training
capacity or long-match stability.

The checked-in [release validation result](release-validation-420.json) contains
the compact portable record of the real run. Its full logs, profiles, manifest
copies, individual checks, and detailed JSON remain in `artifacts/training-validation`.

Syntax/unit checks (do not launch a real engine):

```powershell
python -m py_compile tools/TrainingValidation/run_validation.py
python -m unittest discover -s tools/TrainingValidation/tests -v
```
