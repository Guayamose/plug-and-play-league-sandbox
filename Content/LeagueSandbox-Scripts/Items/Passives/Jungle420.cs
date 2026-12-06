// Riot 4.20 patch notes + Data Dragon 4.20.1. New implementation; no Spirit Stone / Sated Devourer mechanics.
using System;
using System.Linq;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace JungleItems420
{
    public static class Rules
    {
        public static bool IsFamily(int id) => id == 1039 || id == 3706 || id == 3707 || id == 3709 || id == 3710;
        public static bool IsBlue(int id) => id == 3706 || id == 3707 || id == 3709 || id == 3710;
        public static bool HasBlue(ObjAIBase owner) => owner.Inventory.GetAllItems().Any(item => IsBlue(item.ItemData.ItemId));
        public static bool MonsterTarget(AttackableUnit unit) => unit is Monster && unit.Team == TeamId.TEAM_NEUTRAL;
        public static bool LargeMonster(AttackableUnit unit) => MonsterTarget(unit)
            && (unit.CharData.UnitTags & (UnitTag.Monster_Large | UnitTag.Monster_Epic)) != 0;
        public static Spell Origin(ObjAIBase owner) => owner.Spells.Values.FirstOrDefault(s => s.SpellName == "SummonerSmite") ?? owner.Spells[0];
        public static int ActiveId(ObjAIBase owner) => owner.Inventory.GetAllItems().Where(item => IsFamily(item.ItemData.ItemId))
            .OrderByDescending(item => item.ItemData.ItemId == 1039 ? 0 : item.ItemData.ItemId == 3706 ? 1 : 2)
            .ThenBy(item => item.ItemData.ItemId).Select(item => item.ItemData.ItemId).FirstOrDefault();
    }
}

namespace ItemPassives
{
    public abstract class JungleItem420 : IItemScript, IItemUpgradeState
    {
        private ObjAIBase _owner;
        private StatsModifier _combatRegen;
        private float _combatRemainingMs;
        private float _upgradeGraceMs;
        private bool _regenActive;
        private Buff _devourerCounter;
        protected abstract int Id { get; }
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private bool Active => JungleItems420.Rules.ActiveId(_owner) == Id;
        protected virtual void Configure() { }
        public void OnActivate(ObjAIBase owner)
        {
            _owner = owner;
            Configure(); owner.AddStatModifier(StatsModifier);
            _combatRegen = new StatsModifier();
            _combatRegen.HealthRegeneration.FlatBonus = Id == 1039 ? 7f : 10f;
            _combatRegen.ManaRegeneration.FlatBonus = Id == 1039 ? 3f : 5f;
            ApiEventManager.OnHitUnit.AddListener(this, owner, Hit, false);
            ApiEventManager.OnDealDamage.AddListener(this, owner, Dealt, false);
            ApiEventManager.OnTakeDamage.AddListener(this, owner, Taken, false);
            ApiEventManager.OnDeath.AddListener(this, owner, Death, false);
            if (Id == 3710)
            {
                _devourerCounter = AddBuff("Jungle420DevourerCounter", 0, 0, JungleItems420.Rules.Origin(owner), owner, owner, true);
                ApiEventManager.OnKillUnit.AddListener(this, owner, Kill, false);
                ApiEventManager.OnAssist.AddListener(this, owner, Assist, false);
            }
        }
        private void EnterCombat()
        {
            if (_owner.IsDead || !Active) return;
            _combatRemainingMs = 3000f; // Local Effect5: combat grace after the last qualifying interaction.
            if (!_regenActive) { _owner.AddStatModifier(_combatRegen); _regenActive = true; }
        }
        private void StopCombat()
        {
            _combatRemainingMs = 0;
            if (_regenActive) { _owner.RemoveStatModifier(_combatRegen); _regenActive = false; }
        }
        private void Dealt(DamageData hit)
        {
            // Our own burn does not recursively extend its combat-regeneration window.
            if (hit.DamageSource != DamageSource.DAMAGE_SOURCE_PERIODIC && hit.HealthDamage > 0 && JungleItems420.Rules.MonsterTarget(hit.Target)) EnterCombat();
        }
        private void Taken(DamageData hit)
        { if (hit.HealthDamage > 0 && JungleItems420.Rules.MonsterTarget(hit.Attacker)) EnterCombat(); }
        private void Death(DeathData death) { StopCombat(); }
        private void Hit(DamageData hit)
        {
            if (_owner.IsDead || !Active || !hit.IsAutoAttack || hit.Target == null || hit.Target.IsDead
                || hit.Target.Team == _owner.Team || hit.DamageResultType == DamageResultType.RESULT_MISS
                || hit.DamageResultType == DamageResultType.RESULT_DODGE) return;
            if (JungleItems420.Rules.MonsterTarget(hit.Target))
            {
                EnterCombat();
                var existing = hit.Target.GetBuffsWithName("Jungle420MonsterBurn").FirstOrDefault(b => b.SourceUnit == _owner && !b.Elapsed());
                if (existing != null)
                {
                    existing.ResetTimeElapsed(2f);
                    if (existing.BuffScript is Buffs.Jungle420MonsterBurn burn) burn.SetDamage(Id == 1039 ? 30f : 45f);
                }
                else AddBuff("Jungle420MonsterBurn", 2f, 1, JungleItems420.Rules.Origin(_owner), hit.Target, _owner);
            }
            if (Id == 3710 && hit.Target is ObjAIBase && !(hit.Target is BaseTurret) && !(hit.Target is Minion ward && ward.IsWard))
                hit.Target.TakeDamage(_owner, 40f + (_devourerCounter?.StackCount ?? 0), DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_PROC, false);
        }
        private void Credit(int amount)
        {
            if (!Active || _devourerCounter == null || _devourerCounter.Elapsed()) return;
            _devourerCounter.SetStacks(Math.Min(int.MaxValue - amount, _devourerCounter.StackCount) + amount);
        }
        private void Kill(DeathData death)
        {
            if (death.Unit is Champion) Credit(2);
            else if (JungleItems420.Rules.LargeMonster(death.Unit)) Credit(1);
        }
        private void Assist(DeathData death) { if (death.Unit is Champion) Credit(2); }
        public void OnUpdate(float diff)
        {
            if (_owner.IsDead || !Active) { StopCombat(); return; }
            if (_combatRemainingMs > 0)
            {
                _combatRemainingMs -= diff;
                if (_combatRemainingMs <= 0) StopCombat();
            }
        }
        public void OnDeactivate(ObjAIBase owner)
        {
            _upgradeGraceMs = _combatRemainingMs;
            StopCombat();
            if (_devourerCounter != null && !_devourerCounter.Elapsed()) _devourerCounter.DeactivateBuff();
            ApiEventManager.RemoveAllListenersForOwner(this);
            // Inventory removes StatsModifier after this callback; do not remove it twice.
        }
        public void TransferUpgradeFrom(IItemScript previous)
        {
            if (previous is JungleItem420 jungle && jungle._upgradeGraceMs > 0)
            {
                EnterCombat();
                _combatRemainingMs = jungle._upgradeGraceMs;
            }
        }
    }
    public class ItemID_1039 : JungleItem420 { protected override int Id => 1039; }
    public class ItemID_3706 : JungleItem420 { protected override int Id => 3706; }
    public class ItemID_3707 : JungleItem420
    {
        protected override int Id => 3707;
        protected override void Configure() { StatsModifier.AttackDamage.FlatBonus = 45; StatsModifier.CooldownReduction.FlatBonus = .1f; StatsModifier.ArmorPenetration.FlatBonus = 10; }
    }
    public class ItemID_3709 : JungleItem420
    {
        protected override int Id => 3709;
        protected override void Configure() { StatsModifier.HealthPoints.FlatBonus = 500; StatsModifier.CooldownReduction.FlatBonus = .1f; StatsModifier.Tenacity.FlatBonus = .35f; StatsModifier.TenacityGroup = "ItemTenacity"; }
    }
    public class ItemID_3710 : JungleItem420
    {
        protected override int Id => 3710;
        protected override void Configure() { StatsModifier.AttackSpeed.PercentBaseBonus = .5f; }
    }
}
