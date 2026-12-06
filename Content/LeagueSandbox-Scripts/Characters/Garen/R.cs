// Pinned4.20 execution; references Jorge74f9720 and CB6dcac298 GarenJustice.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Sector;
using LeagueSandbox.GameServer.Scripting.CSharp;
namespace Spells {
 public class GarenR : ISpellScript {
  public SpellScriptMetadata ScriptMetadata {get;}=new SpellScriptMetadata {TriggersSpellCasts=true,IsDamagingSpell=true};
  public void OnActivate(ObjAIBase owner,Spell spell) {
   ApiEventManager.OnSpellHit.AddListener(this,spell,Hit);
  }
  public void OnSpellPostCast(Spell spell) {
   if(spell.CastInfo.Targets.Count>0 && spell.CastInfo.Targets[0].Unit!=null)spell.ApplyEffects(spell.CastInfo.Targets[0].Unit);
  }
  private void Hit(Spell spell,AttackableUnit target,SpellMissile missile,SpellSector sector) {
   if (!(target is Champion) || target.Team==spell.CastInfo.Owner.Team || target.IsDead) return;
   int rank=spell.CastInfo.SpellLevel; if(rank<1||rank>3)return;
   float missing=target.Stats.HealthPoints.Total-target.Stats.CurrentHealth;
   target.TakeDamage(spell.CastInfo.Owner,175f*rank+missing/(4f-.5f*rank),DamageType.DAMAGE_TYPE_MAGICAL,DamageSource.DAMAGE_SOURCE_SPELL,false);
  }
 }
}
