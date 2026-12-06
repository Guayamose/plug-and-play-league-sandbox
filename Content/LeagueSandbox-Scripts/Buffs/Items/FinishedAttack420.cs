using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Buffs
{
    public class PhantomDancer420Ghost : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING, PersistsThroughDeath = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell) { buff.SetStatusEffect(StatusFlags.Ghosted, true); }
    }
    public class Sheen420Ready : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
    }
}
