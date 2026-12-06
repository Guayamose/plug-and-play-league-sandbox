// Original runtime code. Data: local EnchantedCrystalArrow / Riot DDragon4.20.1.
// Distance curve and400 splash radius researched from Chronobreak6dcac29 EnchantedCrystalArrow.cs (AGPLv3);
// Jorge74f9720 AD ratio/fixed2s stun rejected. No donor runtime copied. See docs/champions/adc-ashe.md.
using System;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Spells
{
    public class EnchantedCrystalArrow : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true };
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            ApiEventManager.OnLevelUpSpell.AddListener(this, spell, SetRange, false);
            ApiEventManager.OnCanCast.AddListener(this, owner, (unit, requested) => { if (requested != spell) return true; SetRange(spell); return AsheRules.ReadyCaster(spell, 3); }, false);
        }
        private void SetRange(Spell spell) => spell.SetOverrideCastRange(20000);
        public void OnDeactivate(ObjAIBase owner, Spell spell) => ApiEventManager.RemoveAllListenersForOwner(this);
        public void OnSpellPostCast(Spell spell)
        {
            if (!AsheRules.ReadyCaster(spell, 3)) return;
            var owner = spell.CastInfo.Owner;
            var launch = new Vector2(spell.CastInfo.SpellCastLaunchPosition.X, spell.CastInfo.SpellCastLaunchPosition.Z);
            var context = new CrystalFlight(owner, spell, launch, 75 + 175 * spell.CastInfo.SpellLevel + owner.Stats.AbilityPower.Total);
            var missile = spell.CreateSpellMissile(new MissileParameters { Type = MissileType.Circle, OverrideEndPosition = AsheRules.Aim(spell, 20000) });
            if (missile == null) return;
            ApiEventManager.OnSpellMissileHit.AddListener(context, missile, context.Hit, false);
            ApiEventManager.OnSpellMissileEnd.AddListener(context, missile, context.End, true);
        }
        private sealed class CrystalFlight
        {
            private readonly ObjAIBase _owner;
            private readonly Spell _spell;
            private readonly Vector2 _origin;
            private readonly float _damage;
            private bool _resolved;
            public CrystalFlight(ObjAIBase owner, Spell spell, Vector2 origin, float damage) { _owner = owner; _spell = spell; _origin = origin; _damage = damage; }
            public void Hit(SpellMissile missile, AttackableUnit target)
            {
                if (_resolved || !(target is Champion) || !AsheRules.Enemy(_owner, target)) return;
                _resolved = true;
                var center = target.Position;
                var stun = Math.Clamp(Vector2.Distance(_origin, center) * 0.00125f, 1f, 3.5f);
                target.TakeDamage(_owner, _damage, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
                if (!target.IsDead) AddBuff("AsheArrowStun", stun, 1, _spell, target, _owner);
                foreach (var unit in GetUnitsInRange(center, 400, true))
                {
                    if (unit == target || !AsheRules.MobileEnemy(_owner, unit)) continue;
                    unit.TakeDamage(_owner, _damage / 2, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
                    if (!unit.IsDead) AddBuff("AsheArrowSlow", 3f, 1, _spell, unit, _owner);
                }
                missile.SetToRemove();
            }
            public void End(SpellMissile missile) { ApiEventManager.RemoveAllListenersForOwner(this); }
        }
    }
}
