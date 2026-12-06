using System;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;

namespace Talents
{
    public class Talent_4111 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            ApiEventManager.OnPreDealDamage.AddListener(this, owner, data => { if (data.DamageType != DamageType.DAMAGE_TYPE_TRUE) data.Damage *= owner.IsMelee ? 1.02f : 1.015f; });
            ApiEventManager.OnPreTakeDamage.AddListener(this, owner, data => { if (data.DamageType != DamageType.DAMAGE_TYPE_TRUE) data.PostMitigationDamage *= owner.IsMelee ? 1.01f : 1.015f; });
        }
    }
    public class Talent_4114 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            ApiEventManager.OnPreDealDamage.AddListener(this, owner, data =>
            {
                // Spell-source fidelity depends on each kit separating periodic/AOE damage.
                if (data.Target is Minion && (data.IsAutoAttack || data.DamageSource == DamageSource.DAMAGE_SOURCE_SPELL) && data.DamageType != DamageType.DAMAGE_TYPE_TRUE) data.Damage += 2;
            });
        }
    }
    public class Talent_4124 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            ApiEventManager.OnKillUnit.AddListener(this, owner, _ =>
            {
                owner.TakeHeal(owner, 3);
                owner.Stats.CurrentMana = Math.Min(owner.Stats.ManaPoints.Total, owner.Stats.CurrentMana + 1);
            });
        }
    }
    public class Talent_4134 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            ApiEventManager.OnPreDealDamage.AddListener(this, owner, data =>
            {
                if (data.Target is Champion && data.DamageType != DamageType.DAMAGE_TYPE_TRUE && data.Target.Stats.CurrentHealth < data.Target.Stats.HealthPoints.Total * new[] { .2f, .35f, .5f }[rank - 1]) data.Damage *= 1.05f;
            });
        }
    }
    public abstract class BonusStatMastery : ITalentScript
    {
        private readonly StatsModifier _modifier = new StatsModifier();
        protected abstract void Configure(ObjAIBase owner, StatsModifier modifier, byte rank);
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            void Refresh() { owner.RemoveStatModifier(_modifier); Configure(owner, _modifier, rank); owner.AddStatModifier(_modifier); }
            Refresh();
            ApiEventManager.OnUpdateStats.AddListener(this, owner, (_, _) => Refresh());
        }
    }
    public class Talent_4142 : BonusStatMastery
    {
        protected override void Configure(ObjAIBase owner, StatsModifier modifier, byte rank) { modifier.AttackDamage.FlatBonus = Math.Max(0, owner.Stats.AttackDamage.Total - owner.Stats.AttackDamage.BaseValue) * new[] { .02f, .035f, .05f }[rank - 1]; }
    }
    public class Talent_4213 : BonusStatMastery
    {
        protected override void Configure(ObjAIBase owner, StatsModifier modifier, byte rank)
        {
            modifier.Armor.FlatBonus = Math.Max(0, owner.Stats.Armor.Total - owner.Stats.Armor.BaseValue) * .025f * rank;
            modifier.MagicResist.FlatBonus = Math.Max(0, owner.Stats.MagicResist.Total - owner.Stats.MagicResist.BaseValue) * .025f * rank;
        }
    }
    public class Talent_4151 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            var modifier = new StatsModifier(); var stacks = 0; var generation = 0;
            void Reset() { owner.RemoveStatModifier(modifier); modifier.AttackSpeed.FlatBonus = 0; stacks = 0; generation++; }
            ApiEventManager.OnDealDamage.AddListener(this, owner, data =>
            {
                if (!data.IsAutoAttack || data.DamageResultType != DamageResultType.RESULT_CRITICAL || data.HealthDamage + data.AbsorbedDamage <= 0) return;
                owner.RemoveStatModifier(modifier); stacks = Math.Min(3, stacks + 1);
                modifier.AttackSpeed.FlatBonus = .05f * stacks; owner.AddStatModifier(modifier);
                var expiryGeneration=++generation;
                ApiFunctionManager.CreateTimer(3,()=>{if(expiryGeneration==generation)Reset();});
            });
            ApiEventManager.OnDeath.AddListener(this, owner, _ => Reset());
        }
    }
    public class Talent_4154 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            ApiEventManager.OnHitUnit.AddListener(this, owner, data => { if (data.IsAutoAttack && data.Target is ObjAIBase && owner.Stats.AbilityPower.Total > 0) data.Target.TakeDamage(owner, .05f * owner.Stats.AbilityPower.Total, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_PROC, false); });
        }
    }
    public class Talent_4162 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank) { ApiEventManager.OnPreDealDamage.AddListener(this, owner, data => { if (data.DamageType != DamageType.DAMAGE_TYPE_TRUE) data.Damage *= 1.03f; }); }
    }
    public class Talent_4211 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank) { ApiEventManager.OnPreTakeDamage.AddListener(this, owner, data => { if (data.Attacker is Champion && data.IsAutoAttack && data.DamageType != DamageType.DAMAGE_TYPE_TRUE) data.PostMitigationDamage = Math.Max(0, data.PostMitigationDamage - rank); }); }
    }
    public class Talent_4221 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank) { ApiEventManager.OnPreTakeDamage.AddListener(this, owner, data => { if (data.Attacker is Champion && data.DamageType != DamageType.DAMAGE_TYPE_TRUE) data.PostMitigationDamage = Math.Max(0, data.PostMitigationDamage - (owner.IsMelee ? 2 : 1)); }); }
    }
}
