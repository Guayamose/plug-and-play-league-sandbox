// Per-instance simulation ticks; pinned4.20 radius,damage,minion multiplier.
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.Buildings;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Buffs {
 internal class GarenE:IBuffGameScript {
  public BuffScriptMetaData BuffMetaData{get;}=new BuffScriptMetaData{BuffType=BuffType.COMBAT_ENCHANCER,BuffAddType=BuffAddType.REPLACE_EXISTING};
  public StatsModifier StatsModifier{get;}=new StatsModifier();
  private ObjAIBase _owner;private Spell _spell;private Buff _buff;
  private float _elapsed;private int _ticks;private float _cooldown;
  private readonly StatsModifier _crossing=new StatsModifier();
  private bool _crossingApplied;
  private Vector2 _lastPosition;
  public void OnActivate(AttackableUnit unit,Buff buff,Spell spell){
   _owner=spell.CastInfo.Owner;_spell=spell;_buff=buff;_cooldown=spell.GetCooldown();_lastPosition=_owner.Position;_crossing.MultiplicativeSpeedBonus=-.2f;
   buff.SetStatusEffect(StatusFlags.CanAttack,false);buff.SetStatusEffect(StatusFlags.Ghosted,true);
   ApiEventManager.OnDeath.AddListener(this,_owner,data=>buff.DeactivateBuff());
  }
  public void OnUpdate(float diff){
   if(_owner.IsDead){_buff.DeactivateBuff();return;}
   UpdateCrossingPenalty();
   _elapsed+=diff;
   while(_ticks<6 && _elapsed+.01f>=(_ticks+1)*500f){
    _ticks++;int rank=_spell.CastInfo.SpellLevel;
    float damage=(20f+25f*(rank-1)+(.6f+.1f*rank)*_owner.Stats.AttackDamage.Total)*.5f;
    bool crit=RandomInt(0,1000000)<_owner.Stats.CriticalChance.Total*1000000;
    if(crit)damage*=1.5f;
    foreach(var target in GetUnitsInRange(_owner.Position,325f,true))
     if(target is ObjAIBase && target!=_owner && target.Team!=_owner.Team && !target.IsDead && target.Stats.IsTargetable && target.GetIsTargetableToTeam(_owner.Team) && !(target is ObjBuilding) && !(target is Minion ward && ward.IsWard))
      target.TakeDamage(_owner,target is Minion?damage*.75f:damage,DamageType.DAMAGE_TYPE_PHYSICAL,DamageSource.DAMAGE_SOURCE_SPELLAOE,crit);
   }
  }
  private void UpdateCrossingPenalty(){
   bool crossing=false;
   if(Vector2.DistanceSquared(_lastPosition,_owner.Position)>.001f)
    foreach(var unit in GetUnitsInRange(_owner.Position,250,true))
     if(unit is Minion && !unit.IsDead && Vector2.DistanceSquared(unit.Position,_owner.Position)<(unit.CollisionRadius+_owner.CollisionRadius)*(unit.CollisionRadius+_owner.CollisionRadius)){crossing=true;break;}
   _lastPosition=_owner.Position;
   if(crossing==_crossingApplied)return;
   if(crossing)_owner.AddStatModifier(_crossing);else _owner.RemoveStatModifier(_crossing);
   _crossingApplied=crossing;_owner.Stats.CalculateTrueMoveSpeed();
  }
  public void OnDeactivate(AttackableUnit unit,Buff buff,Spell spell){
   if(_crossingApplied){_owner.RemoveStatModifier(_crossing);_owner.Stats.CalculateTrueMoveSpeed();}
   var restored=_owner.SetSpell("GarenE",2,true);restored.SetCooldown(_cooldown,true);
  }
 }
}
