// New hit-callback implementation; behaviour informed by Jorge74f9720 Garen/Q.cs.
using System.Linq;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells {
 public class GarenQ:ISpellScript {
  public SpellScriptMetadata ScriptMetadata{get;}=new SpellScriptMetadata{TriggersSpellCasts=true};
  public void OnSpellPostCast(Spell spell) {
   var owner=spell.CastInfo.Owner;
   foreach(var buff in owner.GetBuffs().ToArray()) if(buff.BuffType==BuffType.SLOW)owner.RemoveBuff(buff);
   owner.CancelAutoAttack(true);
   AddBuff("GarenQBuff",4.5f,1,spell,owner,owner);
   AddBuff("GarenQHaste",.75f+.75f*spell.CastInfo.SpellLevel,1,spell,owner,owner);
  }
 }
}
