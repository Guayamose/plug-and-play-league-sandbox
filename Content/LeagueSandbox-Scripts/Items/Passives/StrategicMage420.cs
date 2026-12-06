// Versioned Riot Data Dragon 4.20.1; see docs/strategic-mage-420.md.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace ItemPassives
{
    public class ItemID_3165 : IItemScript
    {
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private ObjAIBase _owner;
        public void OnActivate(ObjAIBase owner)
        {
            _owner = owner;
            // AP, base mana regeneration and per-copy CDR are imported by ItemData.
            ApiEventManager.OnDealDamage.AddListener(this, owner, Dealt);
        }
        private void Dealt(DamageData damage)
        {
            var target = damage.Target;
            if (damage.DamageType != DamageType.DAMAGE_TYPE_MAGICAL || damage.PostMitigationDamage <= 0
                || !(target is Champion) || target.Team == _owner.Team || target.Stats.CurrentHealth <= 0
                || target.Stats.CurrentHealth >= target.Stats.HealthPoints.Total * .4f) return;
            // The damage event follows health subtraction, so a hit crossing the threshold qualifies.
            AddBuff("Morellonomicon420Wounds", 4, 1, _owner.Spells[0], target, _owner);
        }
        public void OnDeactivate(ObjAIBase owner) { ApiEventManager.RemoveAllListenersForOwner(this); }
    }
}
