// Adapted from LeagueSandbox Annie scripts, Jorge 74f9720. Riot Data Dragon 4.20.1 values.
using System;
using System.Numerics;
using System.Collections.Generic;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class InfernalGuardian : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata => new SpellScriptMetadata
        { TriggersSpellCasts = true, IsDamagingSpell = true, IsPetDurationBuff = true, NotSingleTargetSpell = true, SpellDamageRatio = .5f };
        public void OnSpellPostCast(Spell spell)
        {
            if (!(spell.CastInfo.Owner is Champion owner) || owner.IsDead || spell.CastInfo.SpellLevel < 1) return;
            var stun = CharScripts.CharScriptAnnie.UseSpell(owner, true);
            var position = new Vector2(spell.CastInfo.TargetPosition.X, spell.CastInfo.TargetPosition.Z);
            var tibbers = CreatePet(owner, spell, position, "Tibbers", "AnnieTibbers", "InfernalGuardian", 45,
                cloneInventory: false, showMinimapIfClone: false, isClone: false);
            AddBuff("InfernalGuardianBurning", 45, 1, spell, tibbers, owner);
            AddBuff("InfernalGuardianTimer", 45, 1, spell, owner, owner);
            SetSpell(owner, "InfernalGuardianGuide", SpellSlotType.SpellSlots, 3);
            var seen = new HashSet<uint>();
            foreach (var target in GetUnitsInRange(position, spell.SpellData.CastRadius[0], true))
            {
                if (!seen.Add(target.NetId) || !spell.SpellData.IsValidTarget(owner, target)) continue;
                target.TakeDamage(owner, 50 + 125 * spell.CastInfo.SpellLevel + .8f * owner.Stats.AbilityPower.Total,
                    DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false, spell);
                if (stun > 0 && !target.IsDead) CharScripts.CharScriptAnnie.Stun(spell, target, stun);
            }
            AddParticle(owner, null, "Annie_R_cas", position);
        }
    }
    public class InfernalGuardianGuide : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata => new SpellScriptMetadata { TriggersSpellCasts = true, DoesntBreakShields = true };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            var pet = owner.GetPet();
            if (pet == null || pet.IsDead || pet.IsToRemove() || owner.IsDead) return;
            var end = new Vector2(spell.CastInfo.TargetPositionEnd.X, spell.CastInfo.TargetPositionEnd.Z);
            AttackableUnit chosen = null;
            foreach (var target in GetUnitsInRange(end, 100, true))
                if (target.Team != owner.Team && target.Status.HasFlag(StatusFlags.Targetable)
                    && (chosen == null || Vector2.DistanceSquared(end, target.Position) < Vector2.DistanceSquared(end, chosen.Position))) chosen = target;
            if (chosen != null)
            {
                pet.SetTargetUnit(chosen, true);
                pet.UpdateMoveOrder(OrderType.PetHardAttack, false);
            }
            else
            {
                pet.SetTargetUnit(null, true);
                pet.UpdateMoveOrder(OrderType.PetHardMove, false);
                pet.SetWaypoints(GetPath(pet.Position, end, pet.PathfindingRadius));
            }
        }
    }
}
