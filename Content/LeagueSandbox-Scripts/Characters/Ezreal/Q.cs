// Adapted from LeagueSandbox/Jorge Q.cs, commit74f9720dd1873385ecf3cf56cfaedad516b180f7.
// Numbers: pinned data and Riot Data Dragon4.20.1. See docs/champions/adc.md.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Sector;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class EzrealMysticShot : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true };
        public void OnSpellPostCast(Spell spell)
        {
            var end = EzrealKit.End(spell, 1150);
            var extra = spell.CastInfo.Owner.SkinID == 5 ? 3 : 0;
            spell.CastInfo.Owner.Spells[(short)((int)SpellSlotType.ExtraSlots + extra)]
                .Script.ScriptMetadata.MissileParameters.OverrideEndPosition = end;
            SpellCast(spell.CastInfo.Owner, extra,
                SpellSlotType.ExtraSlots, end, end, true, spell.CastInfo.Owner.Position,
                overrideForceLevel: spell.CastInfo.SpellLevel);
        }
    }
    public class EzrealMysticShotPulseMissile : EzrealMysticShotMissile { }
    public class EzrealMysticShotMissile : EzrealMissileScript
    {
        public override SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        {
            IsDamagingSpell = true, MissileParameters = new MissileParameters { Type = MissileType.Circle }
        };
        protected override void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            if (missile == null || missile.IsToRemove() || !EzrealKit.Enemy(Owner, target)
                || !Casts.TryGetValue(missile, out var cast) || cast.Level < 1 || cast.Level > 5 || !cast.Hit.Add(target.NetId)) return;
            // Remove first, before re-entrant on-hit effects.
            missile.SetToRemove();
            var primary = Owner.Spells[0].SpellData;
            var damage = 15 + 20 * cast.Level + cast.AttackDamage * primary.AttackDamageCoefficient
                + cast.AbilityPower * primary.MagicDamageCoefficient;
            var data = new DamageData
            {
                Attacker = Owner, Target = target, Damage = damage, IsAutoAttack = true,
                DamageType = DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource = DamageSource.DAMAGE_SOURCE_ATTACK,
                PostMitigationDamage = target.Stats.GetPostMitigationDamage(damage, DamageType.DAMAGE_TYPE_PHYSICAL, Owner)
            };
            ApiEventManager.OnHitUnit.Publish(Owner, data);
            data.PostMitigationDamage = target.Stats.GetPostMitigationDamage(data.Damage, data.DamageType, Owner);
            target.TakeDamage(data, false, spell);
            for (short slot = 0; slot < 4; slot++) Owner.Spells[slot].LowerCooldown(1);
            EzrealKit.Passive(spell);
        }
    }
}
