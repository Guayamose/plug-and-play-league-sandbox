# Malphite R against actual Janna and Leona control

This focused R3 regression uses two fresh normal Map11 worlds. Four champions reach level6 through normal `AddExperience`; pages/items are empty and stats are unboosted. Preparation directly learns rank1 abilities, pauses AI and places units. A second phase resets only the enemy spell cooldown to isolate immunity cleanup. This is a controlled interaction fixture, not a complete match.

Both scenarios compare a dashing Malphite with a stationary Malphite control. Actual `Spell.Cast` and world updates resolve all attacks:

- An uncharged enemy Janna Q hits both. It knocks up the control, damages the dashing Malphite, and fails to knock him up or interrupt his R.
- An enemy Leona R center hits both during the dash. It stuns the control, damages the dashing Malphite, and fails to stun or interrupt his R.
- Both dashes reach the original destination and spend100 mana. Immunity ends on arrival; the same real enemy spells then control Malphite after landing.

`validation-r3.json` records **28/28 checks**, two worlds and zero script errors on approved R3 `78B4965E…D3A7993`. Release build used `BuildProjectReferences=false`, with zero warnings/errors. No gameplay/core/Content change was necessary: the existing R already opens and disposes a scoped immunity.

`source-manifest.json` hashes the cached official4.20.1 Malphite/Janna/Leona JSON and local UFSlash data. The damage expectations60/150 and R cost100 come from these sources. The official Malphite tooltip does not enumerate immunity categories. These runtime cases close the selected Janna knockup/Leona stun interactions, without claiming that the implementation's entire `All` immunity set is independently certified against an original4.20 server.

Run from the repository root with the approved R3 Release bundle:

```powershell
& $dotnet build tools/ChampionTests/top/MalphiteUnstoppableTests/MalphiteUnstoppableTests.csproj -c Release -p:BuildProjectReferences=false
& $dotnet tools/ChampionTests/top/MalphiteUnstoppableTests/bin/Release/net6.0/MalphiteUnstoppableTests.dll Content result.json 64647 janna
& $dotnet tools/ChampionTests/top/MalphiteUnstoppableTests/bin/Release/net6.0/MalphiteUnstoppableTests.dll Content result.json 64648 leona
```

Initial fixture diagnostics remain in the detailed run directory. The first cost observation included normal mana regeneration after the cast; it now measures payment immediately. The first Leona aim point missed the moving target at the real500ms impact delay; the corrected crossing intercepts both targets in the stun center. No gameplay code changed to address either preparation issue.

Fresh R4 selected acceptance is in `validation-r4.json`:28/28 checks, zero script errors, core `3AE91AEC…B9711AB`, and all6,304 Content hashes matching `6d37a6af…34bb6` before/after. The fixture accepts an optional final expected-core SHA argument for coordinated runtime regressions. The selected Janna/Leona records are retained from an attested four-world batch whose separate initial Annie fixture assertions failed; those unrelated diagnostics are explicitly identified, and Annie's corrected fixture passed separately.
