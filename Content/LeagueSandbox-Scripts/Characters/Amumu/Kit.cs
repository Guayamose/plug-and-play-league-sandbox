// Adapted from Jorge 74f9720 (Amumu Q/Q1/W/E/R/CharScript), with 4.20.1 data corrections.
// Cursed Touch tiers cross-checked against Chronobreak 6dcac29 converted CharScriptAmumu.
// Provenance and remaining historical questions: docs/champions/jungle.md.
using System;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Sector;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace CharScripts
{
    public class CharScriptAmumu : ICharScript
    {
        private ObjAIBase _owner;
        private Spell _origin;
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            _owner = owner;
            _origin = spell ?? owner.Spells[0];
            ApiEventManager.OnHitUnit.AddListener(this, owner, OnHit, false);
        }
        private void OnHit(DamageData hit)
        {
            if (!_owner.IsDead && hit.IsAutoAttack && hit.Target is ObjAIBase && !(hit.Target is BaseTurret) && hit.Target.Team != _owner.Team
                && !hit.Target.IsDead && hit.DamageResultType != DamageResultType.RESULT_MISS
                && hit.DamageResultType != DamageResultType.RESULT_DODGE)
                AddBuff("CursedTouch", 3f, 1, _origin, hit.Target, _owner);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) { ApiEventManager.RemoveAllListenersForOwner(this); }
    }
}

namespace Spells
{
    public class BandageToss : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            var end = new Vector2(spell.CastInfo.TargetPosition.X, spell.CastInfo.TargetPosition.Z);
            var delta = end - owner.Position;
            if (delta.LengthSquared() < 0.01f) delta = new Vector2(owner.Direction.X, owner.Direction.Z);
            if (delta.LengthSquared() < 0.01f) delta = Vector2.UnitX;
            end = owner.Position + Vector2.Normalize(delta) * 1100f;
            FaceDirection(end, owner);
            SpellCast(owner, 0, SpellSlotType.ExtraSlots, end, end, false, Vector2.Zero,
                overrideForceLevel: spell.CastInfo.SpellLevel);
        }
    }
    public class SadMummyBandageToss : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { MissileParameters = new MissileParameters { Type = MissileType.Circle, MaximumHits = 1 }, IsDamagingSpell = true };
        public void OnActivate(ObjAIBase owner, Spell spell) { ApiEventManager.OnSpellHit.AddListener(this, spell, Hit, false); }
        public void OnSpellPreCast(ObjAIBase owner, Spell spell, AttackableUnit target, Vector2 start, Vector2 end)
        { ScriptMetadata.MissileParameters.OverrideEndPosition = end; }
        public void OnDeactivate(ObjAIBase owner, Spell spell) { ApiEventManager.RemoveAllListenersForOwner(this); }
        private void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            var owner = spell.CastInfo.Owner;
            if (owner.IsDead || target.IsDead || !spell.SpellData.IsValidTarget(owner, target) || !(target is ObjAIBase)) return;
            var rank = owner.Spells[0].CastInfo.SpellLevel;
            if (rank < 1) return;
            target.TakeDamage(owner, 30f + 50f * rank + 0.7f * owner.Stats.AbilityPower.Total,
                DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
            if (!target.IsDead)
            {
                AddBuff("Stun", 1f, 1, spell, target, owner);
            }
            ForceMovement(owner, "Spell1", target.Position, 2200f, 0, 0, 0);
            missile?.SetToRemove();
        }
    }
    public class AuraofDespair : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (owner.HasBuff("AuraofDespair")) RemoveBuff(owner, "AuraofDespair");
            else AddBuff("AuraofDespair", 1f, 1, spell, owner, owner, true);
            spell.SetCooldown(1f, true);
        }
    }
    public class Tantrum : ISpellScript
    {
        private ObjAIBase _owner;
        private Spell _spell;
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true };
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            _owner = owner; _spell = spell;
            ApiEventManager.OnPreTakeDamage.AddListener(this, owner, ReduceDamage, false);
            ApiEventManager.OnTakeDamage.AddListener(this, owner, Struck, false);
        }
        private void ReduceDamage(DamageData data)
        {
            if (_spell.CastInfo.SpellLevel > 0 && data.DamageType == DamageType.DAMAGE_TYPE_PHYSICAL)
                data.PostMitigationDamage = Math.Max(0f, data.PostMitigationDamage - 2f * _spell.CastInfo.SpellLevel);
        }
        private void Struck(DamageData data)
        {
            if (data.IsAutoAttack && _spell.CastInfo.SpellLevel > 0 && !_owner.IsDead)
                _spell.SetCooldown(Math.Max(0f, _spell.CurrentCooldown - 0.5f), true);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) { ApiEventManager.RemoveAllListenersForOwner(this); }
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            foreach (var unit in GetUnitsInRange(owner.Position, 350f, true))
                if (unit is ObjAIBase && spell.SpellData.IsValidTarget(owner, unit))
                    unit.TakeDamage(owner, 50f + 25f * spell.CastInfo.SpellLevel + 0.5f * owner.Stats.AbilityPower.Total,
                        DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
        }
    }
    public class CurseoftheSadMummy : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            foreach (var unit in GetUnitsInRange(owner.Position, 550f, true))
                if (unit is ObjAIBase && spell.SpellData.IsValidTarget(owner, unit))
                {
                    unit.TakeDamage(owner, 50f + 100f * spell.CastInfo.SpellLevel + 0.8f * owner.Stats.AbilityPower.Total,
                        DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
                    if (!unit.IsDead) AddBuff("CurseoftheSadMummyCastEffects", 2f, 1, spell, unit, owner);
                }
        }
    }
    // Melee attacks resolve in Spell.FinishCasting; no attack-launch side effects are needed.
    public class AmumuBasicAttack : ISpellScript { public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata(); }
    public class AmumuBasicAttack2 : AmumuBasicAttack { }
    public class AmumuCritAttack : AmumuBasicAttack { }
    public class CursedTouchMarker : AmumuBasicAttack { }
}
