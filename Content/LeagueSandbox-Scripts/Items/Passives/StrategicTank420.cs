// Riot Data Dragon 4.20.1. Provenance and historical limits: docs/strategic-tank-420.md.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace ItemPassives
{
    public class ItemID_3065 : IItemScript
    {
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(ObjAIBase owner)
        {
            // Inventory imports ordinary health, MR, base regeneration and CDR per copy.
            owner.Stats.AddHealingAmplification(this, .2f, true);
        }
        public void OnDeactivate(ObjAIBase owner) { owner.Stats.RemoveHealingAmplification(this); }
    }

    public class ItemID_3143 : IItemScript
    {
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private ObjAIBase _owner;
        public void OnActivate(ObjAIBase owner)
        {
            _owner = owner;
            ApiEventManager.OnTakeDamage.AddListener(this, owner, Hit);
        }
        private void Hit(DamageData hit)
        {
            var attacker = hit.Attacker as ObjAIBase;
            if (attacker == null || attacker is BaseTurret || attacker.IsDead || attacker.Team == _owner.Team
                || !hit.IsAutoAttack || hit.DamageSource != DamageSource.DAMAGE_SOURCE_ATTACK
                || hit.DamageResultType == DamageResultType.RESULT_MISS || hit.PostMitigationDamage <= 0) return;
            // Target-owned replacement means copies and separate wearers refresh one Cold Steel.
            AddBuff("RanduinColdSteel420", 1, 1, _owner.Spells[0], attacker, _owner);
        }
        public void OnDeactivate(ObjAIBase owner) { ApiEventManager.RemoveAllListenersForOwner(this); }
    }
}
