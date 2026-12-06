using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
using static LeagueSandbox.GameServer.API.ApiMapFunctionManager;

namespace Talents
{
    // Data Dragon 4.20.1 is the rank/value authority; additional timing/range
    // references and limitations are recorded in docs/MASTERIES_4_20.md.
    internal static class Mastery420
    {
        public static float Now() => GameTime();
        public static bool Landed(DamageData d) => d.Attacker != null && d.Target != null && d.HealthDamage + d.AbsorbedDamage > 0 && d.Attacker.Team != d.Target.Team &&
            (d.DamageResultType == DamageResultType.RESULT_NORMAL || d.DamageResultType == DamageResultType.RESULT_CRITICAL);
        public static bool Spell(DamageData d) => !d.IsAutoAttack && d.DamageType != DamageType.DAMAGE_TYPE_TRUE &&
            (d.DamageSource == DamageSource.DAMAGE_SOURCE_SPELL || d.DamageSource == DamageSource.DAMAGE_SOURCE_SPELLAOE || d.DamageSource == DamageSource.DAMAGE_SOURCE_SPELLPERSIST);
        public static bool Near(AttackableUnit a, AttackableUnit b, float range) => Vector2.DistanceSquared(a.Position, b.Position) <= range * range;
        public static bool Impaired(AttackableUnit unit) => unit.IsAirborne || unit.GetBuffs().Any(b => !b.Elapsed() && (new[] {
            BuffType.SLOW, BuffType.SNARE, BuffType.TAUNT, BuffType.STUN, BuffType.FEAR, BuffType.FLEE,
            BuffType.CHARM, BuffType.SUPPRESSION, BuffType.KNOCKUP, BuffType.KNOCKBACK, BuffType.SLEEP }.Contains(b.BuffType) || (b.BuffScript.StatsModifier?.MoveSpeed.PercentBonus ?? 0) < 0));
    }

    public class Talent_4121 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            ApiEventManager.OnDealDamage.AddListener(this, owner, d =>
            {
                if (!Mastery420.Landed(d) || !Mastery420.Spell(d)) return;
                AddBuff("ExposeWeakness420", 3, 1, null, d.Target, owner);
            });
        }
    }

    public abstract class Weaving420 : ITalentScript
    {
        protected abstract bool Trigger(DamageData d);
        protected abstract bool Empower(DamageData d);
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            int stacks = 0; float expires = 0;
            ApiEventManager.OnDealDamage.AddListener(this, owner, d =>
            {
                if (!Mastery420.Landed(d) || !(d.Target is Champion) || !Trigger(d)) return;
                if (Mastery420.Now() >= expires) stacks = 0;
                stacks = Math.Min(3, stacks + 1); expires = Mastery420.Now() + 5000;
            });
            ApiEventManager.OnPreDealDamage.AddListener(this, owner, d =>
            {
                if (Mastery420.Now() < expires && d.Target.Team != owner.Team && d.DamageType != DamageType.DAMAGE_TYPE_TRUE && Empower(d)) d.Damage *= 1 + .01f * stacks;
            });
            ApiEventManager.OnDeath.AddListener(this, owner, _ => { stacks = 0; expires = 0; });
        }
    }
    public class Talent_4131 : Weaving420 { protected override bool Trigger(DamageData d) => d.IsAutoAttack; protected override bool Empower(DamageData d) => Mastery420.Spell(d); }
    public class Talent_4141 : Weaving420 { protected override bool Trigger(DamageData d) => Mastery420.Spell(d); protected override bool Empower(DamageData d) => d.IsAutoAttack; }

    public class Talent_4144 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            void Reward(DeathData d) { if (owner.IsDead || !(d.Unit is Champion)) return; owner.TakeHeal(owner, Math.Max(0, owner.Stats.HealthPoints.Total - owner.Stats.CurrentHealth) * .05f); owner.Stats.CurrentMana += Math.Max(0, owner.Stats.ManaPoints.Total - owner.Stats.CurrentMana) * .05f; }
            ApiEventManager.OnKill.AddListener(this, owner, Reward); ApiEventManager.OnAssist.AddListener(this, owner, Reward);
        }
    }
    public class Talent_4214 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank) => ApiEventManager.OnPreTakeDamage.AddListener(this, owner, d =>
        { if (d.Attacker is Monster && d.Attacker.Team == TeamId.TEAM_NEUTRAL && d.DamageType != DamageType.DAMAGE_TYPE_TRUE) d.PostMitigationDamage = Math.Max(0, d.PostMitigationDamage - rank); });
    }
    public class Talent_4224 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            var bleeds = new Dictionary<AttackableUnit, (float next, float end)>();
            void Tick()
            {
                foreach (var monster in bleeds.Keys.ToArray())
                {
                    var state = bleeds[monster];
                    if (owner.IsDead || monster.IsDead) { bleeds.Remove(monster); continue; }
                    while (state.next <= Math.Min(Mastery420.Now(), state.end))
                    {
                        monster.TakeDamage(owner, monster.Stats.CurrentHealth * .01f, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_REACTIVE, false);
                        state.next += 1000;
                    }
                    if (Mastery420.Now() >= state.end) bleeds.Remove(monster); else bleeds[monster] = state;
                }
            }
            ApiEventManager.OnTakeDamage.AddListener(this, owner, d =>
            {
                if (!Mastery420.Landed(d) || !d.IsAutoAttack || !(d.Attacker is Monster) || d.Attacker.Team != TeamId.TEAM_NEUTRAL) return;
                Tick(); var monster = d.Attacker;
                var next = bleeds.TryGetValue(monster, out var previous) ? previous.next : Mastery420.Now() + 1000;
                bleeds[monster] = (next, Mastery420.Now() + 2000);
            });
            ApiEventManager.OnUpdateStats.AddListener(this, owner, (_, _) => Tick());
            ApiEventManager.OnDeath.AddListener(this, owner, _ => bleeds.Clear());
        }
    }
    public class Talent_4231 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank) => ApiEventManager.OnPreTakeDamage.AddListener(this, owner, d =>
        { if (d.Attacker.Team != owner.Team && Mastery420.Impaired(d.Attacker) && d.DamageType != DamageType.DAMAGE_TYPE_TRUE) d.PostMitigationDamage *= .97f; });
    }
    public class Talent_4241 : BonusStatMastery
    {
        protected override void Configure(ObjAIBase owner, StatsModifier modifier, byte rank) => modifier.HealthRegeneration.FlatBonus = Math.Max(0, owner.Stats.HealthPoints.Total - owner.Stats.CurrentHealth) * new[] { .0035f, .00675f, .01f }[rank - 1] / 5;
    }
    public class Talent_4243 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank) => ApiEventManager.OnPreTakeDamage.AddListener(this, owner, d =>
        { if (d.IsAutoAttack && d.DamageResultType == DamageResultType.RESULT_CRITICAL && d.DamageType != DamageType.DAMAGE_TYPE_TRUE) d.PostMitigationDamage *= .9f; });
    }
    public class Talent_4244 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank) => ApiEventManager.OnPreTakeDamage.AddListener(this, owner, d =>
        { if (d.DamageType == DamageType.DAMAGE_TYPE_MAGICAL && d.DamageSource == DamageSource.DAMAGE_SOURCE_SPELLAOE) d.PostMitigationDamage *= .96f; });
    }
    public class Talent_4252 : BonusStatMastery
    {
        protected override void Configure(ObjAIBase owner, StatsModifier modifier, byte rank)
        {
            var count = owner.IsDead ? 0 : GetAllChampions().Count(c => c.Team != owner.Team && !c.IsDead && c.IsVisibleByTeam(owner.Team) && Mastery420.Near(owner, c, 700));
            modifier.Armor.FlatBonus = count * rank; modifier.MagicResist.FlatBonus = count * rank * .5f;
        }
    }
    public class Talent_4251 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank) => owner.AddStatModifier(new StatsModifier { LowHealthSelfHealingBonus = .1f });
    }
    public class Talent_4311 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank) => owner.AddStatModifier(new StatsModifier { RecallChannelReduction = 1 });
    }
    public class Talent_4314 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank) => owner.AddStatModifier(new StatsModifier { TrinketCastRangeBonus = .15f });
    }
    public class Talent_4322 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank) => owner.AddStatModifier(new StatsModifier { SummonerCooldownReduction = new[] { .04f, .07f, .1f }[rank - 1] });
    }
    public class Talent_4353 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            var m = new StatsModifier { ItemCooldownReduction = new[] { .04f, .07f, .1f }[rank - 1] };
            m.CooldownReduction.FlatBonus = new[] { .02f, .035f, .05f }[rank - 1]; owner.AddStatModifier(m);
        }
    }
    public class Talent_4253 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            DamageShield shield = null;
            void Refresh() { if (shield != null) owner.RemoveShield(shield); shield = owner.AddShield(50, float.MaxValue); }
            Refresh(); ApiEventManager.OnResurrect.AddListener(this, owner, _ => Refresh());
        }
    }
    public class Talent_4262 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank) => owner.AddStatModifier(new StatsModifier { CrowdControlDurationReduction = .15f });
    }
    public class Talent_4323 : BonusStatMastery
    {
        protected override void Configure(ObjAIBase owner, StatsModifier modifier, byte rank) => modifier.HealthRegeneration.FlatBonus = owner.Stats.ManaPoints.Total / 1500f;
    }
    public class Talent_4324 : ITalentScript
    {
        private static readonly HashSet<string> Consumables = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "RegenerationPotion", "ManaPotion420", "BiscuitRejuvenation420", "ItemCrystalFlask", "FlaskOfCrystalWater", "ElixirOfIron", "ElixirOfSorcery", "ElixirOfWrath", "ElixirOfRuin" };
        public void OnActivate(ObjAIBase owner, byte rank) => ApiEventManager.OnAllowAddBuff.AddListener(this, owner, (target, source, b) => { if (b.Duration > 0 && Consumables.Contains(b.Name)) b.ResetTimeElapsed(b.Duration * 1.1f); return true; });
    }
    public class Talent_4332 : ITalentScript
    {
        private static readonly HashSet<string> NeutralBuffs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CrestoftheAncientGolem", "BlessingoftheLizardElder", "CrestOfInsight", "CrestOfCinders", "CrestOfCrushingWrath", "SpeedShrine", "StormShield", "MarkOfTheConqueror" };
        public void OnActivate(ObjAIBase owner, byte rank) => ApiEventManager.OnAllowAddBuff.AddListener(this, owner, (target, source, b) => { if (b.Duration > 0 && NeutralBuffs.Contains(b.Name)) b.ResetTimeElapsed(b.Duration * 1.2f); return true; });
    }
    public class Talent_4334 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank) => owner.AddStatModifier(new StatsModifier { HealthPotionUpgradeItemId = 2010 });
    }
    public class Talent_4341 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            var bound = new HashSet<Champion>();
            void Bind() { foreach (var ally in GetAllChampions().Where(c => c != owner && c.Team == owner.Team)) if (bound.Add(ally)) ApiEventManager.OnKillUnit.AddListener(this, ally, d =>
            { if (!owner.IsDead && d.Unit is Minion minion && minion.IsLaneMinion && minion.Team != owner.Team && Mastery420.Near(owner, minion, 1100)) owner.Stats.Gold += 1; }); }
            Bind(); ApiEventManager.OnUpdateStats.AddListener(this, owner, (_, _) => Bind());
        }
    }
    public class Talent_4344 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            var previous = Mastery420.Now(); float eligible = 0;
            ApiEventManager.OnUpdateStats.AddListener(this, owner, (_, _) =>
            {
                var now = Mastery420.Now(); var delta = Math.Max(0, now - previous); previous = now;
                if (owner.IsDead || !(owner is Champion champion) || !GetAllChampions().Any(c => c != owner && c.Team == owner.Team && !c.IsDead && c.Stats.Level > owner.Stats.Level && Mastery420.Near(owner, c, 900))) { eligible = 0; return; }
                eligible += delta; while (eligible >= 10000) { eligible -= 10000; champion.AddExperience(5 * rank); }
            });
        }
    }
    public class Talent_4352 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            var last = new Dictionary<AttackableUnit, float>();
            ApiEventManager.OnDealDamage.AddListener(this, owner, d =>
            {
                if (owner.IsMelee || !d.IsAutoAttack || !(d.Target is Champion) || !Mastery420.Landed(d)) return;
                if (last.TryGetValue(d.Target, out var time) && Mastery420.Now() < time + 5000) return;
                last[d.Target] = Mastery420.Now(); owner.Stats.Gold += 3;
            });
            void Reward(DeathData d) { if (owner.IsMelee && d.Unit is Champion) owner.Stats.Gold += 15; }
            ApiEventManager.OnKill.AddListener(this, owner, Reward); ApiEventManager.OnAssist.AddListener(this, owner, Reward);
        }
    }
    public class Talent_4362 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            var modifier = new StatsModifier { MultiplicativeSpeedBonus = .05f }; bool active = false; float combatUntil = 0;
            void Refresh() { var desired = !owner.IsDead && Mastery420.Now() >= combatUntil; if (desired == active) return; if (desired) owner.AddStatModifier(modifier); else owner.RemoveStatModifier(modifier); active = desired; owner.Stats.CalculateTrueMoveSpeed(); }
            void Damage(DamageData d) { if (Mastery420.Landed(d)) { combatUntil = Mastery420.Now() + 5000; Refresh(); } }
            ApiEventManager.OnDealDamage.AddListener(this, owner, Damage); ApiEventManager.OnTakeDamage.AddListener(this, owner, Damage);
            ApiEventManager.OnUpdateStats.AddListener(this, owner, (_, _) => Refresh()); ApiEventManager.OnDeath.AddListener(this, owner, _ => { if (active) owner.RemoveStatModifier(modifier); active = false; });
            ApiEventManager.OnResurrect.AddListener(this, owner, _ => Refresh()); Refresh();
        }
    }
}

namespace Buffs
{
    public class BiscuitRejuvenation420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.HEAL, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit owner, Buff buff, Spell spell)
        { StatsModifier.HealthRegeneration.FlatBonus = 8; StatsModifier.ManaRegeneration.FlatBonus = 5; owner.AddStatModifier(StatsModifier); }
    }
    public class ExposeWeakness420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COMBAT_DEHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING, IsHidden = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit owner, Buff buff, Spell spell)
        {
            ApiEventManager.OnPreTakeDamage.AddListener(this, owner, d =>
            { if (!buff.Elapsed() && d.Attacker is Champion && d.Attacker.Team == buff.SourceUnit.Team && d.DamageType != DamageType.DAMAGE_TYPE_TRUE) d.PostMitigationDamage *= 1.01f; });
        }
        public void OnDeactivate(AttackableUnit owner, Buff buff, Spell spell) => ApiEventManager.OnPreTakeDamage.RemoveListener(this, owner);
    }
}

namespace ItemSpells
{
    // Both 4.20 biscuit IDs share the active name but have different effects.
    public class ItemMiniRegenPotion : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { CooldownIsAffectedByCDR = false };
        public void OnSpellPreCast(ObjAIBase owner, Spell spell, AttackableUnit target, Vector2 start, Vector2 end)
        {
            if (owner.IsDead) return;
            var item = owner.Inventory.GetItem(spell.SpellName);
            if (item == null || (item.ItemData.ItemId != 2009 && item.ItemData.ItemId != 2010)) return;
            var upgraded = item.ItemData.ItemId == 2010;
            var buff = AddBuff(upgraded ? "RegenerationPotion" : "BiscuitRejuvenation420", upgraded ? 15 : 10, 1, spell, owner, owner);
            // STACKS_AND_CONTINUE keeps the existing buff instance when queued;
            // the newly constructed instance is therefore not a membership test.
            if (buff == null) return;
            if (upgraded) { owner.TakeHeal(owner, 20); owner.Stats.CurrentMana += 10; }
            owner.Inventory.RemoveItem(owner.Inventory.GetItemSlot(item), owner);
        }
    }
}

