# SupportEconomyTests

Real map11 probe, no mock economy or reward function.

```powershell
dotnet build tools/SupportEconomyTests/SupportEconomyTests.csproj -c Release --no-dependencies
dotnet tools/SupportEconomyTests/bin/Release/net6.0/SupportEconomyTests.dll <map11-config.json> <results.json> 62100
```

Use the common approved GameServerLib/related DLL bundle in the harness output directory. The runtime result records its actual SHA256 and any script errors. Item historical confidence and active exclusions: `docs/support-economy-420.md`. Tests do not certify unimplemented3401/3092 actives.

For a reproducible run, use `Run-Acceptance.ps1 -Dotnet <dotnet.exe> -Config <map11-config.json> -EvidenceDirectory <directory> -ApprovedEngineSha256 <SHA256>`. It builds only this harness, checks the common engine hash, copies the approved DLL bundle and runs on port 62100 (override with `-Port`).

Seven eligible IDs: **3301, 3096, 3069, 3302, 3097, 3303, 3098**. Checks for 3401/3092 cover their passive diagnostics only; neither final item is eligible for the supported catalog. No trainer, policy or reward is included.
