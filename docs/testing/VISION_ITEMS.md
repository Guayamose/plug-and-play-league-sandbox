# Vision items for the 4.20 environment

This is environment content for testing user-selected algorithms and reward definitions. It does not contain a trainer, policy, reward function, or a complete item catalogue.

## Scope and behavior

The selected IDs come from `tools/SharedContentTests/scope-gaps.json` and Riot Data Dragon **4.20.1**:

| IDs | Behavior |
| --- | --- |
| 2044 | Consumable Stealth Ward, 180 seconds, three attack hit points. |
| 2043 | Consumable Vision Ward, visible, unlimited duration, five attack hit points, true sight. |
| 2049 / 2045 | Sightstone / Ruby Sightstone, four / five shared Ward Refresh charges, refilled when the living owner visits the shop. A charge places a 180 second Stealth Ward. |
| 3340 | Warding Totem: 60 seconds below level nine, 120 seconds at level nine; 120 second cooldown. |
| 3361 / 3362 | Greater Stealth / Vision Totem, level nine: 180 second stealth ward / permanent visible vision ward; 90 / 180 second cooldown. |
| 3341 / 3364 | Sweeping Lens / Oracle's Lens: targeted six second ward reveal and disable. Basic Lens uses 400 / 600 range and radius below / at level nine, with 120 / 60 second cooldown. Oracle adds ten seconds of attached true sight and a 60 second cooldown. |
| 3342 / 3363 | Scrying / Farsight Orb: two seconds of area sight and five seconds of tracking for ordinary visible enemy champions found. Range 2500 / 3500 by level for basic Orb; 4000 for upgraded Orb. Cooldowns 120 / 90 seconds. This is the historical orb; it does not place a modern Farsight ward. |

All sources share a per-player limit of three Stealth Wards and a separate limit of one Vision Ward. Placing a fourth / second removes the oldest relevant ward. The replacement cleans up its attached region and buff listeners. Wards remain actual targetable `Minion` objects in `ObjectManager`, with ordinary team vision evaluated through `PlayerHasVisionOn`. They are not observations injected into a bot.

Consumable inventory limits are three Stealth Wards and two Vision Wards. Trinkets occupy the dedicated seventh inventory slot and are mutually exclusive. Greater trinket purchases require level nine. Trinkets cannot activate in the first 30 simulated seconds; selling one blocks all trinkets for 120 seconds. Recipe upgrades preserve any existing cooldown and do not impose a sale lock. The passive listens to the native explicit-sale event before item removal, rather than treating every passive deactivation as a sale.

Sight Ward, Ghost Ward and Yellow Trinket use their respective bundled models and character statistics. Nonattack damage cannot remove ward health; an enemy basic attack removes one hit point, including a critical attack. Stealth begins after one second. Vision Ward uses a separate 1000 radius attached true-sight region. Sweeper disables the ward's actual vision radius and restores its previous value after the last overlapping disable ends. Basic sweeper only reveals the detected ward, rather than revealing nearby stealth champions.

## Sources and licensing

- Primary versioned source: [Riot Data Dragon 4.20.1 item data](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/item.json). The input snapshot is preserved in the workspace under `work/league-sandbox/shared-content/item-4.20.1.json`.
- Primary patch-note snapshot: `work/league-sandbox/shared-content/patch-4.20-official-20141121.txt` and its HTML original. This preserves the contemporary Greater Lens indicator fix; its text does not independently specify every geometry parameter.
- Existing local `Content/LeagueSandbox-Default/Items`, `Spells`, and `Stats` records are retained. Their older generic spell metadata is not assumed to override versioned item descriptions; in particular the scripts enforce the documented cooldowns and level-nine behavior.
- The new source files retain the repository's GPL-3.0 licensing. Riot game data and model names remain subject to their existing ownership and notices.

## Reproduction

`tools/VisionItemTests` starts the real server, purchases through `Shop`, casts through `CastSpellRequest`, advances `Game.Update`, and checks the runtime objects, HP and player-specific visibility. It captures engine errors and fails on any error or exception. Each case runs in a separate process. Map AI is paused and participant champions are invulnerable to prevent nearby turrets from killing a vision target or swept ward during a duration assertion; ward HP and damage remain live. The ordered-attack case resumes the attacker's actual AI.

Sightstone passive scripts expose the shared charge count through their public `Charges` property for the owner's inventory observation. The engine's generic spell ammo field is not the Ward Refresh counter.

```powershell
& tools/VisionItemTests/Run-VisionItemTests.ps1 `
  -Config <map11-config.json> -ResultsDirectory <retained-evidence-directory> `
  -DotnetPath <dotnet-sdk>
```

The runner builds only its own project with `--no-dependencies`; the coordinator must first publish the agreed common runtime. The pre-D2b diagnostic is retained separately and intentionally fails because the old runtime lacks the required new primitives. It is not an acceptance run.

## Limits to interpret explicitly

- Exact historical vision and detection geometry is less well supported than the versioned item descriptions. The engine's terrain/brush implementation and the local YellowTrinket radius of 900 are reused; ordinary SightWard/GhostWard inherit the existing 1100 vision radius. These local values are not a complete independent historical certification of the original 4.20 server.
- The selected fifteen-champion roster has no deployable trap spell. Sweeper handles real ward minions; arbitrary future champion traps need their own disable contract and validation before being claimed supported.
- This work does not certify ward bounty sharing, enemy reveal bounty attribution, ward kills counted in champion minion statistics, inventory charge-number presentation in an actual 4.20 client, or exact particles/animations. It does not claim a full continuous 5v5 match or all item combinations have been tested.
- Runtime validation certifies the behavior in the retained cases, not perfect historical parity of League of Legends.

## D2c acceptance

The final coordinated run passes **21/21 fresh processes and 207/207 checks**, with no captured engine errors. Every process identifies runtime SHA-256 `AB1F76A6DB45448873C71A93E64D79D1D1A72891D9D380375101E2AEA79B2DC6`. Eligible IDs are **2043, 2044, 2045, 2049, 3340, 3341, 3342, 3361, 3362, 3363, 3364**.

Evidence is retained in the task workspace at `work/league-sandbox/resume/vision/D2c-final/summary.json`, with individual JSON/log pairs and the configuration at `resume/vision/config.json`. Cases cover ward consumption, health and attack damage, stealth and true sight, finite/permanent lifetimes, per-player and shared-source limits, Sightstone charges/refill/upgrade, basic/upgraded trinkets, six-second sweep restoration, ten-second Oracle detection, overlap restoration after the last disable, orb area/tracking expiration, inventory limits, explicit-sale lock, upgrade cooldown preservation, actual ordered attacks and level-nine range/cooldown transitions.

`D2b-initial` and diagnostic reruns remain as evidence of test-fixture contamination: nearby turrets killed two orb targets, an ordered attacker and an overlapping swept ward. The corrected harness pauses map AI and protects participant champions; the vision scripts and common runtime stayed frozen throughout those reruns. The final acceptance does not erase the earlier failing evidence.

The prior D2b acceptance remains in `D2b-final`. The interrupted first D2c attempt remains in `D2c-before-youmuu-fix`; an unrelated Youmuu script property typo prevented the package from compiling. The final D2c suite above ran after the coordinator fixed and smoke-tested that package, with no change to the vision cases.
