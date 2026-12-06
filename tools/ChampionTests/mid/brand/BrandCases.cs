using System.Numerics;
using GameServerCore.Enums;
using LeagueSandbox.GameServer.API;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;

namespace ChampionTests.Mid;

public static class BrandCases
{
    public static void Run(MidTestContext t)
    {
        var a = t.Actor;
        var b = t.Target;
        var c = t.OtherTarget;
        var twin = t.Twin;
        var origin = new Vector2(7000, 7000);
        bool Near(float x, float y, float tolerance = 0.1f) => Math.Abs(x - y) <= tolerance;
        void Reset(float distance = 300)
        {
            t.Step(5000);
            foreach (var unit in new[] { a, b, c, twin }) t.ClearTarget(unit);
            t.Place(a, origin);
            t.Place(b, origin + new Vector2(distance, 0));
            t.Place(c, origin + new Vector2(1500, 1500));
            t.Place(twin, origin + new Vector2(2000, 2000));
            foreach (var owner in new[] { a, twin })
                for (var slot = 0; slot < 4; slot++) t.Learn(owner, slot);
            for (var slot = 0; slot < 4; slot++) { t.Ready(a, slot); t.Ready(twin, slot); }
        }
        t.RunCase("brand.q", () => {
        Reset();
        var initial = b.Stats.CurrentHealth;
        var mana = a.Stats.CurrentMana;
        var cast = t.Cast(a, 0, position: b.Position);
        t.Step(600);
        t.Check("brand.q.first_collision_damage_and_no_stun", cast && Near(initial - b.Stats.CurrentHealth, 80)
            && b.HasBuff("BrandAblaze") && !b.Status.HasFlag(StatusFlags.Stunned),
            new { cast, damage = initial - b.Stats.CurrentHealth, b.Status });
        t.Check("brand.q.mana_and_cooldown", Near(mana - a.Stats.CurrentMana, 50)
            && a.Spells[0].CurrentCooldown > 7 && a.Spells[0].CurrentCooldown <= 8,
            new { manaSpent = mana - a.Stats.CurrentMana, a.Spells[0].CurrentCooldown });
        var repeated = t.Cast(a, 0, position: b.Position);
        t.Check("brand.q.cooldown_blocks", !repeated && Near(mana - a.Stats.CurrentMana, 50), new { repeated });
        var burnStart = b.Stats.CurrentHealth;
        t.Step(4250);
        t.Check("brand.passive.eight_percent_magic_over_four_seconds", Near(burnStart - b.Stats.CurrentHealth, 800)
            && !b.HasBuff("BrandAblaze"), new { burn = burnStart - b.Stats.CurrentHealth });

        Reset();
        t.Place(c, origin + new Vector2(550, 0));
        initial = c.Stats.CurrentHealth;
        t.Cast(a, 0, position: c.Position);
        t.Step(700);
        t.Check("brand.q.blocked_by_first_enemy", Near(initial, c.Stats.CurrentHealth) && b.HasBuff("BrandAblaze"),
            new { fartherDamage = initial - c.Stats.CurrentHealth });

        Reset();
        t.Cast(a, 2, b);
        t.Step(300);
        t.Ready(a, 0);
        t.Cast(a, 0, position: b.Position);
        t.Step(600);
        t.Check("brand.q.ablaze_stuns_two_seconds", b.Status.HasFlag(StatusFlags.Stunned), new { b.Status });
        t.Step(2050);
        t.Check("brand.q.stun_expires", !b.Status.HasFlag(StatusFlags.Stunned), new { b.Status });
        });
        t.RunCase("brand.w", () => {
        Reset();
        var initial = b.Stats.CurrentHealth;
        t.Cast(a, 1, position: b.Position);
        t.Step(450);
        t.Check("brand.w.delayed", Near(initial, b.Stats.CurrentHealth), new { damage = initial - b.Stats.CurrentHealth });
        t.Step(500);
        t.Check("brand.w.single_delayed_circle_hit", Near(initial - b.Stats.CurrentHealth, 75), new { damage = initial - b.Stats.CurrentHealth });
        Reset();
        t.Cast(a, 2, b);
        t.Step(300);
        initial = b.Stats.CurrentHealth;
        t.Cast(a, 1, position: b.Position);
        t.Step(800);
        // The E burn has not reached its first second until 1.25 s after E's request.
        t.Check("brand.w.ablaze_bonus_twenty_five_percent", Near(initial - b.Stats.CurrentHealth, 93.75f),
            new { damage = initial - b.Stats.CurrentHealth });
        });
        t.RunCase("brand.e", () => {
        Reset();
        t.Place(c, b.Position + new Vector2(0, 330));
        var initial = c.Stats.CurrentHealth;
        t.Cast(a, 2, b);
        t.Step(800);
        t.Check("brand.e.no_spread_without_prior_blaze", Near(initial, c.Stats.CurrentHealth), new { damage = initial - c.Stats.CurrentHealth });
        t.Ready(a, 2);
        t.Cast(a, 2, b);
        t.Step(800);
        t.Check("brand.e.spread_hits_nearby_once", Near(initial - c.Stats.CurrentHealth, 70) && c.HasBuff("BrandAblaze"),
            new { damage = initial - c.Stats.CurrentHealth });
        });
        t.RunCase("brand.r", () => {
        Reset();
        var initial = b.Stats.CurrentHealth;
        t.Cast(a, 3, b);
        t.Step(900);
        t.Check("brand.r.empty_bounce_set_stops_safely", Near(initial - b.Stats.CurrentHealth, 150),
            new { damage = initial - b.Stats.CurrentHealth });

        Reset();
        t.Place(c, b.Position + new Vector2(300, 0));
        var hits = new List<DamageData>();
        ApiEventManager.OnTakeDamage.AddListener(hits, b, damage => {
            if (damage.DamageSource == DamageSource.DAMAGE_SOURCE_SPELLAOE) hits.Add(damage);
        });
        ApiEventManager.OnTakeDamage.AddListener(hits, c, damage => {
            if (damage.DamageSource == DamageSource.DAMAGE_SOURCE_SPELLAOE) hits.Add(damage);
        });
        initial = b.Stats.CurrentHealth + c.Stats.CurrentHealth;
        t.Cast(a, 3, b);
        t.Step(2300);
        var directPlusBurn = initial - b.Stats.CurrentHealth - c.Stats.CurrentHealth;
        t.Check("brand.r.five_total_impacts_no_infinite_chain", hits.Count == 5 && Near(hits.Sum(x => x.Damage), 750)
            && hits.Count(x => x.Target == b) == 3 && hits.Count(x => x.Target == c) == 2,
            new { count = hits.Count, directDamage = hits.Sum(x => x.Damage), directPlusBurn });
        t.ClearTarget(b); t.ClearTarget(c);
        var stoppedHealth = b.Stats.CurrentHealth + c.Stats.CurrentHealth;
        t.Step(1000);
        t.Check("brand.r.chain_finished", Near(stoppedHealth, b.Stats.CurrentHealth + c.Stats.CurrentHealth),
            new { extraDamage = stoppedHealth - b.Stats.CurrentHealth - c.Stats.CurrentHealth });
        ApiEventManager.RemoveAllListenersForOwner(hits);
        });
        t.RunCase("brand.passive.instances", () => {
        Reset();
        t.Place(twin, origin + new Vector2(0, 400));
        t.Cast(a, 2, b);
        t.Step(300);
        t.Cast(twin, 2, b);
        t.Step(300);
        var casterCount = b.GetBuffsWithName("BrandAblaze").Select(x => x.SourceUnit.NetId).Distinct().Count();
        t.Check("brand.passive.two_casters_independent", casterCount == 2, new { casterCount });
        var beforeBurn = b.Stats.CurrentHealth;
        t.Step(1000);
        t.Check("brand.passive.both_casters_tick", Near(beforeBurn - b.Stats.CurrentHealth, 400),
            new { damage = beforeBurn - b.Stats.CurrentHealth });
        });
        t.RunCase("brand.passive.magic", () => {
        Reset();
        b.Stats.MagicResist.BaseValue = 100;
        var ticks = new List<DamageData>();
        ApiEventManager.OnTakeDamage.AddListener(ticks, b, damage => {
            if (damage.DamageSource == DamageSource.DAMAGE_SOURCE_PERIODIC) ticks.Add(damage);
        });
        t.Cast(a, 2, b);
        t.Step(4500);
        t.Check("brand.passive.magic_mitigated_four_ticks", ticks.Count == 4
            && ticks.All(x => x.DamageType == DamageType.DAMAGE_TYPE_MAGICAL && Near(x.Damage, 200) && Near(x.PostMitigationDamage, 100)),
            new { count = ticks.Count, raw = ticks.Sum(x => x.Damage), mitigated = ticks.Sum(x => x.PostMitigationDamage) });
        ApiEventManager.RemoveAllListenersForOwner(ticks);
        });
        t.RunCase("brand.passive.refresh", () => {
        Reset();
        var ticks = new List<DamageData>();
        ApiEventManager.OnTakeDamage.AddListener(ticks, b, damage => { if (damage.DamageSource == DamageSource.DAMAGE_SOURCE_PERIODIC) ticks.Add(damage); });
        t.Cast(a, 2, b);
        t.Step(800);
        t.Ready(a, 2);
        t.Cast(a, 2, b);
        t.Step(500);
        t.Check("brand.passive.refresh_preserves_tick_cadence_and_single_source", ticks.Count == 1
            && b.GetBuffsWithName("BrandAblaze").Count == 1,
            new { count = ticks.Count, instances = b.GetBuffsWithName("BrandAblaze").Count });
        t.Step(4000);
        t.Check("brand.passive.refresh_expires_without_stacking", ticks.Count == 4 && !b.HasBuff("BrandAblaze"),
            new { count = ticks.Count, damage = ticks.Sum(x => x.Damage) });
        ApiEventManager.RemoveAllListenersForOwner(ticks);
        });
        t.RunCase("brand.r.instances", () => {
        Reset();
        t.Place(twin, a.Position + new Vector2(0, 350));
        t.Place(c, b.Position + new Vector2(300, 0));
        t.Learn(a, 3, 3); t.Learn(twin, 3, 2);
        a.Stats.AbilityPower.BaseValue = 100;
        twin.Stats.AbilityPower.BaseValue = 200;
        var hits = new List<DamageData>();
        ApiEventManager.OnTakeDamage.AddListener(hits, b, damage => { if (damage.DamageSource == DamageSource.DAMAGE_SOURCE_SPELLAOE) hits.Add(damage); });
        ApiEventManager.OnTakeDamage.AddListener(hits, c, damage => { if (damage.DamageSource == DamageSource.DAMAGE_SOURCE_SPELLAOE) hits.Add(damage); });
        t.Cast(a, 3, b); t.Cast(twin, 3, b);
        t.Step(3000);
        t.Check("brand.r.independent_chains_rank_and_ap", hits.Count(x => x.Attacker == a) == 5
            && hits.Count(x => x.Attacker == twin) == 5
            && hits.Where(x => x.Attacker == a).All(x => Near(x.Damage, 400))
            && hits.Where(x => x.Attacker == twin).All(x => Near(x.Damage, 350)),
            new { count = hits.Count, first = hits.Where(x => x.Attacker == a).Select(x => x.Damage), second = hits.Where(x => x.Attacker == twin).Select(x => x.Damage) });
        ApiEventManager.RemoveAllListenersForOwner(hits);
        });
        t.RunCase("brand.r.casterdeath", () => {
        Reset();
        // Preserve legitimate team vision after the caster dies. Otherwise
        // the visible-target bounce rule, rather than death, ends the chain.
        t.Place(twin, a.Position + new Vector2(0, 350));
        t.Place(c, b.Position + new Vector2(300, 0));
        var hits = new List<DamageData>();
        ApiEventManager.OnTakeDamage.AddListener(hits, b, damage => { if (damage.DamageSource == DamageSource.DAMAGE_SOURCE_SPELLAOE) hits.Add(damage); });
        ApiEventManager.OnTakeDamage.AddListener(hits, c, damage => { if (damage.DamageSource == DamageSource.DAMAGE_SOURCE_SPELLAOE) hits.Add(damage); });
        t.Cast(a, 3, b);
        t.Step(300);
        a.TakeDamage(b, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
        t.Step(25);
        t.Check("brand.r.casterdeath_targets_visible", b.IsVisibleByTeam(a.Team) && c.IsVisibleByTeam(a.Team),
            new { firstVisible = b.IsVisibleByTeam(a.Team), secondVisible = c.IsVisibleByTeam(a.Team) });
        t.Step(2500);
        t.Check("brand.r.persists_after_caster_death", a.IsDead && hits.Count == 5,
            new { a.IsDead, count = hits.Count });
        ApiEventManager.RemoveAllListenersForOwner(hits);
        });
        t.RunCase("brand.r.overlap", () => {
        Reset();
        t.Place(c, b.Position + new Vector2(300, 0));
        var hits = new List<DamageData>();
        ApiEventManager.OnTakeDamage.AddListener(hits, b, damage => { if (damage.DamageSource == DamageSource.DAMAGE_SOURCE_SPELLAOE) hits.Add(damage); });
        ApiEventManager.OnTakeDamage.AddListener(hits, c, damage => { if (damage.DamageSource == DamageSource.DAMAGE_SOURCE_SPELLAOE) hits.Add(damage); });
        t.Cast(a, 3, b);
        t.Step(300);
        t.Ready(a, 3);
        t.Learn(a, 3, 3);
        a.Stats.AbilityPower.BaseValue = 100;
        t.Cast(a, 3, b);
        t.Step(3000);
        t.Check("brand.r.same_caster_overlapping_chains_snapshot", hits.Count == 10
            && hits.Count(x => Near(x.Damage, 150)) == 5 && hits.Count(x => Near(x.Damage, 400)) == 5,
            new { count = hits.Count, damage = hits.Select(x => x.Damage) });
        ApiEventManager.RemoveAllListenersForOwner(hits);
        });
        t.RunCase("brand.r.priority", () => {
        Reset();
        var minion = new Minion(t.Game, null, b.Position + new Vector2(0, 300), "Blue_Minion_Wizard", "brand_priority_fixture",
            team: TeamId.TEAM_NEUTRAL);
        minion.PauseAI(true);
        minion.Stats.HealthPoints.BaseValue = 10000;
        minion.Stats.CurrentHealth = 10000;
        t.Game.ObjectManager.AddObject(minion);
        t.Place(c, b.Position + new Vector2(300, 0));
        t.Cast(a, 2, b);
        t.Step(300);
        var direct = new List<DamageData>();
        foreach (var unit in new LeagueSandbox.GameServer.GameObjects.AttackableUnits.AttackableUnit[] { b, c, minion })
            ApiEventManager.OnTakeDamage.AddListener(direct, unit, damage => { if (damage.DamageSource == DamageSource.DAMAGE_SOURCE_SPELLAOE) direct.Add(damage); });
        t.Cast(a, 3, b);
        t.Step(3000);
        t.Check("brand.r.ablaze_prefers_champion_next", direct.Count >= 2 && direct[0].Target == b && direct[1].Target == c,
            new { targets = direct.Select(x => x.Target.NetId), champion = c.NetId, minion = minion.NetId });
        ApiEventManager.RemoveAllListenersForOwner(direct);
        });
        t.RunCase("brand.negatives", () => {
        Reset();
        var mana = a.Stats.CurrentMana;
        a.Stats.CurrentMana = 0;
        t.Check("brand.negative.no_mana", !t.Cast(a, 2, b) && a.Stats.CurrentMana == 0, new { a.Stats.CurrentMana });
        a.Stats.CurrentMana = mana;
        t.Check("brand.negative.friendly_target", !t.Cast(a, 2, twin), new { a.Stats.CurrentMana });
        t.Place(b, origin + new Vector2(1500, 0));
        var farHealth = b.Stats.CurrentHealth;
        t.Cast(a, 2, b);
        t.Step(300);
        t.Check("brand.negative.out_of_range_no_damage_or_cost", Near(farHealth, b.Stats.CurrentHealth)
            && Near(mana, a.Stats.CurrentMana), new { b.Stats.CurrentHealth, a.Stats.CurrentMana });
        t.Ready(a, 2);
        t.Place(b, origin + new Vector2(300, 0));
        a.Spells[2].SetLevel(0);
        var unlearned = t.Cast(a, 2, b);
        t.Step(300);
        t.Check("brand.negative.unlearned", !unlearned && Near(mana, a.Stats.CurrentMana)
            && Near(b.Stats.CurrentHealth, 10000), new { unlearned, a.Stats.CurrentMana, b.Stats.CurrentHealth });
        t.Learn(a, 2);
        t.Ready(a, 2);
        a.TakeDamage(b, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
        var deadCast = t.Cast(a, 2, b);
        t.Step(300);
        t.Check("brand.negative.dead_caster", a.IsDead && !deadCast && Near(b.Stats.CurrentHealth, 10000),
            new { a.IsDead, deadCast, b.Stats.CurrentHealth });
        });
        t.RunCase("brand.formulas", () => {
        for (var slot = 0; slot < 4; slot++)
        for (var rank = 1; rank <= (slot == 3 ? 3 : 5); rank++)
        {
            Reset();
            t.Learn(a, slot, rank);
            a.Stats.AbilityPower.BaseValue = 100;
            var hits = new List<DamageData>();
            ApiEventManager.OnTakeDamage.AddListener(hits, b, damage => {
                if (damage.DamageSource != DamageSource.DAMAGE_SOURCE_PERIODIC) hits.Add(damage);
            });
            var mana = a.Stats.CurrentMana;
            var cast = t.Cast(a, slot, slot is 2 or 3 ? b : null, b.Position);
            t.Step(950);
            var expected = slot switch { 0 => 40 + 40 * rank + 65, 1 => 30 + 45 * rank + 60,
                2 => 35 + 35 * rank + 55, _ => 50 + 100 * rank + 50 };
            var cost = slot switch { 0 => 50, 1 or 2 => 65 + 5 * rank, _ => 100 };
            var cooldown = slot switch { 0 => 8.5f - .5f * rank, 1 => 10, 2 => 13 - rank, _ => 120 - 15 * rank };
            t.Check($"brand.formulas.slot{slot}.rank{rank}", cast && hits.Count == 1
                && Near(hits[0].Damage, expected) && Near(mana - a.Stats.CurrentMana, cost)
                && Near(a.Spells[(short)slot].GetCooldown(), cooldown),
                new { cast, count = hits.Count, damage = hits.Select(x => x.Damage), expected, cost,
                    manaSpent = mana - a.Stats.CurrentMana, cooldown = a.Spells[(short)slot].GetCooldown() });
            ApiEventManager.RemoveAllListenersForOwner(hits);
        }
        });
        t.RunCase("brand.passive.death", () => {
        Reset();
        t.Cast(a, 2, b);
        t.Step(300);
        b.TakeDamage(a, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
        t.Step(4500);
        t.Check("brand.passive.death_cleanup", b.IsDead && !b.HasBuff("BrandAblaze"), new { b.IsDead, b.Stats.CurrentHealth });
        });
    }
}
