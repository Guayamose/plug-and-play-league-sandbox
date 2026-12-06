using GameServerLib.GameObjects.AttackableUnits;
// ManaBarrier adapted from Jorge Passive.cs and Chronobreak Converted ManaBarrierIcon.
// 4.20: 50% CURRENT mana, 10 second shield, 90 second independent cooldown.
using System;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace CharScripts
{
    public class CharScriptBlitzcrank : ICharScript
    {
        private ObjAIBase _owner;
        private Spell _spell;
        private float _cooldown;
        private DamageData _triggerDamage;
        private float _remainingShield;
        private float _blocked;
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            _owner = owner; _spell = spell;
            ApiEventManager.OnPreTakeDamage.AddListener(this, owner, PreDamage);
            ApiEventManager.OnTakeDamage.AddListener(this, owner, AfterDamage);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) => ApiEventManager.RemoveAllListenersForOwner(this);
        public void OnUpdate(float diff) { _cooldown = Math.Max(0, _cooldown - diff / 1000f); }
        private void PreDamage(DamageData data)
        {
            if (_owner.IsDead || !_owner.CanTakeDamage(data.DamageType) || _cooldown > 0 || data.PostMitigationDamage <= 0) return;
            var threshold = 0.2f * _owner.Stats.HealthPoints.Total;
            var availableShield = _owner.GetShieldAmount(ShieldType.Universal);
            if (data.DamageType == GameServerCore.Enums.DamageType.DAMAGE_TYPE_PHYSICAL) availableShield += _owner.GetShieldAmount(ShieldType.Physical);
            if (data.DamageType == GameServerCore.Enums.DamageType.DAMAGE_TYPE_MAGICAL) availableShield += _owner.GetShieldAmount(ShieldType.Magical);
            var healthDamage = Math.Max(0, data.PostMitigationDamage - availableShield);
            if (_owner.Stats.CurrentHealth - healthDamage > threshold) return;
            var manaShield = 0.5f * _owner.Stats.CurrentMana;
            if (manaShield <= 0) return;
            var damageBeyondThreshold = Math.Max(0, healthDamage - Math.Max(0, _owner.Stats.CurrentHealth - threshold));
            _blocked = Math.Min(manaShield, damageBeyondThreshold);
            _remainingShield = manaShield - _blocked;
            _triggerDamage = data;
            data.PostMitigationDamage -= _blocked;
            _cooldown = 90f;
            AddBuff("BlitzcrankManaBarrierCD", 90f, 1, _spell, _owner, _owner);
        }
        private void AfterDamage(DamageData data)
        {
            if (!ReferenceEquals(_triggerDamage, data)) return;
            _triggerDamage = null;
            data.AbsorbedDamage += _blocked;
            data.PostMitigationDamage += _blocked;
            _blocked = 0;
            if (_remainingShield > 0)
            {
                var buff = AddBuff("ManaBarrier", 10f, 1, _spell, _owner, _owner);
                ((Buffs.ManaBarrier)buff.BuffScript).SetShield(_remainingShield);
            }
            _remainingShield = 0;
        }
    }
}
