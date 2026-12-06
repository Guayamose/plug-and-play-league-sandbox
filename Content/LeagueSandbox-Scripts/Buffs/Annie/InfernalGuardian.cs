// Adapted from LeagueSandbox Annie scripts, Jorge 74f9720; lifecycle/CD accounting corrected.
using System;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using GameServerLib.GameObjects.AttackableUnits;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Buffs
{
    internal class InfernalGuardian : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.INTERNAL };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Buff _buff;
        private float _remaining;
        private Pet _pet;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            _buff = buff; _pet = unit as Pet; _remaining = ownerSpell.CurrentCooldown;
            ApiEventManager.OnDeath.AddListener(this, unit, OnDeath, false);
            ApiEventManager.OnDeath.AddListener(this, buff.SourceUnit, OnDeath, false);
        }
        public void OnUpdate(float diff) { _remaining = Math.Max(0, _remaining - diff / 1000); }
        private void OnDeath(DeathData data) { _buff.DeactivateBuff(); }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            unit.GetBuffWithName("InfernalGuardianBurning")?.DeactivateBuff();
            var owner = buff.SourceUnit;
            owner.GetBuffWithName("InfernalGuardianTimer")?.DeactivateBuff();
            if (_pet != null && !_pet.IsDead && !_pet.IsToRemove())
            {
                // TakeDamage sets death state; Die alone only removes the object.
                _pet.TakeDamage(owner, float.MaxValue, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_INTERNALRAW, false, ownerSpell);
                _pet.SetToRemove();
            }
            if (owner.GetPet() == _pet) owner.SetPet(null);
            if (owner.Spells[3].SpellName == "InfernalGuardianGuide")
            {
                var restored = SetSpell(owner, "InfernalGuardian", SpellSlotType.SpellSlots, 3);
                restored.SetCooldown(_remaining, true);
            }
        }
    }
}
