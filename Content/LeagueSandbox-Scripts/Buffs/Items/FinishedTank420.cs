using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Buffs
{
    public class FrozenHeart420Aura : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COMBAT_DEHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private AttackableUnit _target;
        private Buff _buff;
        public void OnActivate(AttackableUnit target, Buff buff, Spell origin)
        {
            _target = target; _buff = buff;
            target.Stats.AddAttackSpeedReduction(this, "FrozenHeart", FinishedTank420.FrozenHeart.Reduction);
        }
        public void Refresh()
        {
            if (!_buff.Elapsed() && (!FinishedTank420.FrozenHeart.Eligible(_target)
                || !FinishedTank420.FrozenHeart.HasSource(_target))) _buff.DeactivateBuff();
        }
        public void OnDeactivate(AttackableUnit target, Buff buff, Spell origin)
        { target.Stats.RemoveAttackSpeedReduction(this); }
        public void OnUpdate(float diff) { Refresh(); }
    }
}
