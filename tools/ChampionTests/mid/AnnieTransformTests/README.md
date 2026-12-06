# Annie upgrades while Tibbers is alive

This focused integration regression exercises the actual request handlers around Annie's transformed ultimate. It uses normal Map11 champions, empty item/rune/mastery pages and unmodified statistics. Controlled XP awards call normal `Champion.AddExperience`; positions and paused AI are preparation. It does not certify a complete match.

Two fresh-world scenarios start at level6, learn R1 through `UpgradeSpellReq`, and cast the real R through `CastSpellRequest`:

- `rank2`: Tibbers is active while Annie gains XP to11 and spends one point through the real handler to upgrade the Guide/R slot to rank2.
- `rank3`: the same sequence also gains XP to16 and spends another point to upgrade the active Guide/R slot to rank3.

After every upgrade, real Guide casts issue move and attack orders and demonstrably move Tibbers. A subsequent real move command cancels the attack before unrelated kills can add uncontrolled XP. The test verifies slot3 owns its Guide instance and leaves extra-slot helper prototypes unchanged.

Normal world updates expire Tibbers after45 seconds. The original R must return at the upgraded rank, in canonical slot3, with the original rank1 cast's120-second cooldown minus elapsed time. The new rank's full cooldown is independently checked as100/80; it must not replace the already-running timer. Another second of simulation must reduce remaining cooldown once.

`source-manifest.json` pins official4.20.1 Annie data and local R/Guide/character data. All skill upgrades use real handler point accounting; no direct rank or level assignment is used. The sibling parent project excludes this directory's C# sources so each executable keeps its own entry point.

Build only after the coordinated runtime is approved, without rebuilding dependencies:

```powershell
& $dotnet build tools/ChampionTests/mid/AnnieTransformTests/AnnieTransformTests.csproj -c Release -p:BuildProjectReferences=false
& $dotnet tools/ChampionTests/mid/AnnieTransformTests/bin/Release/net6.0/AnnieTransformTests.dll Content result.json 64647 EXPECTED_CORE_SHA256 rank2
& $dotnet tools/ChampionTests/mid/AnnieTransformTests/bin/Release/net6.0/AnnieTransformTests.dll Content result.json 64648 EXPECTED_CORE_SHA256 rank3
```

R4 acceptance: `validation-r4.json` records **44/44 checks in two worlds**, zero script errors and approved runtime `3AE91AEC…B9711AB`. The full6,304-file Content identity matched `6d37a6af…34bb6` before and after this run. Both rank upgrades spend one point, preserve the same live pet, and restore R2/R3 at expiry with74.997 seconds remaining versus the independent75-second expectation. The core fix suffices; no Annie production code changed.

Initial fixture diagnostics are preserved separately. Consecutive zero-CD commands initially arrived before the Guide's next READY update; the fixture now advances one normal tick. Pet AI then normalizes `PetHardAttack` into `AttackTo` while preserving the commanded target; the test checks that effective command instead of requiring a transient order value. Actual move/attack/cancel requests pass after both upgrades.
