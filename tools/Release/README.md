# Build a source-bound training runtime

Run with PowerShell 7 and .NET SDK **6.0.428** from a checkout containing both submodules:

```powershell
git -c core.longpaths=true -c core.autocrlf=true clone --recurse-submodules https://github.com/Guayamose/plug-and-play-league-sandbox.git plug-and-play-league-sandbox
Set-Location plug-and-play-league-sandbox
./tools/Release/Build-TrainingRuntime.ps1 -DotnetPath (Get-Command dotnet).Source
```

The clone flags preserve the frozen Content bytes and enable the long paths used by some fixtures on Windows. The root `global.json` selects SDK 6.0.428 without rolling forward. See the [validated checkout policy](../../docs/validated-checkout-420.md) before recreating Content or submodule files; pass `-c core.autocrlf=true` to those Git operations too. These per-command settings do not change global Git configuration.

The default output is `artifacts/training-runtime`. Use `-OutputDirectory` to choose another **new** directory; an existing destination is rejected. `-PackageCache` optionally selects an existing NuGet cache without embedding a machine-specific location. Restore runs explicitly and may reuse that cache or the normal .NET cache; it does not demonstrate a build from an empty cache or an offline package fetch.

The builder checks the selected SDK, restores packages, and rebuilds the worker and all project references in Release mode. Deterministic compilation, continuous integration mode, a stable source path map, and the fixed `GameServerBuildTimestamp=2026-12-06T00:00:00Z` remove the changing build-date attribute. Ordinary development builds keep their current-time default. The builder does not start a server or client.

Before building, Content must match the historical R5 identity: `content-path-sha256-v1`, 6,304 files, fingerprint `ede06674083d8b4d2f62fae9977175a98b71a3050960ed02e1153d281a3ec101`. No Content or source catalog is modified. The exact accepted 74-ID source catalog is copied as `supported-catalog-420.source-r5.json`. The runtime copy, `supported-catalog-420.json`, binds the newly compiled engine hash and retains the original Content identity and R5 evidence. Its `validation.rebinding` explains that this evidence is historical and that runtime verification is separate. Its `accepted` field preserves the existing loader contract; it does not assert new test results.

`runtime-manifest.json` records the SDK, flags, fixed timestamp, source Git revision and dirty state, engine/worker/catalog hashes, Content identity, and hashes of output files except PDB symbols and the manifest itself. Its initial status is `built_content_bound_pending_validation`. A successful build establishes source and Content binding; subsequent verification must establish runtime behavior.

For a reproducibility check, build into two distinct new output directories without changing source, then compare `engineSha256` and `workerSha256` in their manifests. Build products stay outside tracked source under the ignored `artifacts` directory.
