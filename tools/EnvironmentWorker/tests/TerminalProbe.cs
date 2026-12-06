using System.Reflection;
using System.Text.Json;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;

// In-process integration fixture only. No terminal/cheat operation is added to
// the external environment protocol. The actual engine records the result.
if (args.Length != 4) throw new ArgumentException("config resultPath port winner|stop");
var originalOut = Console.Out;
Console.SetOut(Console.Error);
var workerType = Assembly.Load("EnvironmentWorker").GetType("Worker", true)!;
var protocol = new StringWriter();
var worker = Activator.CreateInstance(workerType, protocol)!;
var commands = new[] {
    "{\"op\":\"init\",\"id\":1}", "{\"op\":\"start\",\"id\":2}",
    "{\"op\":\"step\",\"id\":3,\"ticks\":200}", "{\"op\":\"step\",\"id\":4}",
    "{\"op\":\"observe\",\"id\":5}", "{\"op\":\"close\",\"id\":6}"
};
var prefix = string.Join("\n", commands.Take(2)) + "\n";
Console.SetIn(new TransitionReader(string.Join("\n", commands) + "\n", prefix.Length, () => {
    var game = (Game)workerType.GetField("game", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(worker)!;
    if (!game.IsInitialized || !game.IsRunning) throw new Exception("Fixture requires a real initialized and started engine.");
    if (args[3] == "winner") {
        if (!game.TryEndMatch(TeamId.TEAM_BLUE)) throw new Exception("Expected first actual engine end transition.");
    } else if (args[3] == "stop") game.Stop();
    else throw new ArgumentException("Unknown fixture transition.");
}));
var code = (int)workerType.GetMethod("Run")!.Invoke(worker, new object[] { new[] {
    "--config", args[0], "--seed", "420", "--port", args[2], "--episode-max-ms", "10000"
} })!;
var lines = protocol.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
var responses = lines.Select(line => JsonDocument.Parse(line).RootElement.Clone()).ToArray();
var stepped = responses.Single(r => r.TryGetProperty("id", out var id) && id.GetInt32() == 3);
var status = stepped.GetProperty("status");
var checks = new Dictionary<string, bool> {
    ["real_worker_initialized"] = responses[0].GetProperty("type").GetString() == "ready" && responses[0].GetProperty("status").GetProperty("isInitialized").GetBoolean(),
    ["terminal_response"] = stepped.GetProperty("type").GetString() == "stepped" && status.GetProperty("terminated").GetBoolean(),
    ["terminal_not_truncation_or_invalid"] = !status.GetProperty("truncated").GetBoolean() && !status.GetProperty("invalid").GetBoolean(),
    ["authoritative_winner_or_no_winner_on_stop"] = args[3] == "winner" ? status.GetProperty("winner").GetInt32() == 200 : status.GetProperty("winner").ValueKind == JsonValueKind.Null,
    ["ends_before_requested_200_ticks"] = stepped.GetProperty("ticksAdvanced").GetInt32() < 200,
    ["further_step_rejected"] = responses.Single(r => r.TryGetProperty("id", out var id) && id.GetInt32() == 4).GetProperty("code").GetString() == "invalid_request",
    ["observation_still_available_after_terminal"] = responses.Single(r => r.TryGetProperty("id", out var id) && id.GetInt32() == 5).GetProperty("type").GetString() == "observation",
    ["clean_exit"] = code == 0
};
var report = new { fixture = args[3], checks, passed = checks.Values.All(x => x), responses,
    limitation = "Fixture injects the engine TryEndMatch/Stop transition after real initialization/start; does not simulate a legal match to nexus destruction." };
var result = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
File.WriteAllText(args[1], result);
originalOut.WriteLine(JsonSerializer.Serialize(new { fixture = args[3], passed = checks.Values.All(x => x), checks }));
return checks.Values.All(x => x) ? 0 : 1;

sealed class TransitionReader : TextReader
{
    readonly string input;
    readonly int transitionOffset;
    readonly Action transition;
    int offset;
    bool transitioned;
    public TransitionReader(string input, int transitionOffset, Action transition) {
        this.input = input; this.transitionOffset = transitionOffset; this.transition = transition;
    }
    public override int Read() {
        if (!transitioned && offset == transitionOffset) { transitioned = true; transition(); }
        return offset < input.Length ? input[offset++] : -1;
    }
}
