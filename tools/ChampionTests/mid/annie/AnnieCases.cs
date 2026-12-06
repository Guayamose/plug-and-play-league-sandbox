using System.Numerics;
using GameServerCore.Enums;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace ChampionTests.Mid;

public static class AnnieCases
{
    static bool Near(float a, float b, float tolerance = .08f) => Math.Abs(a - b) < tolerance;
    static int Stacks(Champion owner) => (int?)owner.CharScript.GetType().GetProperty("StackCount")?.GetValue(owner.CharScript) ?? -1;
    static void Charge(MidTestContext t, Champion owner)
    {
        t.Learn(owner, 2);
        for (int i = 0; i < 4 && Stacks(owner) != 4; i++)
        { t.Ready(owner, 2); t.Cast(owner, 2); t.Step(300); }
    }
    static void UntilPet(MidTestContext t)
    { for (int i = 0; i < 40 && t.Actor.GetPet() == null; i++) t.Step(25); }
    public static void Run(MidTestContext t)
    {
        t.RunCase("annie.q", () =>
        {
            t.Actor.Stats.AbilityPower.FlatBonus = 100;
            for (int rank = 1; rank <= 5; rank++)
            {
                t.Place(t.Target, new Vector2(7300, 7000));
                t.Learn(t.Actor, 0, rank); t.Ready(t.Actor, 0);
                var before = t.Target.Stats.CurrentHealth;
                var mana = t.Actor.Stats.CurrentMana;
                t.Cast(t.Actor, 0, t.Target); t.Step(800);
                t.Check("q_rank_" + rank, Near(before - t.Target.Stats.CurrentHealth, 45 + 35 * rank + 80),
                    new { damage = before - t.Target.Stats.CurrentHealth, expected = 45 + 35 * rank + 80 });
                t.Check("q_cost_" + rank, Near(mana - t.Actor.Stats.CurrentMana, 55 + 5 * rank),
                    new { paid = mana - t.Actor.Stats.CurrentMana, expected = 55 + 5 * rank });
            }
        });
        t.RunCase("annie.q_inflight", () =>
        {
            t.Learn(t.Actor, 2);
            for (int i = 0; i < 3; i++) { t.Ready(t.Actor, 2); t.Cast(t.Actor, 2); t.Step(300); }
            var q = t.Learn(t.Actor, 0);
            // Isolate a visible in-flight interval without relying on wall time.
            q.SpellData.MissileSpeed = 250;
            t.Place(t.Target, new Vector2(7600, 7000));
            t.Cast(t.Actor, 0, t.Target); t.Step(300);
            t.Check("q_does_not_stack_before_hit", Stacks(t.Actor) == 3, Stacks(t.Actor));
            t.Ready(t.Actor, 2); t.Cast(t.Actor, 2); t.Step(300);
            t.Check("e_readies_inflight_q", Stacks(t.Actor) == 4, Stacks(t.Actor));
            t.Step(2100);
            t.Check("q_uses_passive_at_hit", Stacks(t.Actor) == 0 && t.Target.Status.HasFlag(StatusFlags.Stunned),
                new { stacks = Stacks(t.Actor), status = t.Target.Status.ToString() });
        });
        t.RunCase("annie.q_refund", () =>
        {
            var spell = t.Learn(t.Actor, 0, 3);
            t.Actor.Stats.SpellCostReduction = .25f;
            t.Place(t.Target, new Vector2(7300, 7000), 1);
            var before = t.Actor.Stats.CurrentMana;
            t.Cast(t.Actor, 0, t.Target); t.Step(800);
            t.Check("last_hit_kills", t.Target.IsDead, new { t.Target.IsDead });
            t.Check("refund_actual_paid_mana", Near(before, t.Actor.Stats.CurrentMana), new { before, after = t.Actor.Stats.CurrentMana });
            t.Check("refund_half_cooldown", spell.CurrentCooldown > 1 && spell.CurrentCooldown < 2,
                new { cooldown = spell.CurrentCooldown, expected = "between 1 and 2 after travel" });
        });
        t.RunCase("annie.w", () =>
        {
            var start = t.Actor.Position;
            t.Actor.Stats.AbilityPower.FlatBonus = 100;
            t.Place(t.Target, start + new Vector2(-300, 1));
            t.Place(t.OtherTarget, start + new Vector2(300, 0));
            t.Place(t.Twin, start + new Vector2(-200, -1));
            t.Learn(t.Actor, 1, 5);
            var before = t.Target.Stats.CurrentHealth;
            var other = t.OtherTarget.Stats.CurrentHealth;
            var ally = t.Twin.Stats.CurrentHealth;
            t.Cast(t.Actor, 1, position: start + new Vector2(-400, -1)); t.Step(800);
            t.Check("cone_wrap_damage_once", Near(before - t.Target.Stats.CurrentHealth, 335), new { damage = before - t.Target.Stats.CurrentHealth });
            t.Check("behind_excluded", Near(other, t.OtherTarget.Stats.CurrentHealth), new { before = other, after = t.OtherTarget.Stats.CurrentHealth });
            t.Check("ally_excluded", Near(ally, t.Twin.Stats.CurrentHealth), new { before = ally, after = t.Twin.Stats.CurrentHealth });
        });
        t.RunCase("annie.e", () =>
        {
            for (int rank = 1; rank <= 5; rank++)
            {
                t.Actor.GetBuffWithName("MoltenShield")?.DeactivateBuff(); t.Step(25);
                t.Place(t.Actor, new Vector2(7000, 7000));
                t.Place(t.Target, new Vector2(7300, 7000));
                t.Actor.Stats.AbilityPower.FlatBonus = 100;
                t.Learn(t.Actor, 2, rank); t.Ready(t.Actor, 2);
                t.Cast(t.Actor, 2); t.Step(300);
                t.Check("e_resists_rank_" + rank, Near(t.Actor.Stats.Armor.Total, 10 + 10 * rank) && Near(t.Actor.Stats.MagicResist.Total, 10 + 10 * rank),
                    new { armor = t.Actor.Stats.Armor.Total, mr = t.Actor.Stats.MagicResist.Total });
                var hp = t.Target.Stats.CurrentHealth;
                // Real engine basic-attack impact, with spell damage checked separately.
                t.Target.AutoAttackHit(t.Actor, false);
                t.Check("e_reflect_rank_" + rank, Near(hp - t.Target.Stats.CurrentHealth, 30 + 10 * rank), new { reflected = hp - t.Target.Stats.CurrentHealth });
                hp = t.Target.Stats.CurrentHealth;
                t.Actor.TakeDamage(t.Target, 10, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
                t.Check("e_no_spell_reflect_rank_" + rank, Near(hp, t.Target.Stats.CurrentHealth), new { before = hp, after = t.Target.Stats.CurrentHealth });
                t.Step(5100);
                t.Check("e_expired_rank_" + rank, Near(t.Actor.Stats.Armor.Total, 0) && Near(t.Actor.Stats.MagicResist.Total, 0),
                    new { armor = t.Actor.Stats.Armor.Total, mr = t.Actor.Stats.MagicResist.Total });
                hp = t.Target.Stats.CurrentHealth;
                t.Target.AutoAttackHit(t.Actor, false);
                t.Check("e_listener_removed_rank_" + rank, Near(hp, t.Target.Stats.CurrentHealth), new { before = hp, after = t.Target.Stats.CurrentHealth });
            }
        });
        t.RunCase("annie.passive", () =>
        {
            t.Actor.Stats.Level = 1;
            t.Check("starts_empty", Stacks(t.Actor) == 0 && Stacks(t.Twin) == 0, new { actor = Stacks(t.Actor), twin = Stacks(t.Twin) });
            Charge(t, t.Actor);
            t.Check("four_casts_ready_isolated", Stacks(t.Actor) == 4 && Stacks(t.Twin) == 0, new { actor = Stacks(t.Actor), twin = Stacks(t.Twin) });
            t.Ready(t.Actor, 2); t.Cast(t.Actor, 2); t.Step(300);
            t.Check("e_does_not_consume_ready", Stacks(t.Actor) == 4, Stacks(t.Actor));
            t.Learn(t.Actor, 0); t.Cast(t.Actor, 0, t.Target); t.Step(700);
            var stun = t.Target.GetBuffWithName("AnniePyromaniaStun");
            t.Check("q_consumes_and_stuns", Stacks(t.Actor) == 0 && stun != null && Near(stun.Duration, 1.25f) && t.Target.Status.HasFlag(StatusFlags.Stunned),
                new { stacks = Stacks(t.Actor), duration = stun?.Duration, status = t.Target.Status.ToString() });
            // A second independent CC instance must survive expiration of the first.
            AddBuff("AnniePyromaniaStun", 3, 1, t.Actor.Spells[0], t.Target, t.Actor);
            t.Step(1500);
            t.Check("overlap_cc_preserved", t.Target.Status.HasFlag(StatusFlags.Stunned), t.Target.Status.ToString());
            t.Step(1600);
            t.Check("cc_expires", !t.Target.Status.HasFlag(StatusFlags.Stunned), t.Target.Status.ToString());
        });
        foreach (int rank in new[] { 1, 2, 3 })
        {
            int r = rank;
            t.RunCase("annie.r" + r, () =>
            {
                t.Learn(t.Actor, 3, r); t.Actor.Stats.AbilityPower.FlatBonus = 100;
                var hp = t.Target.Stats.CurrentHealth;
                t.Cast(t.Actor, 3, position: t.Target.Position); UntilPet(t);
                var pet = t.Actor.GetPet();
                t.Check("pet_created", pet != null, new { pet = pet?.Model });
                if (pet == null) return;
                pet.SetStatus(StatusFlags.CanAttack, false);
                pet.UpdateMoveOrder(OrderType.Stop, false); pet.StopMovement();
                t.Check("explosion_damage", Near(hp - t.Target.Stats.CurrentHealth, 50 + 125 * r + 80), new { damage = hp - t.Target.Stats.CurrentHealth });
                t.Check("pet_stats", Near(pet.Stats.HealthPoints.Total, 300 + 900 * r) && Near(pet.Stats.AttackDamage.Total, 55 + 25 * r)
                    && Near(pet.Stats.Armor.Total, 10 + 20 * r) && Near(pet.Stats.MagicResist.Total, 10 + 20 * r),
                    new { hp = pet.Stats.HealthPoints.Total, ad = pet.Stats.AttackDamage.Total, ar = pet.Stats.Armor.Total, mr = pet.Stats.MagicResist.Total });
                t.Check("guide_activated", t.Actor.Spells[3].SpellName == "InfernalGuardianGuide", t.Actor.Spells[3].SpellName);
                hp = t.Target.Stats.CurrentHealth;
                t.Step(1000);
                t.Check("aura_damage_per_second", Near(hp - t.Target.Stats.CurrentHealth, 55), new { damage = hp - t.Target.Stats.CurrentHealth });
                var mana = t.Actor.Stats.CurrentMana; var stacks = Stacks(t.Actor);
                t.Cast(t.Actor, 3, position: new Vector2(7100, 7300)); t.Step(300);
                t.Check("guide_no_mana_or_passive", Near(mana, t.Actor.Stats.CurrentMana) && stacks == Stacks(t.Actor),
                    new { manaBefore = mana, manaAfter = t.Actor.Stats.CurrentMana, stacksBefore = stacks, stacksAfter = Stacks(t.Actor) });
                t.Check("guide_move_order", pet.MoveOrder == OrderType.PetHardMove || pet.Waypoints.Count > 1, new { pet.MoveOrder, waypoints = pet.Waypoints.Count });
                // Prevent unrelated aura/attacks from killing fixture champions while time advances.
                t.Place(t.Target, new Vector2(11000, 11000)); t.Place(t.OtherTarget, new Vector2(11500, 11000));
                t.Step(44000);
                t.Check("pet_expires_and_restores_r", t.Actor.GetPet() == null && (pet.IsDead || pet.IsToRemove()) && t.Actor.Spells[3].SpellName == "InfernalGuardian",
                    new { ownerPet = t.Actor.GetPet()?.Model, pet.IsDead, removed = pet.IsToRemove(), spell = t.Actor.Spells[3].SpellName });
                var expectedCd = 120 - 20 * (r - 1) - 45;
                t.Check("r_cooldown_elapsed_while_guiding", Math.Abs(t.Actor.Spells[3].CurrentCooldown - expectedCd) < .6,
                    new { remaining = t.Actor.Spells[3].CurrentCooldown, expectedCd });
            });
        }
        t.RunCase("annie.r_owner_death", () =>
        {
            t.Learn(t.Actor, 3); t.Cast(t.Actor, 3, position: t.Target.Position); UntilPet(t);
            var pet = t.Actor.GetPet();
            t.Actor.TakeDamage(t.Target, float.MaxValue, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
            t.Step(100);
            t.Check("owner_dead", t.Actor.IsDead, t.Actor.IsDead);
            t.Check("old_tibbers_dies_with_owner", pet != null && (pet.IsDead || pet.IsToRemove()) && t.Actor.GetPet() == null,
                new { pet = pet?.Model, dead = pet?.IsDead, removed = pet?.IsToRemove() });
            t.Check("spell_restored_after_death", t.Actor.Spells[3].SpellName == "InfernalGuardian", t.Actor.Spells[3].SpellName);
        });
        t.RunCase("annie.e_refresh", () =>
        {
            t.Learn(t.Actor, 2, 3); t.Cast(t.Actor, 2); t.Step(1000);
            t.Ready(t.Actor, 2); t.Cast(t.Actor, 2); t.Step(300);
            t.Check("refresh_does_not_stack", Near(t.Actor.Stats.Armor.Total, 40) && Near(t.Actor.Stats.MagicResist.Total, 40),
                new { armor = t.Actor.Stats.Armor.Total, mr = t.Actor.Stats.MagicResist.Total });
            t.Step(4000);
            t.Check("refreshed_duration_still_active", Near(t.Actor.Stats.Armor.Total, 40), t.Actor.Stats.Armor.Total);
            t.Step(1200);
            t.Check("refreshed_duration_expires", Near(t.Actor.Stats.Armor.Total, 0), t.Actor.Stats.Armor.Total);
        });
        t.RunCase("annie.passive_aoe", () =>
        {
            t.Actor.Stats.Level = 6; Charge(t, t.Actor);
            t.Learn(t.Actor, 1); t.Cast(t.Actor, 1, position: t.Target.Position); t.Step(500);
            var first = t.Target.GetBuffWithName("AnniePyromaniaStun");
            var second = t.OtherTarget.GetBuffWithName("AnniePyromaniaStun");
            t.Check("w_stuns_all_targets_level6", first != null && second != null && Near(first.Duration, 1.5f) && Near(second.Duration, 1.5f),
                new { first = first?.Duration, second = second?.Duration });
            t.ClearTarget(t.Target); t.ClearTarget(t.OtherTarget);
            t.Actor.Stats.Level = 11; Charge(t, t.Actor);
            t.Learn(t.Actor, 3); t.Cast(t.Actor, 3, position: t.Target.Position); UntilPet(t);
            first = t.Target.GetBuffWithName("AnniePyromaniaStun");
            second = t.OtherTarget.GetBuffWithName("AnniePyromaniaStun");
            t.Check("r_stuns_all_targets_level11", first != null && second != null && Near(first.Duration, 1.75f) && Near(second.Duration, 1.75f),
                new { first = first?.Duration, second = second?.Duration });
        });
        t.RunCase("annie.r_pet_death", () =>
        {
            t.Learn(t.Actor, 3); t.Cast(t.Actor, 3, position: t.Target.Position); UntilPet(t);
            var pet = t.Actor.GetPet();
            t.Check("pet_created_before_kill", pet != null, pet?.Model ?? "missing");
            if (pet == null) return;
            t.Step(3000);
            pet.TakeDamage(t.Target, float.MaxValue, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
            t.Step(100);
            t.Check("pet_death_restores_r", t.Actor.GetPet() == null && t.Actor.Spells[3].SpellName == "InfernalGuardian",
                new { pet = t.Actor.GetPet()?.Model, spell = t.Actor.Spells[3].SpellName });
            t.Check("early_death_preserves_remaining_cd", Math.Abs(t.Actor.Spells[3].CurrentCooldown - 117) < .3f, t.Actor.Spells[3].CurrentCooldown);
            t.Check("pet_aura_removed", !pet.HasBuff("InfernalGuardianBurning") || pet.GetBuffWithName("InfernalGuardianBurning").Elapsed(), pet.IsDead);
        });
        t.RunCase("annie.negatives", () =>
        {
            t.Learn(t.Actor, 0); t.Learn(t.Actor, 1);
            var hp = t.Target.Stats.CurrentHealth;
            t.Actor.Stats.CurrentMana = 0;
            t.Cast(t.Actor, 0, t.Target); t.Step(800);
            t.Check("no_mana_no_effect", Near(hp, t.Target.Stats.CurrentHealth) && Stacks(t.Actor) == 0, new { hp = t.Target.Stats.CurrentHealth, stacks = Stacks(t.Actor) });
            t.Actor.Stats.CurrentMana = 10000;
            t.Place(t.Target, new Vector2(10000, 7000));
            t.Cast(t.Actor, 0, t.Target); t.Step(100);
            t.Check("out_of_range_no_immediate_effect", Near(hp, t.Target.Stats.CurrentHealth), t.Target.Stats.CurrentHealth);
            t.Ready(t.Actor, 0);
            t.Target.SetStatus(StatusFlags.Targetable, false);
            t.Place(t.Actor, new Vector2(9700, 7000));
            t.Cast(t.Actor, 0, t.Target); t.Step(1000);
            t.Check("untargetable_no_hit", Near(hp, t.Target.Stats.CurrentHealth), t.Target.Stats.CurrentHealth);
        });
    }
}
