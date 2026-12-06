using System.Collections;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using GameServerCore.Enums;
using GameServerLib.GameObjects;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.Logging;
using log4net;
using log4net.Repository.Hierarchy;

if (args.Length != 3) { Console.Error.WriteLine("BaronCueTests config results port"); return 2; }
var checks = new Dictionary<string, object>(); var failed = new List<string>(); var errors = new ErrorCounter();
void Check(string name, bool pass, object observed) { checks[name] = new { passed = pass, observed }; if (!pass) failed.Add(name); Console.WriteLine($"BARONCUE {name}: {(pass ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}"); }
try
{
    _ = LoggerProvider.GetLogger(); errors.ActivateOptions();
    foreach (var repository in LogManager.GetAllRepositories()) if (repository is Hierarchy h) { h.Root.AddAppender(errors); h.Configured = true; }
    var launcher = new GameServerLauncher(ushort.Parse(args[2]), File.ReadAllText(args[0])); var game = launcher.game; game.Start();
    game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    var players = game.PlayerManager.GetPlayers().Select(x => x.Champion).ToArray();
    var blue = players.First(x => x.Team == TeamId.TEAM_BLUE); var ally = players.First(x => x.Team == TeamId.TEAM_BLUE && x != blue); var purple = players.First(x => x.Team == TeamId.TEAM_PURPLE);
    foreach (var player in players) { player.PauseAI(true); player.SetTargetUnit(null); player.SetPosition(game.Map.MapScript.GetFountainPosition(player.Team)); player.Stats.HealthPoints.BaseValue = 100000; player.Stats.CurrentHealth = 100000; }
    var scripts = game.Map.MapScript.GetType().Assembly; var neutral = scripts.GetType("MapScripts.Map11.NeutralMinionSpawn", true)!;
    var camps = ((IDictionary)neutral.GetField("MonsterCamps")!.GetValue(null)!).Keys.Cast<MonsterCamp>().ToArray(); var camp = camps.Single(x => x.CampIndex == 12);
    neutral.GetMethod("SpawnCamp")!.Invoke(null,new object[]{camp}); var baron = camp.Monsters.Single(x=>x.Model=="SRU_Baron");
    var front = Vector2.Normalize(new Vector2(-271.065f,-363.462f)); var side = new Vector2(-front.Y,front.X);
    var target = baron.Position+front*500;
    void Step(float duration) { for(float left=duration;left>0;left-=Math.Min(left,50)) game.Update(Math.Min(left,50)); }
    void Engage()
    {
        blue.SetPosition(target); purple.SetPosition(target+side*100);
        baron.TakeDamage(blue,1,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false);
        baron.PauseAI(true); baron.SetTargetUnit(null); baron.CharScript.OnUpdate(0);
    }
    void Hits(int count) { for(int i=0;i<count;i++) baron.AutoAttackHit(blue,false); }
    VisibleParticle[] Cues(Champion observer,string name) => VisibleEffects.ParticleSnapshot(game,observer).Where(p=>p.Name==name).ToArray();
    Particle[] WorldCues() => game.ObjectManager.GetObjects().Values.OfType<Particle>().Where(p=>p.Caster==baron&&!p.IsToRemove()).ToArray();
    Engage(); Hits(4);
    const string tail="sru_baron_tail_target.troy", breath="sru_baron_deathbreath_warn.troy", indicator="sru_baron_acidball_indicator.troy", pool="sru_baron_acidball_pool.troy";
    Check("tentacle_warning_public_before_damage", Cues(blue,tail).Length==1&&Cues(purple,tail).Length==1&&!blue.IsAirborne,new {blue=Cues(blue,tail),purple=Cues(purple,tail),blue.IsAirborne});
    Check("tentacle_warning_marks_announced_ground_not_following_target", Cues(blue,tail).All(p=>Math.Abs(p.Position.X-target.X)<.01&&Math.Abs(p.Position.Y-target.Y)<.01),new {targetX=target.X,targetY=target.Y,particles=Cues(blue,tail)});
    Check("team_copies_never_duplicate_visible_warning", WorldCues().Count(p=>p.Name==tail)==2&&Cues(blue,tail).Length==1&&Cues(purple,tail).Length==1,new {copies=WorldCues().Count(p=>p.Name==tail),blue=Cues(blue,tail).Length,purple=Cues(purple,tail).Length});
    foreach(var player in players.Where(p=>p.Team==TeamId.TEAM_PURPLE)) player.SetPosition(game.Map.MapScript.GetFountainPosition(player.Team));
    Check("unseen_pit_warning_not_observed_by_enemy", Cues(purple,tail).Length==0,new {seen=Cues(purple,tail).Length,world=WorldCues().Length});
    var purpleCue=WorldCues().Single(p=>p.Name==tail&&p.SpecificTeam==TeamId.TEAM_PURPLE); bool wallBlocked=false; Vector2 wallPosition=Vector2.Zero;
    foreach(var radius in new[]{600f,800f,1000f})
    {
        for(int angle=0;angle<24&&!wallBlocked;angle++)
        {
            var candidate=target+new Vector2(MathF.Cos(angle*MathF.PI/12),MathF.Sin(angle*MathF.PI/12))*radius;
            candidate=game.Map.NavigationGrid.GetClosestTerrainExit(candidate,purple.CollisionRadius);
            purple.SetPosition(candidate);
            if(Vector2.DistanceSquared(candidate,target)<purple.VisionRadius*purple.VisionRadius&&game.Map.NavigationGrid.IsAnythingBetween(purple,purpleCue,true)&&Cues(purple,tail).Length==0)
            {wallBlocked=true;wallPosition=candidate;}
        }
        if(wallBlocked)break;
    }
    Check("terrain_blocks_warning_even_inside_observer_sight_radius",wallBlocked,new{wallBlocked,x=wallPosition.X,y=wallPosition.Y,sightRadius=purple.VisionRadius});
    purple.SetPosition(game.Map.MapScript.GetFountainPosition(purple.Team));
    ally.SetPosition(target); blue.SetStatus(StatusFlags.NearSighted,true); blue.SetPosition(game.Map.MapScript.GetFountainPosition(blue.Team));
    Check("nearsight_cannot_use_ally_sight_for_ground_warning", Cues(blue,tail).Length==0&&Cues(ally,tail).Length==1,new {blue=Cues(blue,tail).Length,ally=Cues(ally,tail).Length});
    blue.SetStatus(StatusFlags.NearSighted,false); blue.SetPosition(target+side*600); ally.SetPosition(game.Map.MapScript.GetFountainPosition(ally.Team));
    var hp=blue.Stats.CurrentHealth; Step(700);
    Check("tentacle_warning_survives_until_existing_windup_boundary", WorldCues().Any(p=>p.Name==tail)&&!blue.IsAirborne,new {world=WorldCues().Select(p=>p.Name),blue.IsAirborne});
    Step(50);
    Check("tentacle_warning_removed_at_impact", !WorldCues().Any(p=>p.Name==tail),WorldCues().Select(p=>p.Name));
    Check("moving_after_visible_tentacle_warning_avoids_knockup", !blue.IsAirborne&&hp-blue.Stats.CurrentHealth<100,new {blue.IsAirborne,damage=hp-blue.Stats.CurrentHealth});
    blue.SetPosition(target+side*100); Hits(5);
    var shot=Cues(blue,breath).SingleOrDefault(); var aim=Vector2.Normalize(blue.Position-baron.Position);
    Check("acid_shot_has_public_oriented_caster_warning", shot!=null&&Math.Abs(shot.Position.X-baron.Position.X)<.01&&Math.Abs(shot.Position.Y-baron.Position.Y)<.01&&Math.Abs(shot.Direction.X-aim.X)<.001&&Math.Abs(shot.Direction.Z-aim.Y)<.001,new {shot,aimX=aim.X,aimY=aim.Y});
    Check("cue_projection_has_no_pending_endpoint_or_impact_time", typeof(VisibleParticle).GetProperties().Select(p=>p.Name).ToHashSet().SetEquals(new[]{"NetId","Name","Position","Scale","Direction","CasterNetId","BindNetId"}),typeof(VisibleParticle).GetProperties().Select(p=>p.Name));
    blue.SetPosition(target-side*600); Step(750);
    Check("acid_shot_warning_removed_at_impact", !WorldCues().Any(p=>p.Name==breath),WorldCues().Select(p=>p.Name));
    blue.SetPosition(target); Hits(4);
    Check("acid_pool_has_three_public_ground_warnings", Cues(blue,indicator).Length==3&&!WorldCues().Any(p=>p.Name==pool),new {warnings=Cues(blue,indicator),pools=WorldCues().Count(p=>p.Name==pool)});
    Step(750);
    Check("acid_pool_replaces_warnings_with_visible_hazards", Cues(blue,indicator).Length==0&&Cues(blue,pool).Length==3,new {warnings=Cues(blue,indicator).Length,pools=Cues(blue,pool)});
    Step(3100);
    Check("acid_pool_visual_expires_with_slow_hazard", !WorldCues().Any(p=>p.Name==pool),WorldCues().Select(p=>p.Name));
    Hits(5); Step(750); Hits(4); Step(750); Hits(5); Step(750);
    Check("active_pool_exists_before_encounter_reset", WorldCues().Any(p=>p.Name==pool),WorldCues().Select(p=>p.Name));
    foreach(var player in players) player.SetPosition(game.Map.MapScript.GetFountainPosition(player.Team));
    for(int tick=0;tick<5;tick++) baron.AIScript.OnUpdate(250); baron.CharScript.OnUpdate(0);
    Check("encounter_reset_clears_all_pending_cues", !WorldCues().Any()&&VisibleEffects.ParticleSnapshot(game,blue).All(p=>p.CasterNetId!=baron.NetId),WorldCues().Select(p=>p.Name));
    baron.Stats.CurrentHealth=baron.Stats.HealthPoints.Total; baron.AIScript.OnUpdate(0); Engage(); Hits(4);
    Check("new_encounter_rearms_public_warning", WorldCues().Any(p=>p.Name==tail),WorldCues().Select(p=>p.Name));
    baron.TakeDamage(blue,1000000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false); Step(50);
    Check("boss_death_clears_all_cues_immediately", baron.IsDead&&!WorldCues().Any(),new {baron.IsDead,effects=WorldCues().Select(p=>p.Name)});
    hp=blue.Stats.CurrentHealth; Step(1000);
    Check("boss_death_cancels_pending_warned_damage", !blue.IsAirborne&&blue.Stats.CurrentHealth>=hp-.1,new {blue.IsAirborne,before=hp,after=blue.Stats.CurrentHealth});
    game.Stop();
}
catch(Exception error){failed.Add("exception");checks["exception"]=error.ToString();Console.Error.WriteLine(error);}
Check("no_script_errors",errors.Messages.Count==0,errors.Messages);
var engine=typeof(Game).Assembly.Location;
var result=new{passed_all=failed.Count==0,checks,failed_checks=failed,enginePath=engine,engineSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(engine))),limitations="Real attack impacts trigger the existing special cycle. Projection links the actual worker VisibleEffects.cs. Cues use pinned existing client assets; exact original server warning cadence remains unverified."};
File.WriteAllText(args[1],JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true})); return failed.Count==0?0:1;
sealed class ErrorCounter:log4net.Appender.AppenderSkeleton
{ public List<string> Messages{get;}=new();protected override void Append(log4net.Core.LoggingEvent entry){if(entry.Level>=log4net.Core.Level.Error)Messages.Add(entry.RenderedMessage+" "+entry.GetExceptionString());}}
