// Adapted from LeagueSandbox Annie scripts, Jorge 74f9720. Formula: Riot Data Dragon 4.20.1.
using System;
using System.Numerics;
using System.Collections.Generic;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class Incinerate : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata => new SpellScriptMetadata
        { TriggersSpellCasts = true, IsDamagingSpell = true, NotSingleTargetSpell = true };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (owner.IsDead || spell.CastInfo.SpellLevel < 1) return;
            var stun = CharScripts.CharScriptAnnie.UseSpell(owner, true);
            var end = new Vector2(spell.CastInfo.TargetPositionEnd.X, spell.CastInfo.TargetPositionEnd.Z);
            var direction = end - owner.Position;
            if (direction.LengthSquared() < .001f) direction = new Vector2(owner.Direction.X, owner.Direction.Z);
            if (direction.LengthSquared() < .001f) direction = Vector2.UnitX;
            direction = Vector2.Normalize(direction);
            FaceDirection(owner.Position + direction, owner, false);
            // Retain donor half-angle 24.76 degrees; dot product handles angle wrap.
            var seen = new HashSet<uint>();
            foreach (var target in GetUnitsInRange(owner.Position, 625, true))
            {
                if (!seen.Add(target.NetId) || !spell.SpellData.IsValidTarget(owner, target)) continue;
                var delta = target.Position - owner.Position;
                var distance = delta.Length();
                if (distance > 625 + target.CollisionRadius) continue;
                var angle = distance > .001f ? MathF.Acos(Math.Clamp(Vector2.Dot(direction, delta / distance), -1, 1)) : 0;
                var edge = distance > .001f ? MathF.Asin(Math.Min(1, target.CollisionRadius / distance)) : MathF.PI;
                if (angle > 24.76f * MathF.PI / 180 + edge) continue;
                target.TakeDamage(owner, 25 + 45 * spell.CastInfo.SpellLevel + .85f * owner.Stats.AbilityPower.Total,
                    DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false, spell);
                if (stun > 0 && !target.IsDead) CharScripts.CharScriptAnnie.Stun(spell, target, stun);
            }
            AddParticleTarget(owner, owner, "Incinerate_cas", owner);
        }
    }
}
