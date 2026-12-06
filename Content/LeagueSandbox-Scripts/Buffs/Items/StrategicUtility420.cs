using System;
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
    public class StasisUtility420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit target, Buff buff, Spell spell)
        {
            buff.SetStatusEffect(StatusFlags.Stasis | StatusFlags.Invulnerable, true);
            buff.SetStatusEffect(StatusFlags.Targetable | StatusFlags.CanMove | StatusFlags.CanAttack | StatusFlags.CanCast, false);
            if (target is ObjAIBase actor)
            {
                actor.CancelAutoAttack(true, true);
                actor.SetTargetUnit(null, true);
                actor.StopMovement();
            }
        }
    }
    public class LegionUtility420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private AttackableUnit _target;
        private Buff _buff;
        public void OnActivate(AttackableUnit target, Buff buff, Spell spell)
        {
            _target = target; _buff = buff;
            StatsModifier.MagicResist.FlatBonus = 20;
            StatsModifier.HealthRegeneration.PercentBaseBonus = .75f;
            target.AddStatModifier(StatsModifier);
        }
        public void Refresh() { if (!_buff.Elapsed() && !StrategicUtility420.Legion.HasSource(_target)) _buff.DeactivateBuff(); }
        public void OnUpdate(float diff) { Refresh(); }
    }
    public class LocketShieldUtility420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private AttackableUnit _target;
        private DamageShield _shield;
        public void OnActivate(AttackableUnit target, Buff buff, Spell spell)
        {
            _target = target;
            float level = Math.Max(1, Math.Min(18, Math.Max((int)target.Stats.Level, (int)spell.CastInfo.Owner.Stats.Level)));
            _shield = target.AddShield(50 + 10 * level, 5);
        }
        public void OnDeactivate(AttackableUnit target, Buff buff, Spell spell) { if (_shield != null) _target.RemoveShield(_shield); }
    }
}

