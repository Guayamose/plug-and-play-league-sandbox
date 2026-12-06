using GameServerCore.Enums;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using GameServerLib.GameObjects.AttackableUnits;

namespace Buffs
{
    internal class SummonerExhaustDebuff : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; set; } = new BuffScriptMetaData
        {
            BuffType = BuffType.COMBAT_DEHANCER,
            BuffAddType = BuffAddType.REPLACE_EXISTING
        };

        public StatsModifier StatsModifier { get; private set; } = new StatsModifier();

        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            StatsModifier.MoveSpeed.PercentBonus = -0.3f;
            StatsModifier.AttackSpeed.PercentBonus = -0.3f;
            StatsModifier.Armor.BaseBonus = -10;
            StatsModifier.MagicResist.BaseBonus = -10;
            unit.AddStatModifier(StatsModifier);
            ApiEventManager.OnPreDealDamage.AddListener(this, unit, ReduceOutgoingDamage);
        }

        private void ReduceOutgoingDamage(DamageData damage)
        {
            if (damage.DamageType != DamageType.DAMAGE_TYPE_TRUE) damage.Damage *= 0.6f;
        }

        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            ApiEventManager.OnPreDealDamage.RemoveListener(this);
        }
    }
}
