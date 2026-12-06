# Vision regression probe

```powershell
./tools/VisionRulesTests/Run-VisionTests.ps1 -Config config.json -ResultsDirectory work/vision
```

The config requires Map 11 and at least two champions on each team. The runner builds Release unless `-NoBuild` is specified, then launches 21 independent processes and saves each case's checks plus engine/config SHA-256 in `summary.json`.

To run one case against an existing snapshot:

```powershell
dotnet tools/VisionRulesTests/bin/Release/net6.0/VisionRulesTests.dll config.json result.json brush_boundary 55138
```

Validated: 65 checks, 21 fresh processes. Most terrain/brush fixtures are discovered in the real loaded navigation grid. `separate_brush` sets two grass clusters inside an isolated open rectangle as a controlled geometry fixture. Ward visibility tests use real spawned ward minions with explicit flags/regions; they do not certify item placement scripts. See `docs/VISION_RULES_EVIDENCE.md` for behavior, evidence and remaining historical-fidelity limits.
