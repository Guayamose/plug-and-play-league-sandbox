using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.API;

namespace Talents
{
    internal class Talent_4122 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            var attackPerLevel = new StatsModifier();
            float[] statPerRank = new[] { 0.22f, 0.39f, 0.55f };
            attackPerLevel.AttackDamage.FlatBonus = statPerRank[rank - 1] * owner.Stats.Level;
            owner.AddStatModifier(attackPerLevel);
            ApiEventManager.OnLevelUp.AddListener(this, owner, _ =>
            {
                owner.RemoveStatModifier(attackPerLevel);
                attackPerLevel.AttackDamage.FlatBonus = statPerRank[rank - 1] * owner.Stats.Level;
                owner.AddStatModifier(attackPerLevel);
            });
        }
    }
}
