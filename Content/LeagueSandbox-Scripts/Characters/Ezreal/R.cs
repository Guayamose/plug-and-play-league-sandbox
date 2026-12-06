// Adapted from LeagueSandbox/Jorge R.cs, commit74f9720dd1873385ecf3cf56cfaedad516b180f7.
// Riot Data Dragon4.20.1: 350/500/650+bonusAD+.9AP, minus10 percentage points per prior victim, floor30%.
// Chronobreak multiplicative .92 falloff is not used. See docs/champions/adc.md.
using System;
using GameServerCore.Enums;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Sector;
using LeagueSandbox.GameServer.Scripting.CSharp;
namespace Spells
{
    public class EzrealTrueshotBarrage : EzrealMissileScript
    {
        public override SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        {
            TriggersSpellCasts = true, IsDamagingSpell = true, CastTime = 1,
            MissileParameters = new MissileParameters { Type = MissileType.Circle }
        };
        protected override void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            if (missile == null || !EzrealKit.Enemy(Owner, target) || !Casts.TryGetValue(missile, out var cast)
                || cast.Level < 1 || cast.Level > 3 || !cast.Hit.Add(target.NetId)) return;
            var multiplier = Math.Max(0.3f, 1 - 0.1f * cast.EnemiesHit++);
            var damage = (200 + 150 * cast.Level + cast.BonusAttackDamage + 0.9f * cast.AbilityPower) * multiplier;
            target.TakeDamage(Owner, damage, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false, spell);
            EzrealKit.Passive(spell);
        }
    }
}
