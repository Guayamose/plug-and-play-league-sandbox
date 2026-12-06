using System.Collections.Generic;
using System.Linq;
// Adapted from LeagueSandbox/Jorge Blitzcrank scripts and Chronobreak Converted
// RocketGrab{,Missile}.cs; local LeagueSandbox-Default 4.20 values take precedence.
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Sector;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class RocketGrab : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true };
        public void OnSpellPreCast(ObjAIBase owner, Spell spell, AttackableUnit target, Vector2 start, Vector2 end) => FaceDirection(end, owner);
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (owner.IsDead || spell.CastInfo.SpellLevel == 0) return;
            var end = GetPointFromUnit(owner, 925);
            SpellCast(owner, 0, SpellSlotType.ExtraSlots, end, end, false, Vector2.Zero, overrideForceLevel: spell.CastInfo.SpellLevel);
        }
    }
    public class RocketGrabMissile : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, MissileParameters = new MissileParameters { Type = MissileType.Circle } };
        private readonly Dictionary<SpellMissile, int> _missileRanks = new Dictionary<SpellMissile, int>();
        public void OnActivate(ObjAIBase owner, Spell spell) { ApiEventManager.OnSpellHit.AddListener(this, spell, Hit); ApiEventManager.OnLaunchMissile.AddListener(this, spell, Launch); }
        private void Launch(Spell spell, SpellMissile missile) { _missileRanks[missile] = spell.CastInfo.SpellLevel; }
        public void OnUpdate(float diff) { foreach (var missile in _missileRanks.Keys.ToArray()) { if (missile.CastInfo.Owner.IsDead) missile.SetToRemove(); if (missile.IsToRemove()) _missileRanks.Remove(missile); } }
        public void OnDeactivate(ObjAIBase owner, Spell spell) { ApiEventManager.RemoveAllListenersForOwner(this); foreach (var missile in _missileRanks.Keys) missile.SetToRemove(); _missileRanks.Clear(); }
        public void OnSpellPreCast(ObjAIBase owner, Spell spell, AttackableUnit target, Vector2 start, Vector2 end)
        {
            ScriptMetadata.MissileParameters.OverrideEndPosition = GetPointFromUnit(owner, 925);
        }
        private void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            var owner = spell.CastInfo.Owner;
            if (missile == null || missile.IsToRemove() || owner.IsDead || target == null || target.IsDead || target.Team == owner.Team || !target.Status.HasFlag(StatusFlags.Targetable) || (target is Minion ward && ward.IsWard) || !(target is Champion || target is Minion) || !target.GetIsTargetableToTeam(owner.Team)) return;
            missile.SetToRemove(); // first collision consumes this particular missile
            var level = _missileRanks.TryGetValue(missile, out var capturedRank) ? capturedRank : missile.CastInfo.SpellLevel;
            if (level < 1 || level > 5) return;
            target.TakeDamage(owner, 80 + 55 * (level - 1) + owner.Stats.AbilityPower.Total, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
            if (!target.IsDead && target.Stats.CurrentHealth > 0)
            {
                AddBuff("RocketGrab", Vector2.Distance(owner.Position, target.Position) / 1350f, 1, spell, target, owner);
                AddBuff("RocketGrab2", 0.6f, 1, spell, target, owner);
            }
        }
    }
}
