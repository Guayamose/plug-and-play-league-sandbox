// Adapted from Chronobreak AGPL-3.0 Landslide (6dcac298). Corrected to4.20: .3armor+.2AP, AS debuff3s.
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class Landslide : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true, NotSingleTargetSpell = true };
        public void OnSpellPostCast(Spell spell)
        {
            if (!MalphiteRules.Learned(spell)) return;
            var owner = spell.CastInfo.Owner;
            var damage = 20 + 40 * spell.CastInfo.SpellLevel + .3f * owner.Stats.Armor.Total + .2f * owner.Stats.AbilityPower.Total;
            AddParticleTarget(owner, owner, "landslide_nova.troy", owner, 1);
            foreach (var target in GetUnitsInRange(owner.Position, 400, true))
                if (MalphiteRules.Enemy(owner, target) && Vector2.DistanceSquared(owner.Position, target.Position) <= 400 * 400)
                {
                    target.TakeDamage(owner, damage, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
                    AddBuff("LandslideDebuff", 3, 1, spell, target, owner);
                }
        }
    }
}
