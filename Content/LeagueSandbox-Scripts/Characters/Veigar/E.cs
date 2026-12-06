// Historical cage adapted from Chronobreak 6dcac298 CBProject-Converted/
// Spells/VeigarEventHorizon{,Marker,Prevent}.cs (GNU AGPL v3 at root).
// 4.20 package/DD ranks retained; obsolete donor cooldown override omitted.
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
using LeagueSandbox.GameServer.GameObjects.SpellNS.Sector;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Spells
{
    public class VeigarEventHorizon : ISpellScript
    {
        private sealed class Cage
        {
            public Vector2 Center;
            public float Remaining = 3000f;
            public float StunDuration;
            public readonly HashSet<uint> Hit = new HashSet<uint>();
            public readonly Dictionary<uint, Vector2> Previous = new Dictionary<uint, Vector2>();
        }
        private Spell _spell;
        private Cage _resolving;
        private readonly List<Cage> _cages = new List<Cage>();
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { TriggersSpellCasts = true, NotSingleTargetSpell = true, DoesntBreakShields = true };

        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            _spell = spell;
            ApiEventManager.OnSpellHit.AddListener(this, spell, OnHit);
        }
        public void OnSpellPostCast(Spell spell)
        {
            var rank = spell.CastInfo.SpellLevel;
            if (rank < 1 || rank > 5) return;
            var center = new Vector2(spell.CastInfo.TargetPositionEnd.X, spell.CastInfo.TargetPositionEnd.Z);
            var cage = new Cage { Center = center, StunDuration = 1.25f + .25f * rank };
            _cages.Add(cage);
            ApiFunctionManager.AddParticle(spell.CastInfo.Owner, null, "permission_desecrate_red_cas.troy", center, 3f);
            CheckBorder(cage, 0f);
        }

        private void CheckBorder(Cage cage, float diff)
        {
            _resolving = cage;
            try
            {
                foreach (var target in ApiFunctionManager.GetUnitsInRange(cage.Center, 1000f, true))
                {
                    if (!(target is Champion || target is Minion) || !_spell.SpellData.IsValidTarget(_spell.CastInfo.Owner, target)) continue;
                    var position = target.Position;
                    float distance = Vector2.Distance(position, cage.Center);
                    // Border contact includes the target's gameplay hitbox.
                    bool border = Math.Abs(distance - 350f) <= Math.Max(5f, target.CollisionRadius);
                    if (cage.Previous.TryGetValue(target.NetId, out var previous))
                    {
                        float oldDistance = Vector2.Distance(previous, cage.Center);
                        // Sweep continuous movement across the perimeter. A discontinuous blink
                        // only tests its landing position, so it can skip the wall.
                        float travel = Vector2.Distance(previous, position);
                        float allowance = target.Stats.MoveSpeed.Total * diff * .001f + 10f;
                        bool continuous = travel <= allowance || (target is ObjAIBase ai && ai.MovementParameters != null);
                        border |= continuous && ((oldDistance < 350f && distance >= 350f) || (oldDistance > 350f && distance <= 350f));
                    }
                    cage.Previous[target.NetId] = position;
                    if (border && !cage.Hit.Contains(target.NetId)) _spell.ApplyEffects(target);
                }
            }
            finally { _resolving = null; }
        }
        private void OnHit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            var cage = _resolving;
            if (cage == null || target == null || target.IsDead || !cage.Hit.Add(target.NetId)) return;
            var buff = ApiFunctionManager.AddBuff("VeigarEventHorizonStun", cage.StunDuration, 1, spell, target, spell.CastInfo.Owner);
            if (buff != null && target.HasBuff(buff) && target.Status.HasFlag(StatusFlags.Stunned)
                && target is Champion victim && spell.CastInfo.Owner is Champion contributor)
                victim.RecordAssistContribution(contributor);
        }
        public void OnUpdate(float diff)
        {
            for (int i = _cages.Count - 1; i >= 0; --i)
            {
                var cage = _cages[i];
                cage.Remaining -= diff;
                if (cage.Remaining <= 0) { _cages.RemoveAt(i); continue; }
                CheckBorder(cage, diff);
            }
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            _cages.Clear();
            _resolving = null;
        }
    }
}
