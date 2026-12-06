// Adapted from Jorge 74f9720 HungeringStrike; 4.20 data/formula corrections.
using System;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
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
    public class HungeringStrike : ISpellScript
    {
        private AttackableUnit _target;
        private bool _pending;
        public SpellScriptMetadata ScriptMetadata { get; } = new() { TriggersSpellCasts = true, IsDamagingSpell = true };
        public void OnActivate(ObjAIBase owner, Spell spell) => ApiEventManager.OnSpellHit.AddListener(this, spell, OnHit);
        public void OnDeactivate(ObjAIBase owner, Spell spell) => ApiEventManager.RemoveAllListenersForOwner(this);
        public void OnSpellPreCast(ObjAIBase owner, Spell spell, AttackableUnit target, Vector2 start, Vector2 end)
        { _target = target; _pending = true; }
        public void OnSpellPostCast(Spell spell)
        {
            if (_pending && _target != null) spell.ApplyEffects(_target);
        }
        private void OnHit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            if (!_pending || target != _target) return;
            _pending = false;
            var owner = spell.CastInfo.Owner;
            var rank = spell.CastInfo.SpellLevel;
            if (rank < 1 || rank > 5 || owner.IsDead || target is not ObjAIBase || target.IsDead
                || target.Team == owner.Team || !target.Status.HasFlag(StatusFlags.Targetable)
                || Vector2.DistanceSquared(owner.Position, target.Position) > 400 * 400) return;
            var damage = 25 + 50 * rank;
            var baseDamage = target is Champion ? Math.Max(damage, target.Stats.HealthPoints.Total * (.06f + .02f * rank)) : damage;
            var result = target.TakeDamage(owner, baseDamage + owner.Stats.AbilityPower.Total,
                DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
            owner.TakeHeal(owner, .8f * result.HealthDamage);
            AddParticleTarget(owner, target, "HungeringStrike_tar.troy", target, 1f, 1f);
        }
    }
}
