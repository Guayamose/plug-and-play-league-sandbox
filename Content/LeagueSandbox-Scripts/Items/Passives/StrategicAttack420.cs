// Riot 4.20.1 item data; provenance and limits in docs/strategic-attack-420.md.
using System;
using System.Linq;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace ItemPassives
{
 public class ItemID_3078 : IItemScript
 {
  public StatsModifier StatsModifier { get; } = new StatsModifier();
  private ObjAIBase _owner; private float _cooldown; private float _baseDamage; private Buff _ready; private Buff _rage;
  public void OnActivate(ObjAIBase owner)
  {
   _owner=owner;
   foreach(var stale in owner.GetBuffsWithName("Sheen420Ready").ToArray()) if(!stale.Elapsed()) RemoveBuff(stale);
   for(short slot=0;slot<4;slot++) ApiEventManager.OnSpellPostCast.AddListener(this,owner.Spells[slot],Cast);
   ApiEventManager.OnHitUnit.AddListener(this,owner,Hit);
   ApiEventManager.OnKillUnit.AddListener(this,owner,Killed);
  }
  private void Cast(Spell spell)
  {
   if(_cooldown>0 || _owner.GetBuffsWithName("Spellblade420Cooldown").Any(b=>!b.Elapsed()) || _owner.IsDead) return;
   _baseDamage=(_owner.Stats.AttackDamage.BaseValue+_owner.Stats.AttackDamage.BaseBonus)*(1+_owner.Stats.AttackDamage.PercentBaseBonus);
   _ready=AddBuff("Trinity420Ready",10,1,spell,_owner,_owner);
  }
  private void Rage(bool kill)
  {
   // A weaker attack refresh must not replace the stronger kill haste.
   if(!kill && _owner.GetBuffsWithName("Trinity420KillRage").Any(b=>!b.Elapsed())) return;
   if(_rage!=null) RemoveBuff(_rage);
   _rage=AddBuff(kill?"Trinity420KillRage":"Trinity420Rage",2,1,_owner.Spells[0],_owner,_owner);
  }
  private void Killed(DeathData death) { if(!_owner.IsDead && death.Unit.Team!=_owner.Team) Rage(true); }
  private void Hit(DamageData hit)
  {
   if(!hit.IsAutoAttack || (hit.DamageResultType==DamageResultType.RESULT_MISS || hit.DamageResultType==DamageResultType.RESULT_DODGE) || hit.Target.IsDead) return;
   Rage(false);
   if(_cooldown>0 || _owner.GetBuffsWithName("Spellblade420Cooldown").Any(b=>!b.Elapsed()) || _ready==null || !_owner.GetBuffsWithName("Trinity420Ready").Any(b=>!b.Elapsed())) return;
   if(hit.DamageType==DamageType.DAMAGE_TYPE_PHYSICAL) hit.Damage+=2*_baseDamage;
   else hit.Target.TakeDamage(_owner,2*_baseDamage,DamageType.DAMAGE_TYPE_PHYSICAL,DamageSource.DAMAGE_SOURCE_ATTACK,false);
   RemoveBuff(_ready); _ready=null; _cooldown=1500;
   AddBuff("Spellblade420Cooldown",1.5f,1,_owner.Spells[0],_owner,_owner);
  }
  public void OnUpdate(float diff) { _cooldown=Math.Max(0,_cooldown-diff); }
  public void OnDeactivate(ObjAIBase owner)
  {
   if(_ready!=null) RemoveBuff(_ready); if(_rage!=null) RemoveBuff(_rage);
   ApiEventManager.RemoveAllListenersForOwner(this);
  }
 }
 public class ItemID_3153 : IItemScript
 {
  public StatsModifier StatsModifier { get; } = new StatsModifier();
  public void OnActivate(ObjAIBase owner) { ApiEventManager.OnHitUnit.AddListener(this,owner,Hit); }
  private void Hit(DamageData hit)
  {
   if(!hit.IsAutoAttack || (hit.DamageResultType==DamageResultType.RESULT_MISS || hit.DamageResultType==DamageResultType.RESULT_DODGE) || hit.Target.IsDead
    || !(hit.Target is Champion || hit.Target is Minion) || (hit.Target is Minion ward && ward.IsWard)) return;
   var bonus=.08f*hit.Target.Stats.CurrentHealth;
   if(hit.Target is Minion) bonus=Math.Min(60,bonus);
   // Add after crit multiplication; native physical mitigation and lifesteal run once.
   if(hit.DamageType==DamageType.DAMAGE_TYPE_PHYSICAL) hit.Damage+=bonus;
   else hit.Target.TakeDamage(hit.Attacker,bonus,DamageType.DAMAGE_TYPE_PHYSICAL,DamageSource.DAMAGE_SOURCE_ATTACK,false);
  }
  public void OnDeactivate(ObjAIBase owner) { ApiEventManager.RemoveAllListenersForOwner(this); }
 }
}
