using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Buffs
{
    internal class BlitzcrankStaticSilence : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.SILENCE, BuffAddType = BuffAddType.REPLACE_EXISTING, IsHidden = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            buff.SetStatusEffect(StatusFlags.Silenced, true);
            buff.SetStatusEffect(StatusFlags.CanCast, false);
            if (unit is ObjAIBase ai) ai.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.StunnedOrSilencedOrTaunted);
        }
    }
    internal class BlitzcrankManaBarrierCD : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COUNTER, PersistsThroughDeath = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
    }
    internal class ManaBarrier : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private AttackableUnit _unit;
        private Buff _buff;
        private DamageShield _shield;
        private Particle _particle;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell) { _unit = unit; _buff = buff; _particle = AddParticleTarget(buff.SourceUnit, unit, "SteamGolemShield.troy", unit, buff.Duration); }
        public void SetShield(float amount) { _shield = _unit.AddShield(amount, 10f, ShieldType.Universal); }
        public void OnUpdate(float diff) { if (_unit.IsDead || (_shield != null && _shield.IsExpired)) _buff.DeactivateBuff(); }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell ownerSpell) { if (_shield != null) unit.RemoveShield(_shield); if (_particle != null) RemoveParticle(_particle); }
    }
}
