// Riot Data Dragon4.20.1:10%AS per hit, maximum5 stacks, full6s refresh.
// Integration uses LeagueSandbox STACKS_AND_RENEWS; no shared mutable state.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
namespace Buffs
{
    public class EzrealRisingSpellForceBuff : IBuffGameScript
    {
        private bool _applied;
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        {
            BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.STACKS_AND_RENEWS, MaxStacks = 5
        };
        public StatsModifier StatsModifier { get; private set; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            if (_applied) unit.RemoveStatModifier(StatsModifier);
            StatsModifier = new StatsModifier();
            StatsModifier.AttackSpeed.PercentBonus = 0.1f * buff.StackCount;
            unit.AddStatModifier(StatsModifier);
            _applied = true;
        }
    }
}
