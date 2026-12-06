// Adapted from Jorge 74f9720 InfiniteDuress; scoped controls replace global flag writes.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
namespace Buffs
{
    public class WarwickDuressSuppression : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new() { BuffType = BuffType.SUPPRESSION, BuffAddType = BuffAddType.STACKS_AND_OVERLAPS, MaxStacks = 254 };
        public StatsModifier StatsModifier { get; } = new();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            buff.SetStatusEffect(StatusFlags.Suppressed, true);
            buff.SetStatusEffect(StatusFlags.CanMove | StatusFlags.CanAttack | StatusFlags.CanCast, false);
            unit.StopMovement();
        }
    }
    public class WarwickDuressLifesteal : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new() { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING, MaxStacks = 1 };
        public StatsModifier StatsModifier { get; } = new();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        { StatsModifier.LifeSteal.FlatBonus = .3f; unit.AddStatModifier(StatsModifier); }
    }
}
