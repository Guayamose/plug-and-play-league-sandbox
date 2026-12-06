using System.Numerics;
using System.Text.Json;
using GameServerCore.Enums;
using GameServerCore.Packets.PacketDefinitions.Requests;
using GameServerLib.GameObjects;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.Logging;
using LeagueSandbox.GameServer.Packets.PacketHandlers;
using log4net;
using log4net.Repository.Hierarchy;

if (args.Length != 4) { Console.Error.WriteLine("JungleAggroTests config.json result.json port aggro|leash|switches|partial|kite|reacquire"); return 2; }
var checks = new Dictionary<string, object?>();
var failures = new List<string>();
var errors = new ErrorCounter();
void Check(string name, bool pass, object observed) { checks[name] = new { passed = pass, observed }; if (!pass) failures.Add(name); Console.WriteLine($"AGGRO {name}: {(pass ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed,new JsonSerializerOptions{IncludeFields=true})}"); }
try
{
    _ = LoggerProvider.GetLogger(); errors.ActivateOptions();
    foreach (var repo in LogManager.GetAllRepositories()) if (repo is Hierarchy h) { h.Root.AddAppender(errors); h.Configured = true; }
    var launcher = new GameServerLauncher(ushort.Parse(args[2]), File.ReadAllText(args[0]), 420);
    var game = launcher.game; game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    foreach(var player in game.PlayerManager.GetPlayers()) player.IsDisconnected=false;
    game.Start();
    if(args[3] is "crab" or "crab-native")
    { if(args[3]=="crab") ScuttleProbe.Run(game,Check); else ScuttleProbe.RunCrossKit(game,Check); game.Stop(); } else {
    var people = game.PlayerManager.GetPlayers().Select(p => p.Champion).ToArray();
    var a = people[0]; var b = people[1]; var c = people[2]; var d = people[3];
    var handler = new HandleMove(game);
    Vector2 Centered(Vector2 v) => (v - game.Map.NavigationGrid.MiddleOfMap) / 2;
    bool Order(Champion actor, OrderType order, AttackableUnit? target = null, Vector2? destination = null)
    {
        var to = destination ?? target?.Position ?? actor.Position;
        return handler.HandlePacket(game.PlayerManager.GetPlayers().Single(p => p.Champion == actor).ClientId,
            new MovementRequest(order, to, target?.NetId ?? 0, 0, false, new List<Vector2>{ Centered(actor.Position), Centered(to) }));
    }
    void Advance(float ms) { while(ms > 0) { var step = Math.Min(25, ms); game.Update(step); ms -= step; } }
    bool Until(Func<bool> predicate, float ms) { while(!predicate() && ms > 0) { Advance(25); ms -= 25; } return predicate(); }
    void Hold(Champion actor) { Order(actor, OrderType.Stop); actor.CancelAutoAttack(true, true); }
    foreach(var actor in people) { actor.PauseAI(true); Hold(actor); actor.Stats.HealthPoints.BaseValue = 20000; actor.Stats.CurrentHealth = 20000; actor.Stats.HealthRegeneration.BaseValue = 0; actor.Stats.AttackDamage.BaseValue = 50; var fountain=game.Map.MapScript.GetFountainPosition(actor.Team); actor.TeleportTo(fountain.X,fountain.Y); }
    var origin = game.Map.NavigationGrid.GetClosestTerrainExit(new Vector2(7000,7000), 120);
    var camp = new MonsterCamp(game,new Vector3(origin.X,0,origin.Y),90,TeamId.TEAM_UNKNOWN,"Camp",300000);
    game.ObjectManager.AddObject(camp);
    Check("camp_marker_registered_but_not_physical",game.ObjectManager.GetObjectById(camp.NetId)==camp
        && !game.Map.CollisionHandler.GetNearestObjects(new System.Activities.Presentation.View.Circle(origin,100)).Contains(camp),camp.NetId);
    Monster Spawn(string model,Vector2 offset) => camp.AddMonster(new Monster(game,model+camp.Monsters.Count,model,origin+offset,Vector3.UnitX,camp,aiScript:"BasicJungleMonsterAI"));
    var large=Spawn("SRU_Blue",Vector2.Zero);
    if(args[3] is "aggro" or "partial" or "reacquire") { Spawn("SRU_BlueMini",new Vector2(0,200)); Spawn("SRU_BlueMini2",new Vector2(0,-200)); }
    a.TeleportTo(origin.X+450,origin.Y); b.TeleportTo(origin.X+200,origin.Y); Advance(100);
    void Stimulus(Champion actor, Monster? victim = null) => (victim??large).TakeDamage(actor,1,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false);
    void Park(Champion actor) { Hold(actor); var fountain=game.Map.MapScript.GetFountainPosition(actor.Team); actor.TeleportTo(fountain.X,fountain.Y); }
    void RemoveActors() { foreach(var actor in people) Park(actor); Advance(50); }
    Check("idle_ignores_proximity",camp.Monsters.All(m=>m.TargetUnit==null),camp.Monsters.Select(m=>m.TargetUnit?.NetId));
    if(args[3]=="aggro")
    {
        var before=large.Stats.CurrentHealth;
        Check("legal_ranged_attack_order",Order(a,OrderType.AttackTo,large),a.MoveOrder);
        Check("actual_attack_hits",Until(()=>large.Stats.CurrentHealth<before,2500),new{before,after=large.Stats.CurrentHealth}); Hold(a);
        Check("nearest_tanks_not_first_attacker",large.TargetUnit==b,new{target=large.TargetUnit?.NetId,nearest=b.NetId,attacker=a.NetId});
        Check("camp_members_wake",camp.Monsters.All(m=>m.TargetUnit!=null),camp.Monsters.Select(m=>m.TargetUnit?.NetId));
        var health=b.Stats.CurrentHealth; Advance(3000);
        Check("actual_monster_attack_hits_nearest",b.Stats.CurrentHealth<health,new{before=health,after=b.Stats.CurrentHealth});
        Stimulus(a); Check("far_latest_attacker_does_not_steal",large.TargetUnit==b,large.TargetUnit?.NetId??0);
        b.TeleportTo(large.Position.X+350,large.Position.Y); c.TeleportTo(large.Position.X,large.Position.Y+330); Advance(25); Stimulus(a);
        Check("twenty_unit_advantage_keeps_target",large.TargetUnit==b,new{target=large.TargetUnit?.NetId,expected=b.NetId});
        c.TeleportTo(large.Position.X+40,large.Position.Y); Advance(50); Stimulus(a);
        Check("closer_actor_takes_aggro",large.TargetUnit==c,new{target=large.TargetUnit?.NetId,closer=c.NetId});
        c.SetStatus(StatusFlags.Targetable,false); Advance(50);
        Check("untargetable_actor_dropped",large.TargetUnit!=c,large.TargetUnit?.NetId??0);
        c.SetStatus(StatusFlags.Targetable,true); c.TeleportTo(large.Position.X+35,large.Position.Y); Advance(50); Stimulus(a);
        c.SetStatus(StatusFlags.Stealthed,true); Advance(100);
        Check("invisible_actor_dropped",large.TargetUnit!=c,large.TargetUnit?.NetId??0);
        c.SetStatus(StatusFlags.Stealthed,false); Park(c); b.TeleportTo(large.Position.X+40,large.Position.Y); Advance(50); Stimulus(a);
        b.TakeDamage(a,1000000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false); Advance(100);
        Check("dead_actor_dropped",b.IsDead&&large.TargetUnit!=b,new{b.IsDead,target=large.TargetUnit?.NetId});
        Check("surviving_visible_actor_reacquired",large.TargetUnit==a,new{target=large.TargetUnit?.NetId,expected=a.NetId});
    }
    else if(args[3]=="leash" || args[3]=="partial")
    {
        Stimulus(a); large.Stats.CurrentHealth=large.Stats.HealthPoints.Total*.25f;
        Monster? dead=null;
        if(args[3]=="partial") { dead=camp.Monsters.Last(); dead.TakeDamage(a,1000000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false); Advance(25); }
        var count=camp.Monsters.Count; var hp=large.Stats.CurrentHealth; RemoveActors();
        Check("lost_targets_begin_return",Until(()=>large.TargetUnit==null,600),large.TargetUnit?.NetId??0);
        Check("reset_does_not_instantly_heal",large.Stats.CurrentHealth<=hp+.01f,new{hp,now=large.Stats.CurrentHealth});
        Advance(1000); var healed=large.Stats.CurrentHealth;
        Check("return_heals_in_steps",Math.Abs(healed-hp-large.Stats.HealthPoints.Total*.125f)<.1f,new{hp,healed,max=large.Stats.HealthPoints.Total});
        Advance(7000);
        Check("reset_reaches_full_over_time",Math.Abs(large.Stats.CurrentHealth-large.Stats.HealthPoints.Total)<.1f,large.Stats.CurrentHealth);
        Check("returns_home",Vector2.Distance(large.Position,origin)<100,new{large.Position,origin});
        Check("partial_camp_preserves_survivors",camp.Monsters.Count==count&&(dead==null||dead.IsDead&&!camp.Monsters.Contains(dead)),new{count,now=camp.Monsters.Count,dead=dead?.IsDead});
        a.TeleportTo(origin.X+400,origin.Y); Advance(100); beforeReacquire();
        void beforeReacquire()
        {
            var launches=0; var hits=0;
            LeagueSandbox.GameServer.API.ApiEventManager.OnLaunchAttack.AddListener(checks,a,_=>launches++,false);
            LeagueSandbox.GameServer.API.ApiEventManager.OnTakeDamage.AddListener(checks,large,_=>hits++,false);
            var health=large.Stats.CurrentHealth;
            Order(a,OrderType.AttackTo,large);
            Check("legal_attack_reacquires_after_return",Until(()=>large.Stats.CurrentHealth<health&&large.TargetUnit==a,3000),
                new{health,now=large.Stats.CurrentHealth,target=large.TargetUnit?.NetId,launches,hits,actor=a.Position,monster=large.Position});
        }
    }
    else if(args[3]=="reacquire")
    {
        Stimulus(a); large.Stats.CurrentHealth=large.Stats.HealthPoints.Total*.25f;
        large.TeleportTo(origin.X+600,origin.Y); RemoveActors(); Advance(100);
        Check("return_in_progress_before_call",large.TargetUnit==null&&Vector2.Distance(large.Position,origin)>400,new{large.Position,target=large.TargetUnit?.NetId});
        a.TeleportTo(origin.X+400,origin.Y); Advance(50); var hp=large.Stats.CurrentHealth;
        Stimulus(a,camp.Monsters[1]);
        Check("camp_call_reacquires_during_return",large.TargetUnit==a,new{target=large.TargetUnit?.NetId,expected=a.NetId});
        Hold(a); Advance(1100);
        Check("reacquisition_stops_return_regen",Math.Abs(large.Stats.CurrentHealth-hp)<.1f,new{hp,now=large.Stats.CurrentHealth});
    }
    else if(args[3]=="switches")
    {
        Stimulus(a); var hp=large.Stats.CurrentHealth;
        for(var i=0;i<11;i++) { var near=large.TargetUnit==a?b:a; var far=near==a?b:a; far.TeleportTo(origin.X+450,origin.Y); near.TeleportTo(origin.X+150,origin.Y); Advance(25); Stimulus(far); }
        Check("eleven_switches_still_combat",large.TargetUnit!=null,large.TargetUnit?.NetId??0);
        var next=large.TargetUnit==a?b:a; var other=next==a?b:a; other.TeleportTo(origin.X+450,origin.Y); next.TeleportTo(origin.X+150,origin.Y); Advance(25); Stimulus(other);
        Check("lua_counter_exhaustion_returns",large.TargetUnit==null,large.TargetUnit?.NetId??0);
        Check("switch_reset_no_instant_heal",large.Stats.CurrentHealth<=hp, new{hp,now=large.Stats.CurrentHealth});
    }
    else if(args[3]=="kite")
    {
        Park(b); Advance(50);
        var before=large.Stats.CurrentHealth;
        Order(a,OrderType.AttackTo,large); Check("kite_initial_real_hit",Until(()=>large.Stats.CurrentHealth<before,2500),large.Stats.CurrentHealth); Hold(a);
        var start=large.Position;
        var directions=Enumerable.Range(0,32).Select(i=>new Vector2(MathF.Cos(i*MathF.PI/16),MathF.Sin(i*MathF.PI/16))).ToArray();
        var direction=directions.FirstOrDefault(v=>!game.Map.NavigationGrid.CastCircle(origin,origin+v*1300,large.PathfindingRadius,true));
        if(direction==Vector2.Zero) throw new Exception("Fixture needs an unobstructed kite corridor");
        a.TeleportTo(large.Position.X+direction.X*450,large.Position.Y+direction.Y*450); Advance(50);
        var route=origin+direction*1300;
        Check("legal_kite_move_order",Order(a,OrderType.MoveTo,null,route),route);
        var maxDistance=0f; var returnDetected=false; var healedInstantly=false; var lastHealth=large.Stats.CurrentHealth;
        for(var i=0;i<600;i++) { Advance(25); maxDistance=Math.Max(maxDistance,Vector2.Distance(large.Position,origin)); if(large.TargetUnit==null&&Vector2.Distance(large.Position,origin)>100) { returnDetected=true; healedInstantly=large.Stats.CurrentHealth>lastHealth+.01f; break; } lastHealth=large.Stats.CurrentHealth; }
        Check("monster_follows_actual_movement",maxDistance>250,new{start,large.Position,maxDistance});
        Check("sustained_chase_eventually_returns",returnDetected,new{monster=large.Position,actor=a.Position,maxDistance,target=large.TargetUnit?.NetId});
        Check("kite_reset_preserves_damage_initially",!healedInstantly,new{lastHealth,now=large.Stats.CurrentHealth});
        RemoveActors(); Advance(10000); Check("kite_return_reaches_anchor",Vector2.Distance(large.Position,origin)<100,new{large.Position,origin});
    }
    else throw new Exception("Unknown scenario");
    game.Stop();
    }
}
catch(Exception e) { failures.Add("exception"); checks["exception"]=e.ToString(); Console.Error.WriteLine(e); }
Check("no_script_errors",errors.Messages.Count==0,errors.Messages);
checks["failed_checks"]=failures; checks["passed_all"]=failures.Count==0;
File.WriteAllText(args[1],JsonSerializer.Serialize(checks,new JsonSerializerOptions{WriteIndented=true,IncludeFields=true}));
return failures.Count==0?0:1;
sealed class ErrorCounter:log4net.Appender.AppenderSkeleton { public List<string> Messages { get; }=new(); protected override void Append(log4net.Core.LoggingEvent e) { if(e.Level>=log4net.Core.Level.Error) Messages.Add(e.RenderedMessage+" "+e.GetExceptionString()); } }






