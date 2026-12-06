// Adapted from Jorge 74f9720 WarwickW/WarwickWAura; values from 4.20 SpellData.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
namespace Buffs
{
    public class WarwickHuntersCall : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new() { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING, MaxStacks = 1 };
        public StatsModifier StatsModifier { get; } = new();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            StatsModifier.AttackSpeed.PercentBaseBonus = (.3f + .1f * spell.CastInfo.SpellLevel) * (unit == buff.SourceUnit ? 1 : .5f);
            unit.AddStatModifier(StatsModifier);
        }
    }
}
