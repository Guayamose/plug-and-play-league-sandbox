// Riot 4.20.0.315 / DDragon 4.20.1 active damage and 50% wounds for five seconds.
// New server-event implementation; donor behavior comparison: adc-tristana.md.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
namespace Buffs
{
    public class ExplosiveShotDebuff : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.DAMAGE, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Buff _buff;
        private AttackableUnit _target;
        private ObjAIBase _source;
        private float _tickDamage, _elapsed;
        private int _ticks;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _buff = buff; _target = unit; _source = buff.SourceUnit;
            _tickDamage = Spells.TristanaRules.EActive(spell.CastInfo.SpellLevel, _source.Stats.AbilityPower.Total) / 5;
            StatsModifier.HealingReductionPercent = .5f;
            unit.AddStatModifier(StatsModifier);
            ApiEventManager.OnDeath.AddListener(this, unit, death => _buff.DeactivateBuff());
        }
        public void OnUpdate(float diff)
        {
            if (_target == null || _target.IsDead) { _buff.DeactivateBuff(); return; }
            _elapsed += diff;
            while (_ticks < 5 && _elapsed >= (_ticks + 1) * 1000 && !_target.IsDead)
            {
                ++_ticks;
                _target.TakeDamage(_source, _tickDamage, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_PERIODIC, false);
            }
        }
    }
}
