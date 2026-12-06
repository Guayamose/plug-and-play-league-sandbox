# Support income items, patch 4.20

The recommended support economy scope is **3301, 3096, 3069, 3302, 3097, 3303, 3098**. Face of the Mountain **3401** and Frost Queen's Claim **3092** remain excluded because their active effects are incomplete. Their passive scripts and diagnostic probes do not make those items supported. The nine historical IDs below were selected from Riot Data Dragon **4.20.1** and the repository scope audit. This does not claim the complete 219-item catalogue.

| Family | IDs | Official 4.20 effects |
|---|---|---|
| Spoils of War | 3302 Relic Shield → 3097 Targon's Brace → 3401 Face of the Mountain | Melee attack executes below 200 HP with nearby allied champion; any minion last hit with charge heals owner and nearest ally and shares kill gold. Charges 2/3/4, recharge 60/30/30s; heal40/50/(50+1% owner maxHP). |
| Tribute | 3303 Spellthief's Edge → 3098 Frostfang → 3092 Frost Queen's Claim | Champion/building attacks and spells add10/15/15 damage and5/10/10gold. Up to3 charges, one per10s. Minion kill disables12s on3303/3098;3092 removes that lockout. |
| Favor | 3301 Ancient Coin →3096 Nomad's Medallion →3069 Talisman of Ascension | Nearby enemy minion death without owner last hit gives2/3/3gold and5/5/10HP. |

Official item stats and recipe/cost/sale values remain data driven. Script adds effects absent from raw keys: CDR10% on3069/3092/3401; move10/20 on3096/3069;2gold/10s on3303/3098/3092/3096/3069. These are not copied onto3301 or Relic items. Base regeneration already uses ItemData's PercentBaseBonus mapping.

`StatsModifier.GoldPerSecond` uses canonical gold/second. The script contributes **0.2 gold/s**, and the D2b engine converts that contribution to the actual ambient-gold tick interval. The harness measures ten seconds of gold generation; the script must not compensate for the tick a second time.

Favor and Spoils use1100 radius from the corresponding local item data. Spoils shares the minion's current GoldGivenOnDeath and increments the ally's CS; XP remains the production death distribution, with no item XP duplicated. Ranged owners can consume on ordinary last hits but cannot execute. GoldBase shop preflight and upgrade state are supplied by the inventory owner. New support scripts receive old same-family charge/recharge/lockout state without granting another charge.

Talisman uses the local ShurelyasCrest server decomp: all living allied champions including self in700 radius gain40% movement speed for3s. Its60s cooldown ignores ordinary ability CDR. Effects are applied at completed cast, with normal core validation before cost.

## Historical confidence boundaries

The official descriptions specify maximum charges and recurrence, but do not specify purchase initial charges, upgrade fractional recharge semantics, or all spell/DoT attribution rules. The implementation starts Spoils at1charge, Tribute at3, preserves charge count on same-family upgrade, and clamps recharge remaining to the faster tier's interval. These details remain explicit historical verification gaps rather than a claim of Riot server equivalence.

Face3401 and FrostQueen3092 active geometry are not certified by the available primary server sources. The local HealthBomb client spell contains old/copied coefficient data and a710 cast radius, while the tooltip describes a changed shield/explosion formula; it cannot establish explosion radius. Likewise FrostQueen client data has inconsistent600/25000 cast ranges and no corroborated server collision handler. **Do not advertise either final item as fully supported until those active paths are implemented and verified.** Talisman is the final support item presently implemented end to end; per-item supported status belongs in the accepted evidence catalogue, not inferred merely from script presence.

Tribute extra damage retains the triggering hit's damage type. This is consistent with the4.3 patch transcription, but no primary Riot server capture is included. This script handles source categories ATTACK/SPELL/SPELLAOE/SPELLPERSIST, excludes proc recursion, and does not invent an ally proximity gate from modern support items. Multi-target/cast and periodic attribution beyond those categories remains a documented boundary.

## Sources

- Riot Data Dragon: https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/item.json (local research snapshot `item-4.20.1.json`). Authoritative names, IDs, descriptions, recipes, costs and visible mechanics.
- Repository `tools/SharedContentTests/scope-gaps.json`: candidate IDs and local data paths; presence does not certify runtime.
- Local `Content/LeagueSandbox-Default/Items/<id>/<id>.json`: base regen,1100 passive range,700 final range and original spell names. Original values are preserved.
- Chronobreak `Content/CBProject-Converted/Spells/ShurelyasCrest.cs` (AGPL-3.0):700 radius,40% haste,3s,60s explicit active code. Its old15% CDR and older3097/3098 passive scripts are rejected in favor of4.20.1 values.
- Historical secondary transcription, only for confidence comparison: https://www.surrenderat20.net/2014/02/patch-43-notes.html ; https://wiki.leagueoflegends.com/en-us/Spellthief%27s_Edge . These are not substitutes for a primary4.20 server capture.

## Runtime validation

`tools/SupportEconomyTests` initializes the actual map11 server and uses purchase/cast packet handlers, production damage/death/XP, game updates and per-owner loaded scripts. It covers historical IDs and prices, shared gold/CS/XP, healing, melee/ranged/ally/HP threshold gates, refill/caps, Tribute amounts and lockout, Favor last-hit/range/death gates, GoldBase limit and recipe replacement, no free upgrade charge, actual2gp10, Talisman cast/range/duration/resources/cooldown, independent owner state, and runtime script errors. Harness fixture preparation is not a trained scenario, policy, algorithm or reward.

Build only the harness with `--no-dependencies`; run it against the coordinator-approved engine bundle. `tools/SupportEconomyTests/Run-Acceptance.ps1` verifies that bundle's exact SHA-256 before running. Acceptance results are reported separately with exact assembly hash. An unexecuted harness is not evidence of passing behavior.

Resume acceptance: **113/113 checks**, zero runtime script errors on D2b SHA-256 `0FB1E79F3B662B4EF74ED62B472B277E06D6CAD64816DF2053A4D31C0C8C67F7`. Evidence is `work/league-sandbox/resume/support/D2b-accepted/results.json`, with the exact script/harness hashes in `source-manifest.json` and the seven eligible IDs pinned in `family-acceptance.json`. Of the 113 checks, 25 exercise excluded final-item passive diagnostics; 88 cover eligible items and cross-item behavior. Neither 3401 nor 3092 is promoted by those diagnostics.

The initial run is preserved in `D2b-initial` (107/110). Its only three failures checked Tribute recharge at exactly 10,000ms, where float-second accumulation deferred the charge until the next 25ms update. The accepted harness verifies no refill at 9,975ms and refill by 10,025ms, allowing one simulation tick at that boundary. No gameplay scripts changed between these two runtime runs.
