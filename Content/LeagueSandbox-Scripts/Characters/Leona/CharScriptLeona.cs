// Adaptation of Chronobreak Converted CharScriptLeona (AGPL-3.0).
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace CharScripts
{
    public class CharScriptLeona : ICharScript
    {
        public void OnActivate(ObjAIBase owner, Spell spell = null)
        {
            AddBuff("LeonaSunlightPassive", 25000, 1, spell, owner, owner, true);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell = null) { owner.RemoveBuffsWithName("LeonaSunlightPassive"); }
    }
}
