// Malphite 4.20 adaptation. Logic reference: Chronobreak AGPL-3.0, commit
// 6dcac298fb641547f69d4a9d8c5160165484e7a2, CBProject-Converted/Spells/MalphiteShield*.cs and MalphiteCleave.cs.
// Data/formula provenance and historical discrepancies: docs/champions/top-malphite.md.
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace CharScripts
{
    public class CharScriptMalphite : ICharScript
    {
        private ObjAIBase _owner;
        private DamageShield _shield;
        private float _undamaged;
        public void OnActivate(ObjAIBase owner, Spell spell = null)
        {
            _owner = owner;
            _undamaged = 10000; // A freshly spawned Malphite begins with Granite Shield ready.
            ApiEventManager.OnTakeDamage.AddListener(this, owner, OnDamage, false);
            ApiEventManager.OnHitUnit.AddListener(this, owner, Cleave, false);
        }
        private void OnDamage(DamageData data)
        {
            if (data.PostMitigationDamage > 0 || data.AbsorbedDamage > 0) _undamaged = 0;
        }
        public void OnUpdate(float diff)
        {
            if (_owner.IsDead)
            {
                if (_shield != null) _owner.RemoveShield(_shield);
                _shield = null;
                _undamaged = 0;
                return;
            }
            _undamaged += diff;
            if (_undamaged < 10000) return;
            var amount = _owner.Stats.HealthPoints.Total * .1f;
            if (_shield == null || _shield.IsExpired || _shield.RemainingAmount != amount)
            {
                if (_shield != null) _owner.RemoveShield(_shield);
                _shield = _owner.AddShield(amount, float.MaxValue, ShieldType.Universal);
            }
            _undamaged = 10000;
        }
        private void Cleave(DamageData data)
        {
            var w = _owner.GetSpell("Obduracy");
            var rank = w == null ? 0 : w.CastInfo.SpellLevel;
            if (_owner.IsDead || rank < 1 || rank > 5 || !data.IsAutoAttack || !Spells.MalphiteRules.Enemy(_owner, data.Target)) return;
            var damage = data.Damage * (.22f + .08f * rank);
            var facing = new Vector2(_owner.Direction.X, _owner.Direction.Z);
            if (facing.LengthSquared() < .001f) facing = data.Target.Position - _owner.Position;
            // Donor cleave: targets within325 of primary, within200 of attacker and in front.
            foreach (var target in GetUnitsInRange(data.Target.Position, 325, true))
                if (target != data.Target && Spells.MalphiteRules.Enemy(_owner, target)
                    && Vector2.DistanceSquared(target.Position, data.Target.Position) <= 325 * 325
                    && Vector2.DistanceSquared(target.Position, _owner.Position) < 200 * 200
                    && Vector2.Dot(target.Position - _owner.Position, facing) > 0)
                    target.TakeDamage(_owner, damage, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell = null)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            if (_shield != null) owner.RemoveShield(_shield);
        }
    }
}
namespace Spells
{
    public static class MalphiteRules
    {
        public static bool Enemy(ObjAIBase owner, AttackableUnit target)
            => target is ObjAIBase && !target.IsDead && target.Team != owner.Team && target.Status.HasFlag(StatusFlags.Targetable);
        public static bool Learned(Spell spell, int max = 5)
            => !spell.CastInfo.Owner.IsDead && spell.CastInfo.SpellLevel >= 1 && spell.CastInfo.SpellLevel <= max;
    }
}



