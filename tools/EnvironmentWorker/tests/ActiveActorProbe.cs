using System.Numerics;
using System.Reflection;
using System.Text.Json;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;

// Test-only intervention around the actual worker loop. Movement and respawn
// advance with Game.Update; direct damage is an explicit combat fixture.
if (args.Length != 3) throw new ArgumentException("diagnostic10Config resultPath port");
var originalOut = Console.Out;
Console.SetOut(Console.Error);
var workerType = Assembly.Load("EnvironmentWorker").GetType("Worker", true)!;
var protocol = new StringWriter();
var worker = Activator.CreateInstance(workerType, protocol)!;
var checks = new Dictionary<string, bool>();
var evidence = new Dictionary<string, object?>();
var initial = Array.Empty<(float Armor, float Mr, Vector2 Position)>();
Game Engine() => (Game)workerType.GetField("game", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(worker)!;
bool NormalDefenses() => Engine().PlayerManager.GetPlayers().Select((p, n) =>
    Math.Abs(p.Champion.Stats.Armor.Total - initial[n].Armor) < .001f && Math.Abs(p.Champion.Stats.MagicResist.Total - initial[n].Mr) < .001f).All(x => x);
var commands = new[] {
    "{\"op\":\"init\",\"id\":1}", "{\"op\":\"start\",\"id\":2}",
    "{\"op\":\"step\",\"id\":3,\"ticks\":25}",
    JsonSerializer.Serialize(new { op = "step", id = 4, ticks = 200,
        actions = Enumerable.Range(0, 10).Select(n => new { clientId = n, type = "move", position = new { x = n < 5 ? 3500 : 11000, y = n < 5 ? 3500 : 11000 } }).ToArray() }),
    "{\"op\":\"step\",\"id\":5,\"ticks\":200}", "{\"op\":\"step\",\"id\":6,\"ticks\":100}",
    "{\"op\":\"observe\",\"id\":7}", "{\"op\":\"close\",\"id\":8}"
};
int Offset(int index) => commands.Take(index).Sum(s => s.Length + 1);
var interventions = new Dictionary<int, Action> {
    [Offset(2)] = () => {
        var game = Engine();
        checks["real_worker_initialized_started"] = game.IsInitialized && game.IsRunning;
        initial = game.PlayerManager.GetPlayers().Select(p => (p.Champion.Stats.Armor.Total, p.Champion.Stats.MagicResist.Total, p.Champion.Position)).ToArray();
        checks["all_initial_spawns_walkable_for_actor_radius"] = game.PlayerManager.GetPlayers().All(p => game.Map.NavigationGrid.IsWalkable(p.Champion.Position, p.Champion.PathfindingRadius));
        evidence["initialDefenses"] = initial.Select((p, n) => new { actor = n, armor = p.Armor, mr = p.Mr,
            position = new { x = p.Position.X, y = p.Position.Y },
            terrainWalkable = game.Map.NavigationGrid.IsWalkable(p.Position, game.PlayerManager.GetPlayers()[n].Champion.PathfindingRadius) }).ToArray();
    },
    [Offset(3)] = () => { checks["normal_defenses_after_real_fountain_tick"] = NormalDefenses(); },
    [Offset(4)] = () => {
        var game = Engine(); var players = game.PlayerManager.GetPlayers();
        var target = players[0].Champion; var attacker = players[5].Champion;
        checks["all_ten_actors_move_outside_fountain"] = Enumerable.Range(0, 10).All(n => Vector2.Distance(players[n].Champion.Position, game.Map.MapScript.GetFountainPosition(players[n].Team)) > 1500);
        checks["normal_defenses_after_movement"] = NormalDefenses();
        var before = target.Stats.CurrentHealth;
        var expected = 100f * 100f / (100f + initial[0].Armor);
        var damage = target.TakeDamage(attacker, 100, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_ATTACK, false);
        var healthLoss = before - target.Stats.CurrentHealth;
        checks["physical_damage_matches_normal_armor"] = Math.Abs(damage.PostMitigationDamage - expected) < .001f;
        checks["physical_damage_reduces_actual_health_normally"] = Math.Abs(healthLoss - expected) < .001f;
        evidence["physicalDamage"] = new { raw = 100, expected, actual = damage.PostMitigationDamage, healthLoss, armor = target.Stats.Armor.Total, mr = target.Stats.MagicResist.Total, position = new { x = target.Position.X, y = target.Position.Y } };
        target.TakeDamage(attacker, target.Stats.CurrentHealth + 1000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
        checks["actual_lethal_damage_marks_death"] = target.IsDead;
    },
    [Offset(6)] = () => {
        var game = Engine(); var target = game.PlayerManager.GetPlayers()[0].Champion;
        checks["engine_timer_respawns_actor_at_fountain"] = !target.IsDead && target.ChampStats.Deaths == 1 && Vector2.Distance(target.Position, game.Map.MapScript.GetFountainPosition(target.Team)) < 1000;
        checks["normal_defenses_after_respawn_and_fountain_ticks"] = NormalDefenses();
        evidence["afterRespawn"] = new { target.IsDead, deaths = target.ChampStats.Deaths, target.RespawnTimer, armor = target.Stats.Armor.Total, mr = target.Stats.MagicResist.Total, gameTimeMs = game.GameTime };
    }
};
Console.SetIn(new PhasedReader(string.Join("\n", commands) + "\n", interventions));
var code = (int)workerType.GetMethod("Run")!.Invoke(worker, new object[] { new[] { "--config", args[0], "--seed", "420", "--port", args[2], "--episode-max-ms", "60000" } })!;
var responses = protocol.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => JsonDocument.Parse(line).RootElement.Clone()).ToArray();
checks["no_engine_errors_or_invalid_episode"] = responses.Where(r => r.TryGetProperty("status", out _)).All(r => !r.GetProperty("status").GetProperty("invalid").GetBoolean() && r.GetProperty("status").GetProperty("errorStats").GetProperty("errors").GetInt32() == 0);
checks["clean_worker_close"] = code == 0;
var passed = checks.Values.All(x => x);
File.WriteAllText(args[1], JsonSerializer.Serialize(new { passed, checks, evidence, responses, limitation = "Direct nonlethal/lethal damage is a test intervention; movement, fountain updates and timed respawn use the actual worker engine. No combat/cheat protocol action is added." }, new JsonSerializerOptions { WriteIndented = true }));
originalOut.WriteLine(JsonSerializer.Serialize(new { passed, checks, evidence }));
return passed ? 0 : 1;

sealed class PhasedReader : TextReader
{
    readonly string input;
    readonly Dictionary<int, Action> interventions;
    int offset;
    public PhasedReader(string input, Dictionary<int, Action> interventions) { this.input = input; this.interventions = interventions; }
    public override int Read() {
        if (interventions.Remove(offset, out var intervene)) intervene();
        return offset < input.Length ? input[offset++] : -1;
    }
}
