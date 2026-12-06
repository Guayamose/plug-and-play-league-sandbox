using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace CharScripts
{
    public class CharScriptSRU_Red : ICharScript
    {
        public void OnActivate(ObjAIBase owner, Spell spell = null) => AddBuff("BlessingoftheLizardElder",0,1,spell,owner,owner,true);
    }
}
