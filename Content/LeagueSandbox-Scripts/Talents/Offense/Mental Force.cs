using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
namespace Talents
{
    public class Talent_4123 : ITalentScript
    {
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            var modifier = new StatsModifier();
            float growth = new[] { .33f, .61f, .89f }[rank - 1];
            modifier.AbilityPower.FlatBonus = growth * owner.Stats.Level;
            owner.AddStatModifier(modifier);
            ApiEventManager.OnLevelUp.AddListener(this, owner, _ =>
            {
                owner.RemoveStatModifier(modifier);
                modifier.AbilityPower.FlatBonus = growth * owner.Stats.Level;
                owner.AddStatModifier(modifier);
            });
        }
    }
}
