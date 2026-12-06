# Active-item sale/rebuy cooldown audit

Observation harness for items 3157, 3153 and 3190. Each invocation starts a new process and game, buys through the real handler, casts the item, returns to its fountain, sells, advances one second in 25ms ticks and repurchases. It records cooldowns, spell identity and the loaded engine hash. Exit success verifies that the observed transaction and cast occurred; it does not assert that a reset or persistence is the correct retail 4.20 behavior.

The audited `ObjAIBase.SetSpell` creates a new inventory spell when replacing `BaseSpell`; no removed-spell cache is present. The pinned Zhonya and IronStylus client descriptors establish durations, not cooldown lifetime after removing the item. The old Randuin client explicitly updates spells in extant inventory slots but does not establish off-inventory persistence. Data Dragon 4.20 item descriptions likewise do not specify this lifecycle.

The modern wiki describes cooldowns ticking while an item is absent, but it does not establish that behavior for patch 4.20. No generic cooldown-retention rule is added without historical evidence. This remains a declared fidelity uncertainty; a successful harness result is not certification of the original server.

Build only against a parent-frozen common engine with `-p:BuildProjectReferences=false`; run from the repository root:

```powershell
& $dotnet tools/InventoryCooldownAudit/bin/Release/net6.0/InventoryCooldownAudit.dll 3157 64950 tools/StrategicItemTests/Utility/config.json <result.json>
```

Source evidence: `tools/StrategicItemTests/Utility/sources/provenance.json` pins Riot Data Dragon 4.20.1 and Chronobreak commit 6dcac298fb641547f69d4a9d8c5160165484e7a2; `tools/StrategicItemTests/Tank/sources/RanduinsOmen-old-client.lua` contains the slot cooldown updates.
