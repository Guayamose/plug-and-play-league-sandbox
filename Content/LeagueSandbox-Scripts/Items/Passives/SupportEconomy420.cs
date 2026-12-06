// Riot Data Dragon 4.20.1 values; source mapping and boundary notes: docs/support-economy-420.md.
using System;
using System.Linq;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.Buildings.AnimatedBuildings;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace ItemPassives
{
    public abstract class SupportIncome420 : IItemScript, IItemUpgradeState
    {
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        protected ObjAIBase Owner;
        protected abstract int Id { get; }
        public int Charges { get; protected set; }
        public float RechargeRemaining { get; protected set; }
        public float TributeDisabledRemaining { get; protected set; }
        protected bool Spoils => Id == 3302 || Id == 3097 || Id == 3401;
        protected bool Tribute => Id == 3303 || Id == 3098 || Id == 3092;
        protected int Maximum => Spoils ? (Id == 3302 ? 2 : Id == 3097 ? 3 : 4) : 3;
        protected float Recharge => Spoils ? (Id == 3302 ? 60 : 30) : 10;
        public void OnActivate(ObjAIBase owner)
        {
            Owner = owner;
            // Canonical units are gold/second; Stats converts to the actual ambient-gold tick.
            if (Id == 3303 || Id == 3098 || Id == 3092 || Id == 3096 || Id == 3069) StatsModifier.GoldPerSecond.FlatBonus = .2f;
            if (Id == 3069 || Id == 3092 || Id == 3401) StatsModifier.CooldownReduction.FlatBonus = .1f;
            if (Id == 3096 || Id == 3069) StatsModifier.MoveSpeed.FlatBonus = Id == 3096 ? 10 : 20;
            owner.AddStatModifier(StatsModifier);
            Charges = Spoils ? 1 : Tribute ? 3 : 0;
            RechargeRemaining = Recharge;
            ApiEventManager.OnKillUnit.AddListener(this, owner, Killed);
            if (Spoils) ApiEventManager.OnPreDealDamage.AddListener(this, owner, BeforeDamage);
            if (Tribute) ApiEventManager.OnDealDamage.AddListener(this, owner, DealtDamage);
            if (!Spoils && !Tribute && owner is Champion champion) ApiEventManager.OnNearbyDeath.AddListener(this, champion, NearbyDeath);
        }
        public void TransferUpgradeFrom(IItemScript previous)
        {
            if (!(previous is SupportIncome420 prior) || Spoils != prior.Spoils || Tribute != prior.Tribute) return;
            Charges = Math.Min(prior.Charges, Maximum);
            // Upgrade changes the recharge interval without granting a new charge.
            RechargeRemaining = Math.Min(prior.RechargeRemaining, Recharge);
            TributeDisabledRemaining = prior.TributeDisabledRemaining;
        }
        public void OnDeactivate(ObjAIBase owner) { ApiEventManager.RemoveAllListenersForOwner(this); Owner = null; }
        public void OnUpdate(float diff)
        {
            if (Owner == null) return;
            TributeDisabledRemaining = Math.Max(0, TributeDisabledRemaining - diff / 1000f);
            if ((!Spoils && !Tribute) || Charges >= Maximum) return;
            RechargeRemaining -= diff / 1000f;
            while (RechargeRemaining <= 0 && Charges < Maximum) { Charges++; RechargeRemaining += Recharge; }
            if (Charges >= Maximum) RechargeRemaining = Recharge;
        }
        protected bool EnemyMinion(AttackableUnit unit) => unit is Minion m && !m.IsWard && !(m is Monster) && m.Team != Owner.Team && m.Team != TeamId.TEAM_NEUTRAL;
        private Champion NearestAlly() => GetChampionsInRange(Owner.Position, 1100, true)
            .Where(c => c != Owner && c.Team == Owner.Team && c.Stats.CurrentHealth > 0)
            .OrderBy(c => System.Numerics.Vector2.DistanceSquared(c.Position, Owner.Position)).ThenBy(c => c.NetId).FirstOrDefault();
        private void BeforeDamage(DamageData data)
        {
            if (Owner.IsDead || !Owner.IsMelee || Charges <= 0 || !EnemyMinion(data.Target)
                || data.DamageSource != DamageSource.DAMAGE_SOURCE_ATTACK || data.Damage <= 0 || data.Target.Stats.CurrentHealth >= 200 || NearestAlly() == null) return;
            // Execute is represented by true damage so armor cannot prevent the kill.
            data.Damage = data.Target.Stats.CurrentHealth;
            data.DamageType = DamageType.DAMAGE_TYPE_TRUE;
        }
        private void Killed(DeathData data)
        {
            if (!EnemyMinion(data.Unit)) return;
            if (Tribute && Id != 3092) { TributeDisabledRemaining = 12; return; }
            if (!Spoils || Owner.IsDead || Charges <= 0 || !(Owner is Champion)) return;
            var ally = NearestAlly(); if (ally == null) return;
            Charges--;
            float heal = Id == 3302 ? 40 : Id == 3097 ? 50 : 50 + .01f * Owner.Stats.HealthPoints.Total;
            Owner.TakeHeal(Owner, heal); ally.TakeHeal(Owner, heal);
            ally.AddGold(data.Unit, data.Unit.Stats.GoldGivenOnDeath.Total);
            ally.ChampStats.MinionsKilled++;
        }
        private bool _insideTribute;
        private void DealtDamage(DamageData data)
        {
            if (_insideTribute || Owner.IsDead || Charges <= 0 || TributeDisabledRemaining > 0 || data.Target.Team == Owner.Team
                || !(data.Target is Champion || data.Target is BaseTurret || data.Target is Inhibitor || data.Target is Nexus)
                || data.PostMitigationDamage <= 0 || !(Owner is Champion champion)) return;
            var source = data.DamageSource;
            if (source != DamageSource.DAMAGE_SOURCE_ATTACK && source != DamageSource.DAMAGE_SOURCE_SPELL
                && source != DamageSource.DAMAGE_SOURCE_SPELLAOE && source != DamageSource.DAMAGE_SOURCE_SPELLPERSIST) return;
            Charges--;
            champion.AddGold(data.Target, Id == 3303 ? 5 : 10);
            _insideTribute = true;
            try { data.Target.TakeDamage(Owner, Id == 3303 ? 10 : 15, data.DamageType, DamageSource.DAMAGE_SOURCE_PROC, false); }
            finally { _insideTribute = false; }
        }
        private void NearbyDeath(Champion nearbyOwner, DeathData data)
        {
            if (Owner.IsDead || Owner.Stats.CurrentHealth <= 0 || data.Killer == Owner || !EnemyMinion(data.Unit) || !(Owner is Champion champion)
                || System.Numerics.Vector2.DistanceSquared(Owner.Position, data.Unit.Position) > 1100 * 1100) return;
            champion.AddGold(data.Unit, Id == 3301 ? 2 : 3);
            Owner.TakeHeal(Owner, Id == 3069 ? 10 : 5);
        }
    }
    public class ItemID_3301 : SupportIncome420 { protected override int Id => 3301; }
    public class ItemID_3302 : SupportIncome420 { protected override int Id => 3302; }
    public class ItemID_3303 : SupportIncome420 { protected override int Id => 3303; }
    public class ItemID_3096 : SupportIncome420 { protected override int Id => 3096; }
    public class ItemID_3097 : SupportIncome420 { protected override int Id => 3097; }
    public class ItemID_3098 : SupportIncome420 { protected override int Id => 3098; }
    public class ItemID_3069 : SupportIncome420 { protected override int Id => 3069; }
    public class ItemID_3092 : SupportIncome420 { protected override int Id => 3092; }
    public class ItemID_3401 : SupportIncome420 { protected override int Id => 3401; }
}






