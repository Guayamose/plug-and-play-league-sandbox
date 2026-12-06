using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Buffs
{
    public class RanduinColdSteel420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COMBAT_DEHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private AttackableUnit _target;
        public void OnActivate(AttackableUnit target, Buff buff, Spell spell)
        {
            _target = target;
            target.Stats.AddAttackSpeedReduction(this, "ColdSteel", .15f);
        }
        public void OnDeactivate(AttackableUnit target, Buff buff, Spell spell)
        { _target.Stats.RemoveAttackSpeedReduction(this); }
    }
    public class RanduinActiveSlow420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.SLOW, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit target, Buff buff, Spell spell)
        {
            StatsModifier.MoveSpeed.PercentBonus = -.35f;
            target.AddStatModifier(StatsModifier);
        }
    }
}
