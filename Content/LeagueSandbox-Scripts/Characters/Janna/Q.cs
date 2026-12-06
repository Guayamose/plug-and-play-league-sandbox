// Adapted from Chronobreak HowlingGale (AGPL-3.0). 4.20 formulas: local
// HowlingGale.json and Riot Data Dragon 4.20.1, rather than older donor constants.
// First-cast cooldown: original Riot4.13 announcement. Range: Riot5.17's
// predecessor1100/+20% per second; speed/LineWidth: extracted4.20 helper.
// Source snapshots, hashes and limits: JannaTests/sources/historical-evidence.json.
using System;
using System.Collections.Generic;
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

namespace Spells
{
    public class HowlingGale : ISpellScript, ISpellChargeScript, ISpellRecastScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { TriggersSpellCasts = true, NotSingleTargetSpell = true, CastTime = 0.001f };
        private ObjAIBase _owner;
        private Spell _spell;
        private bool _charging;
        private float _charge;
        private float _ap;
        private byte _rank;
        private Vector2 _origin;
        private Vector2 _direction;
        private TargetingType _normalTargeting;
        private float[] _costs;
        public bool IsCharging => _charging;
        private readonly Dictionary<SpellMissile, (float damage, float knockup)> _shots
            = new Dictionary<SpellMissile, (float damage, float knockup)>();

        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            _owner = owner;
            _spell = spell;
            _normalTargeting = spell.SpellData.TargetingType;
            _costs = (float[])spell.SpellData.ManaCost.Clone();
            spell.SpellData.MissileSpeed = 900;
            spell.SpellData.LineWidth = 150;
            spell.SpellData.MissileEffect = "HowlingGale_mis.troy";
            spell.SpellData.Flags = SpellDataFlags.AffectEnemies | SpellDataFlags.AffectNeutral
                | SpellDataFlags.AffectMinions | SpellDataFlags.AffectHeroes;
            ApiEventManager.OnSpellHit.AddListener(this, spell, Hit);
        }

        public void OnSpellPostCast(Spell spell)
        {
            if (_charging) { Release(); return; }
            if (_owner.IsDead || spell.CastInfo.SpellLevel == 0) return;
            _charging = true;
            _charge = 0;
            _ap = _owner.Stats.AbilityPower.Total;
            _rank = spell.CastInfo.SpellLevel;
            _origin = _owner.Position;
            _direction = new Vector2(spell.CastInfo.TargetPositionEnd.X, spell.CastInfo.TargetPositionEnd.Z) - _origin;
            if (_direction.LengthSquared() < 0.01f) _direction = new Vector2(1, 0);
            else _direction = Vector2.Normalize(_direction);
            for (int i = 0; i < spell.SpellData.ManaCost.Length; i++) spell.SpellData.ManaCost[i] = 0;
            _owner.Stats.ManaCost[0] = 0;
            SetTargetingType(_owner, SpellSlotType.SpellSlots, 0, TargetingType.Self);
            // Since Riot 4.13 the cooldown runs from the first cast. The
            // explicit recast contract permits release while it counts down.
            spell.SetSpellToggle(true);
        }

        public bool CanRecast(Spell spell) => _charging;
        public bool OnRecast(Spell spell, AttackableUnit target, Vector2 start, Vector2 end)
        {
            if (!_charging) return false;
            Release();
            return true;
        }

        public void OnUpdate(float diff)
        {
            if (!_charging) return;
            _charge = Math.Min(3f, _charge + diff / 1000f);
            if (_charge >= 3f || _owner.IsDead) Release();
        }

        public bool OnChargeUpdate(Spell spell, Vector2 position, bool release)
        {
            if (!_charging || _owner.IsDead || !_owner.CanCast(spell)) return false;
            // Direction remains the initial cast's direction. Updates only ask
            // to release the existing storm; they are not another paid cast.
            if (release) Release();
            return true;
        }

        private void Restore()
        {
            for (int i = 0; i < _costs.Length; i++) _spell.SpellData.ManaCost[i] = _costs[i];
            _owner.Stats.ManaCost[0] = _costs[_spell.CastInfo.SpellLevel];
            SetTargetingType(_owner, SpellSlotType.SpellSlots, 0, _normalTargeting);
            _spell.SetSpellToggle(false);
            _charging = false;
        }

        private void Release()
        {
            float seconds = _charge;
            Restore();
            _spell.CastInfo.SpellCastLaunchPosition = new Vector3(_origin.X, _owner.GetHeight(), _origin.Y);
            var end = _origin + _direction * (1100f * (1 + 0.2f * seconds));
            _spell.CastInfo.TargetPositionEnd = new Vector3(end.X, _owner.GetHeight(), end.Y);
            var missile = _spell.CreateSpellMissile(new MissileParameters
                { Type = MissileType.Circle, OverrideEndPosition = end });
            if (missile != null)
            {
                _shots[missile] = (35 + 25 * _rank + .35f * _ap + seconds * (10 + 5 * _rank + .1f * _ap), .5f + .25f * seconds);
                ApiEventManager.OnSpellMissileEnd.AddListener(this, missile, MissileEnded, true);
            }
            // Preserve the cooldown already elapsed while charging.
        }

        private void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            if (missile == null || !_shots.TryGetValue(missile, out var shot) || target.IsDead || target.Team == _owner.Team
                || target is Minion minion && minion.IsWard) return;
            target.TakeDamage(_owner, shot.damage, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
            if (!target.IsDead)
            {
                AddBuff("JannaHowlingGaleKnockup", shot.knockup, 1, spell, target, _owner);
            }
        }
        private void MissileEnded(SpellMissile missile) { _shots.Remove(missile); }
        public void OnDeactivate(ObjAIBase owner, Spell spell)
        {
            if (_charging) Restore();
            ApiEventManager.RemoveAllListenersForOwner(this);
            _shots.Clear();
        }
    }

    // Trusted auxiliary casts use the uncharged projectile. Player Q launches
    // its own snapshot-bound missile and never also casts this helper.
    public class HowlingGaleSpell : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { MissileParameters = new MissileParameters { Type = MissileType.Circle } };
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            for (int i = 0; i < spell.SpellData.CastRange.Length; i++) spell.SpellData.CastRange[i] = 1100;
            spell.SpellData.Flags = SpellDataFlags.AffectEnemies | SpellDataFlags.AffectNeutral
                | SpellDataFlags.AffectMinions | SpellDataFlags.AffectHeroes;
            ApiEventManager.OnSpellHit.AddListener(this, spell, Hit);
        }
        private void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            var owner = spell.CastInfo.Owner;
            int rank = owner.Spells[0].CastInfo.SpellLevel;
            if (rank <= 0 || target.IsDead || target.Team == owner.Team || target is Minion minion && minion.IsWard) return;
            target.TakeDamage(owner, 35 + 25 * rank + .35f * owner.Stats.AbilityPower.Total,
                DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
            if (!target.IsDead) target.ApplyKnockup(.5f, owner);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) { ApiEventManager.RemoveAllListenersForOwner(this); }
    }
}
