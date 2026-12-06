# Official 4.20 masteries

Scope: the **57 nodes** in Riot Data Dragon **4.20.1**, not the 60 legacy local entries. Numeric descriptions/ranks come from [Riot mastery.json](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/mastery.json), pinned in `work/league-sandbox/shared-content/mastery-4.20.1.json`. Remaining implementation is `Content/LeagueSandbox-Scripts/Talents/RemainingMasteries420.cs`; the prior 31 live in the other talent scripts.

The remaining IDs are 4121, 4131, 4141, 4144, 4214, 4224, 4231, 4241, 4243, 4244, 4251, 4252, 4253, 4262, 4311, 4314, 4322, 4323, 4324, 4332, 4334, 4341, 4344, 4352, 4353, 4362. Official Legendary Guardian has **4 ranks** and Phasewalker **1**, despite legacy local rank entries.

## Implemented contracts

| Mastery | Behavior |
|---|---|
| Expose Weakness | Landed ability damage marks the target for 3 seconds; allied champion damage, including the caster, increases 1%. Reapplication refreshes one mark and does not stack between owners. |
| Spell / Blade Weaving | Landed champion auto / ability hits give 1% per stack, cap 3, refresh a 5 second timer. Empower the opposite category; death clears stacks. |
| Dangerous Game | Champion kills and assists restore 5% of missing health/mana while the owner is alive. |
| Tough Skin | Neutral monster incoming damage reduced by rank 1/2, never lane minions. |
| Bladed Armor | Actual monster basic attack damage starts a physical bleed: 1% current monster health each second, 2 seconds. Refresh preserves the pending tick. Coarse updates catch up scheduled ticks. |
| Oppression | Incoming nontrue damage from movement-impaired attackers reduced 3%; silence alone is not movement impairment. |
| Perseverance | Missing health contributes .35/.675/1% per 5 seconds, refreshed without adding its prior modifier back into itself. |
| Reinforced Armor / Evasive | Critical basic attacks reduced 10%; AOE magic reduced 4%. |
| Second Wind | Below, strictly, 25% health: self healing, regen, lifesteal/spellvamp healing increase 10%. External heals are unchanged. |
| Legendary Guardian | Each visible living enemy champion within 700 contributes rank armor and half rank MR. |
| Runic Blessing | Independent 50 universal shield at activation and each respawn; refresh replaces its remainder. |
| Tenacious | 15% crowd-control duration reduction, combined multiplicatively per source and separately from item tenacity. Garen W uses its own30% source; mixed Mercurys35% × mastery15% × Courage30% leaves38.675% duration. Suppression/airborne stay excluded from duration tenacity. |
| Phasewalker | Recall duration reduced by 1 second. For Map11: normal 8→7; Baron 4→3 follows applying the official fixed subtraction to empowered Recall. Dominion is outside this Map11 acceptance. |
| Scout | Trinket slot cast range increases 15%, including explicit range overrides; other spell slots retain their range. |
| Summoner's Insight | Summoner cooldowns reduced 4/7/10%, independently of ability CDR. |
| Strength of Spirit | Regen per second = max mana / 1500, tracking max-mana changes without self-feedback. |
| Alchemist | Recognized potion/elixir buff durations increase 10%; exact supported identifiers are explicit in the script. |
| Runic Affinity | Recognized non-epic neutral/relic/shrine/quest buffs last 20% longer. Baron, Aspect and Smite bonuses are excluded. |
| Culinary Master | Purchasing potion2003 converts to item2010 at the original35gold price; item2010 cannot be bought directly. Its active restores20health/10mana instantly and150health/15seconds. ID2009 shares the active name but restores80health/50mana over10seconds. |
| Scavenger | Allied champion last hits on enemy lane minions within 1100 grant 1 gold, excluding the owner and dead spectators. |
| Inspiration | 5/10 XP per 10 seconds of proximity to a living higher-level ally within 900; equal level/enemies/owner excluded. |
| Bandit | Melee champion kill/assist +15 gold; ranged landed champion auto +3 gold, target-specific 5 second cooldown stored per owner. |
| Intelligence | Ability CDR2/3.5/5%; activated item cooldown reduction4/7/10%, independently of ability CDR. |
| Wanderer | 5% multiplicative movement speed while out of combat, restored after 5 seconds without actual damage dealt/received. |

Ability CDR uses a **positive reduction fraction** and a 40% normal cap. Negative `rPercentCooldownMod` rune data is inverted on import. Ability, summoner, activated inventory item and Recall reductions are separate owner stats. `SetCooldown` uses the same category formula, and subtracting from an already reduced current cooldown does not apply CDR twice. Data is per spell instance, never modified in the shared cache.

## Supplemental historical references and limits

- [Spell Weaving history](https://lol.fandom.com/wiki/Spell_Weaving_%28Mastery%29), [2014 mastery observations](https://www.reddit.com/r/leagueoflegends/comments/284hxm/some_mastery_tips_you_may_not_know/) and [2015 timer discussion](https://gaming.stackexchange.com/questions/229577/how-long-does-a-stack-of-the-spell-weaving-mastery-last) support the 5 second refresh, Expose self inclusion, and 2 second physical Bladed Armor bleed. These are secondary evidence, not a Riot server capture.
- [Legendary Guardian history](https://leagueoflegends.fandom.com/wiki/Legendary_Guardian) records the 3.15 range change900→700 and the later5.12 rank/value change; the latter is not imported here.
- [FeralPony statements archived November2013](https://www.surrenderat20.net/2013/11/red-post-collection-preseason-mastery.html) give Inspiration range900 with an explicit uncertainty qualifier in the original statement. The 900 boundary is therefore a documented historical estimate. Nearby-time accumulation/reset semantics lack a precise 4.20 server capture.
- [Scavenger history](https://leagueoflegends.fandom.com/wiki/Scavenger) records its4.5 range increase900→1100.
- [Runic Affinity history](https://leagueoflegends.fandom.com/wiki/Runic_Affinity) records the Season2014 exclusions; its Season2016 15% value/epic inclusion are not used.
- [Tenacious history](https://leagueoflegends.fandom.com/wiki/Tenacious) distinguishes the4.20 15% value from the5.12 10% change. Mixed-source multiplicative composition also has [contemporary academic documentation](https://www.math.cmu.edu/users/math/math/af1p/Teaching/OR2/Projects/P36/LeagueofLegends.pdf).
- [Wanderer history](https://leagueoflegends.fandom.com/wiki/Wanderer) distinguishes the4.20 5% bonus from the later flat20 bonus.

`DamageData` does not preserve the originating spell/script. Ability classification accepts SPELL/SPELLAOE/SPELLPERSIST and excludes PROC/REACTIVE/item damage/true damage. PERIODIC is ambiguous between ability DOT and item DOT; it is deliberately not guessed. Kit-specific damage classification remains a fidelity limit, including on-hit abilities. AOE magic classification similarly depends on the producer's damage-source tag.

Alchemist/Runic Affinity use explicit known buff identifiers rather than matching arbitrary names. Missing or inactive consumable/buff scripts cannot be certified by adding a name to a set. Modes other than Map11 classic, exact visual presentation, and the full prerequisite/tree point validation are separate work.

## Validation

`tools/SharedContentTests/MasteriesRemaining` is a standalone real-server probe. Its source uses `.cs.test` to avoid being pulled into the enclosing SharedContentTests project's default C# glob. Run the project with a content-resolved config, result JSON path and optional isolated UDP port. It captures script error logs and the engine hash; a zero exit code alone is not acceptance.

Final D2 validation: **76/76 checks passed**, zero captured script errors, engine SHA256 `8638D00D55E4093D20A09D181C25D92AFD23F20B0B490E755241038D7E0CE917`. Artifact: `work/league-sandbox/masteries-remaining/results-final.json`; port61211, seed420. Tests cover numeric positives, negative targets/sources, zero damage, multiple owners, expiration boundaries, coarse update bleed, changing resources/levels, death and respawn. Real TalentInventory activation confirms Guardian rank4 and Phasewalker clamped to1 after the two pinned content-rank corrections. The isolated executable was compiled directly with Roslyn against copied D2 dependencies, avoiding a common build or restore. Earlier failed fixture results remain preserved; DamageData probes were corrected to call the real mitigation overload. This is behavioral evidence, not full historical fidelity or full-match acceptance.


