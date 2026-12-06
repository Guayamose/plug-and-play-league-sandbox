using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace CharScripts
{
    public class CharScriptSRU_Blue : ICharScript
    {
        public void OnActivate(ObjAIBase owner, Spell spell = null) => AddBuff("CrestoftheAncientGolem",0,1,spell,owner,owner,true);
    }
}
