// Brand 4.20.1. Formulas: Riot Data Dragon 4.20.1 and LeagueSandbox-Default 4.20 package.
// Behavior researched against Jorge 74f9720 (Characters/Brand) and Chronobreak 6dcac298
// (CBProject-Converted/Spells/Brand*). No source notices existed in those files.
// Rewritten for this server's explicit OnSpellHit contract; donor license provenance
// is recorded in docs/champions/mid.md (Jorge GPL-3.0-or-later engine, Chronobreak AGPLv3).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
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
    public class CharScriptBrand : ICharScript
    {
        public void OnActivate(ObjAIBase owner, Spell spell = null)
        {
            // CharScript activation runs after the champion has a registered
            // client. Spell construction is too early for the range packet.
            owner.Spells[0].SetOverrideCastRange(1050);
            owner.Spells[45].SetOverrideCastRange(1050);
        }
    }
}

namespace Spells
{
    public static class BrandRules
    {
        public static bool Valid(ObjAIBase owner, AttackableUnit target)
        {
            return target != null && !target.IsDead && !target.IsToRemove()
                && target.Team != owner.Team && target.Status.HasFlag(StatusFlags.Targetable)
                && (target is Champion || target is Minion minion && !minion.IsWard);
        }

        public static bool Ablaze(ObjAIBase owner, AttackableUnit target)
        {
            return target.GetBuffsWithName("BrandAblaze").Any(b => !b.Elapsed() && b.SourceUnit == owner);
        }

        public static void Burn(ObjAIBase owner, AttackableUnit target, Spell origin)
        {
            if (!Valid(owner, target)) return;
            var existing = target.GetBuffsWithName("BrandAblaze").FirstOrDefault(b => !b.Elapsed() && b.SourceUnit == owner);
            if (existing != null)
            {
                existing.ResetTimeElapsed();
                ((Buffs.BrandAblaze)existing.BuffScript).Refresh();
            }
            else AddBuff("BrandAblaze", 4f, 1, origin, target, owner);
        }

        public static void Hit(ObjAIBase owner, AttackableUnit target, Spell origin, float damage, bool area = false)
        {
            target.TakeDamage(owner, damage, DamageType.DAMAGE_TYPE_MAGICAL,
                area ? DamageSource.DAMAGE_SOURCE_SPELLAOE : DamageSource.DAMAGE_SOURCE_SPELL, false);
            Burn(owner, target, origin);
        }
    }

    public class BrandBlaze : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            var end = new Vector2(spell.CastInfo.TargetPositionEnd.X, spell.CastInfo.TargetPositionEnd.Z);
            SpellCast(owner, 0, SpellSlotType.ExtraSlots, end, end, true, Vector2.Zero, overrideForceLevel: spell.CastInfo.SpellLevel);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) { ApiEventManager.RemoveAllListenersForOwner(this); }
    }

    public class BrandBlazeMissile : ISpellScript
    {
        private readonly Dictionary<uint, float> _damage = new Dictionary<uint, float>();
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { IsDamagingSpell = true, MissileParameters = new MissileParameters { Type = MissileType.Circle, MaximumHits = 1 } };
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            ApiEventManager.OnLaunchMissile.AddListener(this, spell, Launch);
            ApiEventManager.OnSpellHit.AddListener(this, spell, Hit);
        }
        private void Launch(Spell spell, SpellMissile missile)
        {
            _damage[missile.NetId] = 40 + 40 * missile.CastInfo.SpellLevel + .65f * missile.CastInfo.Owner.Stats.AbilityPower.Total;
            ApiEventManager.OnSpellMissileEnd.AddListener(this, missile, End, true);
        }
        private void End(SpellMissile missile) { _damage.Remove(missile.NetId); }
        private void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            if (missile == null || !_damage.TryGetValue(missile.NetId, out var damage)) return;
            var owner = missile.CastInfo.Owner;
            if (!BrandRules.Valid(owner, target)) return;
            _damage.Remove(missile.NetId);
            if (BrandRules.Ablaze(owner, target)) AddBuff("BrandSearStun", 2, 1, spell, target, owner);
            BrandRules.Hit(owner, target, spell, damage);
            AddParticleTarget(owner, target, "BrandConflagration_tar.troy", target, .5f);
            missile.SetToRemove();
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) { _damage.Clear(); ApiEventManager.RemoveAllListenersForOwner(this); }
    }

    public class BrandFissure : ISpellScript
    {
        private class Cast { public Vector2 Position; public float Delay; public float Damage; public ObjAIBase Owner; }
        private readonly List<Cast> _casts = new List<Cast>();
        private Cast _impact;
        private Spell _spell;
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { TriggersSpellCasts = true, IsDamagingSpell = true, NotSingleTargetSpell = true, PersistsThroughDeath = true };
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            _spell = spell;
            ApiEventManager.OnSpellHit.AddListener(this, spell, Hit);
        }
        public void OnSpellPostCast(Spell spell)
        {
            var position = new Vector2(spell.CastInfo.TargetPositionEnd.X, spell.CastInfo.TargetPositionEnd.Z);
            _casts.Add(new Cast { Position = position, Delay = 500, Owner = spell.CastInfo.Owner,
                Damage = 30 + 45 * spell.CastInfo.SpellLevel + .6f * spell.CastInfo.Owner.Stats.AbilityPower.Total });
            AddParticle(spell.CastInfo.Owner, null, "BrandPOF_charge.troy", position, .5f);
        }
        public void OnUpdate(float diff)
        {
            for (var i = _casts.Count - 1; i >= 0; i--)
            {
                var cast = _casts[i];
                cast.Delay -= diff;
                if (cast.Delay > 0) continue;
                _casts.RemoveAt(i);
                _impact = cast;
                AddParticle(cast.Owner, null, "BrandPOF_tar.troy", cast.Position, .5f);
                foreach (var target in GetUnitsInRange(cast.Position, 240, true).ToArray())
                    if (BrandRules.Valid(cast.Owner, target) && Vector2.DistanceSquared(target.Position, cast.Position) <= 240 * 240)
                        _spell.ApplyEffects(target);
                _impact = null;
            }
        }
        private void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            if (_impact == null || !BrandRules.Valid(_impact.Owner, target)) return;
            var damage = _impact.Damage * (BrandRules.Ablaze(_impact.Owner, target) ? 1.25f : 1);
            BrandRules.Hit(_impact.Owner, target, spell, damage, true);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) { _casts.Clear(); ApiEventManager.RemoveAllListenersForOwner(this); }
    }

    public class BrandConflagration : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true };
        public void OnActivate(ObjAIBase owner, Spell spell) { ApiEventManager.OnSpellHit.AddListener(this, spell, Hit); }
        public void OnSpellPostCast(Spell spell)
        {
            if (spell.CastInfo.Targets.Count > 0 && BrandRules.Valid(spell.CastInfo.Owner, spell.CastInfo.Targets[0].Unit))
                spell.ApplyEffects(spell.CastInfo.Targets[0].Unit);
        }
        private void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            var owner = spell.CastInfo.Owner;
            if (!BrandRules.Valid(owner, target)) return;
            var spread = BrandRules.Ablaze(owner, target);
            var damage = 35 + 35 * spell.CastInfo.SpellLevel + .55f * owner.Stats.AbilityPower.Total;
            var position = target.Position;
            BrandRules.Hit(owner, target, spell, damage);
            AddParticleTarget(owner, target, "BrandConflagration_tar.troy", target, .5f);
            if (!spread) return;
            foreach (var nearby in GetUnitsInRange(position, 375, true).ToArray())
                if (nearby != target && BrandRules.Valid(owner, nearby) && Vector2.DistanceSquared(nearby.Position, position) <= 375 * 375)
                {
                    // The engine suppresses zero-length client missiles; the
                    // validated co-located spread still has an immediate impact.
                    if (nearby.Position == position) BrandRules.Hit(owner, nearby, spell, damage);
                    else SpellCast(owner, 2, SpellSlotType.ExtraSlots, true, nearby, position, overrideForceLevel: spell.CastInfo.SpellLevel);
                }
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) { ApiEventManager.RemoveAllListenersForOwner(this); }
    }

    public class BrandConflagrationMissile : ISpellScript
    {
        private readonly Dictionary<uint, float> _damage = new Dictionary<uint, float>();
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { IsDamagingSpell = true, PersistsThroughDeath = true, MissileParameters = new MissileParameters { Type = MissileType.Target } };
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            ApiEventManager.OnLaunchMissile.AddListener(this, spell, Launch);
            ApiEventManager.OnSpellHit.AddListener(this, spell, Hit);
        }
        private void Launch(Spell spell, SpellMissile missile)
        {
            _damage[missile.NetId] = 35 + 35 * missile.CastInfo.SpellLevel + .55f * missile.CastInfo.Owner.Stats.AbilityPower.Total;
            ApiEventManager.OnSpellMissileEnd.AddListener(this, missile, End, true);
        }
        private void End(SpellMissile missile) { _damage.Remove(missile.NetId); }
        private void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            if (missile == null || !_damage.TryGetValue(missile.NetId, out var damage)) return;
            _damage.Remove(missile.NetId);
            if (BrandRules.Valid(missile.CastInfo.Owner, target)) BrandRules.Hit(missile.CastInfo.Owner, target, spell, damage);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) { _damage.Clear(); ApiEventManager.RemoveAllListenersForOwner(this); }
    }

    public class BrandWildfire : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { TriggersSpellCasts = true, IsDamagingSpell = true, PersistsThroughDeath = true };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (spell.CastInfo.Targets.Count == 0 || !BrandRules.Valid(owner, spell.CastInfo.Targets[0].Unit)) return;
            var chain = new BrandWildfireChain { Owner = owner, Origin = spell, Rank = spell.CastInfo.SpellLevel,
                Damage = 50 + 100 * spell.CastInfo.SpellLevel + .5f * owner.Stats.AbilityPower.Total, Remaining = 5 };
            ((BrandWildfireMissile)owner.Spells[46].Script).Launch(chain, spell.CastInfo.Targets[0].Unit, owner.Position);
        }
    }

    public class BrandWildfireChain
    {
        public ObjAIBase Owner;
        public Spell Origin;
        public byte Rank;
        public float Damage;
        public int Remaining;
    }

    public class BrandWildfireMissile : ISpellScript
    {
        private readonly Dictionary<uint, BrandWildfireChain> _chains = new Dictionary<uint, BrandWildfireChain>();
        private BrandWildfireChain _pending;
        private Spell _spell;
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { IsDamagingSpell = true, PersistsThroughDeath = true, MissileParameters = new MissileParameters { Type = MissileType.Target } };
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            _spell = spell;
            ApiEventManager.OnLaunchMissile.AddListener(this, spell, Created);
            ApiEventManager.OnSpellHit.AddListener(this, spell, Hit);
        }
        public void Launch(BrandWildfireChain chain, AttackableUnit target, Vector2 position)
        {
            if (chain.Remaining <= 0 || !BrandRules.Valid(chain.Owner, target)) return;
            _pending = chain;
            if (target.Position == position) _spell.ApplyEffects(target);
            else SpellCast(chain.Owner, 1, SpellSlotType.ExtraSlots, true, target, position, overrideForceLevel: chain.Rank);
            _pending = null;
        }
        private void Created(Spell spell, SpellMissile missile)
        {
            if (_pending != null) _chains[missile.NetId] = _pending;
            ApiEventManager.OnSpellMissileEnd.AddListener(this, missile, End, true);
        }
        private void End(SpellMissile missile) { _chains.Remove(missile.NetId); }
        private void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            BrandWildfireChain chain;
            if (missile == null) chain = _pending;
            else
            {
                if (!_chains.TryGetValue(missile.NetId, out chain)) return;
                _chains.Remove(missile.NetId);
            }
            if (chain == null || chain.Remaining <= 0 || !BrandRules.Valid(chain.Owner, target)) return;
            var prioritizeChampions = BrandRules.Ablaze(chain.Owner, target);
            var position = target.Position;
            chain.Remaining--;
            BrandRules.Hit(chain.Owner, target, chain.Origin, chain.Damage, true);
            if (chain.Remaining == 0) return;
            // Converted target search is 600; package BounceRadius is generic metadata.
            var candidates = GetUnitsInRange(position, 600, true).Where(u => u != target
                && BrandRules.Valid(chain.Owner, u) && u.IsVisibleByTeam(chain.Owner.Team)
                && Vector2.DistanceSquared(u.Position, position) <= 600 * 600).OrderBy(u => u.NetId).ToList();
            if (prioritizeChampions && candidates.Any(u => u is Champion)) candidates = candidates.Where(u => u is Champion).ToList();
            if (candidates.Count > 0) Launch(chain, candidates[RandomInt(0, candidates.Count)], position);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) { _chains.Clear(); _pending = null; ApiEventManager.RemoveAllListenersForOwner(this); }
    }
}
