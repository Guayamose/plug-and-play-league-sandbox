using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells {
 public class GarenW:ISpellScript {
  public SpellScriptMetadata ScriptMetadata{get;}=new SpellScriptMetadata{TriggersSpellCasts=true};
  public void OnSpellPostCast(Spell spell)=>AddBuff("GarenW",1f+spell.CastInfo.SpellLevel,1,spell,spell.CastInfo.Owner,spell.CastInfo.Owner);
 }
}
