using System.Numerics;
using GameServerCore.Enums;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;

namespace ChampionTests.Mid;

// Each named case starts a fresh real server world. Ready/Learn/fixture changes
// arrange state; request-handler casts and Game.Update execute all spell effects.
public static class VeigarCases
{
    private static bool Near(float actual, float expected, float tolerance = .1f) => Math.Abs(actual - expected) <= tolerance;
    private static void Finish(MidTestContext t, Spell spell)
    {
        for (int i = 0; i < 60 && spell.State == SpellState.STATE_CASTING; i++) t.Step(25);
    }
    private static bool Stunned(AttackableUnit target) => target.Status.HasFlag(StatusFlags.Stunned);
    private static Minion Minion(MidTestContext t, Vector2 position, float health = 30)
    {
        var unit = ApiFunctionManager.AddMinion(t.Actor, "SRU_OrderMinionMelee", "VeigarTestMinion", position, TeamId.TEAM_PURPLE);
        unit.Stats.HealthPoints.BaseValue = health;
        unit.Stats.CurrentHealth = health;
        unit.Stats.MagicResist.BaseValue = 0;
        unit.Stats.HealthRegeneration.BaseValue = 0;
        return unit;
    }

    public static void Run(MidTestContext t)
    {
        t.RunCase("veigar.q", () =>
        {
            var q = t.Learn(t.Actor, 0, 5);
            t.Actor.Stats.AbilityPower.FlatBonus = 100;
            var mana = t.Actor.Stats.CurrentMana;
            var hp = t.Target.Stats.CurrentHealth;
            t.Check("q_cast", t.Cast(t.Actor, 0, t.Target), q.SpellName);
            t.Check("q_cost80", Near(mana - t.Actor.Stats.CurrentMana, 80), new { mana, after = t.Actor.Stats.CurrentMana });
            Finish(t, q);
            t.Check("q_cd4", q.State == SpellState.STATE_COOLDOWN && Near(q.CurrentCooldown, 4, .05f), new { q.State, q.CurrentCooldown });
            t.Check("q_no_preimpact_damage", Near(t.Target.Stats.CurrentHealth, hp), t.Target.Stats.CurrentHealth);
            t.Step(1000);
            t.Check("q_target_damage320", Near(hp - t.Target.Stats.CurrentHealth, 320), hp - t.Target.Stats.CurrentHealth);
            t.Check("q_no_line_or_splash", Near(t.OtherTarget.Stats.CurrentHealth, 10000), t.OtherTarget.Stats.CurrentHealth);
            t.Check("q_cooldown_rejects", !t.Cast(t.Actor, 0, t.Target), q.CurrentCooldown);
            t.Step(3100);
            t.Check("q_cooldown_expires", q.State == SpellState.STATE_READY, q.CurrentCooldown);
            t.Check("q_second_cast", t.Cast(t.Actor, 0, t.Target), q.State);
            t.Step(1000);
            t.Check("q_second_hit_once", Near(hp - t.Target.Stats.CurrentHealth, 640), hp - t.Target.Stats.CurrentHealth);
        });

        t.RunCase("veigar.q_last_hits", () =>
        {
            var q = t.Learn(t.Actor, 0, 5);
            var minion = Minion(t, t.Actor.Position + new Vector2(250, 0));
            var ap = t.Actor.Stats.AbilityPower.Total;
            t.Check("q_minion_cast", t.Cast(t.Actor, 0, minion), minion.NetId);
            t.Step(1000);
            t.Check("q_minion_died", minion.IsDead, minion.Stats.CurrentHealth);
            t.Check("q_minion_permanent1", Near(t.Actor.Stats.AbilityPower.Total - ap, 1), t.Actor.Stats.AbilityPower.Total - ap);
            t.Step(5000);
            t.Check("q_bonus_persists", Near(t.Actor.Stats.AbilityPower.Total - ap, 1), t.Actor.Stats.AbilityPower.Total - ap);
            t.Target.Stats.CurrentHealth = 10;
            t.Check("q_champion_cast", t.Cast(t.Actor, 0, t.Target), q.State);
            t.Step(1000);
            t.Check("q_champion_died", t.Target.IsDead, t.Target.Stats.CurrentHealth);
            t.Check("q_champion_gives2plus_rank5", Near(t.Actor.Stats.AbilityPower.Total - ap, 8), t.Actor.Stats.AbilityPower.Total - ap);
            t.Check("q_twin_ap_isolated", Near(t.Twin.Stats.AbilityPower.Total, 0), t.Twin.Stats.AbilityPower.Total);
            var siege = ApiFunctionManager.AddMinion(t.Actor, "SRU_ChaosMinionSiege", "VeigarTestLargeMinion",
                t.Actor.Position + new Vector2(250, 0), TeamId.TEAM_PURPLE);
            siege.Stats.CurrentHealth = 1;
            t.Ready(t.Actor, 0);
            var beforeSiege = t.Actor.Stats.AbilityPower.Total;
            t.Check("q_large_minion_cast", t.Cast(t.Actor, 0, siege), siege.Model);
            t.Step(1000);
            t.Check("q_large_minion_gives2", siege.IsDead && Near(t.Actor.Stats.AbilityPower.Total - beforeSiege, 2), t.Actor.Stats.AbilityPower.Total - beforeSiege);
            var monster = ApiFunctionManager.AddMinion(t.Actor, "SRU_Blue", "VeigarTestLargeMonster",
                t.Actor.Position + new Vector2(250, 0), TeamId.TEAM_NEUTRAL);
            monster.Stats.CurrentHealth = 1;
            t.Ready(t.Actor, 0);
            var beforeMonster = t.Actor.Stats.AbilityPower.Total;
            t.Check("q_large_monster_cast", t.Cast(t.Actor, 0, monster), monster.Model);
            t.Step(1000);
            t.Check("q_large_monster_gives2", monster.IsDead && Near(t.Actor.Stats.AbilityPower.Total - beforeMonster, 2), t.Actor.Stats.AbilityPower.Total - beforeMonster);
        });

        t.RunCase("veigar.passive", () =>
        {
            t.Actor.Stats.ManaRegeneration.BaseValue = 10;
            t.Actor.Stats.CurrentMana = 5000;
            t.Step(25);
            t.Check("equilibrium_half_mana_50percent", Near(t.Actor.Stats.ManaRegeneration.Total, 15, .01f), t.Actor.Stats.ManaRegeneration.Total);
            var before = t.Actor.Stats.CurrentMana;
            t.Step(1000);
            t.Check("equilibrium_real_regeneration", t.Actor.Stats.CurrentMana - before > 14.9f && t.Actor.Stats.CurrentMana - before < 15.1f, t.Actor.Stats.CurrentMana - before);
            t.Actor.Stats.CurrentMana = 0;
            t.Step(25);
            t.Check("equilibrium_empty_nearly_double", Near(t.Actor.Stats.ManaRegeneration.Total, 20, .01f), t.Actor.Stats.ManaRegeneration.Total);
            t.Actor.Stats.CurrentMana = t.Actor.Stats.ManaPoints.Total;
            t.Step(25);
            t.Check("equilibrium_full_no_bonus", Near(t.Actor.Stats.ManaRegeneration.Total, 10, .01f), t.Actor.Stats.ManaRegeneration.Total);
            t.Check("equilibrium_twin_isolated", Near(t.Twin.Stats.ManaRegeneration.Total, 0), t.Twin.Stats.ManaRegeneration.Total);
            var w = t.Learn(t.Actor, 1);
            t.Target.Stats.CurrentHealth = 1;
            t.Check("kill_before_q_learned", t.Cast(t.Actor, 1, position: t.Target.Position), w.State);
            t.Step(1800);
            t.Check("unlearned_q_no_kill_bonus", t.Target.IsDead && Near(t.Actor.Stats.AbilityPower.Total, 0), t.Actor.Stats.AbilityPower.Total);
            t.Learn(t.Actor, 0, 3);
            t.Ready(t.Actor, 1);
            t.OtherTarget.Stats.CurrentHealth = 1;
            t.Check("w_kill_cast", t.Cast(t.Actor, 1, position: t.OtherTarget.Position), w.State);
            t.Step(1800);
            t.Check("any_champion_kill_grants_qrank3", t.OtherTarget.IsDead && Near(t.Actor.Stats.AbilityPower.Total, 3), t.Actor.Stats.AbilityPower.Total);
        });

        t.RunCase("veigar.w", () =>
        {
            var w = t.Learn(t.Actor, 1, 5);
            t.Actor.Stats.AbilityPower.FlatBonus = 100;
            var center = t.Target.Position;
            t.OtherTarget.SetPosition(center + new Vector2(200, 0));
            t.Twin.SetPosition(center + new Vector2(0, 150));
            var mana = t.Actor.Stats.CurrentMana;
            t.Check("w_cast", t.Cast(t.Actor, 1, position: center), w.State);
            t.Check("w_cost110", Near(mana - t.Actor.Stats.CurrentMana, 110), mana - t.Actor.Stats.CurrentMana);
            Finish(t, w);
            t.Check("w_cd10", Near(w.CurrentCooldown, 10, .05f), w.CurrentCooldown);
            t.Step(1100);
            t.Check("w_waits_before1200", Near(t.Target.Stats.CurrentHealth, 10000), t.Target.Stats.CurrentHealth);
            t.Step(150);
            t.Check("w_target420", Near(10000 - t.Target.Stats.CurrentHealth, 420), 10000 - t.Target.Stats.CurrentHealth);
            t.Check("w_aoe420", Near(10000 - t.OtherTarget.Stats.CurrentHealth, 420), 10000 - t.OtherTarget.Stats.CurrentHealth);
            t.Check("w_ally_immune", Near(t.Twin.Stats.CurrentHealth, 10000), t.Twin.Stats.CurrentHealth);
            t.Step(500);
            t.Check("w_hits_once", Near(10000 - t.Target.Stats.CurrentHealth, 420), 10000 - t.Target.Stats.CurrentHealth);
        });

        t.RunCase("veigar.w_movement", () =>
        {
            var w = t.Learn(t.Actor, 1);
            var center = t.Target.Position;
            t.OtherTarget.SetPosition(center + new Vector2(500, 0));
            t.Check("w_cast", t.Cast(t.Actor, 1, position: center), w.State);
            Finish(t, w);
            t.Target.SetPosition(center + new Vector2(400, 0));
            t.OtherTarget.SetPosition(center);
            t.Step(1300);
            t.Check("w_departed_target_misses", Near(t.Target.Stats.CurrentHealth, 10000), t.Target.Stats.CurrentHealth);
            t.Check("w_arriving_target_hit", Near(10000 - t.OtherTarget.Stats.CurrentHealth, 120), 10000 - t.OtherTarget.Stats.CurrentHealth);
        });

        t.RunCase("veigar.w_snapshot", () =>
        {
            var w = t.Learn(t.Actor, 1);
            t.Target.SetPosition(t.Actor.Position + new Vector2(300, 0));
            t.OtherTarget.SetPosition(t.Actor.Position + new Vector2(800, 0));
            t.Check("w_first_pending_cast", t.Cast(t.Actor, 1, position: t.Target.Position), w.State);
            Finish(t, w);
            t.Ready(t.Actor, 1);
            t.Learn(t.Actor, 1, 5);
            t.Check("w_second_pending_cast", t.Cast(t.Actor, 1, position: t.OtherTarget.Position), w.State);
            t.Step(2000);
            t.Check("w_first_center_and_rank_preserved", Near(10000 - t.Target.Stats.CurrentHealth, 120), 10000 - t.Target.Stats.CurrentHealth);
            t.Check("w_second_center_and_rank_preserved", Near(10000 - t.OtherTarget.Stats.CurrentHealth, 320), 10000 - t.OtherTarget.Stats.CurrentHealth);
        });

        t.RunCase("veigar.e", () =>
        {
            var e = t.Learn(t.Actor, 2);
            var center = t.Actor.Position + new Vector2(200, 0);
            t.Target.SetPosition(center + new Vector2(350, 0));
            t.OtherTarget.SetPosition(center);
            var mana = t.Actor.Stats.CurrentMana;
            t.Check("e_cast", t.Cast(t.Actor, 2, position: center), e.State);
            t.Check("e_cost80", Near(mana - t.Actor.Stats.CurrentMana, 80), mana - t.Actor.Stats.CurrentMana);
            Finish(t, e);
            t.Check("e_cd20", Near(e.CurrentCooldown, 20, .05f), e.CurrentCooldown);
            t.Check("e_border_stuns_immediately", Stunned(t.Target), t.Target.Status);
            t.Check("e_inside_not_stunned", !Stunned(t.OtherTarget), t.OtherTarget.Status);
            t.Step(1400);
            t.Check("e_stun_lasts_rank_duration", Stunned(t.Target), t.Target.Status);
            t.Step(150);
            t.Check("e_stun_expires", !Stunned(t.Target), t.Target.Status);
            t.Step(100);
            t.Check("e_same_cage_cannot_restun", !Stunned(t.Target), t.Target.Status);
            t.OtherTarget.SetPosition(center + new Vector2(350, 0));
            t.Step(25);
            t.Check("e_late_border_contact_stuns", Stunned(t.OtherTarget), t.OtherTarget.Status);
            t.Step(1450);
            t.Check("e_cage_no_damage", Near(t.Target.Stats.CurrentHealth, 10000), t.Target.Stats.CurrentHealth);
            t.Target.SetPosition(center);
            t.Step(25);
            t.Target.SetPosition(center + new Vector2(350, 0));
            t.Step(25);
            t.Check("e_expired_cage_inactive", !Stunned(t.Target), t.Target.Status);
            // Both dummies previously shared the perimeter point. Separate
            // them before the next cast so collision cannot push this target
            // away from the cage wall and invalidate the fixture.
            t.OtherTarget.SetPosition(center + new Vector2(0, -1000));
            t.Target.SetPosition(center + new Vector2(350, 0));
            t.Step(25);
            t.Check("e_recast_fixture_on_border", Near(Vector2.Distance(t.Target.Position, center), 350),
                new { t.Target.Position, center, distance = Vector2.Distance(t.Target.Position, center) });
            t.Ready(t.Actor, 2);
            t.Check("e_new_cast", t.Cast(t.Actor, 2, position: center), e.State);
            Finish(t, e);
            t.Check("e_new_cast_can_stun_same_target", Stunned(t.Target), t.Target.Status);
        });

        t.RunCase("veigar.e_overlap", () =>
        {
            var e = t.Learn(t.Actor, 2);
            var twinE = t.Learn(t.Twin, 2, 5);
            var center = t.Actor.Position;
            t.Target.SetPosition(center + new Vector2(350, 0));
            t.Twin.SetPosition(center + new Vector2(-100, 0));
            t.Check("e_first_cast", t.Cast(t.Actor, 2, position: center), e.State);
            Finish(t, e);
            t.Step(500);
            t.Check("e_other_owner_cast", t.Cast(t.Twin, 2, position: center), twinE.State);
            Finish(t, twinE);
            t.Step(1100);
            t.Check("e_shorter_expiry_preserves_longer", Stunned(t.Target), t.Target.Status);
            t.Step(1500);
            t.Check("e_all_overlapping_stuns_expire", !Stunned(t.Target), t.Target.Status);
        });

        t.RunCase("veigar.e_assist", () =>
        {
            var e = t.Learn(t.Actor, 2);
            t.Learn(t.Actor, 0, 3);
            t.Learn(t.Twin, 0);
            var center = t.Actor.Position;
            t.Target.SetPosition(center + new Vector2(350, 0));
            t.Twin.SetPosition(center + new Vector2(100, 100));
            t.Target.Stats.CurrentHealth = 10;
            t.Check("e_assist_cage_cast", t.Cast(t.Actor, 2, position: center), e.State);
            Finish(t, e);
            t.Check("e_assist_actual_cc", Stunned(t.Target), t.Target.Status);
            t.Check("e_assist_ally_kill_cast", t.Cast(t.Twin, 0, t.Target), t.Twin.Spells[0].State);
            t.Step(1000);
            t.Check("e_cc_only_assist_credited", t.Target.IsDead && t.Actor.ChampStats.Assists == 1 && t.Twin.ChampStats.Kills == 1,
                new { t.Target.IsDead, assists = t.Actor.ChampStats.Assists, kills = t.Twin.ChampStats.Kills });
            t.Check("e_assist_no_champion_kill_ap", Near(t.Actor.Stats.AbilityPower.Total, 0), t.Actor.Stats.AbilityPower.Total);
        });

        t.RunCase("veigar.r", () =>
        {
            var r = t.Learn(t.Actor, 3, 3);
            t.Actor.Stats.AbilityPower.FlatBonus = 100;
            t.Target.Stats.AbilityPower.FlatBonus = 200;
            var mana = t.Actor.Stats.CurrentMana;
            t.Check("r_cast", t.Cast(t.Actor, 3, t.Target), r.State);
            t.Check("r_cost225", Near(mana - t.Actor.Stats.CurrentMana, 225), mana - t.Actor.Stats.CurrentMana);
            Finish(t, r);
            t.Check("r_cd90", Near(r.CurrentCooldown, 90, .05f), r.CurrentCooldown);
            t.Step(1000);
            t.Check("r_enemy_ap_formula780", Near(10000 - t.Target.Stats.CurrentHealth, 780), 10000 - t.Target.Stats.CurrentHealth);
            t.Check("r_no_splash", Near(t.OtherTarget.Stats.CurrentHealth, 10000), t.OtherTarget.Stats.CurrentHealth);
            t.Ready(t.Actor, 3);
            t.Target.Stats.CurrentHealth = 2000;
            t.Check("r_second_cast", t.Cast(t.Actor, 3, t.Target), r.State);
            t.Step(1000);
            t.Check("r_no_missing_health_scaling", Near(2000 - t.Target.Stats.CurrentHealth, 780), 2000 - t.Target.Stats.CurrentHealth);
        });

        t.RunCase("veigar.missile_snapshot", () =>
        {
            var q = t.Learn(t.Actor, 0);
            t.Target.SetPosition(t.Actor.Position + new Vector2(600, 0));
            t.OtherTarget.SetPosition(t.Actor.Position + new Vector2(200, 0));
            t.Check("q_oldrank_cast", t.Cast(t.Actor, 0, t.Target), q.State);
            Finish(t, q);
            t.Learn(t.Actor, 0, 5);
            t.Ready(t.Actor, 0);
            t.Check("q_newrank_cast", t.Cast(t.Actor, 0, t.OtherTarget), q.State);
            t.Step(1000);
            t.Check("q_oldmissile_retains_rank1", Near(10000 - t.Target.Stats.CurrentHealth, 80), 10000 - t.Target.Stats.CurrentHealth);
            t.Check("q_newmissile_uses_rank5", Near(10000 - t.OtherTarget.Stats.CurrentHealth, 260), 10000 - t.OtherTarget.Stats.CurrentHealth);
        });

        t.RunCase("veigar.death", () =>
        {
            t.Learn(t.Actor, 0, 3);
            var w = t.Learn(t.Actor, 1);
            var minion = Minion(t, t.Actor.Position + new Vector2(200, 0));
            t.Check("q_stack_before_death_cast", t.Cast(t.Actor, 0, minion), minion.NetId);
            t.Step(1000);
            t.Check("q_stack_before_death_gained", minion.IsDead && Near(t.Actor.Stats.AbilityPower.Total, 1), t.Actor.Stats.AbilityPower.Total);
            t.Check("w_cast_before_death", t.Cast(t.Actor, 1, position: t.Target.Position), w.State);
            Finish(t, w);
            t.Actor.TakeDamage(t.Target, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_ATTACK, false);
            t.Check("caster_died", t.Actor.IsDead, t.Actor.Stats.CurrentHealth);
            t.Step(1300);
            t.Check("q_permanent_ap_survives_death", Near(t.Actor.Stats.AbilityPower.Total, 1), t.Actor.Stats.AbilityPower.Total);
            t.Check("w_launched_effect_survives_caster_death", Near(10000 - t.Target.Stats.CurrentHealth, 121), 10000 - t.Target.Stats.CurrentHealth);
            t.Check("dead_caster_rejects_new_cast", !t.Cast(t.Actor, 0, t.Target), t.Actor.IsDead);
        });

        t.RunCase("veigar.negative", () =>
        {
            var q = t.Actor.Spells[0];
            var mana = t.Actor.Stats.CurrentMana;
            t.Check("unlearned_q_rejected", !t.Cast(t.Actor, 0, t.Target), q.CastInfo.SpellLevel);
            t.Check("unlearned_no_cost", Near(t.Actor.Stats.CurrentMana, mana), t.Actor.Stats.CurrentMana);
            t.Learn(t.Actor, 0);
            t.Ready(t.Actor, 0);
            t.Twin.SetPosition(t.Actor.Position + new Vector2(100, 100));
            t.Check("friendly_q_rejected", !t.Cast(t.Actor, 0, t.Twin), t.Twin.Team);
            t.Check("friendly_q_no_cost", Near(t.Actor.Stats.CurrentMana, mana), t.Actor.Stats.CurrentMana);
            t.Ready(t.Actor, 0);
            t.Target.SetStatus(StatusFlags.Targetable, false);
            t.Check("untargetable_q_rejected", !t.Cast(t.Actor, 0, t.Target), t.Target.Status);
            t.Target.SetStatus(StatusFlags.Targetable, true);
            t.Ready(t.Actor, 0);
            t.Actor.Stats.CurrentMana = 0;
            t.Check("no_mana_q_rejected", !t.Cast(t.Actor, 0, t.Target), t.Actor.Stats.CurrentMana);
            t.Actor.Stats.CurrentMana = mana;
            t.Actor.SetStatus(StatusFlags.Silenced, true);
            t.Check("silenced_q_rejected", !t.Cast(t.Actor, 0, t.Target), t.Actor.Status);
            t.Actor.SetStatus(StatusFlags.Silenced, false);
            t.Ready(t.Actor, 0);
            t.Target.SetPosition(t.Actor.Position + new Vector2(1000, 0));
            t.Check("out_of_range_q_not_cast", !t.Cast(t.Actor, 0, t.Target), q.State);
            t.Check("out_of_range_no_cost", Near(t.Actor.Stats.CurrentMana, mana), t.Actor.Stats.CurrentMana);
            t.Ready(t.Actor, 0);
            var r = t.Learn(t.Actor, 3);
            var minion = Minion(t, t.Actor.Position + new Vector2(100, 0));
            t.Check("r_minion_rejected", !t.Cast(t.Actor, 3, minion), r.State);
            t.Check("invalid_r_no_cost", Near(t.Actor.Stats.CurrentMana, mana), t.Actor.Stats.CurrentMana);
        });
    }
}
