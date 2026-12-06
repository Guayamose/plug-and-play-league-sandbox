# Janna real-server probe

Build the harness only during a coordinated window:
`dotnet build tools/ChampionTests/support/JannaTests/JannaTests.csproj -c Release --no-dependencies`

Run one fresh process per entry in `cases.json`:
`dotnet tools/ChampionTests/support/JannaTests/bin/Release/net6.0/JannaTests.dll config.json result.json 55470 q`

The configuration needs map11, three blue allies and at least
two purple opponents. The fixture converts roster positions0/1 to Janna and
uses empty runes/talents. Normal mana and cooldown flags must remain enabled.
The runner sets up ranks, positions and stats explicitly, then casts through
the real request handlers, advances Game.Update and inspects actual effects.

Output includes `checks`, `failures`, `passed_all` and runtime assembly SHA256s.
Failure exits nonzero; do not accept compilation alone as validation. Results
from an earlier core snapshot do not certify later engine changes. The negative
E-minion/E-ward cases expose the old permissive core category check, including
its wrongful70mana charge, rather than treating the kit's no-effect guard as
an accepted rejection.

The reference snapshot in `sources/Janna-4.20.1.json` came from Riot Data Dragon,
SHA256 `2DAD919572EBAFD49209F700A37F9EB460AD99078341457CA00668F873F8CF4E`.
Implementation provenance and remaining historical limits are recorded in
`docs/champions/support-janna.md`. Original Riot4.13/5.1/5.17 announcements and
their hashes are pinned in `sources/historical-evidence.json`. New cases verify
the1000radius aura, Q14s first-cast cooldown (8.4s with40%CDR), Q1100/1760
destinations and900speed/LineWidth150 translation. The exact historical R
geometry remains unresolved; its existing tests assert current behavior only.

R2 acceptance:29processes/132checks passed with zero captured script errors;
`results/R2/summary.json` pins bundle/fixture hashes and unchanged champion
scripts. Core SHA256 E63ED50F5F2C75997B5ADABB9A5D2EB6A428AD1FAD29C0816511D96F8602DE72.
Initial fixture failures remain under `results/R2-initial`; no unrelated Content
freeze or continuous5v5 acceptance is claimed.
