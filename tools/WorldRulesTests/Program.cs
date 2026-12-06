using System.Collections;
using System.Numerics;
using System.Text.Json;
using GameServerCore.Enums;
using GameServerLib.GameObjects;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.Buildings.AnimatedBuildings;
using LeagueSandbox.GameServer.Logging;
using log4net;
using log4net.Repository.Hierarchy;

// Functional regression probe. Every process creates one fresh world; building
// destruction below is scripted and does not claim to test attacks or pathing.
if (args.Length < 2 || args.Length > 4)
{
    Console.Error.WriteLine("Usage: WorldRulesTests <map11-config.json> <results.json> [port] [objectives]");
    return 2;
}
var results = new Dictionary<string, object?>();
var failures = new List<string>();
var worldErrors = new WorldErrorCounter();
void Check(string name, bool ok, object observed)
{
    results[name] = new { passed = ok, observed };
    if (!ok) failures.Add(name);
    Console.WriteLine($"WORLD {name}: {(ok ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}");
}
try
{
    _ = LoggerProvider.GetLogger(); worldErrors.ActivateOptions();
    foreach (var repository in LogManager.GetAllRepositories())
        if (repository is Hierarchy hierarchy) { hierarchy.Root.AddAppender(worldErrors); hierarchy.Configured = true; }
    var launcher = new GameServerLauncher(args.Length >= 3 ? ushort.Parse(args[2]) : (ushort)55135, File.ReadAllText(args[0]));
    var game = launcher.game;
    if (game.Map?.Id != 11 || game.ObjectManager == null) throw new InvalidOperationException("Map 11 failed to initialize.");
    game.Start();
    if (args.Length == 4 && args[3] == "objectives")
    {
        ObjectiveRulesProbe.Run(game, Check);
        game.Stop();
    }
    else if (args.Length == 4 && args[3] == "jungle-buffs")
    {
        JungleBuffProbe.Run(game, Check);
        game.Stop();
    }
    else
    {
    var players = game.PlayerManager.GetPlayers().ToArray();
    if (!players.Any(x => x.Team == TeamId.TEAM_BLUE) || !players.Any(x => x.Team == TeamId.TEAM_PURPLE))
        throw new InvalidOperationException("This probe requires players on both teams.");
    var blue = players.First(x => x.Team == TeamId.TEAM_BLUE).Champion;
    var purple = players.First(x => x.Team == TeamId.TEAM_PURPLE).Champion;
    var seen = new HashSet<uint>();
    var spawned = new List<(float time, LaneMinion minion)>();
    void Advance(float end)
    {
        while (game.GameTime < end)
        {
            game.Update(Math.Min(100, end - game.GameTime));
            foreach (var minion in game.ObjectManager.GetObjects().Values.OfType<LaneMinion>())
                if (seen.Add(minion.NetId)) spawned.Add((game.GameTime, minion));
        }
    }
    Advance(155000);
    foreach (var (start, expected) in new[] { (90000f, 36), (120000f, 36), (150000f, 42) })
    {
        var wave = spawned.Where(x => x.time >= start && x.time < start + 6000).ToArray();
        var lanes = wave.GroupBy(x => x.minion.BarracksName).ToDictionary(x => x.Key, x => x.Count());
        var cannon = wave.Count(x => x.minion.Model.Contains("Siege"));
        Check($"wave_{start / 1000}s", wave.Length == expected && lanes.Count == 6 && lanes.Values.All(x => x == expected / 6)
            && cannon == (expected == 42 ? 6 : 0), new { count = wave.Length, expected, cannon, lanes, firstSpawn = wave.FirstOrDefault().time });
    }
    // Keep later tests focused on world rules, avoiding unrelated combat deaths.
    game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    foreach (var minion in game.ObjectManager.GetObjects().Values.OfType<LaneMinion>()) minion.SetToRemove();
    var scriptAssembly = game.Map.MapScript.GetType().Assembly;
    var objects = scriptAssembly.GetType("MapScripts.Map11.LevelScriptObjects", true)!;
    var neutral = scriptAssembly.GetType("MapScripts.Map11.NeutralMinionSpawn", true)!;
    var camps = ((IDictionary)neutral.GetField("MonsterCamps")!.GetValue(null)!).Keys.Cast<MonsterCamp>().ToArray();
    Check("camp_inventory", camps.Length == 16 && camps.Select(x => x.CampIndex).Distinct().Count() == 16, new { count = camps.Length, indices = camps.Select(x => x.CampIndex) });
    var buffCamp = camps.Single(x => x.CampIndex == 1);
    Check("buff_camp_initial_spawn", buffCamp.IsAlive && buffCamp.Monsters.Count == 3, new { buffCamp.IsAlive, count = buffCamp.Monsters.Count });

    void ScriptedDeath(AttackableUnit unit, Champion killer)
    {
        unit.Stats.CurrentHealth = 0;
        typeof(AttackableUnit).GetProperty("IsDead")!.SetValue(unit, true);
        unit.Die(new DeathData { Unit = unit, Killer = killer, DamageType = DamageType.DAMAGE_TYPE_TRUE, DamageSource = DamageSource.DAMAGE_SOURCE_ATTACK });
    }
    ScriptedDeath(buffCamp.Monsters[0], blue);
    var timerBeforePartialClear = buffCamp.RespawnTimer;
    neutral.GetMethod("OnUpdate")!.Invoke(null, new object[] { 1000f });
    Check("partial_camp_clear_does_not_start_respawn", buffCamp.IsAlive && buffCamp.Monsters.Count == 2 && buffCamp.RespawnTimer == timerBeforePartialClear,
        new { buffCamp.IsAlive, count = buffCamp.Monsters.Count, buffCamp.RespawnTimer });
    foreach (var monster in buffCamp.Monsters.ToArray()) ScriptedDeath(monster, blue);
    Check("camp_empty_after_last_death", !buffCamp.IsAlive && buffCamp.Monsters.Count == 0, new { buffCamp.IsAlive, count = buffCamp.Monsters.Count });
    neutral.GetMethod("OnUpdate")!.Invoke(null, new object[] { 299900f });
    Check("buff_camp_waits_300s", !buffCamp.IsAlive, new { buffCamp.IsAlive, buffCamp.RespawnTimer });
    neutral.GetMethod("OnUpdate")!.Invoke(null, new object[] { 100f });
    Check("buff_camp_respawns_300s", buffCamp.IsAlive && buffCamp.Monsters.Count == 3 && buffCamp.Monsters.All(x => !x.IsDead && x.Stats.CurrentHealth > 0), new { buffCamp.IsAlive, count = buffCamp.Monsters.Count });

    var turrets = game.ObjectManager.GetObjects().Values.OfType<LaneTurret>().ToArray();
    var inhibs = game.ObjectManager.GetObjects().Values.OfType<Inhibitor>().Where(x => x.Team == TeamId.TEAM_PURPLE).ToArray();
    var nexus = game.ObjectManager.GetObjects().Values.OfType<Nexus>().Single(x => x.Team == TeamId.TEAM_PURPLE);
    bool Protected(AttackableUnit unit) => game.ProtectionManager.IsProtectionActive(unit);
    Check("nexus_initially_protected", Protected(nexus), new { protectedNexus = Protected(nexus) });
    Check("inner_structures_initially_protected", inhibs.All(Protected)
        && turrets.Where(x => x.Team == TeamId.TEAM_PURPLE && (x.Type == TurretType.INNER_TURRET || x.Type == TurretType.INHIBITOR_TURRET || x.Type == TurretType.NEXUS_TURRET)).All(Protected),
        new { inhibitorProtection = inhibs.Select(Protected), protectedTurrets = turrets.Count(x => x.Team == TeamId.TEAM_PURPLE && Protected(x)) });
    var rewardTurret = turrets.First(x => x.Team == TeamId.TEAM_BLUE && x.Type == TurretType.OUTER_TURRET);
    blue.SetPosition(rewardTurret.Position + new Vector2(50, 0));
    purple.SetPosition(rewardTurret.Position + new Vector2(0, 50));
    var purpleBefore = purple.Stats.Gold;
    var blueBefore = blue.Stats.Gold;
    ScriptedDeath(rewardTurret, purple);
    var expectedGold = rewardTurret.CharData.LocalGoldGivenOnDeath + rewardTurret.CharData.GlobalGoldGivenOnDeath;
    Check("turret_local_gold_excludes_defenders", rewardTurret.CharData.LocalGoldGivenOnDeath > 0 && Math.Abs(purple.Stats.Gold - purpleBefore - expectedGold) < 0.01f && blue.Stats.Gold == blueBefore,
        new { attackerDelta = purple.Stats.Gold - purpleBefore, defenderDelta = blue.Stats.Gold - blueBefore, expectedGold });
    blue.SetPosition(game.Map.MapScript.GetFountainPosition(TeamId.TEAM_BLUE));
    purple.SetPosition(game.Map.MapScript.GetFountainPosition(TeamId.TEAM_PURPLE));

    foreach (var lane in new[] { Lane.LANE_L, Lane.LANE_C, Lane.LANE_R })
    {
        var inhibitor = inhibs.Single(x => x.Lane == lane);
        foreach (var tier in new[] { TurretType.OUTER_TURRET, TurretType.INNER_TURRET, TurretType.INHIBITOR_TURRET })
        {
            var turret = turrets.Single(x => x.Team == TeamId.TEAM_PURPLE && x.Lane == lane && x.Type == tier);
            Check($"structure_unlock_{lane}_{tier}", !Protected(turret), new { protectionActive = Protected(turret) });
            ScriptedDeath(turret, blue);
            game.ProtectionManager.Update(1);
        }
        Check($"inhibitor_unlocked_{lane}", !Protected(inhibitor), new { protectionActive = Protected(inhibitor) });
        ScriptedDeath(inhibitor, blue);
        game.ProtectionManager.Update(1);
    }
    var flags = (Dictionary<TeamId, bool>)objects.GetField("AllInhibitorsAreDead")!.GetValue(null)!;
    Check("all_inhibitors_down_flag", flags[TeamId.TEAM_PURPLE], new { allDown = flags[TeamId.TEAM_PURPLE] });
    LaneMinion[] SpawnScriptedWave()
    {
        var before = game.ObjectManager.GetObjects().Keys.ToHashSet();
        var script = game.Map.MapScript;
        for (int slot = 0; slot <= 8; slot++)
        {
            script.GetType().GetField("_minionNumber")!.SetValue(script, slot);
            script.GetType().GetMethod("SetUpLaneMinion")!.Invoke(script, null);
        }
        script.GetType().GetField("_minionNumber")!.SetValue(script, 0);
        var wave = game.ObjectManager.GetObjects().Where(x => !before.Contains(x.Key)).Select(x => x.Value).OfType<LaneMinion>().ToArray();
        foreach (var minion in wave) minion.SetToRemove();
        return wave;
    }
    var doubleSupers = SpawnScriptedWave().Where(x => x.Model.Contains("Super")).ToArray();
    Check("double_supers_spawn_in_each_enemy_lane", doubleSupers.Length == 6 && doubleSupers.All(x => x.Team == TeamId.TEAM_BLUE)
        && doubleSupers.GroupBy(x => x.BarracksName).Count() == 3, new { count = doubleSupers.Length, teams = doubleSupers.Select(x => x.Team.ToString()) });
    foreach (var turret in turrets.Where(x => x.Team == TeamId.TEAM_PURPLE && x.Type == TurretType.NEXUS_TURRET))
    {
        Check($"nexus_turret_unlocked_{turret.NetId}", !Protected(turret), new { protectionActive = Protected(turret) });
        ScriptedDeath(turret, blue);
        game.ProtectionManager.Update(1);
    }
    Check("nexus_unlocked_after_dependencies", !Protected(nexus), new { protectedNexus = Protected(nexus) });
    // Direct map updates exercise countdown boundaries without advancing combat.
    game.Map.MapScript.Update(285000);
    game.ProtectionManager.Update(1);
    Check("inhibitors_dead_until_300s", inhibs.All(x => x.IsDead && x.InhibitorState == DampenerState.RegenerationState) && !Protected(nexus), new { states = inhibs.Select(x => new { x.IsDead, state = x.InhibitorState.ToString(), hp = x.Stats.CurrentHealth }), protectedNexus = Protected(nexus) });
    var cutoffWave = SpawnScriptedWave();
    Check("existing_super_cutoff_keeps_inhibitors_dead", cutoffWave.All(x => !x.Model.Contains("Super")) && inhibs.All(x => x.IsDead),
        new { supers = cutoffWave.Count(x => x.Model.Contains("Super")), deadInhibitors = inhibs.Count(x => x.IsDead) });
    game.Map.MapScript.Update(5000);
    Check("inhibitor_respawn_animation", inhibs.All(x => x.RespawnAnimationAnnounced), new { announced = inhibs.Select(x => x.RespawnAnimationAnnounced) });
    game.Map.MapScript.Update(10000);
    game.ProtectionManager.Update(1);
    Check("inhibitors_revive_full_at_300s", inhibs.All(x => !x.IsDead && x.InhibitorState == DampenerState.RespawningState && x.Stats.CurrentHealth == x.Stats.HealthPoints.Total), new { states = inhibs.Select(x => new { x.IsDead, state = x.InhibitorState.ToString(), hp = x.Stats.CurrentHealth }) });
    Check("double_super_flag_clears_on_respawn", !flags[TeamId.TEAM_PURPLE], new { allDown = flags[TeamId.TEAM_PURPLE] });
    var afterRevive = SpawnScriptedWave();
    Check("super_spawns_end_after_inhibitor_respawn", afterRevive.All(x => !x.Model.Contains("Super")), new { total = afterRevive.Length, supers = afterRevive.Count(x => x.Model.Contains("Super")) });
    Check("nexus_protection_returns", Protected(nexus), new { protectedNexus = Protected(nexus) });
    ScriptedDeath(inhibs[0], blue);
    game.ProtectionManager.Update(1);
    Check("nexus_unlocks_again", !Protected(nexus), new { protectedNexus = Protected(nexus) });
    var singleSuper = SpawnScriptedWave().Where(x => x.Model.Contains("Super")).ToArray();
    Check("one_down_inhibitor_spawns_one_super", singleSuper.Length == 1 && singleSuper[0].Team == TeamId.TEAM_BLUE,
        new { count = singleSuper.Length, barracks = singleSuper.Select(x => x.BarracksName) });
    ScriptedDeath(nexus, blue);
    Check("nexus_death_records_winning_team", game.IsMatchEnded && game.WinningTeam == TeamId.TEAM_BLUE && game.MatchEndTime == game.GameTime,
        new { game.IsMatchEnded, winner = game.WinningTeam?.ToString(), game.MatchEndTime, game.GameTime });
    Advance(game.GameTime + 4900);
    Check("nexus_end_waits_simulated_delay", game.IsRunning, new { game.IsRunning, game.GameTime });
    Advance(game.GameTime + 100);
    Check("nexus_end_stops_after_5s", !game.IsRunning, new { game.IsRunning, game.GameTime });
    game.Stop();
    }
}
catch (Exception error)
{
    failures.Add("exception");
    results["exception"] = error.ToString();
    Console.Error.WriteLine(error);
}
Check("no_script_runtime_errors",worldErrors.Messages.Count==0,worldErrors.Messages);
results["failed_checks"] = failures;
results["passed_all"] = failures.Count == 0;
File.WriteAllText(args[1], JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;

sealed class WorldErrorCounter : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent entry)
    { if (entry.Level>=log4net.Core.Level.Error) Messages.Add(entry.RenderedMessage+" "+entry.GetExceptionString()); }
}
