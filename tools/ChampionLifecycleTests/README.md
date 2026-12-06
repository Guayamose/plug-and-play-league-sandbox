# Champion lifecycle regression probe

Run one fresh process with a Map 11 configuration containing at least three blue champions and one purple champion. The isolated regression config used for validation contains ten Ezreals with empty runes/talents.

```powershell
dotnet build tools/ChampionLifecycleTests/ChampionLifecycleTests.csproj
dotnet tools/ChampionLifecycleTests/bin/Debug/net6.0/ChampionLifecycleTests.dll config.json result.json 55136
```

The 22 checks use production damage, shield, healing, death, experience and respawn paths. Test setup explicitly sets simulation timestamps and resets participants between cases; it does not simulate a continuous match. Assertions cover positive and negative assist eligibility, single/multiple assistant reward allocation and deduplication, first blood, support healing, execution attribution boundaries, persistent buffs, exact respawn deadlines/resources/position and the level-two XP threshold. The final process writes `passed_all` and each numerical observation to JSON.

Passing this probe establishes these named regressions. It does not certify all champion kits, the entire historic XP economy, scripts without damage/buff contribution hooks, pet attribution, zombie passives or a complete 5v5 match. See `docs/CHAMPION_LIFECYCLE_EVIDENCE.md` for pinned data, external-source limitations and the outstanding global content-integrity test.
