// Original adaptation of 4.20 client spell data. Riot's 4.21 notes explicitly
// changed the nontracking attack fireball into a tracking spell; that later
// behavior is deliberately excluded. See OBJECTIVES_4_20.md for evidence limits.
using System;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Spells
{
    public class DragonFireBall : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        {
            DoesntBreakShields = true,
            NotSingleTargetSpell = true,
            IsDamagingSpell = true
        };
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            ScriptMetadata.TriggersSpellCasts = !spell.CastInfo.IsAutoAttack;
            if (ScriptMetadata.TriggersSpellCasts)
                ApiEventManager.OnSpellPostCast.AddListener(this, spell, OnSpellPostCast);
            ApiEventManager.OnLaunchAttack.AddListener(this, owner, attack =>
            {
                if (attack != spell || attack.CastInfo.Targets.Count == 0) return;
                CreateFireball(attack);
            });
            ApiEventManager.OnLaunchMissile.AddListener(this, spell, Launch);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) => ApiEventManager.RemoveAllListenersForOwner(this);
        public void OnSpellPostCast(Spell spell)
        {
            if (!spell.CastInfo.IsAutoAttack) CreateFireball(spell);
        }
        private void CreateFireball(Spell spell)
        {
            var target = spell.CastInfo.Targets.Count > 0 ? spell.CastInfo.Targets[0].Unit : null;
            var destination = target?.Position ?? new Vector2(spell.CastInfo.TargetPositionEnd.X, spell.CastInfo.TargetPositionEnd.Z);
            var wasAutoAttack = spell.CastInfo.IsAutoAttack;
            try
            {
                // Circle missiles have no TargetUnit. Disable only their
                // engine auto-attack collision callback; the endpoint context
                // below explicitly applies the original attack damage tags.
                spell.CastInfo.IsAutoAttack = false;
                spell.CreateSpellMissile(new MissileParameters { Type = MissileType.Circle, OverrideEndPosition = destination });
            }
            finally { spell.CastInfo.IsAutoAttack = wasAutoAttack; }
        }
        private void Launch(Spell spell, SpellMissile missile)
        {
            if (!(missile is SpellCircleMissile circle)) return;
            var context = new Fireball(spell.CastInfo.Owner, spell, circle.Destination);
            ApiEventManager.OnSpellMissileEnd.AddListener(context, missile, context.End, true);
        }
        private sealed class Fireball
        {
            private readonly ObjAIBase _owner;
            private readonly Spell _spell;
            private readonly Vector2 _destination;
            public Fireball(ObjAIBase owner, Spell spell, Vector2 destination)
            { _owner = owner; _spell = spell; _destination = destination; }
            public void End(SpellMissile missile)
            {
                ApiEventManager.RemoveAllListenersForOwner(this);
                // A reset/despawn removal must not create a remote explosion.
                if (Vector2.DistanceSquared(missile.Position, _destination) > .01f) return;
                // CastRadius=100 in DragonFireBall's 4.20 client data. Damage
                // is resolved where it was aimed; moving out avoids the attack.
                var radius = _spell.SpellData.CastRadius[0];
                foreach (var target in GetUnitsInRangeOld(_destination, radius, true))
                {
                    if (!(target is ObjAIBase) || target == _owner || target.Team == _owner.Team
                        || target.IsDead || !target.GetIsTargetableToTeam(_owner.Team)
                        || !target.Status.HasFlag(StatusFlags.Targetable)) continue;
                    var reach = radius + target.CollisionRadius;
                    if (Vector2.DistanceSquared(target.Position, _destination) > reach * reach) continue;
                    var damage = new DamageData
                    {
                        Attacker = _owner, Target = target, Damage = _owner.Stats.AttackDamage.Total,
                        DamageType = DamageType.DAMAGE_TYPE_PHYSICAL,
                        DamageSource = DamageSource.DAMAGE_SOURCE_ATTACK, IsAutoAttack = true
                    };
                    ApiEventManager.OnHitUnit.Publish(_owner, damage);
                    damage.PostMitigationDamage = target.Stats.GetPostMitigationDamage(damage.Damage, damage.DamageType, _owner);
                    target.TakeDamage(damage, DamageResultType.RESULT_NORMAL);
                }
            }
        }
    }
    // Both spellings occur in the original character/spell data, and this
    // runtime's script registry is case sensitive.
    public class DragonFireball : DragonFireBall { }
    public class DragonFireBall2 : DragonFireBall { }
    public class DragonFireball2 : DragonFireBall { }

    public class DragonTakeoff : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        {
            TriggersSpellCasts = true, DoesntBreakShields = true,
            NotSingleTargetSpell = true, CastTime = .6f, ChannelDuration = 1f
        };
        public void OnActivate(ObjAIBase owner, Spell spell)
            => ApiEventManager.OnSpellChannel.AddListener(this, spell, Takeoff);
        public void OnDeactivate(ObjAIBase owner, Spell spell)
            => ApiEventManager.RemoveAllListenersForOwner(this);
        private void Takeoff(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            var radius = spell.SpellData.CastRadius[0];
            foreach (var target in GetUnitsInRangeOld(owner.Position, radius, true))
            {
                if (!(target is ObjAIBase) || target == owner || target.Team == owner.Team
                    || target.IsDead || !target.GetIsTargetableToTeam(owner.Team)) continue;
                var reach = radius + target.CollisionRadius;
                if (Vector2.DistanceSquared(owner.Position, target.Position) > reach * reach) continue;
                // Bounded reconstruction: hold victims airborne for the
                // source's one-second channel. The historical knockback
                // distance/duration are not encoded in this client data.
                target.ApplyKnockup(ScriptMetadata.ChannelDuration, owner);
            }
        }
    }
}
