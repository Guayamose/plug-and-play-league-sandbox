using System;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace ItemSpells
{
 public class ItemSwordOfFeastAndFamine : ISpellScript
 {
  public SpellScriptMetadata ScriptMetadata { get; }=new SpellScriptMetadata { TriggersSpellCasts=true, CooldownIsAffectedByCDR=false };
  public void OnActivate(ObjAIBase owner,Spell spell)
  { for(var rank=0;rank<spell.SpellData.Cooldown.Length;rank++) spell.SpellData.Cooldown[rank]=90; }
  public void OnSpellPostCast(Spell spell)
  {
   var owner=spell.CastInfo.Owner; var target=spell.CastInfo.Targets[0].Unit;
   if(owner.IsDead || !(target is Champion) || target.IsDead || target.Team==owner.Team) return;
   foreach(var other in owner.Spells.Values)
    if(other!=spell && other.SpellName==spell.SpellName) other.SetCooldown(90,true);
   var damage=Math.Max(100,.1f*target.Stats.HealthPoints.Total);
   var speed=.25f*target.Stats.GetTrueMoveSpeed();
   var hit=target.TakeDamage(owner,damage,DamageType.DAMAGE_TYPE_PHYSICAL,DamageSource.DAMAGE_SOURCE_DEFAULT,false,spell);
   owner.TakeHeal(owner,hit.PostMitigationDamage);
   AddBuff("RuinedKing420Slow",3,1,spell,target,owner);
   var haste=AddBuff("RuinedKing420Haste",3,1,spell,owner,owner);
   ((Buffs.RuinedKing420Haste)haste.BuffScript).SetStolenSpeed(speed);
  }
 }
}
