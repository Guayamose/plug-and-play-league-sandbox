# Utility tests (4.20)

Build only after the parent has produced the common final Release engine:

```powershell
& $dotnet build tools/StrategicItemTests/Utility/UtilityTests.csproj -c Release -p:BuildProjectReferences=false
& $dotnet tools/StrategicItemTests/Utility/bin/Release/net6.0/UtilityTests.dll tools/StrategicItemTests/Utility/config.json <result.json> 64420 zhonya
& $dotnet tools/StrategicItemTests/Utility/bin/Release/net6.0/UtilityTests.dll tools/StrategicItemTests/Utility/config.json <result.json> 64421 locket
```

Run from the repository root. The fixture uses real shop/cast handlers, world updates, native damage and shields, living champions and a lane minion. Expected values are independent literals corroborated by the pinned Riot4.20 source; expectedItemStats retains the source item objects (including gold) to make the comparison reviewable. The result records the actual engine path/hash and every reference file hash. Different scenarios run in separate processes.

Historical limits are in `docs/strategic-utility-420.md` and `sources/provenance.json`. Passing an implementation test does not certify uncertain effective radius or uncorroborated legacy aura interactions.

One invocation for the delivery wrapper:

```powershell
& tools/StrategicItemTests/Utility/Run-Suite.ps1 -DotnetPath $dotnet -OutputDirectory <fresh-directory> -StartPort 64420 -ExpectedEngineSha256 <common-final-engine-hash>
```

This produces `zhonya.json`, `locket.json`, logs and `suite-results.json`; it returns1if any process/check/hash fails. `check-id-map.json` maps exact names per item; `expectations.json` preserves independent expected gold/stats/effects.
