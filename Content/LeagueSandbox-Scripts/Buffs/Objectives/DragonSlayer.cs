using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.Buildings;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Buffs
{
    public class S5Test_DragonSlayerBuff : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        {
            BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING,
            MaxStacks = 4, PersistsThroughDeath = true
        };
        public StatsModifier StatsModifier { get; private set; } = new StatsModifier();
        private AttackableUnit _owner;
        private Buff _buff;
        private bool _aspect;

        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _owner = unit; _buff = buff;
            RefreshStats();
            ApiEventManager.OnPreDealDamage.AddListener(this, unit, Damage);
        }
        public void RefreshStats()
        {
            _owner.RemoveStatModifier(StatsModifier);
            _aspect = MapScripts.Map11.ObjectiveRewards.HasActiveBuff(_owner, "S5Test_AspectOfTheDragon");
            var multiplier = _aspect ? 2f : 1f;
            StatsModifier = new StatsModifier();
            StatsModifier.AttackDamage.PercentBonus = .08f * multiplier;
            StatsModifier.AbilityPower.PercentBonus = .08f * multiplier;
            if (_buff.StackCount >= 3) StatsModifier.MoveSpeed.PercentBonus = .05f * multiplier;
            _owner.AddStatModifier(StatsModifier);
        }
        public void OnUpdate(float diff)
        {
            if (_aspect != MapScripts.Map11.ObjectiveRewards.HasActiveBuff(_owner, "S5Test_AspectOfTheDragon")) RefreshStats();
        }
        private void Damage(DamageData damage)
        {
            if (damage.DamageType == DamageType.DAMAGE_TYPE_TRUE || damage.Target.Team == _owner.Team) return;
            var scale = MapScripts.Map11.ObjectiveRewards.HasActiveBuff(_owner, "S5Test_AspectOfTheDragon") ? 2f : 1f;
            if ((_buff.StackCount >= 2 && (damage.Target is Minion)) || (_buff.StackCount >= 4 && (damage.Target is ObjBuilding || damage.Target is BaseTurret)))
                damage.Damage *= 1f + .15f * scale;
        }
    }

    public class S5Test_AspectOfTheDragon : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        {
            BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING
        };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Champion _owner;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _owner = (Champion)unit;
            (_owner.GetBuffWithName("S5Test_DragonSlayerBuff")?.BuffScript as S5Test_DragonSlayerBuff)?.RefreshStats();
            ApiEventManager.OnHitUnit.AddListener(this, _owner, Attack);
        }
        private void Attack(DamageData damage)
        {
            if (damage.Target.Team != _owner.Team && damage.Damage > 0 && !damage.Target.IsDead)
                AddBuff("S5Test_DragonBurn", 5f, 1, null, damage.Target, _owner);
        }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            (_owner.GetBuffWithName("S5Test_DragonSlayerBuff")?.BuffScript as S5Test_DragonSlayerBuff)?.RefreshStats();
        }
    }

    public class S5Test_DragonBurn : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COMBAT_DEHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Buff _buff;
        private double _elapsedMilliseconds;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell) { _buff = buff; }
        public void OnUpdate(float diff)
        {
            var before = System.Math.Min(5000, _elapsedMilliseconds);
            _elapsedMilliseconds += diff;
            var elapsed = System.Math.Min(5000, _elapsedMilliseconds) - before;
            if (elapsed > 0 && !_buff.TargetUnit.IsDead)
                _buff.TargetUnit.TakeDamage(_buff.SourceUnit, (float)(150 * elapsed / 5000), DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_PERIODIC, false);
        }
    }
}
