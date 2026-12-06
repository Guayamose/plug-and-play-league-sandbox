// Adapted from Chronobreak AGPL-3.0 UFSlash / UnstoppableForceMarker (6dcac298).
// The marker rejects roots, charms, slows, fear, sleep, stun, taunt and suppression.
// Uses real engine airborne motion; height300 is presentation, not a verified4.20 constant.
// CastRadius270 is client data, while the old server donor queries300. Current
// All immunity also exceeds the enumerated donor categories. Neither choice is
// certified4.20; see MalphiteTests/sources/historical-evidence.json.
using System;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class UFSlash : ISpellScript
    {
        private ObjAIBase _owner;
        private Spell _spell;
        private IDisposable _immunity;
        private bool _dashing;
        private int _rank;
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { TriggersSpellCasts = true, IsDamagingSpell = true, NotSingleTargetSpell = true };
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            _owner = owner; _spell = spell;
            ApiEventManager.OnCanCast.AddListener(this, owner, (unit, requested) => requested != spell || owner.CanMove(), false);
            ApiEventManager.OnMoveSuccess.AddListener(this, owner, Arrived, false);
            ApiEventManager.OnMoveFailure.AddListener(this, owner, Failed, false);
        }
        public void OnSpellPostCast(Spell spell)
        {
            if (!MalphiteRules.Learned(spell, 3) || !_owner.CanMove()) return;
            var end = new Vector2(spell.CastInfo.TargetPositionEnd.X, spell.CastInfo.TargetPositionEnd.Z);
            var offset = end - _owner.Position;
            if (offset.LengthSquared() > 1000 * 1000) end = _owner.Position + Vector2.Normalize(offset) * 1000;
            Finish();
            _rank = spell.CastInfo.SpellLevel;
            _immunity = _owner.BeginCrowdControlImmunity(CrowdControlImmunityType.All);
            _dashing = true;
            AddParticleTarget(_owner, _owner, "UnstoppableForce_cas.troy", _owner, 1.5f);
            _owner.DashToLocation(end, _owner.GetMoveSpeed() + 1000, "Spell4", consideredCC: true);
        }
        private void Arrived(AttackableUnit unit)
        {
            if (!_dashing) return;
            Finish();
            if (_owner.IsDead) return;
            var damage = 100 + 100 * _rank + _owner.Stats.AbilityPower.Total;
            foreach (var target in GetUnitsInRange(_owner.Position, 270, true))
                if (MalphiteRules.Enemy(_owner, target) && Vector2.DistanceSquared(target.Position, _owner.Position) <= 270 * 270)
                {
                    target.TakeDamage(_owner, damage, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
                    target.ApplyKnockup(1.5f, _owner);
                    AddParticleTarget(_owner, target, "UnstoppableForce_tar.troy", target, 1);
                }
        }
        private void Failed(AttackableUnit unit) => Finish();
        private void Finish() { _dashing = false; _immunity?.Dispose(); _immunity = null; }
        public void OnUpdate(float diff) { if (_owner.IsDead) Finish(); }
        public void OnDeactivate(ObjAIBase owner, Spell spell)
        { Finish(); ApiEventManager.RemoveAllListenersForOwner(this); }
    }
}


