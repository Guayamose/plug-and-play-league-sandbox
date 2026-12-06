// Adapted from LeagueSandbox/Jorge W.cs, commit74f9720dd1873385ecf3cf56cfaedad516b180f7.
// Historical source: Riot Data Dragon4.20.1, Essence Flux. See docs/champions/adc.md.
using System.Linq;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Sector;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class EzrealEssenceFlux : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true };
        public void OnSpellPostCast(Spell spell)
        {
            var end = EzrealKit.End(spell, 1000);
            spell.CastInfo.Owner.Spells[(short)((int)SpellSlotType.ExtraSlots + 2)]
                .Script.ScriptMetadata.MissileParameters.OverrideEndPosition = end;
            SpellCast(spell.CastInfo.Owner, 2, SpellSlotType.ExtraSlots, end, end, true,
                spell.CastInfo.Owner.Position, overrideForceLevel: spell.CastInfo.SpellLevel);
        }
    }
    public class EzrealEssenceFluxMissile : EzrealMissileScript
    {
        public override SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        {
            IsDamagingSpell = true, MissileParameters = new MissileParameters { Type = MissileType.Circle }
        };
        protected override void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            if (!(target is Champion) || target == Owner || target.IsDead || !target.GetIsTargetableToTeam(Owner.Team)
                || missile == null || !Casts.TryGetValue(missile, out var cast) || cast.Level < 1 || cast.Level > 5
                || !cast.Hit.Add(target.NetId)) return;
            if (target.Team == Owner.Team)
            {
                AddBuff("EzrealWBuff", 5, 1, spell, target, Owner, parent: cast);
                if (Owner is Champion champion) ((Champion)target).RecordSupportContribution(champion);
            }
            else target.TakeDamage(Owner, 25 + 45 * cast.Level + 0.8f * cast.AbilityPower,
                DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false, spell);
            EzrealKit.Passive(spell);
            // Essence Flux pierces champions and ignores minions.
        }
        public override void OnUpdate(float diff)
        {
            if (Owner == null || Owner.IsDead) return;
            foreach (var pair in Casts.ToArray())
            {
                var missile = pair.Key;
                var cast = pair.Value;
                if (missile.IsToRemove() || cast.SelfCaught) continue;
                var radius = missile.CollisionRadius + Owner.CollisionRadius;
                var touching = Vector2.DistanceSquared(missile.Position, Owner.Position) <= radius * radius;
                // Self-catch is armed only after the wave leaves its initial overlap with its caster.
                if (!touching) cast.SelfCatchArmed = true;
                else if (cast.SelfCatchArmed && Owner.GetIsTargetableToTeam(Owner.Team))
                {
                    cast.SelfCaught = true;
                    AddBuff("EzrealWBuff", 5, 1, Origin, Owner, Owner, parent: cast);
                    EzrealKit.Passive(Origin);
                }
            }
        }
    }
}
