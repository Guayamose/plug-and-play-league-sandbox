# Headless 5v5 performance

These measurements use four ticks per decision. See the [one-tick measurements](DECISION_LATENCY.md)
for a decision every 50 ms and separate neural inference timings.

On a Windows 11 PC with an i7-12700K and 64 GiB of RAM, advancing 480 simulated seconds took **22.28 s with full traces** after optimization, down from 117.41 s. The same calls took **18.58 s with action logs**. These measurements include all ten actor views.

[Machine-readable results](baseline/headless-performance-420.json) include per-episode timings, seeds, response digests and binary identities. This is a local CPU benchmark from 2026-12-12. It uses a deterministic diagnostic controller. It measures neither model inference nor training.

## What changed

- Navigation reuses search storage, records parent links and caches exact routes, ordered sweeps and interior cell edges. Terrain flag changes invalidate cached answers. The implementation preserves waypoint coordinates, visitation order and priority ties.
- Sight checks reject distant providers early when distance is a necessary condition. Particle visibility, stealth, owner restrictions and individual sight still apply.
- Spell, buff and object iteration avoids redundant copies while retaining callback snapshots. A no-op skips two identical state serializations.
- The worker serializes full responses once. With compact logging and a compatible worker, it can send one indexed table for repeated visible unit data within a frame. Each player gets independently filtered, mutable observations. No previous frame is required.
- The Python API supports selected actor views, compact logs and fixed-workload comparisons. The simulation still runs at 50 ms per tick.

## Sequential measurements

The three 160-second prefixes use the diagnostic [roster rotations](../tools/IntegratedEnvironmentTests/driver.py) and seeds 420, 421 and 422. Every fourth tick, all ten players make a decision using their own observations. That yields 2,400 joint steps, 24,000 player decisions and 9,600 simulation ticks across the three prefixes. Each of the 15 champions appears on both sides.

| Build and trace | Time in `step()` | Simulation speed in `step()` | Speed after 90 s | Lifecycle time | Lifecycle speed |
| --- | ---: | ---: | ---: | ---: | ---: |
| `85f19f9c` full | 117.41 s | 4.09× | 2.66× | 137.86 s | 3.48× |
| `e5d2ef54` full | 22.28 s | 21.54× | 15.17× | 41.54 s | 11.56× |
| `e5d2ef54` actions | 18.58 s | 25.83× | 18.24× | 37.87 s | 12.68× |

The **5.27×** improvement compares full logging on both builds. Switching to action logs brings the total improvement to **6.32×** over the original full-trace setup. Including startup, the controller, response hashing and shutdown, the corresponding speedups were **3.32×** and **3.64×**.

Speed is total simulated time divided by total measured time. The post-90-second column uses the last 70 seconds of each prefix, when more entities are active. A step includes the Python call, worker, transport and decoding. The lifecycle timer ends after worker shutdown, before the benchmark reads back the action file and deletes its temporary directory.

Each row represents one pass over three distinct workloads. Desktop load, cache state and the order of runs affect timings. Intermediate runs in the JSON are development measurements labeled by the corresponding code commit. The final candidate binaries were rebuilt from a clean `e5d2ef54` checkout and matched the measured candidate byte for byte. The original clean runtime was built at `85f19f9c`. Both used the same 6,304 Content files and .NET SDK 6.0.428.

## Parallel measurements

Each process owns an independent simulation and local controller. Total wall time includes process startup, response hashing, action-log verification and cleanup. The same three workloads repeat, so additional repetitions measure throughput and determinism only.

| Processes | Prefixes | Simulated seconds | Wall time | Aggregate speed | Joint steps/s |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 3 | 480 | 40.09 s | 11.97× | 59.87 |
| 6 | 12 | 1,920 | 34.17 s | 56.19× | 280.97 |
| 12 | 12 | 1,920 | 25.33 s | 75.80× | 379.01 |
| 15 | 15 | 2,400 | 32.80 s | 73.16× | 365.82 |

**12 processes** had the highest measured aggregate throughput. The six- and twelve-process runs have identical workloads and episode counts. The fifteen-process run includes three additional prefixes. Use six as a starting point when sharing this CPU with a learner and measure again with the real model. One joint step represents ten player decisions. Aggregate throughput cannot predict single-game latency or late-game performance.

## What to retain

| Mode | Step files over 480 s | All episode files | Use |
| --- | ---: | ---: | --- |
| Original full | 524,821,897 B | 525,992,023 B | Historical comparison |
| Optimized full | 524,821,963 B | 525,992,119 B | Complete diagnostic trace, still the default |
| Optimized actions | 924,713 B | 2,094,827 B | Compact replay inputs and metadata |

The action trace used 99.82% fewer bytes. **Action logs are replay inputs.** Store any observations, rewards, policy outputs and terminal masks required by the learning method separately. See the [API guide](../tools/TrainingEnvironment/README.md#storage-and-replay) for buffering and replay constraints.

For example, the following configuration captures inputs for all ten players. Omit `trace_mode` to retain full diagnostics instead. Each reset creates a new process and verifies runtime identity.

```python
from tools.TrainingEnvironment import LocalEnvironment

with LocalEnvironment(runtime_dir="artifacts/training-runtime-optimized",
                      trace_mode="actions") as env:
    initial = env.reset(seed=420)
    print(len(initial["observations"]))  # 10
```

## Equivalence checks and limits

- Hashing covers the entire Python reset response and every step response, including observations after fog filtering, action outcomes, status and terminal flags. The three digests matched across the original and optimized builds, both logging modes and all measured parallel repetitions. Run metadata and compiler manifests are outside these digests.
- A separate 600-second prefix used seed 1420, default rosters A and B, the same controller, ten ticks per decision and `trace_mode="none"`. The cumulative digest matched at every 50-step checkpoint through 1,200 joint steps, including 2,805 attack orders and 512 cast orders. These counts include attempts.
- The [navigation regression test](../GameServerLibTests/Tests/NavigationRegressionTests.cs) hashes 100,000 circle sweeps and 500 path queries using the original result, including each waypoint's floating-point coordinates.
- The final checks passed 230 engine tests, 46 Python API and benchmark tests, six validation harness tests and 81 combat, missile and particle checks. The [bounded validation harness](../tools/TrainingValidation/README.md) passed six 30-second episodes and two replay prefixes. A separate smoke test checked selected views, rejected input, replay of attempted orders and truncation.
- Existing missing-script warnings persist. The 160-second prefixes each reported 312 warnings. The longer prefix reported 942 warnings, zero engine errors and zero exceptions. Matching outputs preserve existing behavior, including any inherited defects. These samples cover specific early-game situations. They cannot establish equivalence for every possible match or future patch.

## Reproduce the checks

Use the [checkout and build instructions](training-release-420.md) and run these commands from the repository root with the pinned SDK, PowerShell and Python available. Use a fresh output directory for each build.

```powershell
./tools/Release/Build-TrainingRuntime.ps1 -OutputDirectory artifacts/training-runtime-optimized
$expected = "cf95e253ae629d9c5383951636c24cfdaa2cdfbeec83007a33876b1e60750f74"
python -m tools.TrainingEnvironment.parallel_benchmark --runtime-dir artifacts/training-runtime-optimized --workers 1 --episodes 3 --expect-workload-sha256 $expected
python -m tools.TrainingEnvironment.parallel_benchmark --runtime-dir artifacts/training-runtime-optimized --workers 12 --episodes 12 --expect-workload-sha256 $expected
```

The digest covers the three unique seed and roster combinations at the default four ticks per decision and 160 seconds per prefix. The check fails if a repeat differs or if the workload set differs from the reference, even when the new run is internally deterministic. A deliberate simulation change deserves a reviewed new reference.

For a paired comparison, keep the original runtime available in a separate directory. Run both measurements with the current Python package.

```powershell
python -m tools.TrainingEnvironment.benchmark --baseline artifacts/training-runtime --candidate artifacts/training-runtime-optimized --candidate-mode full
python -m tools.TrainingEnvironment.benchmark --baseline artifacts/training-runtime --candidate artifacts/training-runtime-optimized --candidate-mode actions
```

When running experiments, record the engine, worker, catalog and Content identities alongside the model checkpoint. Keep the matching runtime available. This makes later performance work testable without silently changing an experiment in progress.
