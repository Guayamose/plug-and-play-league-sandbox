// Adapted from LeagueSandbox Annie scripts, Jorge 74f9720dd1873385ecf3cf56cfaedad516b180f7.
// API/cast-state corrections and formulas: Riot Data Dragon 4.20.1 / local SpellData.
using System;
using System.Collections.Generic;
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
    public class Disintegrate : ISpellScript
    {
        private sealed class CastDamage { public float Damage, Refund; }
        private readonly Dictionary<uint, CastDamage> _casts = new Dictionary<uint, CastDamage>();
        private float _manaBefore, _paid;
        public SpellScriptMetadata ScriptMetadata => new SpellScriptMetadata
        { TriggersSpellCasts = true, IsDamagingSpell = true, MissileParameters = new MissileParameters { Type = MissileType.Target } };
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            ApiEventManager.OnSpellHit.AddListener(this, spell, Hit, false);
            ApiEventManager.OnLaunchMissile.AddListener(this, spell, Launch, false);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell)
        { ApiEventManager.RemoveAllListenersForOwner(this); _casts.Clear(); }
        public void OnSpellPreCast(ObjAIBase owner, Spell spell, AttackableUnit target, Vector2 start, Vector2 end)
        { _manaBefore = owner.Stats.CurrentMana; _paid = 0; }
        public void OnSpellCast(Spell spell)
        { _paid = Math.Max(0, _manaBefore - spell.CastInfo.Owner.Stats.CurrentMana); }
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (owner.IsDead || spell.CastInfo.SpellLevel < 1) return;
            _casts[spell.CastInfo.MissileNetID] = new CastDamage
            {
                Damage = 45 + 35 * spell.CastInfo.SpellLevel + .8f * owner.Stats.AbilityPower.Total,
                Refund = _paid
            };
        }
        private void Launch(Spell spell, SpellMissile missile)
        { ApiEventManager.OnSpellMissileEnd.AddListener(this, missile, End, true); }
        private void End(SpellMissile missile) { _casts.Remove(missile.NetId); }
        private void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            if (missile == null || !_casts.TryGetValue(missile.NetId, out var cast)) return;
            _casts.Remove(missile.NetId);
            var owner = spell.CastInfo.Owner;
            if (target.IsDead || !spell.SpellData.IsValidTarget(owner, target)) return;
            // Q consumes/generates Pyromania at impact, including E during flight.
            var stun = CharScripts.CharScriptAnnie.UseSpell(owner, true);
            var result = target.TakeDamage(owner, cast.Damage, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false, spell);
            if (target.IsDead && result.HealthDamage > 0)
            {
                owner.Stats.CurrentMana = Math.Min(owner.Stats.ManaPoints.Total, owner.Stats.CurrentMana + cast.Refund);
                spell.SetCooldown(Math.Max(0, spell.CurrentCooldown - spell.GetCooldown() * .5f), true);
            }
            else if (stun > 0) CharScripts.CharScriptAnnie.Stun(spell, target, stun);
            AddParticleTarget(owner, target, owner.SkinID == 5 ? "DisintegrateHit_tar_frost" : "DisintegrateHit_tar", target);
        }
    }
}
