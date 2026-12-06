// Original adaptation for this server. Numeric data: LeagueSandbox-Default 4.20 / Riot DDragon 4.20.1.
// Donors reviewed: Jorge 74f9720 (scripts have no independent license found), Chronobreak 6dcac29 (AGPLv3).
// No donor runtime code is copied. Source discrepancies and remaining provisional Focus timings: docs/champions/adc-ashe.md.
using System;
using System.Numerics;
using GameServerCore.Enums;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.Buildings;
using LeagueSandbox.GameServer.GameObjects.SpellNS;

namespace Spells
{
    public static class AsheRules
    {
        public static bool Enemy(ObjAIBase owner, AttackableUnit target) => target != null && target != owner
            && target.Team != owner.Team && !target.IsDead && target.Status.HasFlag(StatusFlags.Targetable)
            && target.Stats.IsTargetable && target.GetIsTargetableToTeam(owner.Team);
        public static bool MobileEnemy(ObjAIBase owner, AttackableUnit target) => Enemy(owner, target)
            && target is ObjAIBase && !(target is ObjBuilding);
        public static bool ReadyCaster(Spell spell, int maxRank) => spell.CastInfo.Owner != null
            && !spell.CastInfo.Owner.IsDead && spell.CastInfo.SpellLevel > 0 && spell.CastInfo.SpellLevel <= maxRank;
        public static Vector2 Aim(Spell spell, float range)
        {
            var owner = spell.CastInfo.Owner;
            var direction = new Vector2(spell.CastInfo.TargetPositionEnd.X, spell.CastInfo.TargetPositionEnd.Z) - owner.Position;
            if (direction.LengthSquared() < 0.001f) direction = new Vector2(owner.Direction.X, owner.Direction.Z);
            if (direction.LengthSquared() < 0.001f) direction = Vector2.UnitX;
            return owner.Position + Vector2.Normalize(direction) * range;
        }
        public static float FrostFraction(int rank) => rank < 1 ? 0f : (10f + 5f * Math.Min(rank, 5)) / 100f;
    }
}
