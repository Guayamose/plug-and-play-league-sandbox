// Riot Data Dragon 4.20.1. Provenance and bounded historical details: docs/finished-attack-420.md.
using System;
using System.Linq;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace ItemPassives
{
    public class ItemID_3046 : IItemScript
    {
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Buff _ghost;
        public void OnActivate(ObjAIBase owner)
        {
            // The flat item stats are loaded by Inventory; only the UNIQUE effect lives here.
            _ghost = AddBuff("PhantomDancer420Ghost", 1, 1, owner.Spells[0], owner, owner, true);
        }
        public void OnDeactivate(ObjAIBase owner) { if (_ghost != null) RemoveBuff(_ghost); }
    }

    public class ItemID_3072 : IItemScript
    {
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private ObjAIBase _owner;
        private DamageShield _shield;
        private float _idleMs;
        private float Maximum => 50f + 300f * (Math.Max(1, Math.Min(18, (int)_owner.Stats.Level)) - 1) / 17f;
        public void OnActivate(ObjAIBase owner)
        {
            _owner = owner;
            StatsModifier.LifeSteal.FlatBonus = .2f;
            owner.AddStatModifier(StatsModifier);
            ApiEventManager.OnDealDamage.AddListener(this, owner, Dealt);
            ApiEventManager.OnTakeDamage.AddListener(this, owner, Taken);
        }
        private void Taken(DamageData hit)
        {
            if (hit.PostMitigationDamage > 0) _idleMs = 0;
        }
        private void Dealt(DamageData hit)
        {
            if (hit.PostMitigationDamage <= 0) return;
            _idleMs = 0;
            if (_owner.IsDead || hit.DamageSource != DamageSource.DAMAGE_SOURCE_ATTACK || hit.Target.Stats.IsLifestealImmune) return;
            // OnDealDamage fires before the core's native lifesteal TakeHeal. Do not heal a second time.
            var heal = hit.PostMitigationDamage * _owner.Stats.LifeSteal.Total
                * _owner.Stats.GetHealingReceivedMultiplier(true) * _owner.Stats.SelfHealingMultiplier;
            var excess = Math.Max(0, heal - Math.Max(0, _owner.Stats.HealthPoints.Total - _owner.Stats.CurrentHealth));
            if (excess > 0) ReplaceShield(Math.Min(Maximum, Remaining + excess));
        }
        private float Remaining => _shield == null || _shield.IsExpired ? 0 : _shield.RemainingAmount;
        private void ReplaceShield(float amount)
        {
            if (_shield != null) _owner.RemoveShield(_shield);
            _shield = amount > 0 ? _owner.AddShield(amount, float.MaxValue / 1000f) : null;
        }
        public void OnUpdate(float diff)
        {
            if (_owner.IsDead) { ReplaceShield(0); _idleMs = 0; return; }
            var before = Math.Max(0, _idleMs - 25000f);
            _idleMs += diff;
            var decayingMs = Math.Max(0, _idleMs - 25000f) - before;
            if (Remaining > Maximum) ReplaceShield(Maximum);
            if (Remaining > 0 && decayingMs > 0) ReplaceShield(Math.Max(0, Remaining - Maximum * .1f * decayingMs / 1000f));
        }
        public void OnDeactivate(ObjAIBase owner)
        {
            ReplaceShield(0);
            ApiEventManager.RemoveAllListenersForOwner(this);
        }
    }

    public class ItemID_3057 : IItemScript
    {
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private ObjAIBase _owner;
        private float _cooldownMs;
        private Buff _ready;
        private float _baseDamage;
        public void OnActivate(ObjAIBase owner)
        {
            _owner = owner;
            for (short slot = 0; slot < 4; slot++) ApiEventManager.OnSpellPostCast.AddListener(this, owner.Spells[slot], Cast);
            ApiEventManager.OnHitUnit.AddListener(this, owner, Hit);
        }
        private void Cast(Spell spell)
        {
            if (_cooldownMs > 0 || _owner.IsDead || _owner.Inventory.HasItemWithID(3078)
                || _owner.GetBuffsWithName("Spellblade420Cooldown").Any(buff => !buff.Elapsed())) return;
            _baseDamage = (_owner.Stats.AttackDamage.BaseValue + _owner.Stats.AttackDamage.BaseBonus) * (1 + _owner.Stats.AttackDamage.PercentBaseBonus);
            _ready = AddBuff("Sheen420Ready", 10, 1, spell, _owner, _owner);
        }
        private void Hit(DamageData hit)
        {
            if (_owner.Inventory.HasItemWithID(3078) || _cooldownMs > 0
                || _owner.GetBuffsWithName("Spellblade420Cooldown").Any(buff => !buff.Elapsed())
                || _ready == null || !_owner.GetBuffsWithName("Sheen420Ready").Any(buff => !buff.Elapsed()) || !hit.IsAutoAttack
                || hit.DamageResultType == DamageResultType.RESULT_MISS || hit.Target.IsDead) return;
            // Add to pre-mitigation attack damage after critical multiplication, exactly once.
            hit.Damage += _baseDamage;
            AddBuff("Spellblade420Cooldown", 1.5f, 1, _owner.Spells[0], _owner, _owner);
            RemoveBuff(_ready); _ready = null; _cooldownMs = 1500;
        }
        public void OnUpdate(float diff) { _cooldownMs = Math.Max(0, _cooldownMs - diff); }
        public void OnDeactivate(ObjAIBase owner)
        {
            if (_ready != null) RemoveBuff(_ready);
            ApiEventManager.RemoveAllListenersForOwner(this);
        }
    }
}
