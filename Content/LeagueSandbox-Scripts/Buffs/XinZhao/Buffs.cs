// Adapted from fork-jorge 74f9720dd1873385ecf3cf56cfaedad516b180f7; see PROVENANCE.md.
using System;
using System.Linq;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Buffs
{
    public class XenZhaoComboAutoFinish : IBuffGameScript
    {
        private Buff _buff;
        private ObjAIBase _owner;
        private Spell _q;
        private int _hits;
        private Particle _indicator;
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _buff = buff; _owner = (ObjAIBase)unit; _q = spell;
            _indicator = AddParticleTarget(_owner, _owner, "xenZiou_ChainAttack_indicator.troy", _owner, 5);
        }
        public void Empower(DamageData hit)
        {
            if (_buff.Elapsed() || _owner.IsDead || !XinZhaoScripts.Rules.Enemy(_owner, hit.Target)) return;
            _hits++;
            // Basic attack crit multiplication has already happened. The Q bonus does not crit.
            hit.Damage += 15 * _q.CastInfo.SpellLevel + .2f * _owner.Stats.AttackDamage.Total;
            for (short slot = 1; slot <= 3; slot++)
            {
                var other = _owner.Spells[slot];
                if (other.CurrentCooldown > 0) other.SetCooldown(Math.Max(0, other.CurrentCooldown - 1), true);
            }
            _buff.ResetTimeElapsed();
            if (_hits == 3)
            {
                hit.Target.ApplyKnockup(1, _owner);
                _buff.DeactivateBuff();
            }
        }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            RemoveParticle(_indicator);
            // Use the canonical rank/CDR calculation exactly once, at combo end.
            // This also runs when death removes the empowerment.
            _q.SetCooldown(_q.GetCooldown(), true);
        }
    }
    public class XenZhaoBattleCry : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            StatsModifier.AttackSpeed.PercentBaseBonus = .3f + .1f * spell.CastInfo.SpellLevel;
            unit.AddStatModifier(StatsModifier);
        }
    }
    public class XenZhaoPuncture : IBuffGameScript
    {
        private Particle _mark;
        private Buff _buff;
        private bool _ownsModifier;
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.SHRED, BuffAddType = BuffAddType.STACKS_AND_OVERLAPS, MaxStacks = 254 };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private void Apply(AttackableUnit unit)
        {
            _ownsModifier = true;
            StatsModifier.Armor.PercentBonus = -.15f;
            unit.AddStatModifier(StatsModifier);
        }
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _buff = buff;
            if (!unit.GetBuffsWithName("XenZhaoPuncture").Any(b => b != buff && !b.Elapsed() && b.BuffScript is XenZhaoPuncture p && p._ownsModifier)) Apply(unit);
            _mark = AddParticleTarget(buff.SourceUnit, unit, "xen_ziou_intimidate", unit, 3);
        }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            RemoveParticle(_mark);
            if (!_ownsModifier) return;
            var next = unit.GetBuffsWithName("XenZhaoPuncture").FirstOrDefault(b => b != buff && !b.Elapsed());
            if (next?.BuffScript is XenZhaoPuncture p) p.Apply(unit);
        }
    }
    public class XinEDebuff : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.SLOW, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            StatsModifier.MoveSpeed.PercentBonus = -(.20f + .05f * spell.CastInfo.SpellLevel);
            unit.AddStatModifier(StatsModifier);
        }
    }
    public class XenZhaoSweepArmor : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            StatsModifier.Armor.FlatBonus = (10 + 5 * spell.CastInfo.SpellLevel) * buff.StackCount;
            StatsModifier.MagicResist.FlatBonus = StatsModifier.Armor.FlatBonus;
            unit.AddStatModifier(StatsModifier);
        }
    }
}


