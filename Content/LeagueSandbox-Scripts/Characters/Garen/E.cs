// 4.20 behaviour references: Jorge74f9720 Garen/E.cs; pinned GarenE data.
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells {
 public class GarenE : ISpellScript {
  public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, NotSingleTargetSpell = true };
  public void OnSpellPostCast(Spell spell) {
   var owner=spell.CastInfo.Owner;
   AddBuff("GarenE",3f,1,spell,owner,owner);
   var cancel=owner.SetSpell("GarenECancel",2,true); cancel.SetCooldown(1f,true);
  }
 }
 public class GarenECancel : ISpellScript {
  public SpellScriptMetadata ScriptMetadata { get; }=new SpellScriptMetadata { TriggersSpellCasts=true };
  public void OnSpellPostCast(Spell spell)=>RemoveBuff(spell.CastInfo.Owner,"GarenE");
 }
}
