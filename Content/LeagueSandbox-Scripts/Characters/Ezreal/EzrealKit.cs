// Historical rules: pinned LeagueSandbox-Default and Riot Data Dragon4.20.1.
// Adaptation provenance and limitations: docs/champions/adc.md.
using System.Collections.Generic;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.Buildings;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Sector;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Spells
{
    public static class EzrealKit
    {
        public static Vector2 End(Spell spell, float range)
        {
            var owner = spell.CastInfo.Owner;
            var offset = new Vector2(spell.CastInfo.TargetPositionEnd.X, spell.CastInfo.TargetPositionEnd.Z) - owner.Position;
            if (offset.LengthSquared() < 0.0001f) offset = new Vector2(owner.Direction.X, owner.Direction.Z);
            if (offset.LengthSquared() < 0.0001f) offset = Vector2.UnitX;
            return owner.Position + Vector2.Normalize(offset) * range;
        }
        public static bool Enemy(ObjAIBase owner, AttackableUnit target)
        {
            return target != null && !target.IsDead && target.Stats.CurrentHealth > 0
                && target.Team != owner.Team && !(target is ObjBuilding)
                && !(target is Minion minion && minion.IsWard) && target.GetIsTargetableToTeam(owner.Team);
        }
        public static void Passive(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (!owner.IsDead) ApiFunctionManager.AddBuff("EzrealRisingSpellForceBuff", 6, 1, spell, owner, owner);
        }
    }
    // Per-missile snapshot: later casts never replace an earlier missile's damage or victim set.
    public sealed class EzrealMissileCast : IEventSource
    {
        public IEventSource ParentScript { get; set; }
        public uint ScriptNameHash => ParentScript?.ScriptNameHash ?? 0;
        public int Level;
        public float AttackDamage, AbilityPower, BonusAttackDamage;
        public int EnemiesHit;
        public bool SelfCatchArmed, SelfCaught;
        public readonly HashSet<uint> Hit = new HashSet<uint>();
    }
    public abstract class EzrealMissileScript : ISpellScript
    {
        protected ObjAIBase Owner;
        protected Spell Origin;
        protected readonly Dictionary<SpellMissile, EzrealMissileCast> Casts = new Dictionary<SpellMissile, EzrealMissileCast>();
        public abstract SpellScriptMetadata ScriptMetadata { get; }
        public virtual void OnActivate(ObjAIBase owner, Spell spell)
        {
            Owner = owner;
            Origin = spell;
            ApiEventManager.OnLaunchMissile.AddListener(this, spell, Launched, false);
            ApiEventManager.OnSpellHit.AddListener(this, spell, Hit, false);
        }
        private void Launched(Spell spell, SpellMissile missile)
        {
            Casts[missile] = new EzrealMissileCast
            {
                Level = spell.CastInfo.SpellLevel,
                ParentScript = spell,
                AttackDamage = Owner.Stats.AttackDamage.Total,
                AbilityPower = Owner.Stats.AbilityPower.Total,
                BonusAttackDamage = Owner.Stats.AttackDamage.Total - Owner.Stats.AttackDamage.BaseValue
            };
            ApiEventManager.OnSpellMissileEnd.AddListener(this, missile, Ended, true);
        }
        private void Ended(SpellMissile missile) { Casts.Remove(missile); }
        protected abstract void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector);
        public virtual void OnUpdate(float diff) { }
        public virtual void OnDeactivate(ObjAIBase owner, Spell spell)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            Casts.Clear();
        }
    }
}
