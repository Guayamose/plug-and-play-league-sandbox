// New passive UI/CC adapter; mechanic reference Chronobreak 6dcac298 (AGPL-3.0).
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Buffs
{
    public class Pyromania : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COUNTER, MaxStacks = 4, PersistsThroughDeath = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
    }
    public class Pyromania_particle : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COMBAT_ENCHANCER, PersistsThroughDeath = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Particle _particle;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        { _particle = AddParticleTarget(unit, unit, "StunReady", unit, 25000); }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell)
        { if (_particle != null) RemoveParticle(_particle); }
    }
    public class AnniePyromaniaStun : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.STUN, BuffAddType = BuffAddType.STACKS_AND_OVERLAPS, MaxStacks = 254 };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        { buff.SetStatusEffect(StatusFlags.Stunned, true); }
    }
}
