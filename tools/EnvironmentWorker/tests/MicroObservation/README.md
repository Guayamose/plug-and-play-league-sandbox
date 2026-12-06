# Public combat observation probe

The probe runs the actual worker loop and its `Observe` method against a supplied worker DLL. The focused run covers real loaded Annie E/Pyromania, Ashe toggle, basic attack windup and damage, Incinerate windup, Recall channel and the native public Darius Hemorrhage icon. Negative cases cover hidden/internal/deactivated buffs, hidden whole units, hidden target identities, null target lists and omitted enemy cooldown/rank/endpoint fields.

The same real worker initializes map11, spawns the actual Baron camp and triggers the existing special cycle with native attack hits. Its observations must show the ground warning for each team in sight and hide it behind fog and NearSighted. The separate Baron family tests verify impact, hazard timing and cleanup more extensively.

```powershell
dotnet build tools/EnvironmentWorker/tests/MicroObservation/MicroObservationProbe.csproj -c Release -m:1 -p:BuildProjectReferences=false
dotnet tools/EnvironmentWorker/tests/MicroObservation/bin/Release/net6.0/MicroObservationProbe.dll path/to/diagnostic-1.json path/to/results.json 64910 path/to/EnvironmentWorker.dll
```

Build the common engine and worker before this fixture. The explicit worker argument selects the actual assembly under test; the result records its loaded path/hash and the loaded engine hash. Test setup changes actor positions/learned ranks and directly invokes loaded buff/Baron helpers to exercise controlled visibility cases. Casts, attacks and Recall use the native request/engine paths. No test-only policy action, reward, model or trainer is added.

The public schema intentionally excludes private script objects, hidden buff metadata, source identities, enemy cooldowns/ranks/endpoints and the private inter-attack recovery counter. Active attack phase and remaining windup are not an action-readiness guarantee. Buff icon stacks do not expose hidden per-caster gameplay ledgers. These are structured snapshots rather than a complete native event stream or client pixel equivalence.
