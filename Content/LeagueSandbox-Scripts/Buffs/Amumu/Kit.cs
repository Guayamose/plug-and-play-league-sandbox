// Adapted from Jorge 74f9720 Amumu buffs. All mutable state belongs to each buff instance.
using System;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Buffs
{
    public class CursedTouch : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.SHRED, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            var level = buff.SourceUnit.Stats.Level;
            StatsModifier.MagicResist.FlatBonus = -(level >= 13 ? 35f : level >= 7 ? 25f : 15f);
            unit.AddStatModifier(StatsModifier);
        }
    }
    public class AuraofDespair : IBuffGameScript
    {
        private ObjAIBase _owner;
        private Spell _spell;
        private Buff _buff;
        private float _elapsed;
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.AURA, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _owner = buff.SourceUnit; _spell = spell; _buff = buff;
            _spell.SetSpellToggle(true);
        }
        public void OnUpdate(float diff)
        {
            if (_owner.IsDead) { RemoveBuff(_buff); return; }
            _elapsed += diff;
            while (_elapsed >= 500f)
            {
                _elapsed -= 500f;
                if (_owner.Stats.CurrentMana < 4f) { RemoveBuff(_buff); return; }
                _owner.Stats.CurrentMana -= 4f;
                int rank = _spell.CastInfo.SpellLevel;
                foreach (var target in GetUnitsInRange(_owner.Position, 300f, true))
                    if (target is ObjAIBase && !(target is BaseTurret) && target.Team != _owner.Team && target.Status.HasFlag(StatusFlags.Targetable))
                    {
                        // DDragon 4.20.1: (8/12/16/20/24 + (1/1.5/2/2.5/3 + .01 AP)% maxHP) each second.
                        float damage = 0.5f * (4f + 4f * rank + (0.005f + 0.005f * rank + 0.0001f * _owner.Stats.AbilityPower.Total) * target.Stats.HealthPoints.Total);
                        target.TakeDamage(_owner, damage, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLPERSIST, false);
                    }
            }
        }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell) { _spell.SetSpellToggle(false); }
    }
    public class CurseoftheSadMummyCastEffects : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.SNARE, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            buff.SetStatusEffect(StatusFlags.Rooted, true);
            buff.SetStatusEffect(StatusFlags.Disarmed, true);
        }
    }
}
