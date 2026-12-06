// Original buff implementation, values from FrostShot4.20 SpellData; see docs/champions/adc-ashe.md.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Buffs
{
    public class AsheFrostSlow : IBuffGameScript
    {
        private AttackableUnit _target;
        private bool _applied;
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.SLOW, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell) { _target = unit; }
        public void SetFraction(float fraction)
        {
            if (_target == null) return;
            if (_applied) _target.RemoveStatModifier(StatsModifier);
            StatsModifier.MoveSpeed.PercentBonus = -fraction;
            _target.AddStatModifier(StatsModifier);
            _applied = true;
        }
    }
}
