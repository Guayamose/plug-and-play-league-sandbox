// Original runtime adaptation. Local Volley Effect2/Effect3 and Riot DDragon4.20.1: 7 arrows, 40..80+1 total AD.
// Jorge74f9720 and Chronobreak6dcac29 fan designs reviewed; their damage/count/cooldown discrepancies are documented.
using System;
using System.Collections.Generic;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Spells
{
    public class Volley : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true };
        public void OnActivate(ObjAIBase owner, Spell spell) => ApiEventManager.OnCanCast.AddListener(this, owner,
            (unit, requested) => requested != spell || AsheRules.ReadyCaster(spell, 5), false);
        public void OnDeactivate(ObjAIBase owner, Spell spell) => ApiEventManager.RemoveAllListenersForOwner(this);
        public void OnSpellPostCast(Spell spell)
        {
            if (!AsheRules.ReadyCaster(spell, 5)) return;
            var owner = spell.CastInfo.Owner;
            var context = new VolleyCast(owner, spell, 30 + 10 * spell.CastInfo.SpellLevel + owner.Stats.AttackDamage.Total);
            var aim = AsheRules.Aim(spell, 1200) - owner.Position;
            // SpellData CastConeAngle is half-angle24.32deg; seven evenly spaced arrows include both edges.
            for (int i = 0; i < 7; ++i)
            {
                var angle = (-24.32f + i * 48.64f / 6f) * MathF.PI / 180f;
                var rotated = new Vector2(aim.X * MathF.Cos(angle) - aim.Y * MathF.Sin(angle), aim.X * MathF.Sin(angle) + aim.Y * MathF.Cos(angle));
                var extra = owner.Spells[(short)SpellSlotType.ExtraSlots];
                if (!(extra.Script is VolleyAttack arrow)) return;
                arrow.Prepare(context);
                var end = owner.Position + rotated;
                SpellCast(owner, 0, SpellSlotType.ExtraSlots, end, end, true, owner.Position, overrideForceLevel: spell.CastInfo.SpellLevel);
            }
        }
    }
    public sealed class VolleyCast
    {
        private readonly HashSet<uint> _hit = new HashSet<uint>();
        private readonly ObjAIBase _owner;
        private readonly Spell _parent;
        private readonly float _damage;
        private readonly int _qRank;
        public VolleyCast(ObjAIBase owner, Spell parent, float damage) { _owner = owner; _parent = parent; _damage = damage; _qRank = owner.Spells[0].CastInfo.SpellLevel; }
        public void Hit(SpellMissile missile, AttackableUnit target)
        {
            if (missile.IsToRemove() || !AsheRules.MobileEnemy(_owner, target)) return;
            missile.SetToRemove();
            if (!_hit.Add(target.NetId)) return;
            target.TakeDamage(_owner, _damage, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
            if (_qRank > 0 && !target.IsDead)
            {
                var slow = AddBuff("AsheFrostSlow", 2f, 1, _parent, target, _owner);
                (slow?.BuffScript as Buffs.AsheFrostSlow)?.SetFraction(AsheRules.FrostFraction(_qRank));
            }
        }
    }
    public class VolleyAttack : ISpellScript
    {
        private VolleyCast _next;
        public void Prepare(VolleyCast cast) { _next = cast; }
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = false, IsDamagingSpell = true,
            MissileParameters = new MissileParameters { Type = MissileType.Circle } };
        public void OnActivate(ObjAIBase owner, Spell spell) => ApiEventManager.OnLaunchMissile.AddListener(this, spell, Launched, false);
        public void OnDeactivate(ObjAIBase owner, Spell spell) => ApiEventManager.RemoveAllListenersForOwner(this);
        private void Launched(Spell spell, SpellMissile missile)
        {
            var context = _next;
            _next = null;
            if (context == null) return; // Auxiliary casts cannot manufacture an independent Volley hit context.
            var listener = new ArrowListener(context);
            ApiEventManager.OnSpellMissileHit.AddListener(listener, missile, listener.Hit, false);
            ApiEventManager.OnSpellMissileEnd.AddListener(listener, missile, listener.End, true);
        }
        private sealed class ArrowListener
        {
            private readonly VolleyCast _context;
            public ArrowListener(VolleyCast context) { _context = context; }
            public void Hit(SpellMissile missile, AttackableUnit target) { _context.Hit(missile, target); }
            public void End(SpellMissile missile) { ApiEventManager.RemoveAllListenersForOwner(this); }
        }
    }
}
