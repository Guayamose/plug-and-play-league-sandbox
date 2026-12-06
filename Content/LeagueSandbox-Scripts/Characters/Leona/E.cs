// Adaptation of Chronobreak Converted LeonaZenithBlade/Missile (AGPL-3.0).
using System.Collections.Generic;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Sector;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class LeonaZenithBlade : ISpellScript
    {
        private Spell _spell;
        private bool _initialized;
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true };
        public void OnActivate(ObjAIBase owner, Spell spell) { _spell = spell; }
        public void OnUpdate(float diff)
        {
            if (_initialized) return;
            _initialized = true;
            _spell.SetOverrideCastRange(900);
        }
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (owner.IsDead || spell.CastInfo.SpellLevel < 1) return;
            var end = new Vector2(spell.CastInfo.TargetPosition.X, spell.CastInfo.TargetPosition.Z);
            var delta = end - owner.Position;
            if (delta.LengthSquared() < .01f) delta = Vector2.UnitX;
            end = owner.Position + Vector2.Normalize(delta) * 900;
            SpellCast(owner, 1, SpellSlotType.ExtraSlots, end, end, true, Vector2.Zero, overrideForceLevel: spell.CastInfo.SpellLevel);
        }
    }
    public class LeonaZenithBladeMissile : ISpellScript
    {
        private class Flight
        {
            public ObjAIBase Owner;
            public float Damage;
            public Champion Last;
            public float LastDistance = -1;
            public Vector2 Start;
            public HashSet<AttackableUnit> Hit = new HashSet<AttackableUnit>();
        }
        private readonly Dictionary<SpellMissile, Flight> _flights = new Dictionary<SpellMissile, Flight>();
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        {
            MissileParameters = new MissileParameters { Type = MissileType.Circle }, IsDamagingSpell = true, NotSingleTargetSpell = true
        };
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            ApiEventManager.OnSpellHit.AddListener(this, spell, OnHit);
            ApiEventManager.OnLaunchMissile.AddListener(this, spell, OnLaunch);
            ApiEventManager.OnDeath.AddListener(this, owner, OnDeath);
        }
        private void OnLaunch(Spell spell, SpellMissile missile)
        {
            var owner = spell.CastInfo.Owner;
            var rank = spell.CastInfo.SpellLevel;
            if (owner.IsDead || rank < 1 || rank > 5) return;
            if (missile == null) return;
            _flights.Add(missile, new Flight { Owner = owner, Start = owner.Position, Damage = 20 + 40 * rank + .4f * owner.Stats.AbilityPower.Total });
            ApiEventManager.OnSpellMissileEnd.AddListener(this, missile, OnEnd, true);
        }
        private void OnHit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            if (missile == null || !_flights.TryGetValue(missile, out var flight) || flight.Owner.IsDead ||
                !LeonaRules.Enemy(flight.Owner, target) || !flight.Hit.Add(target)) return;
            if (target is Champion champion)
            {
                var distance = Vector2.DistanceSquared(flight.Start, target.Position);
                if (distance >= flight.LastDistance) { flight.Last = champion; flight.LastDistance = distance; }
            }
            target.TakeDamage(flight.Owner, flight.Damage, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
            LeonaRules.Mark(spell, target);
        }
        private void OnEnd(SpellMissile missile)
        {
            if (!_flights.TryGetValue(missile, out var flight)) return;
            _flights.Remove(missile);
            if (flight.Owner.IsDead || flight.Last == null || !LeonaRules.Enemy(flight.Owner, flight.Last)) return;
            AddBuff("LeonaZenithBladeRoot", .5f, 1, missile.SpellOrigin, flight.Last, flight.Owner);
            ForceMovement(flight.Owner, flight.Last, "Spell3", 1900, 0, 0, 0, 1.25f, movementOrdersType: ForceMovementOrdersType.CANCEL_ORDER);
        }
        private void OnDeath(DeathData data)
        {
            var missiles = new List<SpellMissile>(_flights.Keys);
            _flights.Clear();
            foreach (var missile in missiles) { ApiEventManager.OnSpellMissileEnd.RemoveListener(this, missile); missile.SetToRemove(); }
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) { OnDeath(null); ApiEventManager.RemoveAllListenersForOwner(this); }
    }
}
