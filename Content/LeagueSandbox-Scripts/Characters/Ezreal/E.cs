// Adapted from LeagueSandbox/Jorge E.cs, commit74f9720dd1873385ecf3cf56cfaedad516b180f7.
// Radius750: Chronobreak converted EzrealArcaneShift.cs, commit6dcac298fb641547f69d4a9d8c5160165484e7a2.
// Damage and blink range: pinned data/Riot Data Dragon4.20.1. See docs/champions/adc.md.
using System.Linq;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Sector;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class EzrealArcaneShift : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true, CastingBreaksStealth = true };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            var destination = new Vector2(spell.CastInfo.TargetPosition.X, spell.CastInfo.TargetPosition.Z);
            var delta = destination - owner.Position;
            if (delta.LengthSquared() > 475 * 475) destination = owner.Position + Vector2.Normalize(delta) * 475;
            TeleportTo(owner, destination.X, destination.Y);
            var target = GetUnitsInRange(owner.Position, 750, true).Where(u => EzrealKit.Enemy(owner, u))
                .OrderBy(u => Vector2.DistanceSquared(u.Position, owner.Position)).ThenBy(u => u.NetId).FirstOrDefault();
            if (target == null) return;
            AddUnitPerceptionBubble(target, 100, 1, owner.Team);
            // A zero-distance target has no flight segment; the engine rejects such a missile.
            if (Vector2.DistanceSquared(owner.Position, target.Position) < 0.01f)
            {
                target.TakeDamage(owner, 25 + 50 * spell.CastInfo.SpellLevel + 0.75f * owner.Stats.AbilityPower.Total,
                    DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false, spell);
                EzrealKit.Passive(spell);
            }
            else SpellCast(owner, 1, SpellSlotType.ExtraSlots, true, target, owner.Position,
                overrideForceLevel: spell.CastInfo.SpellLevel);
        }
    }
    public class EzrealArcaneShiftMissile : EzrealMissileScript
    {
        public override SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        {
            IsDamagingSpell = true, MissileParameters = new MissileParameters { Type = MissileType.Target }
        };
        protected override void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            if (missile == null || !EzrealKit.Enemy(Owner, target) || !Casts.TryGetValue(missile, out var cast)
                || cast.Level < 1 || cast.Level > 5 || !cast.Hit.Add(target.NetId)) return;
            target.TakeDamage(Owner, 25 + 50 * cast.Level + 0.75f * cast.AbilityPower,
                DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false, spell);
            EzrealKit.Passive(spell);
        }
    }
}
