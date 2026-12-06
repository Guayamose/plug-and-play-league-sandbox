using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Buffs
{
    public class Jungle420ChillingSmite : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.SLOW, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell origin)
        {
            StatsModifier.MoveSpeed.PercentBonus = -.5f;
            unit.AddStatModifier(StatsModifier);
        }
    }
    public class Jungle420MonsterBurn : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.DAMAGE, BuffAddType = BuffAddType.STACKS_AND_OVERLAPS, MaxStacks = 254 };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private AttackableUnit _target;
        private ObjAIBase _owner;
        private float _damage;
        private float _tick;
        public void SetDamage(float total) { _damage = total / 4f; }
        public void OnActivate(AttackableUnit unit, Buff buff, Spell origin)
        {
            _target = unit; _owner = buff.SourceUnit;
            SetDamage(JungleItems420.Rules.HasBlue(_owner) ? 45f : 30f);
        }
        public void OnUpdate(float diff)
        {
            _tick += diff;
            while (_tick >= 500f && !_target.IsDead)
            {
                _tick -= 500f;
                _target.TakeDamage(_owner, _damage, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_PERIODIC, false);
            }
        }
    }
    public class Jungle420DevourerCounter : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COUNTER, BuffAddType = BuffAddType.REPLACE_EXISTING, MaxStacks = int.MaxValue, PersistsThroughDeath = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
    }
}
