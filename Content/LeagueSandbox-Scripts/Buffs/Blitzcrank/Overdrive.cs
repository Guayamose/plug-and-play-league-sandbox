// Jorge Overdrive.cs, constrained to local 4.20 bonuses; no later OverdriveSlow.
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
    internal class Overdrive : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.HASTE, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Particle _particle;
        private Buff _buff;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            _buff = buff;
            var level = ownerSpell.CastInfo.SpellLevel;
            StatsModifier.MoveSpeed.PercentBonus = (12f + level * 4f) / 100f;
            StatsModifier.AttackSpeed.PercentBonus = (22f + level * 8f) / 100f;
            unit.AddStatModifier(StatsModifier);
            _particle = AddParticleTarget(buff.SourceUnit, unit, "Overdrive_buf", unit, buff.Duration);
        }
        public void OnUpdate(float diff) { if (_buff.TargetUnit.IsDead) _buff.DeactivateBuff(); }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell ownerSpell) { if (_particle != null) RemoveParticle(_particle); }
    }
}
