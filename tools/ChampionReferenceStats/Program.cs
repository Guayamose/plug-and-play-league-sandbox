using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.Logging;
using log4net;
using log4net.Appender;
using log4net.Core;
using log4net.Repository.Hierarchy;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length != 4)
{
    Console.Error.WriteLine("Usage: ChampionReferenceStats <normal-content-path> <results.json> <port:64650-64699> <group:0-2>");
    return 2;
}
string[] selected = { "Garen", "Malphite", "Darius", "Amumu", "Warwick", "XinZhao", "Annie", "Brand", "Veigar", "Ezreal", "Ashe", "Tristana", "Leona", "Janna", "Blitzcrank" };
int[] levels = { 1, 6, 11, 18 };
var checks = new List<object>();
var failures = new List<string>();
var report = new Dictionary<string, object?>();
var errors = new ScriptErrors();
Game? game = null;
void Check(string name, bool passed, object observed)
{
    checks.Add(new { name, passed, observed });
    if (!passed) { failures.Add(name); Console.WriteLine($"REFERENCE FAIL {name}: {JsonSerializer.Serialize(observed)}"); }
}
void Near(string name, double actual, double expected, double tolerance)
    => Check(name, double.IsFinite(actual) && Math.Abs(actual - expected) <= tolerance,
        new { actual, expected, difference = actual - expected, tolerance });
try
{
    var group = int.Parse(args[3]);
    var port = ushort.Parse(args[2]);
    if (group is < 0 or > 2 || port is < 64650 or > 64699) throw new ArgumentOutOfRangeException("group or port");
    var content = Path.GetFullPath(args[0]);
    var roster = selected.Skip(group * 5).Take(5).ToArray();
    report["scope"] = new { patch = "4.20.1", selected, roster, levels, group, content, port };
    report["runtime_bundle_sha256"] = new[] { "GameServerLib.dll", "GameServerCore.dll", "GameMaths.dll", "LeaguePackets.dll", "QuadTree.dll" }
        .ToDictionary(name => name, name => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, name)))).ToLowerInvariant());
    report["runtime_library_location"] = typeof(Game).Assembly.Location;
    report["evidence_scope"] = "Normal champion data and approved common Release runtime component snapshot; not a claim that the entire concurrently edited content tree is frozen.";
    var referencePath = Path.Combine(AppContext.BaseDirectory, "sources", "champion-4.20.1.json");
    var manifestPath = Path.Combine(AppContext.BaseDirectory, "source-manifest.json");
    using var manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
    foreach (var source in manifest.RootElement.GetProperty("sources").EnumerateArray())
    {
        var path = Path.Combine(AppContext.BaseDirectory, source.GetProperty("path").GetString()!);
        var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
        if (hash != source.GetProperty("sha256").GetString()) throw new InvalidDataException($"Reference hash mismatch: {path}");
    }
    using var reference = JsonDocument.Parse(File.ReadAllText(referencePath));
    Check("reference.version", reference.RootElement.GetProperty("version").GetString() == "4.20.1", reference.RootElement.GetProperty("version").GetString()!);
    report["provenance"] = manifest.RootElement.Clone();
    report["normal_content_sha256"] = roster.ToDictionary(name => name, name =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(content, "LeagueSandbox-Default", "Stats", name, name + ".json")))).ToLowerInvariant());

    // Independent closed-form oracle from Riot's original 4.20 level increments.
    // Deliberately never call Stats.GetLevelUpStatValue to compute expectations.
    Near("oracle.level1", Growth(1), 0, 1e-12);
    Near("oracle.level6", Growth(6), 3.95, 1e-12);
    Near("oracle.level11", Growth(11), 8.775, 1e-12);
    Near("oracle.level18", Growth(18), 17, 1e-12);

    _ = LoggerProvider.GetLogger();
    errors.ActivateOptions();
    foreach (var repository in LogManager.GetAllRepositories())
        if (repository is Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
    var config = JsonSerializer.Serialize(new
    {
        players = roster.Select((name, i) => new
        {
            playerId = i + 1, blowfishKey = "17BLOhi6KZsTtldTsizvHg==", rank = "DIAMOND", name = "Reference" + name,
            champion = name, team = i < 3 ? "BLUE" : "PURPLE", skin = 0,
            summoner1 = "SummonerHeal", summoner2 = "SummonerFlash", ribbon = 0, icon = 0,
            runes = new Dictionary<string, int>(), talents = new Dictionary<string, int>()
        }),
        game = new { map = 11, gameMode = "CLASSIC", dataPackage = "LeagueSandbox-Scripts" },
        gameInfo = new
        {
            MANACOSTS_ENABLED = true, COOLDOWNS_ENABLED = true, CHEATS_ENABLED = false,
            MINION_SPAWNS_ENABLED = true, CONTENT_PATH = content, IS_DAMAGE_TEXT_GLOBAL = false
        },
        forcedStart = 60
    });
    // These are normal player champions, not supplied Stats fixtures or normalized targets.
    // No stat, level, resource, passive, spell rank, or modifier is assigned by this harness.
    game = new GameServerLauncher(port, config, 420).game;
    if (!game.IsInitialized || game.Map?.Id != 11) throw new InvalidOperationException("Normal map 11 initialization failed.");
    game.Start();
    var champions = game.PlayerManager.GetPlayers().Select(player => player.Champion).ToArray();
    Check("roster.complete", champions.Select(c => c.Model).SequenceEqual(roster), champions.Select(c => c.Model).ToArray());
    foreach (var champion in champions)
    {
        var name = champion.Model;
        var stats = champion.Stats;
        var source = reference.RootElement.GetProperty("data").GetProperty(name).GetProperty("stats");
        double Expected(string key) => source.GetProperty(key).GetDouble();
        Check(name + ".unboosted_spawn", stats.Level == 1 && champion.RuneList.Runes.Count == 0
            && champion.TalentInventory.Talents.Count == 0 && Enumerable.Range(0, 7).All(slot => champion.Inventory.GetItem((byte)slot) == null)
            && Enumerable.Range(0, 4).All(slot => champion.Spells[(short)slot].CastInfo.SpellLevel == 0),
            new { stats.Level, runes = champion.RuneList.Runes.Count, masteries = champion.TalentInventory.Talents.Count,
                spellRanks = Enumerable.Range(0, 4).Select(slot => champion.Spells[(short)slot].CastInfo.SpellLevel).ToArray() });

        Near(name + ".growth.hp", stats.HealthPerLevel, Expected("hpperlevel"), .00002);
        Near(name + ".growth.mp", stats.ManaPerLevel, Expected("mpperlevel"), .00002);
        Near(name + ".growth.ad", stats.AttackDamagePerLevel.Total, Expected("attackdamageperlevel"), .00002);
        Near(name + ".growth.armor", stats.ArmorPerLevel, Expected("armorperlevel"), .00002);
        Near(name + ".growth.mr", stats.MagicResistPerLevel, Expected("spellblockperlevel"), .00002);
        Near(name + ".growth.hp_regen_per_second", stats.HealthRegenerationPerLevel, Expected("hpregenperlevel") / 5, .00002);
        Near(name + ".growth.mp_regen_per_second", stats.ManaRegenerationPerLevel, Expected("mpregenperlevel") / 5, .00002);
        Near(name + ".growth.attack_speed_percent", stats.GrowthAttackSpeed, Expected("attackspeedperlevel"), .00002);
        var baseAttackSpeed = .625 / (1 + Expected("attackspeedoffset"));
        Near(name + ".base_attack_speed", stats.AttackSpeedFlat, baseAttackSpeed, .000002);
        var levelEvents = 0;
        Action<LeagueSandbox.GameServer.GameObjects.AttackableUnits.AttackableUnit> onLevel = _ => levelEvents++;
        LeagueSandbox.GameServer.API.ApiEventManager.OnLevelUp.AddListener(checks, champion, onLevel);
        foreach (var level in levels)
        {
            if (level > 1)
            {
                // Award exactly the normal cumulative XP threshold; Champion.AddExperience
                // drives every intermediate level, stat modifier, skill point and event.
                var requiredXp = game.Map.MapData.ExpCurve[level - 2];
                champion.AddExperience(requiredXp - stats.Experience, false);
            }
            var prefix = name + ".level" + level;
            var growth = Growth(level);
            Check(prefix + ".normal_progression", stats.Level == level && champion.SkillPoints == level && levelEvents == level - 1,
                new { stats.Level, stats.Experience, champion.SkillPoints, levelEvents, growth });
            Near(prefix + ".hp", stats.HealthPoints.Total, Expected("hp") + Expected("hpperlevel") * growth, .005);
            Near(prefix + ".mp", stats.ManaPoints.Total, Expected("mp") + Expected("mpperlevel") * growth, .005);
            Near(prefix + ".ad", stats.AttackDamage.Total, Expected("attackdamage") + Expected("attackdamageperlevel") * growth, .0002);
            Near(prefix + ".armor", stats.Armor.Total, Expected("armor") + Expected("armorperlevel") * growth, .0002);
            Near(prefix + ".mr", stats.MagicResist.Total, Expected("spellblock") + Expected("spellblockperlevel") * growth, .0002);
            // Legacy DDragon truncates some mp5 values. Permit at most .0011/sec
            // (0.0055 per five seconds), independently of runtime content values.
            Near(prefix + ".hp_regen_per_second", stats.HealthRegeneration.Total, (Expected("hpregen") + Expected("hpregenperlevel") * growth) / 5, .0011);
            Near(prefix + ".mp_regen_per_second", stats.ManaRegeneration.Total, (Expected("mpregen") + Expected("mpregenperlevel") * growth) / 5, .0011);
            Near(prefix + ".attack_speed", stats.GetTotalAttackSpeed(), baseAttackSpeed * (1 + Expected("attackspeedperlevel") * growth / 100), .000003);
            Near(prefix + ".full_health", stats.CurrentHealth, stats.HealthPoints.Total, .005);
            Near(prefix + ".full_mana", stats.CurrentMana, stats.ManaPoints.Total, .005);
        }
        LeagueSandbox.GameServer.API.ApiEventManager.OnLevelUp.RemoveListener(checks, champion, onLevel);
        Console.WriteLine($"REFERENCE {name}: checked levels 1, 6, 11, 18 against official 4.20.1");
    }
    Check("server.no_script_errors", errors.Errors.Count == 0, errors.Errors);
}
catch (Exception error) { failures.Add("exception"); report["exception"] = error.ToString(); Console.Error.WriteLine(error); }
finally { game?.Stop(); }
report["checks"] = checks;
report["check_count"] = checks.Count;
report["failed_checks"] = failures;
report["passed_all"] = failures.Count == 0;
report["script_errors"] = errors.Errors;
File.WriteAllText(args[1], JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"REFERENCE {(failures.Count == 0 ? "PASS" : "FAIL")}: {checks.Count} checks, {failures.Count} failures");
return failures.Count == 0 ? 0 : 1;

// Sum from new level 2 through n of (0.65 + 0.035*newLevel).
static double Growth(int level) => (7d * level * level + 267d * level - 274d) / 400d;

sealed class ScriptErrors : AppenderSkeleton
{
    public List<string> Errors { get; } = new();
    protected override void Append(LoggingEvent item)
    {
        if (item.Level >= Level.Error) Errors.Add(item.RenderedMessage + " " + item.GetExceptionString());
    }
}
