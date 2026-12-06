// New implementation informed by Jorge74f9720 Garen buffs. See docs/champions/top.md.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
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
 internal class GarenQHaste:IBuffGameScript {
  public BuffScriptMetaData BuffMetaData{get;}=new BuffScriptMetaData{BuffType=BuffType.HASTE,BuffAddType=BuffAddType.REPLACE_EXISTING};
  public StatsModifier StatsModifier{get;}=new StatsModifier();
  public void OnActivate(AttackableUnit unit,Buff buff,Spell spell){StatsModifier.MoveSpeed.PercentBonus=.35f;unit.AddStatModifier(StatsModifier);}
 }
 internal class GarenQBuff:IBuffGameScript {
  public BuffScriptMetaData BuffMetaData{get;}=new BuffScriptMetaData{BuffType=BuffType.COMBAT_ENCHANCER,BuffAddType=BuffAddType.REPLACE_EXISTING};
  public StatsModifier StatsModifier{get;}=new StatsModifier();
  private Buff _buff;private Spell _spell;
  public void OnActivate(AttackableUnit unit,Buff buff,Spell spell){
   _buff=buff;_spell=spell;StatsModifier.Range.FlatBonus=25f;unit.AddStatModifier(StatsModifier);
   ApiEventManager.OnPreDealDamage.AddListener(this,unit,Hit);
  }
  private void Hit(DamageData data){
   if(!data.IsAutoAttack || data.Target==null || data.Target.IsDead || data.Target.Team==data.Attacker.Team || _buff.Elapsed())return;
   int rank=_spell.CastInfo.SpellLevel;
   data.Damage+=5f+25f*rank+.4f*data.Attacker.Stats.AttackDamage.Total;
   _buff.TargetUnit.RemoveBuff(_buff);
   if(!(data.Target is ObjBuilding))AddBuff("Silence",1.25f+.25f*rank,1,_spell,data.Target,_spell.CastInfo.Owner);
  }
 }
 internal class GarenW:IBuffGameScript {
  public BuffScriptMetaData BuffMetaData{get;}=new BuffScriptMetaData{BuffType=BuffType.COMBAT_ENCHANCER,BuffAddType=BuffAddType.REPLACE_EXISTING};
  public StatsModifier StatsModifier{get;}=new StatsModifier();
  public void OnActivate(AttackableUnit unit,Buff buff,Spell spell){
   StatsModifier.CrowdControlDurationReduction=.30f;unit.AddStatModifier(StatsModifier);
   ApiEventManager.OnPreTakeDamage.AddListener(this,unit,data=>{if(data.DamageType!=DamageType.DAMAGE_TYPE_TRUE)data.PostMitigationDamage*=.7f;});
  }
 }
}

