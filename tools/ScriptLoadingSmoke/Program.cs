using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.Logging;
using LeagueSandbox.GameServer.Packets;
using LeagueSandbox.GameServer.Scripting.CSharp;
using log4net;
using log4net.Appender;
using log4net.Core;
using log4net.Repository.Hierarchy;
using Newtonsoft.Json.Linq;
using PacketDefinitions420;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length != 4) { Console.Error.WriteLine("ScriptLoadingSmoke <four-Ezreal-config> <results> <port> <valid|compile_error|required_missing>"); return 2; }
var checks = new Dictionary<string, object?>();
var failures = new List<string>();
var errors = new ErrorCounter();
void Check(string name, bool passed, object? observed) { checks[name] = new { passed, observed }; if (!passed) failures.Add(name); }
try
{
    _ = LoggerProvider.GetLogger();
    errors.ActivateOptions();
    foreach (var repo in LogManager.GetAllRepositories())
        if (repo is Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
    var mode = args[3];
    if (mode != "valid" && mode != "compile_error" && mode != "required_missing") throw new ArgumentException("Unknown case.");
    var configJson = JObject.Parse(File.ReadAllText(args[0]));
    if (mode == "compile_error")
    {
        var content = Path.GetFullPath(args[1] + ".content");
        var package = Path.Combine(content, "Smoke-Broken");
        Directory.CreateDirectory(package);
        File.WriteAllText(Path.Combine(package, "packageInfo.json"), "{\"dependencies\":[]}");
        File.WriteAllText(Path.Combine(package, "Good.cs"), "namespace Smoke { public class Good { } }");
        File.WriteAllText(Path.Combine(package, "Broken.cs"), "namespace Broken { public class Bad");
        configJson["game"]!["dataPackage"] = "Smoke-Broken";
        configJson["gameInfo"]!["CONTENT_PATH"] = content;
    }
    var game = new Game(420);
    var profile = mode == "required_missing"
        ? new SpellScriptIntegrityProfile("typo", new SpellScriptRequirement("MisspelledSpells", "EzrealMysticShot", SpellScriptExpectation.Required))
        : new SpellScriptIntegrityProfile("Ezreal-main",
            new SpellScriptRequirement("Spells", "EzrealMysticShot", SpellScriptExpectation.Required),
            new SpellScriptRequirement("Spells", "EzrealEssenceFlux", SpellScriptExpectation.Required),
            new SpellScriptRequirement("Spells", "EzrealArcaneShift", SpellScriptExpectation.Required),
            new SpellScriptRequirement("Spells", "EzrealTrueshotBarrage", SpellScriptExpectation.Required));
    game.ConfigureSpellIntegrity(profile);
    var config = Config.LoadFromJson(game, configJson.ToString());
    var server = new PacketServer();
    server.InitServer(ushort.Parse(args[2]), config.Players.Select(p => p.BlowfishKey).ToArray(), game, game.RequestHandler, game.ResponseHandler);
    Exception? startupFailure = null;
    try { game.Initialize(config, server); } catch (Exception error) { startupFailure = error; }
    checks["compilation_reports"] = game.ScriptCompilationReports;
    checks["integrity"] = game.SpellIntegrity.Entries;
    if (mode == "valid")
    {
        Check("initialization_complete", startupFailure == null && game.IsInitialized, startupFailure?.ToString());
        Check("complete_compilation", game.ScriptCompilationReports.Count > 0 && game.ScriptCompilationReports.All(r => r.IsComplete && r.Published), game.ScriptCompilationReports.Select(r => new { r.Source, r.Status, r.Published }));
        Check("complete_roster", game.PlayerManager.GetPlayers().Count == config.Players.Count, game.PlayerManager.GetPlayers().Count);
        Check("required_scripts", game.SpellIntegrity.Entries.Count(e => e.Expectation == SpellScriptExpectation.Required) == 4 && game.SpellIntegrity.Entries.All(e => !e.IsStrictFailure), game.SpellIntegrity.Entries.Count);
        if (game.IsInitialized)
        {
            game.Start();
            var champion = game.PlayerManager.GetPlayers().First().Champion;
            champion.Spells[0].SetLevel(1);
            var mana = champion.Stats.CurrentMana;
            var point = champion.Position + new Vector2(300, 0);
            var accepted = champion.Spells[0].Cast(point, point);
            var spent = mana - champion.Stats.CurrentMana;
            for (var n = 0; n < 20; n++) game.Update(25);
            Check("real_cast_and_ticks", accepted && game.IsRunning && game.GameTime == 500 && Math.Abs(spent - 28) < .01f, new { accepted, game.IsRunning, game.GameTime, spent });
            Check("shared_resolver", CSharpScriptEngine.FindStaticScriptType("Spells", "EzrealMysticShot") == champion.Spells[0].Script.GetType(), champion.Spells[0].Script.GetType().Assembly.FullName);
        }
        Check("zero_errors", errors.Count == 0, errors.Messages);
    }
    else
    {
        Check("initialization_rejected", startupFailure != null && !game.IsInitialized && !game.IsRunning, startupFailure?.ToString());
        Check("before_map_and_players", game.Map == null && game.PlayerManager.GetPlayers().Count == 0, game.PlayerManager.GetPlayers().Count);
        Check("public_failure", !string.IsNullOrEmpty(game.InitializationFailure), game.InitializationFailure);
        bool startRejected = false;
        try { game.Start(); } catch (InvalidOperationException) { startRejected = true; }
        Check("cannot_start_invalid_world", startRejected && !game.IsRunning, startRejected);
        if (mode == "compile_error")
        {
            Check("structured_compilation_failure", startupFailure is ScriptCompilationException exception && exception.Report.Status == CompilationStatus.SomeCompiled && exception.Report.ErrorCount > 0, startupFailure?.GetType().FullName);
            Check("no_partial_publication", game.ScriptCompilationReports.Count > 0 && game.ScriptCompilationReports.All(r => !r.Published), game.ScriptCompilationReports.Select(r => r.Published));
            Check("expected_compile_errors_visible", errors.Count > 0, errors.Messages);
        }
        else
        {
            Check("compilation_succeeded", game.ScriptCompilationReports.All(r => r.IsComplete && r.Published), game.ScriptCompilationReports.Select(r => r.Status));
            var missing = game.SpellIntegrity.Entries.Single();
            Check("missing_script_with_existing_data", missing.Resolution == SpellScriptResolution.Missing && missing.HasSpellData && missing.IsStrictFailure, missing);
            Check("zero_compiler_runtime_errors", errors.Count == 0, errors.Messages);
        }
    }
    checks["core_sha256"] = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(Game).Assembly.Location)));
}
catch (Exception error) { Check("unexpected_exception", false, error.ToString()); }
checks["passed_all"] = failures.Count == 0;
checks["failures"] = failures;
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1], JsonSerializer.Serialize(checks, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine(JsonSerializer.Serialize(new { mode = args[3], passed = failures.Count == 0, failures }));
return failures.Count == 0 ? 0 : 1;

sealed class ErrorCounter : AppenderSkeleton
{
    public int Count;
    public List<string> Messages = new();
    protected override void Append(LoggingEvent item) { if (item.Level >= Level.Error) { Count++; if (Messages.Count < 12) Messages.Add(item.RenderedMessage); } }
}

