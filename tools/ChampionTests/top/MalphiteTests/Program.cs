using System.Numerics;
using System.Globalization;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameServerCore.Enums;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;

// Preparation sets stats/positions directly; all ability assertions use real Spell.Cast and simulated world updates.
if(args.Length < 2) { Console.Error.WriteLine("MalphiteTests <map11-config.json> <result.json> [port]"); return 2; }
CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture=CultureInfo.InvariantCulture;
var requestedCase=args.Length>3?args[3]:"all";
var highRank=requestedCase.EndsWith("5",StringComparison.Ordinal)||requestedCase=="r3";
var testCase=highRank?requestedCase[..^1]:requestedCase;
var rank=highRank?5:1; var ultimateRank=highRank?3:1;
var errors=new MalphiteErrorCounter();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach(var repository in log4net.LogManager.GetAllRepositories())
 if(repository is log4net.Repository.Hierarchy.Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured=true; }
var result = new Dictionary<string,object>();
var failures = new List<string>();
void Check(string name,bool ok,object data) { result[name]=new {passed=ok,observed=data}; if(!ok) failures.Add(name); Console.WriteLine($"MALPHITE {name} {(ok?"PASS":"FAIL")} {JsonSerializer.Serialize(data)}"); }
bool Near(float a,float b,float e=.05f)=>Math.Abs(a-b)<e;
try {
 var cfg=JsonNode.Parse(File.ReadAllText(args[0]))!;
 var roster=cfg["players"]!.AsArray();
 roster[0]!["champion"]="Malphite";
 roster[1]!["champion"]="Malphite";
 var launcher=new GameServerLauncher(args.Length>2?ushort.Parse(args[2]):(ushort)55143,cfg.ToJsonString());
 var game=launcher.game; game.Start();
 game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled=false;
 var players=game.PlayerManager.GetPlayers().ToArray();
 var mal=players[0].Champion; var other=players[1].Champion;
 var enemies=players.Where(x=>x.Team!=players[0].Team).Take(3).Select(x=>x.Champion).ToArray();
 if(enemies.Length<3) throw new InvalidOperationException("Requires two Malphites and three enemies.");
 void Advance(float ms) { while(ms>0) { var step=Math.Min(25,ms); game.Update(step); ms-=step; } }
 foreach(var p in players) { var c=p.Champion; c.SetPosition(new Vector2(6000+p.PlayerId*10,6000)); c.Stats.HealthPoints.BaseValue=10000; c.Stats.CurrentHealth=10000; c.Stats.HealthRegeneration.BaseValue=0; c.Stats.ManaPoints.BaseValue=10000; c.Stats.CurrentMana=10000; c.Stats.ManaRegeneration.BaseValue=0; c.Stats.Armor.BaseValue=0; c.Stats.MagicResist.BaseValue=0; }
 mal.SetPosition(new Vector2(7000,7000)); other.SetPosition(new Vector2(6000,6000));
 var target=enemies[0]; var splash=enemies[1]; var distant=enemies[2];
 target.SetPosition(new Vector2(7350,7000)); splash.SetPosition(new Vector2(7400,7050)); distant.SetPosition(new Vector2(8000,7000));
 mal.Stats.AttackDamage.BaseValue=100; mal.Stats.Armor.BaseValue=100; mal.Stats.AbilityPower.BaseValue=100;
 void Rank(int slot,int rank) { var s=mal.Spells[(short)slot]; while(s.CastInfo.SpellLevel<rank) s.LevelUp(); s.SetCooldown(0); }
 bool Cast(int slot,Champion? t=null,Vector2? pos=null) { var s=mal.Spells[(short)slot]; var p=pos??t?.Position??mal.Position; return mal.CanCast(s)&&s.Cast(p,p,t); }
 Rank(0,rank); Rank(1,rank); Rank(2,rank); Rank(3,ultimateRank);
 Advance(10100);
 if(testCase is "all" or "passive") {
 Check("passive_shield10pct_two_instances",Near(mal.GetShieldAmount(),1000)&&Near(other.GetShieldAmount(),1000),new {first=mal.GetShieldAmount(),second=other.GetShieldAmount()});
 var passiveHp=mal.Stats.CurrentHealth; mal.TakeDamage(target,100,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false);
 Check("passive_absorbs_damage",Near(mal.Stats.CurrentHealth,passiveHp)&&Near(mal.GetShieldAmount(),900),new{hp=mal.Stats.CurrentHealth,shield=mal.GetShieldAmount()});
 Advance(9900); Check("passive_waits10s",Near(mal.GetShieldAmount(),900),new{shield=mal.GetShieldAmount()});
 mal.TakeDamage(target,50,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false); Advance(125);
 Check("passive_repeated_damage_resets_timer",Near(mal.GetShieldAmount(),850),new{shield=mal.GetShieldAmount()});
 Advance(9900); Check("passive_refresh10s",Near(mal.GetShieldAmount(),1000),new{shield=mal.GetShieldAmount()});
 }
 float hp, mana;
 if(testCase is "all" or "q") {
 var q=mal.Spells[0]; mana=mal.Stats.CurrentMana; hp=target.Stats.CurrentHealth; var speed=target.GetMoveSpeed(); var ownerSpeed=mal.GetMoveSpeed(); var ownerFlat=mal.Stats.MoveSpeed.FlatBonus;
 Check("q_cast",Cast(0,target),new{q.SpellName}); Advance(800);
 Check("q_damage_cost_cd",Near(hp-target.Stats.CurrentHealth,80+50*rank)&&Near(mana-mal.Stats.CurrentMana,65+5*rank)&&q.State!=SpellState.STATE_READY,new{damage=hp-target.Stats.CurrentHealth,cost=mana-mal.Stats.CurrentMana,state=q.State.ToString()});
 Check("q_steals_speed",Near(target.GetMoveSpeed(),speed*(.89f-.03f*rank))&&Near(mal.Stats.MoveSpeed.FlatBonus-ownerFlat,speed*(.11f+.03f*rank)),new{speed,targetSpeed=target.GetMoveSpeed(),ownerSpeed,boost=mal.GetMoveSpeed()});
 Check("q_cooldown_reject",!Cast(0,target),new{state=q.State.ToString()}); Advance(4200);
 Check("q_speed_expires",Near(target.GetMoveSpeed(),speed)&&Near(mal.GetMoveSpeed(),ownerSpeed),new{targetSpeed=target.GetMoveSpeed(),ownerSpeed=mal.GetMoveSpeed()});
 }
 if(testCase is "all" or "w") {
 target.SetPosition(new Vector2(7125,7000)); splash.SetPosition(new Vector2(7180,7050)); distant.SetPosition(new Vector2(7600,7000));
 ApiFunctionManager.FaceDirection(target.Position,mal,true);
 mana=mal.Stats.CurrentMana; var ad=mal.Stats.AttackDamage.Total; var armor=mal.Stats.Armor.Total;
 Check("w_cast",Cast(1),new{}); Advance(400);
 Check("w_stats_cost",Near(mal.Stats.AttackDamage.Total,ad*(1.15f+.05f*rank))&&Near(mal.Stats.Armor.Total,armor*(1.15f+.05f*rank))&&Near(mana-mal.Stats.CurrentMana,25),new{ad=mal.Stats.AttackDamage.Total,armor=mal.Stats.Armor.Total,cost=mana-mal.Stats.CurrentMana});
 hp=target.Stats.CurrentHealth; var splashHp=splash.Stats.CurrentHealth; var distantHp=distant.Stats.CurrentHealth;
 mal.AutoAttackHit(target,false);
 Check("w_cleave_once",Near(hp-target.Stats.CurrentHealth,ad*(1.15f+.05f*rank))&&Near(splashHp-splash.Stats.CurrentHealth,ad*(1.15f+.05f*rank)*(.22f+.08f*rank))&&Near(distant.Stats.CurrentHealth,distantHp),new{primary=hp-target.Stats.CurrentHealth,splash=splashHp-splash.Stats.CurrentHealth,distant=distantHp-distant.Stats.CurrentHealth});
 distant.SetPosition(new Vector2(6900,7000)); distantHp=distant.Stats.CurrentHealth; splashHp=splash.Stats.CurrentHealth; hp=target.Stats.CurrentHealth;
 var crit=mal.Stats.CriticalDamage.Total; mal.AutoAttackHit(target,true);
 Check("w_critical_cleave_and_front_filter",Near(hp-target.Stats.CurrentHealth,ad*(1.15f+.05f*rank)*crit)&&Near(splashHp-splash.Stats.CurrentHealth,ad*(1.15f+.05f*rank)*crit*(.22f+.08f*rank))&&Near(distantHp,distant.Stats.CurrentHealth),new{primary=hp-target.Stats.CurrentHealth,splash=splashHp-splash.Stats.CurrentHealth,behind=distantHp-distant.Stats.CurrentHealth,crit});
 Advance(6200); Check("w_stats_expire",Near(mal.Stats.AttackDamage.Total,ad)&&Near(mal.Stats.Armor.Total,armor),new{ad=mal.Stats.AttackDamage.Total,armor=mal.Stats.Armor.Total});
 }
 if(testCase is "all" or "e") {
 hp=target.Stats.CurrentHealth; mana=mal.Stats.CurrentMana; var attackSpeed=target.Stats.AttackSpeedMultiplier.Total;
 Check("e_cast",Cast(2),new{}); Advance(300);
 Check("e_damage_as_cost",Near(hp-target.Stats.CurrentHealth,70+40*rank)&&Near(target.Stats.AttackSpeedMultiplier.Total,attackSpeed*(.75f-.05f*rank))&&Near(mana-mal.Stats.CurrentMana,45+5*rank),new{damage=hp-target.Stats.CurrentHealth,attackSpeed=target.Stats.AttackSpeedMultiplier.Total,before=attackSpeed,cost=mana-mal.Stats.CurrentMana});
 Advance(3100); Check("e_as_expires",Near(target.Stats.AttackSpeedMultiplier.Total,attackSpeed),new{attackSpeed=target.Stats.AttackSpeedMultiplier.Total});
 }
 if(testCase is "all" or "r") {
 target.SetPosition(new Vector2(7800,7000)); splash.SetPosition(new Vector2(7800,7100)); distant.SetPosition(new Vector2(8100,7000));
 hp=target.Stats.CurrentHealth; mana=mal.Stats.CurrentMana; var distantHp=distant.Stats.CurrentHealth;
 target.Stats.Tenacity.BaseValue=.9f;
 Check("r_cast",Cast(3,pos:new Vector2(7600,7000)),new{}); Advance(400);
 Check("r_immune_to_displacement_during_dash",mal.MovementParameters!=null && !mal.ApplyKnockup(.25f,target),new{dashing=mal.MovementParameters!=null,mal.IsAirborne}); Advance(600);
 Check("r_arrival_damage_cost",Vector2.Distance(mal.Position,new Vector2(7600,7000))<10&&Near(hp-target.Stats.CurrentHealth,200+100*ultimateRank)&&Near(mana-mal.Stats.CurrentMana,100)&&Near(distant.Stats.CurrentHealth,distantHp),new{x=mal.Position.X,y=mal.Position.Y,distance=Vector2.Distance(mal.Position,new Vector2(7600,7000)),damage=hp-target.Stats.CurrentHealth,distantDamage=distantHp-distant.Stats.CurrentHealth,cost=mana-mal.Stats.CurrentMana});
 Check("r_controls_target",target.IsAirborne&&target.AirborneHeight>0&&!target.CanMove()&&!target.CanAttack()&&!target.CanCast(),new{target.IsAirborne,target.AirborneHeight,status=target.Status.ToString(),canMove=target.CanMove()});
 Check("r_releases_immunity",mal.ApplyKnockup(.1f,target),new{mal.IsAirborne});
 Advance(1800); Check("r_control_expires",target.CanMove()&&target.CanCast(),new{status=target.Status.ToString()});
 }
 if(testCase=="q_overlap") {
  var stronger=new StatsModifier(); stronger.MoveSpeed.PercentBonus=-.4f; target.AddStatModifier(stronger);
  var slowed=target.GetMoveSpeed(); var originalOwner=mal.GetMoveSpeed();
  Check("q_overlap_cast",Cast(0,target),new{}); Advance(800);
  Check("q_weaker_does_not_replace_stronger",Near(target.GetMoveSpeed(),slowed)&&Near(mal.GetMoveSpeed(),originalOwner+slowed*.14f),new{slowed,speed=target.GetMoveSpeed(),haste=mal.GetMoveSpeed()});
  target.RemoveStatModifier(stronger);
  Check("q_remains_after_stronger_removed",Near(target.GetMoveSpeed(),target.Stats.MoveSpeed.BaseValue*.86f),new{speed=target.GetMoveSpeed()});
  Advance(4200); Check("q_overlap_expires",Near(target.GetMoveSpeed(),target.Stats.MoveSpeed.BaseValue)&&Near(mal.GetMoveSpeed(),originalOwner),new{speed=target.GetMoveSpeed(),ownerSpeed=mal.GetMoveSpeed()});
 }
 if(testCase.StartsWith("negative_",StringComparison.Ordinal)) {
  var q=mal.Spells[0]; mana=mal.Stats.CurrentMana;
  bool accepted=false;
  switch(testCase) {
   case "negative_mana": mal.Stats.CurrentMana=0; mana=0; accepted=Cast(0,target); break;
   case "negative_unlearned": q.CastInfo.SpellLevel=0; accepted=Cast(0,target); break;
   case "negative_ally": accepted=Cast(0,other); break;
   case "negative_targetless": accepted=Cast(0); break;
   case "negative_dead": mal.TakeDamage(target,20000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false); Advance(25); accepted=Cast(0,target); break;
   case "negative_r_root": mal.SetStatus(StatusFlags.Rooted,true); accepted=Cast(3,pos:target.Position); break;
   case "negative_range": target.SetPosition(new Vector2(9000,7000)); accepted=Cast(0,target); break;
   default: throw new ArgumentException("Unknown case "+testCase);
  }
  Check(testCase,!accepted&&Near(mal.Stats.CurrentMana,mana),new{accepted,cost=mana-mal.Stats.CurrentMana});
 }
 if(testCase=="death") {
  Check("death_w_cast",Cast(1),new{}); Advance(400);
  mal.TakeDamage(target,20000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false); Advance(100);
  Check("death_clears_shield_and_w",mal.IsDead&&Near(mal.GetShieldAmount(),0)&&Near(mal.Stats.AttackDamage.Total,100)&&Near(mal.Stats.Armor.Total,100),new{mal.IsDead,shield=mal.GetShieldAmount(),ad=mal.Stats.AttackDamage.Total,armor=mal.Stats.Armor.Total});
  Check("death_keeps_other_passive",Near(other.GetShieldAmount(),1000),new{shield=other.GetShieldAmount()});
 }
 if(testCase=="w_launch") {
  foreach(var player in players) player.Champion.PauseAI(true);
  mal.SetPosition(new Vector2(7000,7000)); target.SetPosition(new Vector2(7150,7000));
  splash.SetPosition(new Vector2(7100,7130)); distant.SetPosition(new Vector2(6790,7000));
  Check("w_launch_cast",Cast(1),new{}); Advance(400);
  var capture=new object(); var launches=0; var capturedCrit=false;
  ApiEventManager.OnLaunchAttack.AddListener(capture,mal,attack=>{launches++;capturedCrit=attack.CastInfo.Targets[0].HitResult==HitResult.HIT_Critical;},false);
  void OrderOneAttack(bool critical) {
   mal.Stats.CriticalChance.BaseValue=critical?1:0;
   mal.PauseAI(false); mal.SetTargetUnit(target); mal.UpdateMoveOrder(OrderType.AttackTo);
   var before=target.Stats.CurrentHealth; var elapsed=0;
   Check("w_launch_ready_"+critical,mal.CanAttack(),new{canAttack=mal.CanAttack(),status=mal.Status.ToString(),autoState=mal.AutoAttackSpell.State.ToString(),autoName=mal.AutoAttackSpell.SpellName,mal.AutoAttackSpell.CastInfo.IsAutoAttack,visible=target.IsVisibleByTeam(mal.Team),distance=Vector2.Distance(mal.Position,target.Position),range=mal.Stats.Range.Total,radius=target.CollisionRadius,x=mal.Position.X,y=mal.Position.Y});
   while(Near(target.Stats.CurrentHealth,before) && elapsed<2500) { Advance(25); elapsed+=25; }
   Check("w_launch_end_"+critical,launches>0,new{launches,mal.IsAttacking,autoState=mal.AutoAttackSpell.State.ToString(),autoName=mal.AutoAttackSpell.SpellName,mal.AutoAttackSpell.CastInfo.IsAutoAttack,mal.AutoAttackSpell.CurrentAmmo,status=mal.Status.ToString(),target=mal.TargetUnit?.NetId,distance=Vector2.Distance(mal.Position,target.Position),elapsed});
   mal.SetTargetUnit(null); mal.UpdateMoveOrder(OrderType.Stop); mal.PauseAI(true);
  }
  hp=target.Stats.CurrentHealth; var splashHp=splash.Stats.CurrentHealth; var outsideHp=distant.Stats.CurrentHealth;
  OrderOneAttack(false);
  var damage=100*(1.15f+.05f*rank); var cleave=.22f+.08f*rank;
  Check("w_ordered_normal_and_cleave",launches==1&&!capturedCrit&&Near(hp-target.Stats.CurrentHealth,damage)&&Near(splashHp-splash.Stats.CurrentHealth,damage*cleave)&&Near(outsideHp,distant.Stats.CurrentHealth),new{launches,capturedCrit,primary=hp-target.Stats.CurrentHealth,splash=splashHp-splash.Stats.CurrentHealth,outside=outsideHp-distant.Stats.CurrentHealth});
  Advance(1800); hp=target.Stats.CurrentHealth; splashHp=splash.Stats.CurrentHealth;
  OrderOneAttack(true);
  var multiplier=mal.Stats.CriticalDamage.Total;
  Check("w_ordered_critical_and_cleave",launches==2&&capturedCrit&&Near(hp-target.Stats.CurrentHealth,damage*multiplier)&&Near(splashHp-splash.Stats.CurrentHealth,damage*multiplier*cleave),new{launches,capturedCrit,primary=hp-target.Stats.CurrentHealth,splash=splashHp-splash.Stats.CurrentHealth,multiplier});
  hp=target.Stats.CurrentHealth; Advance(1800);
  Check("w_stop_prevents_extra_attacks",launches==2&&Near(hp,target.Stats.CurrentHealth),new{launches,damageAfterStop=hp-target.Stats.CurrentHealth});
  ApiEventManager.RemoveAllListenersForOwner(capture);
 }
 if(testCase=="q_ownerdeath") {
  foreach(var player in players) player.Champion.PauseAI(true);
  target.SetPosition(new Vector2(7600,7000)); hp=target.Stats.CurrentHealth;
  var q=mal.Spells[0]; Check("q_ownerdeath_cast",Cast(0,target),new{});
  var wait=0;
  while(!game.ObjectManager.GetObjects().Values.OfType<SpellMissile>().Any(m=>m.SpellOrigin==q)&&wait<600) {Advance(25);wait+=25;}
  var inFlight=game.ObjectManager.GetObjects().Values.OfType<SpellMissile>().Any(m=>m.SpellOrigin==q);
  Check("q_missile_in_flight_before_death",inFlight&&Near(hp,target.Stats.CurrentHealth),new{inFlight,wait,damageBeforeDeath=hp-target.Stats.CurrentHealth});
  mal.TakeDamage(target,20000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false); Advance(1000);
  Check("q_hits_after_owner_death",mal.IsDead&&Near(hp-target.Stats.CurrentHealth,130)&&target.HasBuff("SeismicShardBuff"),new{mal.IsDead,damage=hp-target.Stats.CurrentHealth,slow=target.HasBuff("SeismicShardBuff")});
  Check("q_dead_owner_has_no_haste",Near(mal.Stats.MoveSpeed.FlatBonus,0),new{flatSpeed=mal.Stats.MoveSpeed.FlatBonus});
  Advance(4200); Check("q_afterdeath_slow_expires",!target.HasBuff("SeismicShardBuff"),new{slow=target.HasBuff("SeismicShardBuff")});
 }
 if(testCase=="r_ownerdeath") {
  foreach(var player in players) player.Champion.PauseAI(true);
  target.SetPosition(new Vector2(8000,7000)); splash.SetPosition(new Vector2(8000,7160));
  hp=target.Stats.CurrentHealth; var splashHp=splash.Stats.CurrentHealth;
  Check("r_ownerdeath_cast",Cast(3,pos:target.Position),new{});
  var wait=0; while(mal.MovementParameters==null&&wait<600) {Advance(25);wait+=25;} Advance(150);
  Check("r_dash_active_before_death",mal.MovementParameters!=null&&mal.IsCrowdControlImmune(BuffType.STUN)&&Vector2.Distance(mal.Position,new Vector2(7000,7000))>100,new{dashing=mal.MovementParameters!=null,immune=mal.IsCrowdControlImmune(BuffType.STUN),elapsed=wait+150,distance=Vector2.Distance(mal.Position,new Vector2(7000,7000))});
  mal.TakeDamage(target,20000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false); Advance(100);
  Check("r_death_cleans_dash_and_immunity",mal.IsDead&&mal.MovementParameters==null&&!mal.IsCrowdControlImmune(BuffType.STUN),new{mal.IsDead,dashing=mal.MovementParameters!=null,immune=mal.IsCrowdControlImmune(BuffType.STUN)});
  Advance(1500); Check("r_death_prevents_landing_damage",Near(hp,target.Stats.CurrentHealth)&&Near(splashHp,splash.Stats.CurrentHealth)&&!target.IsAirborne&&!splash.IsAirborne,new{damage=hp-target.Stats.CurrentHealth,splash=splashHp-splash.Stats.CurrentHealth,target.IsAirborne});
 }
 game.Stop();
} catch(Exception ex) { failures.Add("exception"); result["exception"]=ex.ToString(); Console.Error.WriteLine(ex); }
if(result.Count==0) failures.Add("no_functional_checks");
Check("no_script_runtime_errors",errors.Messages.Count==0,errors.Messages);
var output=new{champion="Malphite",testCase,requestedCase,rank,ultimateRank,passed_all=failures.Count==0 && result.Count>0,failures,checks=result};
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!); File.WriteAllText(args[1],JsonSerializer.Serialize(output,new JsonSerializerOptions{WriteIndented=true}));
return failures.Count==0 && result.Count>0?0:1;












sealed class MalphiteErrorCounter : log4net.Appender.AppenderSkeleton
{
 public List<string> Messages { get; } = new();
 protected override void Append(log4net.Core.LoggingEvent log)
 { if(log.Level>=log4net.Core.Level.Error) Messages.Add(log.RenderedMessage+" "+log.GetExceptionString()); }
}



