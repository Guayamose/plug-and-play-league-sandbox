// SPDX-License-Identifier: AGPL-3.0-only
// Movement behavior adapted from Chronobreak 6dcac298 Spells/BusterShot.cs
// (AGPL v3). CC uses buff-owned status composition rather than global flags.
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Buffs
{
    public class BusterShot : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.KNOCKBACK, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            var direction = unit.Position - buff.SourceUnit.Position;
            if (direction.LengthSquared() < .001f) direction = Vector2.UnitX;
            var distance = Spells.TristanaRules.RDistance(spell.CastInfo.SpellLevel);
            var destination = unit.Position + Vector2.Normalize(direction) * distance;
            // Resolve any previous dash before attaching the new move-end listener.
            // The engine owns interruption, CC immunity and assist attribution.
            if (!unit.ApplyKnockback(destination, distance / 1500, buff.SourceUnit, 5))
            {
                buff.DeactivateBuff();
                return;
            }
            buff.SetStatusEffect(StatusFlags.Stunned, true);
            ApiEventManager.OnMoveEnd.AddListener(this, unit, moved => buff.DeactivateBuff());
            ApiEventManager.OnDeath.AddListener(this, unit, death => buff.DeactivateBuff());
        }
    }
}

