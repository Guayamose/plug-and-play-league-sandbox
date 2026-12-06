// SPDX-License-Identifier: AGPL-3.0-only
// Riot 4.20.0.315 / DDragon 4.20.1 rank tables. Movement curve adapted from
// Chronobreak 6dcac298 Spells/RocketJump.cs (AGPL v3). See adc-tristana.md.
using System;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class RocketJump : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true, NotSingleTargetSpell = true, DoesntBreakShields = true };
        private ObjAIBase _owner;
        private Spell _spell;
        private bool _jumping;
        private float _damage, _duration;
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            _owner = owner; _spell = spell;
            ApiEventManager.OnCanCast.AddListener(this, owner, (unit, candidate) => candidate != spell ||
                (TristanaRules.Ready(owner, spell) && !_jumping && !owner.Status.HasFlag(StatusFlags.Rooted) && owner.Status.HasFlag(StatusFlags.CanMove)));
            ApiEventManager.OnMoveSuccess.AddListener(this, owner, Land);
            ApiEventManager.OnMoveFailure.AddListener(this, owner, unit => _jumping = false);
            ApiEventManager.OnDeath.AddListener(this, owner, death => _jumping = false);
        }
        public void OnSpellPostCast(Spell spell)
        {
            if (!TristanaRules.Ready(_owner, spell) || _jumping || _owner.Status.HasFlag(StatusFlags.Rooted)) return;
            var end = new Vector2(spell.CastInfo.TargetPosition.X, spell.CastInfo.TargetPosition.Z);
            var delta = end - _owner.Position;
            if (!float.IsFinite(delta.X) || !float.IsFinite(delta.Y)) return;
            var distance = Math.Min(delta.Length(), 900);
            if (delta.LengthSquared() > 900 * 900) end = _owner.Position + Vector2.Normalize(delta) * 900;
            _damage = TristanaRules.WDamage(spell.CastInfo.SpellLevel, _owner.Stats.AbilityPower.Total);
            _duration = TristanaRules.WSlowDuration(spell.CastInfo.SpellLevel);
            _jumping = true;
            if (distance < .01f) { Land(_owner); return; }
            var speed = distance >= 500 ? 1200 : distance >= 400 ? 1100 : distance >= 300 ? 1025 : distance >= 200 ? 975 : 800;
            var gravity = distance >= 600 ? 50 : distance >= 500 ? 80 : distance >= 400 ? 100 : distance >= 300 ? 120 : distance >= 200 ? 150 : distance >= 100 ? 300 : 1000;
            ForceMovement(_owner, "Spell2", end, speed, distance, gravity, 0, false);
        }
        private void Land(AttackableUnit unit)
        {
            if (!_jumping) return;
            _jumping = false;
            if (_owner.IsDead) return;
            // SpellData.CastRadius=270 differs from the older donor's 300/350.
            foreach (var target in GetUnitsInRange(_owner.Position, _spell.SpellData.CastRadius[0], true))
            {
                if (!TristanaRules.Enemy(_owner, target)) continue;
                target.TakeDamage(_owner, _damage, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
                if (!target.IsDead) AddBuff("RocketJumpSlow", _duration, 1, _spell, target, _owner);
            }
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) { _jumping = false; ApiEventManager.RemoveAllListenersForOwner(this); }
    }
}

