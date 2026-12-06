// Adapted from Jorge 74f9720 BloodScentMoveSpeed; corrected to 4.20 ranks.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
namespace Buffs
{
    public class WarwickBloodScentSpeed : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new() { BuffType = BuffType.HASTE, BuffAddType = BuffAddType.REPLACE_EXISTING, MaxStacks = 1 };
        public StatsModifier StatsModifier { get; } = new();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        { StatsModifier.MoveSpeed.PercentBonus = .15f + .05f * spell.CastInfo.SpellLevel; unit.AddStatModifier(StatsModifier); }
    }
}
