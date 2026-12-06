using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
namespace Buffs
{
    public class ManaPotion420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.HEAL, BuffAddType = BuffAddType.STACKS_AND_CONTINUE, MaxStacks = 5 };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            StatsModifier.ManaRegeneration.FlatBonus = 100f / 15;
            unit.AddStatModifier(StatsModifier);
        }
    }
}
