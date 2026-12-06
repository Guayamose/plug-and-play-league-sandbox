<a id="instalación-y-entrega-headless-420"></a>

# Headless 4.20 installation and release

Plug & Play League Sandbox — by Guayamose provides a local research runtime for 15 champions, ten actors and the accepted 74-item catalog. This guide uses the real engine through a synchronous Python API. It requires no graphical client, Gym or learning libraries and defines no model, policy or reward.

<a id="instalar-y-obtener-las-fuentes-en-windows"></a>

## Install tools and obtain the source on Windows

Install these tools and reopen your terminal so their executables are available on `PATH`:

- Git for Windows.
- .NET **SDK 6.0.428**, including its runtime. The repository pins this version through `global.json` and does not allow a newer SDK to replace it.
- Python **3.9 or later**, available as `python`.
- PowerShell **7**, available as `pwsh`. Run this guide's commands in that terminal.

Clone into a new directory. These options apply to the command and do not change global Git settings:

```powershell
git -c core.longpaths=true -c core.autocrlf=true clone --recurse-submodules https://github.com/Guayamose/plug-and-play-league-sandbox.git
Set-Location plug-and-play-league-sandbox
git submodule status
dotnet --version
python --version
pwsh --version
```

The recursive checkout must include `Content/LeagueSandbox-Default`, served by Guayamose's data repository, and `LeaguePackets`. Both repositories are published; tag `v0.1.0` identifies this release. If you omitted the submodules when cloning, initialize them with:

```powershell
git -c core.longpaths=true -c core.autocrlf=true submodule update --init --recursive
```

Using `core.autocrlf=true` is necessary to reproduce Default's historical bytes because it has no attributes of its own. Do not convert Content's line endings. The expected identity is `content-path-sha256-v1`, 6,304 files, SHA-256 fingerprint `ede06674083d8b4d2f62fae9977175a98b71a3050960ed02e1153d281a3ec101`. See the [checkout policy](validated-checkout-420.md).

Run from the root, `dotnet --version` must return `6.0.428`. If you use a portable SDK, pass its path through `-DotnetPath` when building and `dotnet=` in the API or `--dotnet` in the examples. `pwsh` likewise accepts an explicit path through `pwsh=` or `--pwsh`. You do not need to copy the local paths from the R5 evidence.

<a id="compilar-un-runtime-ligado-a-las-fuentes"></a>

## Build a runtime bound to its source

From the repository root in PowerShell 7:

```powershell
./tools/Release/Build-TrainingRuntime.ps1 -DotnetPath (Get-Command dotnet).Source
```

The output is written to `artifacts/training-runtime`. The destination must be new: to retain an earlier result, choose another with `-OutputDirectory artifacts/training-runtime-b`. The builder runs `dotnet restore` and rebuilds the worker and its references in Release mode. It needs access to NuGet packages or a cache that already contains them; `-PackageCache` selects an existing cache. An empty-cache download or offline operation is not assumed.

The build uses deterministic mode, a stable source path map and the fixed timestamp `2026-12-06T00:00:00Z`. It checks Content, preserves `supported-catalog-420.source-r5.json` and creates a catalog bound to the new engine hash. `runtime-manifest.json` records the SDK, options, Git revision, working-tree state and artifact identities. Its initial status is `built_content_bound_pending_validation`: the retained R5 evidence remains historical.

To check binary reproducibility, run two builds against unchanged source and compare `engineSha256` and `workerSha256`:

```powershell
./tools/Release/Build-TrainingRuntime.ps1 -DotnetPath (Get-Command dotnet).Source -OutputDirectory artifacts/repro-a
./tools/Release/Build-TrainingRuntime.ps1 -DotnetPath (Get-Command dotnet).Source -OutputDirectory artifacts/repro-b
$buildA = Get-Content artifacts/repro-a/runtime-manifest.json -Raw | ConvertFrom-Json
$buildB = Get-Content artifacts/repro-b/runtime-manifest.json -Raw | ConvertFrom-Json
[pscustomobject]@{
    EngineMatches = $buildA.engineSha256 -eq $buildB.engineSha256
    WorkerMatches = $buildA.workerSha256 -eq $buildB.workerSha256
}
```

Both values must be `True`. This compares the two binaries without claiming that every output file or every manifest field is identical. See [tools/Release/README.md](../tools/Release/README.md) for details.

<a id="usar-reset-step-y-close-desde-python"></a>

## Use reset, step and close from Python

Save this code as `example.py` in the root and run `python example.py`:

```python
from tools.TrainingEnvironment import LocalEnvironment

env = LocalEnvironment(
    runtime_dir="artifacts/training-runtime",
    run_root="artifacts/training-runs",
)
try:
    response = env.reset(seed=420)
    print("Actors:", len(response["observations"]))
    for _ in range(10):
        if any(response[flag] for flag in ("terminated", "truncated", "invalid")):
            break
        response = env.step([
            {"clientId": 0, "type": "move", "position": {"x": 3500, "y": 3500}},
            {"clientId": 5, "type": "noop"},
        ], ticks=20)
        if response["type"] == "error":
            raise RuntimeError(f"{response['code']}: {response['message']}")
    print(response["status"])
finally:
    env.close()
```

Constructing `LocalEnvironment` checks the artifacts without starting a worker. `reset` generates the profile, starts a new process and performs the real initialization and startup operations. Another `reset` closes and reaps the previous process; `close` is idempotent and acts on the process owned by that instance. You can also use `with LocalEnvironment(...) as env:` for automatic closure.

The default profile matches Garen/Amumu/Annie/Ashe/Leona against Malphite/Warwick/Brand/Ezreal/Janna. You can pass two lists of five names through `blue_roster` and `purple_roster` in `reset`. The 15 accepted names and action constraints are detailed in the [API documentation](../tools/TrainingEnvironment/README.md).

`step` accepts 1 to 200 ticks; each tick represents 50 simulated milliseconds. `observe` returns the current observation without advancing. The default episode limit is 3,600,000 ms, configurable from 50 to 7,200,000 ms in multiples of 50. Wall-clock speed does not control simulated time. Mana costs, cooldowns and minions are enabled, and cheats are disabled.

Responses retain ten individual views filtered by vision. They do not merge actors' knowledge. `terminated` means an engine victory or completed game; `truncated` means the simulated-time limit; `invalid` means a failure that invalidates the episode. A rejected request can return `type="error"` without invalidating the episode. Process, protocol or timeout failures raise exceptions and reap the child process.

Startup requires verification of the manifest, hashes, strict catalog and Content identity. The handshake retains its historical `mode="diagnostic"` and `contentValidated=false` labels; these do not replace the `ready["itemCatalog"]["runtimeIdentityVerified"]` check, which must be true. Do not substitute an old binary directory without a manifest.

<a id="prueba-breve-y-lectura-de-los-resultados"></a>

## Run a short check and read the results

First, you can check transport without a graphical interface:

```powershell
python tools/TrainingEnvironment/run.py --runtime-dir artifacts/training-runtime --seed 420 --steps 10 --ticks 20
```

To validate the engine through the API:

```powershell
python tools/TrainingValidation/run_validation.py --dotnet (Get-Command dotnet).Source --pwsh (Get-Command pwsh).Source --runtime-dir artifacts/training-runtime --run-root artifacts/training-validation/runs --output artifacts/training-validation/summary.json
```

The default workload is six episodes of 30 simulated seconds: three compositions with one worker, then the same three with two independent Python processes, each owning its own worker. Compositions A/B, C/A and B/C cover all 15 champions on both teams. Another pair of resets compares a 20-tick prefix with the same seed. No match reaches the Nexus.

The JSON summary records versions and identities, actions, ticks, states, errors, PIDs and exit codes. Exit code 0 means the checks passed; 1 means a failed check or an environment error. Retain the summary and run directories alongside the manifest of the runtime that produced them.

Per-episode throughput excludes `reset` and `close`; group throughput includes startup, reset, stepping and closure. Memory is a sampled sum of the active engine processes' working sets on Windows and can be null when it could not be queried. It does not represent GPU, model or total training memory. There is no invented performance threshold; these short episodes also do not establish long-match stability. See [TrainingValidation](../tools/TrainingValidation/README.md).

Contract checks run separately and do not prove engine or Content correctness:

```powershell
python -m unittest discover -s tools/TrainingEnvironment/tests -v
python -m unittest discover -s tools/TrainingValidation/tests -v
```

<a id="registro-de-resultados"></a>

## Results record

The portable summary of the new validation is published in [tools/TrainingValidation/release-validation-420.json](../tools/TrainingValidation/release-validation-420.json). The release run passed all six 30-second simulated episodes and the comparison of the two prefixes. All 223 core tests, 23 API contract tests and six harness unit tests also passed. The [source build record](baseline/source-build-420.json) confirms two independent builds with identical engine, worker and catalog hashes and identifies the revision and its local changes. These sets have distinct scopes and remain separate from the historical R5 evidence.

Observed group throughput, including process lifecycles, was 3.90 times real time with one worker and 6.55 times in aggregate with two workers, a ratio of 1.68. The maximum sampled aggregate engine working set was 196.6 MiB with one worker and 387.1 MiB with two. Sampling begins after reset and can miss startup peaks; the JSON also retains the operating system's per-process peaks. These measurements describe that short run on its machine, without a model or training; they are not extrapolated to other machines or long matches.

Missing-hook warnings persisted: 156 per measured episode and 146 per prefix, totaling 1,228 including lines suppressed by the log limit. The short run passed its checks with zero engine errors and exceptions, but those warnings remain a limitation when interpreting the result. The subsequent CLI tick-limit fix passed six unit tests; the first measurement uses the default 50 ticks.

The [public-clone verification](baseline/public-clone-420.json) records a second complete harness run after that fix. Revision `85f19f9c1d99e15172a0a2a5e2b8916d8eeaf155` and its submodules were downloaded from GitHub with no local changes, then built from source. The engine and worker hashes match the two earlier builds. Another six episodes and two prefixes passed, with the same prefix observation hash and eight processes closed with exit code 0. The subsequent commit adds only documentation and this record. Performance differences between the two runs also reflect startup and caches; they are not an engine improvement.

The [historical R5 baseline](baseline/runtime-r5.json) retains the earlier evidence and its identities. Its acceptance is not equivalent to acceptance of a newly built runtime. The [baseline status](../ENTORNO_BASELINE.md) keeps both sets of evidence separate.
