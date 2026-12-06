// Adapted from Chronobreak Janna buff behavior (AGPL-3.0), with Riot 4.20 values.
using System;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Buffs
{
    public class JannaTailwind : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.AURA, BuffAddType = BuffAddType.RENEW_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Buff _buff;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _buff = buff; StatsModifier.MoveSpeed.PercentBonus = .05f; unit.AddStatModifier(StatsModifier);
            if (unit is Champion ally && buff.SourceUnit is Champion contributor) ally.RecordSupportContribution(contributor);
        }
        public void OnUpdate(float diff)
        {
            if (!_buff.SourceUnit.IsDead && _buff.TargetUnit is Champion ally && _buff.SourceUnit is Champion contributor)
                ally.RecordSupportContribution(contributor);
        }
    }

    public class JannaZephyrPassive : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.HASTE, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private AttackableUnit _unit;
        private Spell _spell;
        private float _bonus;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _unit = unit; _spell = spell;
            _bonus = (.02f + .02f * spell.CastInfo.SpellLevel) + .0002f * unit.Stats.AbilityPower.Total;
            StatsModifier.MoveSpeed.PercentBonus = _bonus;
            unit.AddStatModifier(StatsModifier);
            buff.SetStatusEffect(StatusFlags.Ghosted, true);
        }
        public void OnUpdate(float diff)
        {
            float bonus = (.02f + .02f * _spell.CastInfo.SpellLevel) + .0002f * _unit.Stats.AbilityPower.Total;
            if (Math.Abs(bonus - _bonus) < .00001f) return;
            _unit.RemoveStatModifier(StatsModifier);
            StatsModifier.MoveSpeed.PercentBonus = bonus;
            _unit.AddStatModifier(StatsModifier);
            _bonus = bonus;
        }
    }

    public class JannaZephyrSlow : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.SLOW, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            float slow = .20f + .04f * spell.CastInfo.SpellLevel + .0006f * buff.SourceUnit.Stats.AbilityPower.Total;
            StatsModifier.MoveSpeed.PercentBonus = -Math.Min(.8f, slow);
            unit.AddStatModifier(StatsModifier);
        }
    }

    public class JannaEyeOfTheStorm : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Buff _buff;
        private DamageShield _shield;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _buff = buff;
            float ap = buff.SourceUnit.Stats.AbilityPower.Total;
            _shield = unit.AddShield(40 + 40 * spell.CastInfo.SpellLevel + .7f * ap, buff.Duration, ShieldType.Universal);
            StatsModifier.AttackDamage.FlatBonus = 5 + 9 * spell.CastInfo.SpellLevel + .1f * ap;
            unit.AddStatModifier(StatsModifier);
            if (unit is Champion ally && buff.SourceUnit is Champion contributor) ally.RecordSupportContribution(contributor);
            ApiEventManager.OnTakeDamage.AddListener(this, unit, Damaged);
        }
        private void Damaged(DamageData data) { if (_shield.IsExpired) RemoveBuff(_buff); }
        public void OnUpdate(float diff) { if (_shield.IsExpired || _buff.TargetUnit.IsDead) RemoveBuff(_buff); }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell)
        { unit.RemoveShield(_shield); ApiEventManager.RemoveAllListenersForOwner(this); }
    }

    public class JannaHowlingGaleKnockup : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.KNOCKUP, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier => null;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell) { unit.ApplyKnockup(buff.Duration, buff.SourceUnit); }
    }
    public class JannaMonsoonKnockback : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.KNOCKBACK, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier => null;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell) { unit.ApplyKnockup(buff.Duration, buff.SourceUnit, 0); }
    }
}
