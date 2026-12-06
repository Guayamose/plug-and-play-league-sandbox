# TurretAggroTests

Map11 integration tests exercise the real dynamic AI scripts, resolved damage pipeline, `AutoAttackHit`, and Annie Q's normal cast/missile/impact path. Direct AI sweeps isolate priority/range fixtures; visibility is explicitly controlled there. The real spell case uses Game.Update and normal vision. Script compilation and runtime errors fail the run. Results include the loaded engine SHA256.

After the coordinated common engine build:

```powershell
dotnet build tools/TurretAggroTests/TurretAggroTests.csproj -c Release -p:BuildProjectReferences=false
tools/TurretAggroTests/Run-Acceptance.ps1 -Dotnet <dotnet.exe> -ApprovedEngineSha256 <shared-engine-sha256>
```

If the build output did not copy dependencies, copy the approved shared GameServerLib Release bundle into this harness's output before execution. Do not rebuild engine projects concurrently.

Cases: `priority`, `champion_order`, `harass`, `dive`, `sources`, `lane`, `lane_mirror`, `spell`. Reserved ports: 64240–64319. Each case gets an isolated game instance/process. Full CLI: `TurretAggroTests <config> <result> <case> <port>`.

Version boundaries and historical confidence are recorded in `docs/turret-lane-aggro-420.md`. No trainer, policy, algorithm or reward changes are included.

Validated on shared R2: **8/8 cases, 82/82 checks**, zero runtime/script compilation errors. Engine SHA256 `E63ED50F5F2C75997B5ADABB9A5D2EB6A428AD1FAD29C0816511D96F8602DE72`. See `results/summary.json`, per-case JSON/logs, and `results/source-hashes.json`.

Additional bounded regression: `laser_audio` passes **13/13 checks**, with evidence preserved separately in `results-laser-audio`. It covers repeated application/renewal, one buff instance, real laser attacks, expiry and zero runtime errors. The default runner now includes this ninth case; the earlier `results` directory remains the original eight-case/82-check R2 snapshot.
