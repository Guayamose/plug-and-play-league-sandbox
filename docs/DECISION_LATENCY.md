# Decisions every 50 ms

**A decision every tick is practical on the test PC.** At 20 Hz the simulator can request one order per champion every 50 ms of game time. We measured a 5 ms CPU inference budget for a **single batch of ten actors**, each with its own view and memory. This budget is a design target. It does not impose a delay on a trained player, simulate network latency or reproduce human reaction times.

[Download the measurements and reference hashes](baseline/decision-latency-420.json). Local benchmarks were run on 2026-12-12 with Windows 11, an i7-12700K, 64 GiB RAM, .NET SDK 6.0.428, Python 3.15.2, NumPy 2.5.5 and msgspec 0.23.0. The comparison used the same 6,304 game Content files. There was no GPU training, reward optimization or model-controlled gameplay.

## Cost of a ten-player forward pass

The probe reads real fog-filtered observations from a 5v5 game. It packs a subset of numeric fields from each actor and every visible unit into float32 tensors. It pads to the largest view in the batch without dropping units. The diagnostic controller issues all commands. We discard the untrained model's logits, so varying the network does not change the game.

Each network has a shared two-layer entity MLP, attention with an actor-specific query, independent GRU memory and 24 output logits. Width sets the embedding and memory dimensions. The encoder omits information such as spell and item details. A production policy will also need action selection and legality checks. Use these results to budget compute only.

| Width | Parameters | Forward p99 | Packing + forward p99 | Complete cycle p99 | Forward calls ≥5 ms |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 64 | 44,888 | 0.69 ms | 2.34 ms | 12.78 ms | 0 |
| 128 | 155,288 | 1.25 ms | 2.91 ms | 13.20 ms | 0 |
| 256 | 572,696 | 3.64 ms | 5.57 ms | 16.26 ms | 7 |

Each row uses the same 3,200 cycles, seed 420, rotation 0 and 160 simulated seconds with 20 untimed forward passes on the initial views. The environment steps include cold-start work. Each actor saw 21 to 101 units. The report retains the runs before and after the network began reusing intermediate arrays. The table shows the latter. Ten actor memories and logits matched the previous implementation bit for bit in 210 additional synthetic comparisons.

The p99 is an observed duration at the nearest rank covering 99% of calls. Each interval is measured directly. The complete cycle includes packing, inference, diagnostic decisions, the worker step, output checks and sample bookkeeping. Response hashing, startup and shutdown are outside this interval. Occasional cycles exceeded 50 ms, including cycles 1 and 4 in all three runs. The synchronous simulator waits for commands and still advances exactly one tick. Real-time deployment would require a deadline policy.

## Ten-minute check

With 155,288 parameters and the same 5v5 setup, the extended run covered 12,000 ticks, or 120,000 player decisions. Across the ten views the encoder processed 8,035,545 visible unit rows. The largest single view had 105 units, plus the actor's own projection.

| Measured interval | Median | p99 | Maximum | At or above budget |
| --- | ---: | ---: | ---: | ---: |
| Forward pass, all ten | 0.78 ms | 1.48 ms | 2.86 ms | 0 at 5 ms |
| Packing and forward | 1.80 ms | 3.65 ms | 11.87 ms | 5 at 5 ms |
| Whole cycle | 6.85 ms | 15.99 ms | 70.19 ms | 4 at 50 ms |

This run used streaming verification of the action log. It missed the full-cycle deadline on steps 1, 4, 8,480 and 9,601. The earlier run retaining every order in memory had eleven overruns, and the same response hash. The two samples provide no hard real-time guarantee. We would start with width 128 for the next experiment, then remeasure after adding a full feature encoder and the actual action heads.

The cumulative SHA-256 of reset and all 12,000 step responses matched the previous engine using the standard-library decoder. The previous run reported 923 warnings. Missing script warnings are an inherited limitation. The final validation covered 234 engine tests, 64 environment and benchmark tests with optional dependencies, six validation harness tests, 81 combat and effects checks, six short episodes and two replay prefixes. None of these tests establishes parity for all possible matches.

## Throughput at the same decision rate

The [earlier measurements](HEADLESS_PERFORMANCE.md) used 200 ms between decisions. We reran the previous runtime with 50 ms between decisions for this comparison. The following runs use ten views, action logs, all three diagnostic rotations and no neural probe. One process executes three 160-second prefixes. Twelve processes execute twelve prefixes with four repetitions of each rotation.

| Measurement | Previous | Optimized |
| --- | ---: | ---: |
| Single worker, simulated time per second in `step()` | 13.39× | 17.63× |
| Single worker, end to end | 6.20× | 8.61× |
| Twelve workers, end to end | 39.63× | 52.27× |
| Twelve workers, player decisions per second | 7,925 | 10,454 |

End-to-end time includes process startup, the diagnostic controller, hashing all responses, checking action logs and shutdown. It includes the saved time from caching static shop recipes in the diagnostic controller. Comparing the same fixed responses verified both builds. A separate timing-only run without response hashing reached 63.18× across twelve processes. Its timing cannot establish correctness. These are individual runs with ordinary desktop load and timing noise. Repeated seeds add no independent training data.

The previous engine was built from `e5d2ef54` and measured with the `24ba0cb4` client. The optimized worker and engine were rebuilt from a clean `7fee30a1` checkout. Their hashes matched the development binaries used for the throughput measurements. The new runs used the optional msgspec decoder. The standard library remains the default. The table uses the final client at `6c9c1cad` with streaming action-log verification. The JSON includes earlier development measurements before the switch to streaming. The timing-only sample used retained action logs.

### What changed

- The worker shares ordinary team sight within a response and checks private units, nearsight and cast disclosure per observer. No sight entry survives to another tick.
- Typed snapshots replace JSON comparisons around dispatched commands. The compact path writes complete UTF-8 messages directly. The first owner of a visible row can keep the decoded object, and further views receive independent copies.
- Moving units can reuse an A* continuation after computing the exact initial sweeps. The starting cell, initial frontier, exact destination, radius and terrain version must match.
- Verified content runs reuse successful spell resolutions. The diagnostic controller reads each static recipe once per episode and recalculates how many components each inventory can supply.
- In the CPU reference network, per-call activation buffers are reused for attention without changing the model inputs, weights or recurrent equations.

The 50–100× single-worker and 200–300× aggregate goals remain unverified. At 20 Hz, 50× leaves only 1 ms per simulated tick. For 100× the budget is 0.5 ms. A 5 ms inference deadline is appropriate for real-time play but, if fully spent on every sequential tick, limits that worker to 10× even before simulation and input costs. Training throughput will depend on batching across independent matches.

## Run locally

Use the [pinned build and checkout](training-release-420.md). The optional packages below are needed for the recorded probe configuration. For the standard environment without inference, omit NumPy and use the default decoder to avoid the msgspec dependency.

```powershell
./tools/Release/Build-TrainingRuntime.ps1 -OutputDirectory artifacts/training-runtime-20hz
python -m pip install numpy==2.5.5 msgspec==0.23.0
$runtime = "artifacts/training-runtime-20hz"
$workloads = "a27c60a7ac442dc8e1d4d0a049a7b8d62ef0269a457e402bc204b6bcc05490b7"
python -m tools.TrainingEnvironment.parallel_benchmark --runtime-dir $runtime --decoder msgspec --ticks 1 --workers 12 --episodes 12 --expect-workload-sha256 $workloads
$prefix = "28121dc5ff2b2be15ebc6d447b6b59a944c85f52414964b8c0775dad1ff06bfc"
foreach ($width in 64, 128, 256) {
    python -m tools.TrainingEnvironment.live_forward_benchmark --runtime-dir $runtime --decoder msgspec --width $width --seconds 160 --expect-response-sha256 $prefix
}
$long = "c0d2e189c715175313a1a508d89cdc7909889488350e6cd854291befbc31ed05"
python -m tools.TrainingEnvironment.live_forward_benchmark --runtime-dir $runtime --decoder msgspec --width 128 --seconds 600 --expect-response-sha256 $long
```

The two hash options have different scopes. The parallel benchmark checks a set of three workloads. The live probe checks one complete response stream, including reset. A different duration, decision rate or roster requires its own reference. The optional synthetic probe can run independently with `python -m tools.TrainingEnvironment.forward_benchmark --width 128 --entities 96`.
