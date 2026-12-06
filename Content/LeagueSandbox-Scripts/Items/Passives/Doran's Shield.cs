using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using GameServerCore.Enums;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;

namespace ItemPassives
{
    public class ItemID_1054 : IItemScript
    {
        public StatsModifier StatsModifier { get; private set; } = new StatsModifier();

        public void OnActivate(ObjAIBase owner)
        {
            ApiEventManager.OnPreTakeDamage.AddListener(this, owner, BlockDamage);
        }

        private void BlockDamage(DamageData data)
        {
            if (data.Attacker is Champion && data.DamageType != DamageType.DAMAGE_TYPE_TRUE &&
                (data.IsAutoAttack || data.DamageSource == DamageSource.DAMAGE_SOURCE_SPELL))
                data.PostMitigationDamage = System.Math.Max(0, data.PostMitigationDamage - 8);
        }

        public void OnDeactivate(ObjAIBase owner) { ApiEventManager.OnPreTakeDamage.RemoveListener(this); }
    }
}
