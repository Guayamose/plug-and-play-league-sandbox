using System.Globalization;
using System.Text.Json;
using ChampionTests.Mid;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.Logging;
using log4net;
using log4net.Appender;
using log4net.Core;
using log4net.Repository.Hierarchy;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length is < 3 or > 4)
{
    Console.Error.WriteLine("Usage: MidChampionTests <config.json> <results.json> <port> [case]");
    return 2;
}
var result = new Dictionary<string, object?>();
var errors = new ScriptErrorCounter();
MidTestContext? context = null;
Game? game = null;
try
{
    _ = LoggerProvider.GetLogger();
    errors.ActivateOptions();
    foreach (var repository in LogManager.GetAllRepositories())
    {
        if (repository is Hierarchy hierarchy)
        {
            hierarchy.Root.AddAppender(errors);
            hierarchy.Configured = true;
        }
    }
    game = new GameServerLauncher(ushort.Parse(args[2]), File.ReadAllText(args[0]), 420).game;
    if (game.Map?.Id != 11 || game.ObjectManager == null) throw new InvalidOperationException("Map 11 initialization failed.");
    game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    game.Start();
    var model = game.PlayerManager.GetPlayers().First().Champion.Model;
    context = new MidTestContext(game, args.Length == 4 ? args[3] : model.ToLowerInvariant() + ".q");
    switch (model)
    {
        case "Annie": AnnieCases.Run(context); break;
        case "Brand": BrandCases.Run(context); break;
        case "Veigar": VeigarCases.Run(context); break;
        default: throw new ArgumentException("Actor must be Annie, Brand or Veigar.");
    }
    if (context.CaseName != "list")
    {
        context.Check("requested_case_executed", context.ExecutedCase, new { context.CaseName, context.RegisteredCases });
        context.Check("server_script_errors", errors.Errors.Count == 0 && errors.Count == 0, new { count = errors.Count, errors.Errors });
        context.Check("nonempty_acceptance_checks", context.Checks.Count > 2, context.Checks.Count);
    }
    result["case"] = context.CaseName;
    result["cases"] = context.RegisteredCases;
    result["checks"] = context.Checks;
    result["failed_checks"] = context.Failures;
    result["passed_all"] = context.Failures.Count == 0;
    result["game_time_ms"] = game.GameTime;
}
catch (Exception exception)
{
    result["passed_all"] = false;
    result["exception"] = exception.ToString();
    result["checks"] = context?.Checks;
    result["failed_checks"] = context?.Failures;
    result["script_errors"] = errors.Errors;
    Console.Error.WriteLine(exception);
}
finally
{
    game?.Stop();
}
File.WriteAllText(args[1], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
return result.TryGetValue("passed_all", out var passed) && passed is true ? 0 : 1;

sealed class ScriptErrorCounter : AppenderSkeleton
{
    public int Count { get; private set; }
    public List<string> Errors { get; } = new();
    protected override void Append(LoggingEvent item)
    {
        if (item.Level < Level.Error) return;
        Count++;
        if (Errors.Count < 30) Errors.Add(item.RenderedMessage + " " + item.GetExceptionString());
    }
}
