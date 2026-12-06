// New simulation-time implementation. Pinned data and Riot4.20.1 passive:
//10s without enemy damage/abilities;0.4% maxHP/s; minion damage does not stop it.
using System;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
namespace CharScripts {
 public class CharScriptGaren:ICharScript {
  private ObjAIBase _owner;
  private float _quietMs=10000f;
  private readonly StatsModifier _courage=new StatsModifier();
  private bool _hasCourage;
  public void OnActivate(ObjAIBase owner,Spell spell=null) {
   _owner=owner;
   ApiEventManager.OnTakeDamage.AddListener(this,owner,Damage);
   ApiEventManager.OnBeingSpellHit.AddListener(this,owner,(target,cast,missile,sector)=>{
    if(cast.CastInfo.Owner.Team!=owner.Team)_quietMs=0;
   });
  }
  private void Damage(DamageData data) {
   if(data.PostMitigationDamage>0 && (!(data.Attacker is Minion) || data.Attacker is Monster))_quietMs=0;
  }
  public void OnUpdate(float diff) {
   if(_owner.IsDead){_quietMs=0;return;}
   float before=_quietMs; _quietMs+=diff;
   float healingMs=Math.Max(0,_quietMs-Math.Max(before,10000f));
   if(healingMs>0)_owner.TakeHeal(_owner,_owner.Stats.HealthPoints.Total*.004f*healingMs/1000f);
   UpdateCourage();
  }
  private void UpdateCourage() {
   if(_hasCourage){_owner.RemoveStatModifier(_courage);_hasCourage=false;}
   if(_owner.GetSpell("GarenW").CastInfo.SpellLevel<=0)return;
   var armor=_owner.Stats.Armor;var mr=_owner.Stats.MagicResist;
   _courage.Armor.FlatBonus=.2f*Math.Max(0,armor.Total-armor.BaseValue)/Math.Max(.001f,1f+armor.PercentBonus);
   _courage.MagicResist.FlatBonus=.2f*Math.Max(0,mr.Total-mr.BaseValue)/Math.Max(.001f,1f+mr.PercentBonus);
   _owner.AddStatModifier(_courage);_hasCourage=true;
  }
  public void OnDeactivate(ObjAIBase owner,Spell spell=null){
   if(_hasCourage)owner.RemoveStatModifier(_courage);
   ApiEventManager.RemoveAllListenersForOwner(this);
  }
 }
}

