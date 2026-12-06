// Adapted from fork-jorge 74f9720dd1873385ecf3cf56cfaedad516b180f7; see PROVENANCE.md.
using System;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
using static XinZhaoScripts.Rules;

namespace Spells
{
    public class XenZhaoComboTarget : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (!Learned(spell)) return;
            owner.CancelAutoAttack(true);
            AddBuff("XenZhaoComboAutoFinish", 5, 1, spell, owner, owner);
            // Both historical server donors seal Q during the combo and start
            // its cooldown on the final strike/expiry, rather than activation.
            // OnCanCast owns the seal here; the buff owns the eventual cooldown.
            spell.SetCooldown(0, true);
        }
    }
    public class XenZhaoBattleCry : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (Learned(spell)) AddBuff("XenZhaoBattleCry", 5, 1, spell, owner, owner);
        }
    }
    public class XenZhaoSweep : ISpellScript
    {
        private ObjAIBase _owner;
        private Spell _spell;
        private AttackableUnit _target;
        private Particle _trail;
        private bool _charging;
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true };
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            _owner = owner; _spell = spell;
            ApiEventManager.OnMoveSuccess.AddListener(this, owner, Arrive);
            ApiEventManager.OnMoveFailure.AddListener(this, owner, Cancel);
        }
        public void OnSpellPostCast(Spell spell)
        {
            if (!Learned(spell) || spell.CastInfo.Targets.Count == 0) return;
            var target = spell.CastInfo.Targets[0].Unit;
            if (!Enemy(_owner, target) || Vector2.Distance(_owner.Position, target.Position) > spell.GetCurrentCastRange()) return;
            _target = target;
            _charging = true;
            _trail = AddParticleTarget(_owner, _owner, "xenZiou_AudaciousCharge_self_trail_01.troy", _owner);
            ForceMovement(_owner, target, "Spell3", 2200, 0, 0, 100, 1.5f, false);
        }
        private void Arrive(AttackableUnit owner)
        {
            if (!_charging) return;
            _charging = false;
            RemoveParticle(_trail); _trail = null;
            if (_owner.IsDead || !Enemy(_owner, _target) || Vector2.Distance(_owner.Position, _target.Position) > 250) return;
            if (_owner.CharScript is CharScripts.CharScriptXinZhao passive) passive.Challenge(_target, _spell);
            foreach (var unit in GetUnitsInRange(_target.Position, 250, true))
            {
                if (!Enemy(_owner, unit)) continue;
                AddBuff("XinEDebuff", 2, 1, _spell, unit, _owner);
                unit.TakeDamage(_owner, 35 + 35 * _spell.CastInfo.SpellLevel + .6f * _owner.Stats.AbilityPower.Total,
                    DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
                AddParticleTarget(_owner, unit, "xenZiou_AudaciousCharge_tar_03_unit_tar.troy", unit, 1);
            }
        }
        private void Cancel(AttackableUnit owner) { _charging = false; RemoveParticle(_trail); _trail = null; _target = null; }
        public void OnUpdate(float diff)
        {
            if (_charging && (_owner.IsDead || _target == null || _target.IsDead))
            {
                Cancel(_owner);
                _owner.SetDashingState(false, MoveStopReason.LostTarget);
            }
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) { Cancel(owner); ApiEventManager.RemoveAllListenersForOwner(this); }
    }
    public class XenZhaoParry : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true };
        public void OnSpellPostCast(Spell spell)
        {
            if (!Learned(spell)) return;
            var owner = spell.CastInfo.Owner;
            var rank = spell.CastInfo.SpellLevel;
            var count = 0;
            foreach (var unit in GetUnitsInRange(owner.Position, 500, true))
            {
                if (!Enemy(owner, unit)) continue;
                var damage = 75 + 100 * (rank - 1) + (owner.Stats.AttackDamage.Total - owner.Stats.AttackDamage.BaseValue) + .15f * unit.Stats.CurrentHealth;
                if (unit is Champion) count++;
                else damage = Math.Min(600, damage);
                unit.TakeDamage(owner, damage, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
                AddParticleTarget(owner, unit, "xenZiou_utl_tar.troy", unit, 1);
                if (!(owner.CharScript is CharScripts.CharScriptXinZhao passive && passive.IsChallenged(unit)) && !unit.IsDead)
                {
                    var direction = unit.Position - owner.Position;
                    if (direction.LengthSquared() < .01f) direction = Vector2.UnitX;
                    direction = Vector2.Normalize(direction);
                    unit.ApplyKnockback(unit.Position + direction * 450, .25f, owner, 80);
                }
            }
            if (count > 0) AddBuff("XenZhaoSweepArmor", 6, (byte)count, spell, owner, owner);
        }
    }
    // Declared extra spells are visual/compatibility entry points. Empowered damage
    // is resolved once in the ordinary attack hit path, never by a second cast.
    public class XenZhaoThrust : ISpellScript { public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata(); }
    public class XenZhaoThrust2 : XenZhaoThrust { }
    public class XenZhaoThrust3 : XenZhaoThrust { }
    public class XenZhaoPuncture : ISpellScript { public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata(); }
}


