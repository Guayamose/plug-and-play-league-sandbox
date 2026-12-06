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
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Buffs
{
    public class ExaltedWithBaronNashorMinion : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; private set; } = new StatsModifier();
        private StatsModifier _movement = new StatsModifier();
        private LaneMinion _owner;
        private Buff _buff;

        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _owner = (LaneMinion)unit; _buff = buff;
            ApiEventManager.OnDeath.AddListener(this, unit, death => buff.DeactivateBuff());
            switch (_owner.MinionSpawnType)
            {
                case MinionSpawnType.MINION_TYPE_MELEE: StatsModifier.Range.FlatBonus = 75f; break;
                case MinionSpawnType.MINION_TYPE_CASTER:
                    StatsModifier.Range.FlatBonus = 100f;
                    StatsModifier.AttackDamage.FlatBonus = 20f;
                    foreach (var attack in _owner.Spells.Values.Distinct())
                        if (attack.CastInfo.SpellSlot >= 64 && attack.CastInfo.SpellSlot <= 81)
                            ApiEventManager.OnLaunchMissile.AddListener(this, attack, Missile);
                    break;
                case MinionSpawnType.MINION_TYPE_CANNON:
                    StatsModifier.Range.FlatBonus = 600f;
                    StatsModifier.AttackDamage.FlatBonus = 50f;
                    StatsModifier.AttackSpeed.PercentBonus = -.5f;
                    ApiEventManager.OnPreDealDamage.AddListener(this, unit, Deal);
                    break;
                case MinionSpawnType.MINION_TYPE_SUPER: StatsModifier.AttackSpeed.PercentBonus = .25f; break;
            }
            unit.AddStatModifier(StatsModifier);
            ApiEventManager.OnPreTakeDamage.AddListener(this, unit, Take);
            ApiEventManager.OnDealDamage.AddListener(this, unit, Splash);
            OnUpdate(0);
        }
        private void Missile(Spell spell, SpellMissile missile)
        {
            if (missile.IsAutoAttack) missile.SetSpeed(missile.GetSpeed() * 1.5f);
        }
        private void Deal(DamageData damage)
        {
            if (damage.IsAutoAttack && damage.Target is BaseTurret) damage.Damage *= 2f;
        }
        private void Splash(DamageData damage)
        {
            if (_owner.MinionSpawnType != MinionSpawnType.MINION_TYPE_CANNON || !damage.IsAutoAttack || damage.HealthDamage <= 0) return;
            foreach (var unit in GetUnitsInRange(damage.Target.Position, 200f, true))
            {
                if (unit == damage.Target || unit.Team == _owner.Team || !unit.GetIsTargetableToTeam(_owner.Team)) continue;
                var amount = _owner.Stats.AttackDamage.Total * (unit is BaseTurret ? 2f : 1f);
                // PROC avoids recursively splashing or applying the turret bonus
                // a second time. The impact uses each target's own resistance.
                unit.TakeDamage(_owner, amount, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_PROC, false);
            }
        }
        private void Take(DamageData damage)
        {
            if (damage.DamageType == DamageType.DAMAGE_TYPE_TRUE) return;
            var area = damage.DamageSource == DamageSource.DAMAGE_SOURCE_SPELLAOE || damage.DamageSource == DamageSource.DAMAGE_SOURCE_SPELLPERSIST
                || damage.DamageSource == DamageSource.DAMAGE_SOURCE_PERIODIC;
            var factor = 1f;
            if (_owner.MinionSpawnType != MinionSpawnType.MINION_TYPE_SUPER && area) factor *= .25f;
            if (_owner.MinionSpawnType == MinionSpawnType.MINION_TYPE_MELEE)
            {
                if (damage.Attacker is Champion || damage.Attacker is Minion) factor *= .25f;
                if (damage.Attacker is BaseTurret) factor *= .7f;
            }
            damage.PostMitigationDamage *= factor;
        }
        public void OnUpdate(float diff)
        {
            // Retention boundary follows the explicitly unverified spatial
            // envelope in HandOfBaron.cs, separate from the 4.20 combat values.
            var carriers = GetAllPlayersFromTeam(_owner.Team).Where(x => !x.IsDead && MapScripts.Map11.ObjectiveRewards.HasActiveBuff(x, "ExaltedWithBaronNashor")
                && System.Numerics.Vector2.DistanceSquared(x.Position, _owner.Position) <= 1500f * 1500f).ToArray();
            if (carriers.Length == 0) { _buff.DeactivateBuff(); return; }
            _owner.RemoveStatModifier(_movement);
            _owner.Stats.CalculateTrueMoveSpeed();
            var current = _owner.Stats.GetTrueMoveSpeed();
            var desired = Math.Min(500f, .9f * carriers.Average(x => x.Stats.GetTrueMoveSpeed()));
            if ((_owner.MinionSpawnType == MinionSpawnType.MINION_TYPE_MELEE || _owner.MinionSpawnType == MinionSpawnType.MINION_TYPE_SUPER)
                && GetUnitsInRange(_owner.Position, 800f, true).Any(x => x.Team != _owner.Team && (x is LaneMinion || x is BaseTurret))) desired *= 1.5f;
            _movement = new StatsModifier();
            if (current > 0) _movement.MultiplicativeSpeedBonus = Math.Max(0, desired / current - 1f);
            _owner.AddStatModifier(_movement);
            _owner.Stats.CalculateTrueMoveSpeed();
        }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell) { unit.RemoveStatModifier(_movement); unit.Stats.CalculateTrueMoveSpeed(); }
    }
}
