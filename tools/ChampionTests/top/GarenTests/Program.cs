using System.Globalization;
using System.Numerics;
using System.Text.Json;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;

CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture=CultureInfo.InvariantCulture;
if(args.Length<2){Console.Error.WriteLine("GarenTests <config> <results> [port] [case]");return 2;}
var errors=new GarenErrorCounter();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach(var repo in log4net.LogManager.GetAllRepositories())if(repo is log4net.Repository.Hierarchy.Hierarchy h){h.Root.AddAppender(errors);h.Configured=true;}
var test=args.Length>3?args[3]:"q1";
var checks=new Dictionary<string,object>();var failures=new List<string>();
void Check(string name,bool ok,object value){checks[name]=new{passed=ok,observed=value};if(!ok)failures.Add(name);Console.WriteLine($"GAREN {name} {(ok?"PASS":"FAIL")} {JsonSerializer.Serialize(value)}");}
bool Near(float a,float b,float epsilon=.1f)=>Math.Abs(a-b)<=epsilon;
try{
 var launcher=new GameServerLauncher(args.Length>2?ushort.Parse(args[2]):(ushort)55161,File.ReadAllText(args[0]));
 var game=launcher.game;game.Start();game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled=false;
 var players=game.PlayerManager.GetPlayers().ToArray();
 var garen=players[0].Champion;var other=players[1].Champion;var enemy=players[2].Champion;var far=players[3].Champion;
 if(garen.Model!="Garen"||other.Model!="Garen")throw new InvalidOperationException("Requires two Garen allies then two enemies.");
 void Advance(float ms){while(ms>0){float step=Math.Min(25,ms);game.Update(step);ms-=step;}}
 foreach(var p in players){
  var c=p.Champion;c.PauseAI(true);c.Stats.HealthPoints.BaseValue=10000;c.Stats.CurrentHealth=10000;
  c.Stats.HealthRegeneration.BaseValue=0;c.Stats.ManaRegeneration.BaseValue=0;c.Stats.Armor.BaseValue=0;c.Stats.MagicResist.BaseValue=0;
  c.Stats.CriticalChance.BaseValue=0;c.Stats.AttackDamage.BaseValue=100;
 }
 garen.SetPosition(new Vector2(7000,7000));other.SetPosition(new Vector2(6000,6000));
 enemy.SetPosition(new Vector2(7100,7000));far.SetPosition(new Vector2(7500,7000));
 Advance(100);
 Spell Rank(int slot,int rank){var s=garen.Spells[(short)slot];s.SetLevel((byte)rank);s.SetCooldown(0,true);return s;}
 bool Cast(Spell s,Champion? target=null)=>garen.CanCast(s)&&s.Cast(target?.Position??garen.Position,target?.Position??garen.Position,target);
 if(test.StartsWith("q") && int.TryParse(test.Substring(1),out int qr)){
  var q=Rank(0,qr);var speed=garen.Stats.MoveSpeed.Total;
  Check("q_cast",Cast(q),new{rank=qr});Advance(400);
  Check("q_buff_haste",garen.HasBuff("GarenQBuff")&&garen.Stats.MoveSpeed.Total>speed,new{speed,current=garen.Stats.MoveSpeed.Total});
  float hp=enemy.Stats.CurrentHealth;garen.PauseAI(false);garen.SetTargetUnit(enemy);garen.UpdateMoveOrder(OrderType.AttackTo);
  float until=0;while(enemy.Stats.CurrentHealth==hp&&until<1500){Advance(25);until+=25;}
  garen.SetTargetUnit(null);garen.UpdateMoveOrder(OrderType.Stop);garen.PauseAI(true);
  float expected=100+5+25*qr+.4f*100;
  Check("q_launched_attack_damage",Near(hp-enemy.Stats.CurrentHealth,expected),new{actual=hp-enemy.Stats.CurrentHealth,expected,until});
  Check("q_consumed_silence",!garen.HasBuff("GarenQBuff")&&enemy.HasBuffType(BuffType.SILENCE),new{buff=garen.HasBuff("GarenQBuff"),silence=enemy.HasBuffType(BuffType.SILENCE)});
  Check("q_cooldown_reject",!Cast(q),new{q.CurrentCooldown});
  Advance(5000);Check("q_effects_expire",!enemy.HasBuffType(BuffType.SILENCE)&&Near(garen.Stats.MoveSpeed.Total,speed),new{speed=garen.Stats.MoveSpeed.Total});
 }else if(test.StartsWith("w")&&int.TryParse(test.Substring(1),out int wr)){
  var w=Rank(1,wr);
  garen.Stats.Armor.FlatBonus=50;garen.Stats.MagicResist.FlatBonus=50;Advance(25);
  Check("w_passive_bonus_defense",Near(garen.Stats.Armor.Total,60)&&Near(garen.Stats.MagicResist.Total,60),new{armor=garen.Stats.Armor.Total,mr=garen.Stats.MagicResist.Total});
  garen.Stats.Armor.FlatBonus-=50;garen.Stats.MagicResist.FlatBonus-=50;Advance(25);
  Check("w_cast",Cast(w),new{wr});Advance(350);
  float hp=garen.Stats.CurrentHealth;
  garen.TakeDamage(enemy,100,DamageType.DAMAGE_TYPE_PHYSICAL,DamageSource.DAMAGE_SOURCE_SPELL,false);
  Check("w_reduces_physical30",Near(hp-garen.Stats.CurrentHealth,70),new{actual=hp-garen.Stats.CurrentHealth});
  hp=garen.Stats.CurrentHealth;garen.TakeDamage(enemy,100,DamageType.DAMAGE_TYPE_MAGICAL,DamageSource.DAMAGE_SOURCE_SPELL,false);
  Check("w_reduces_magic30",Near(hp-garen.Stats.CurrentHealth,70),new{actual=hp-garen.Stats.CurrentHealth});
  hp=garen.Stats.CurrentHealth;garen.TakeDamage(enemy,100,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false);
  Check("w_true_not_reduced",Near(hp-garen.Stats.CurrentHealth,100),new{actual=hp-garen.Stats.CurrentHealth});
  var stun=ApiFunctionManager.AddBuff("Stun",1f,1,enemy.Spells[0],garen,enemy);
  Check("w_tenacity30",Near(garen.Stats.Tenacity.Total,.3f)&&Near(stun.Duration,.7f),new{tenacity=garen.Stats.Tenacity.Total,stun.Duration});
  Advance(750);Check("w_cc_expires",!garen.HasBuffType(BuffType.STUN),new{stun=garen.HasBuffType(BuffType.STUN)});
  Advance((1+wr)*1000);Check("w_expires",!garen.HasBuff("GarenW")&&Near(garen.Stats.Tenacity.Total,0),new{garen.Stats.Tenacity.Total});
 }else if(test.StartsWith("e")&&int.TryParse(test.Substring(1),out int er)){
  var e=Rank(2,er);float hp=enemy.Stats.CurrentHealth;float farHp=far.Stats.CurrentHealth;
  Check("e_cast",Cast(e),new{er});Advance(400);
  Check("e_disarm_cancel_locked",!garen.CanAttack()&&!Cast(garen.Spells[2]),new{canAttack=garen.CanAttack(),garen.Spells[2].CurrentCooldown});
  Advance(3100);float expected=3*(20+25*(er-1)+(.6f+.1f*er)*100);
  Check("e_six_ticks_damage",Near(hp-enemy.Stats.CurrentHealth,expected),new{actual=hp-enemy.Stats.CurrentHealth,expected});
  Check("e_radius",Near(farHp,far.Stats.CurrentHealth),new{farHp,current=far.Stats.CurrentHealth});
  Check("e_restore_and_cd",garen.CanAttack()&&garen.Spells[2].SpellName=="GarenE"&&garen.Spells[2].CurrentCooldown>0,new{garen.Spells[2].SpellName,garen.Spells[2].CurrentCooldown});
  var after=enemy.Stats.CurrentHealth;Advance(1000);Check("e_no_late_ticks",Near(after,enemy.Stats.CurrentHealth),new{after,current=enemy.Stats.CurrentHealth});
 }else if(test=="ecrit"){
  var e=Rank(2,1);garen.Stats.CriticalChance.BaseValue=1;float hp=enemy.Stats.CurrentHealth;
  Check("ecrit_cast",Cast(e),new{});Advance(3500);
  Check("ecrit_six_ticks",Near(hp-enemy.Stats.CurrentHealth,405),new{actual=hp-enemy.Stats.CurrentHealth,expected=405});
 }else if(test.StartsWith("r")&&int.TryParse(test.Substring(1),out int rr)){
  var r=Rank(3,rr);enemy.Stats.CurrentHealth=8000;float expected=175*rr+2000/(4f-.5f*rr);
  Check("r_cast",Cast(r,enemy),new{rr});Advance(750);
  Check("r_magic_missing_health",Near(8000-enemy.Stats.CurrentHealth,expected),new{actual=8000-enemy.Stats.CurrentHealth,expected});
  Check("r_cooldown_reject",!Cast(r,enemy),new{r.CurrentCooldown});
 }else if(test=="passive"){
  garen.TakeDamage(enemy,100,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false);float hp=garen.Stats.CurrentHealth;
  other.Stats.CurrentHealth=9000;Advance(9900);
  Check("passive_waits10s",Near(garen.Stats.CurrentHealth,hp),new{hp,current=garen.Stats.CurrentHealth});
  Check("passive_per_instance",Near(other.Stats.CurrentHealth,9396),new{current=other.Stats.CurrentHealth});
  Advance(200);Check("passive_heals_point4pct",Near(garen.Stats.CurrentHealth,hp+4),new{hp,current=garen.Stats.CurrentHealth,expected=hp+4});
  garen.Stats.CurrentHealth=9999;Advance(1000);Check("passive_caps",Near(garen.Stats.CurrentHealth,10000),new{hp=garen.Stats.CurrentHealth});
 }else if(test=="cancel"){
  var e=Rank(2,1);Check("cancel_e_cast",Cast(e),new{});Advance(1400);var hp=enemy.Stats.CurrentHealth;
  Check("cancel_recast",Cast(garen.Spells[2]),new{garen.Spells[2].SpellName});Advance(400);
  Check("cancel_restores",garen.Spells[2].SpellName=="GarenE"&&garen.CanAttack(),new{garen.Spells[2].SpellName});
  var after=enemy.Stats.CurrentHealth;Advance(2000);Check("cancel_stops_ticks",Near(after,enemy.Stats.CurrentHealth),new{hp,after,current=enemy.Stats.CurrentHealth});
 }else if(test=="death"){
  var e=Rank(2,1);Cast(e);Advance(400);garen.TakeDamage(enemy,50000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false);
  float hp=enemy.Stats.CurrentHealth;Advance(3500);
  Check("death_stops_spin",garen.IsDead&&Near(hp,enemy.Stats.CurrentHealth)&&garen.Spells[2].SpellName=="GarenE",new{garen.IsDead,hp,current=enemy.Stats.CurrentHealth,garen.Spells[2].SpellName});
 }else if(test=="negative"){
  var q=garen.Spells[0];Check("unlearned_rejected",!Cast(q),new{q.CastInfo.SpellLevel});
  var r=Rank(3,1);Check("r_ally_rejected",!Cast(r,other),new{r.State});
  Check("r_targetless_rejected",!Cast(r),new{r.State});
 }else throw new ArgumentException("Unknown case "+test);
}catch(Exception e){Check("exception",false,new{type=e.GetType().FullName,e.Message,stack=e.StackTrace});}
Check("no_script_runtime_errors",errors.Messages.Count==0,errors.Messages);
var passed=checks.Count>0&&failures.Count==0;
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1],JsonSerializer.Serialize(new{test,passed_all=passed,checks,failures},new JsonSerializerOptions{WriteIndented=true}));
return passed?0:1;
sealed class GarenErrorCounter:log4net.Appender.AppenderSkeleton {
 public List<string> Messages{get;}=new();
 protected override void Append(log4net.Core.LoggingEvent e){if(e.Level>=log4net.Core.Level.Error)Messages.Add(e.RenderedMessage+" "+e.GetExceptionString());}
}
