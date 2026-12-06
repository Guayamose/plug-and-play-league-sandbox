<a id="base-y-entrega-de-plug--play-league-sandbox"></a>

# Plug & Play League Sandbox baseline and release

A project by Guayamose based on League Sandbox. The original history, credits and licenses are preserved. The [Guayamose/plug-and-play-league-sandbox](https://github.com/Guayamose/plug-and-play-league-sandbox) and [Guayamose/plug-and-play-league-sandbox-data](https://github.com/Guayamose/plug-and-play-league-sandbox-data) forks are public. Release `v0.1.0` has been verified through a recursive clone, a source build and a short run of the real engine.

<a id="alcance-fijado"></a>

## Defined scope

LoL 4.20: map 11 CLASSIC, ten actors and fifteen champions: Garen, Malphite, Darius, Amumu, Warwick, XinZhao, Annie, Brand, Veigar, Ezreal, Ashe, Tristana, Leona, Janna and Blitzcrank. The accepted catalog is revision 2 with 74 items. Mana costs, cooldowns and minions are enabled; cheats are disabled and the fixed tick is 50 ms. Kits and rules follow their historical versions; uncertainties are documented in the repository's reference notes.

The Python API uses the worker without a graphical client. It includes no trained model, architecture, learning algorithm or reward. Users define those elements in their experiments. Each `reset` closes the previous worker and creates another; `step` explicitly advances the simulation. Each of the ten actors' observations retains its own vision filter.

<a id="evidencia-histórica-r5"></a>

## Historical R5 evidence

The R5 acceptance record documents tests of all fifteen champions, individual observations filtered by vision, actions through the engine handlers, a legal Nexus victory, and seed repetition and isolation checks. The v2 capsule, containing 9,435 files, was restored and its runtime started with the strict catalog. That evidence belongs to the historical binaries and identities; it does not independently certify a newly compiled runtime.

The complete evidence is retained locally in the Codex workspace under `work/league-sandbox/critical/final-r5`, `critical/integrated/r5-accepted-aggregate` and `outputs/entorno-420-capsula-v2`. The portable identity summary is [docs/baseline/runtime-r5.json](docs/baseline/runtime-r5.json). Its local paths describe the evidence's provenance and are not installation requirements. Small results included alongside their suites remain historical; they do not independently replace the final integrated acceptance record.

<a id="trabajo-de-la-entrega-nueva"></a>

## Work completed for the new release

1. The runtime was built from source using `tools/Release/Build-TrainingRuntime.ps1`, SDK 6.0.428, deterministic compilation, a fixed timestamp and a hash manifest. Two independent builds produced identical engine, worker and catalog hashes. The builder checks Content identity before compilation and preserves a copy of the original R5 catalog. The [source build record](docs/baseline/source-build-420.json) identifies the initial checks; the [clean public clone](docs/baseline/public-clone-420.json) reproduced the engine and worker hashes and all 6,304 Content files. Its derived catalog incorporates the new source revision.
2. `tools.TrainingEnvironment.LocalEnvironment` provides a standard-library Python API with `reset`, `step`, `observe` and `close`. It verifies the manifest, catalog, hashes and the identity attested by the real worker, and retains each episode's profiles and logs.
3. `tools/TrainingValidation/run_validation.py` uses that API for six short episodes, execution with one and two workers, a same-seed prefix comparison, and observed time and memory measurements. The API contract tests are separate from this engine execution.
4. All 223 core tests, 23 API contract tests, six harness unit tests, and the real-engine validation of six 30-second episodes with two additional seed prefixes passed. The public clone passed another six episodes and two prefixes, and closed all eight engine processes with exit code 0. The [release results](docs/training-release-420.md#registro-de-resultados) link to the new summaries and measurements. Missing-hook warnings remain documented; R5 acceptance is not attributed to the new binary.
5. Both forks were published with `main` as their default branch and the corrected Default commit reachable through its public URL. Tag `v0.1.0` identifies the release; the public-clone record gives the exact revision built before the final documentation was added.

The reproducible installation, build and usage guide is [docs/training-release-420.md](docs/training-release-420.md). A successful build establishes its binding to source and Content; its manifest initially reports `built_content_bound_pending_validation`. Subsequent validation establishes only the behavior it actually checks.

<a id="extracción-y-submódulos"></a>

## Checkout and submodules

Content has a byte identity covering 6,304 files, with SHA-256 fingerprint `ede06674083d8b4d2f62fae9977175a98b71a3050960ed02e1153d281a3ec101`. See [docs/validated-checkout-420.md](docs/validated-checkout-420.md): line endings are part of that identity. Use `core.autocrlf=true` and `core.longpaths=true` when cloning recursively and when materializing the submodules again. Do not apply a blanket line-ending conversion to Content.

Default retains the corrections 4252 → 4 and 4311 → 1. Its commit is published in the data repository and the submodule URL points to that fork. LeaguePackets remains at its original commit. A clean checkout is verified in another directory without overwriting the reference Content.

<a id="procedencia-y-límites"></a>

## Provenance and limitations

Display name: Plug & Play League Sandbox — by Guayamose. The fork preserves its LeagueSandbox/GameServer provenance and component licenses, including the root [AGPL v3](LICENSE).

The native launcher's sources are archived in `tools/ManualPlay420/NativeLauncherSource`; their absolute paths are preserved faithfully and still need portability work. The Riot client, SDK, packages, binaries, caches and local matches remain outside versioned source. The old VM and its diagnostics are retained locally as historical material.

Short measurements do not establish training capacity, indefinite stability, compatibility with all champions and items, or complete fidelity to the original game. The Riot graphical client is not distributed here.
