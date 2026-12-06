using System.Security.Cryptography;
using System.Text.Json;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.Logging;
using log4net;
using log4net.Repository.Hierarchy;

if (args.Length != 4) { Console.Error.WriteLine("CatalogBuilds <normal-profile> <candidate-or-accepted-catalog> <result> <port>"); return 2; }
string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
var checks = new Dictionary<string, object>();
var failures = new List<string>();
var errors = new BuildErrorSink();
var actors = new List<object>();
string? buildPlanSha256 = null;
var completed = false;
void Check(string name, bool passed, object observed)
{
    checks[name] = new { passed, observed };
    if (!passed) failures.Add(name);
    Console.WriteLine($"BUILD {name} {(passed ? "PASS" : "FAIL")}");
}
try
{
    _ = LoggerProvider.GetLogger();
    errors.ActivateOptions();
    foreach (var repository in LogManager.GetAllRepositories()) if (repository is Hierarchy h) { h.Root.AddAppender(errors); h.Configured = true; }
    using var catalog = JsonDocument.Parse(File.ReadAllText(args[1]));
    var root = catalog.RootElement;
    if (root.GetProperty("validation").TryGetProperty("buildPlanSha256", out var planHash)) buildPlanSha256 = planHash.GetString();
    var plans = root.GetProperty("championBuilds").EnumerateArray().ToArray();
    var admitted = root.GetProperty("itemIds").EnumerateArray().Select(i => i.GetInt32()).ToHashSet();
    var game = new GameServerLauncher(ushort.Parse(args[3]), File.ReadAllText(args[0]), 420).game;
    if (!game.IsInitialized) throw new Exception(game.InitializationFailure);
    game.Start();
    // Fixture controls resources/position only. It does not claim that farming
    // earned the late budgets or that a continuous legal match was played.
    foreach (var player in game.PlayerManager.GetPlayers())
    {
        player.IsDisconnected = false;
        var owner = player.Champion;
        owner.PauseAI(true);
        var plan = plans.Single(p => p.GetProperty("champions").EnumerateArray().Any(c => c.GetString() == owner.Model));
        var prefix = owner.Model + "_" + player.ClientId;
        actors.Add(new { champion = owner.Model, team = (int)owner.Team, clientId = player.ClientId, role = plan.GetProperty("role").GetString() });
        void SellAll()
        {
            owner.SetPosition(game.Map.MapScript.GetFountainPosition(owner.Team));
            foreach (var item in owner.Inventory.GetAllItems().ToArray())
                if (!owner.Shop.HandleItemSellRequest(owner.Inventory.GetItemSlot(item))) throw new Exception("Real sale failed for " + prefix);
        }
        void Purchase(string label, int[] ids, int budget, bool final)
        {
            SellAll();
            owner.Stats.Gold = budget;
            var before = owner.Stats.Gold;
            var requests = ids.Select(id => new { id, admitted = admitted.Contains(id), bought = owner.Shop.HandleItemBuyRequest(id) }).ToArray();
            var actual = owner.Inventory.GetAllItems().Select(i => i.ItemData.ItemId).OrderBy(i => i).ToArray();
            var expected = ids.Select(id => id == 2003 && owner.Stats.HealthPotionUpgradeItemId > 0 ? owner.Stats.HealthPotionUpgradeItemId : id).OrderBy(i => i).ToArray();
            var officialCost = ids.Sum(id => root.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetInt32() == id).GetProperty("officialGold").GetInt32());
            Check(prefix + "_" + label + "_real_shop", requests.All(r => r.admitted && r.bought) && actual.SequenceEqual(expected), new { requests, actual, expected });
            Check(prefix + "_" + label + "_budget", owner.Stats.Gold >= -.01 && Math.Abs(before - owner.Stats.Gold - officialCost) < .02, new { budget, spent = before - owner.Stats.Gold, officialCost, remaining = owner.Stats.Gold });
            Check(prefix + "_" + label + "_slots", owner.Inventory.GetItem(6)?.ItemData.ItemId == 3340 && (!final || Enumerable.Range(0, 6).All(s => owner.Inventory.GetItem((byte)s) != null)), new { regular = Enumerable.Range(0, 6).Count(s => owner.Inventory.GetItem((byte)s) != null), trinket = owner.Inventory.GetItem(6)?.ItemData.ItemId });
            if (final)
            {
                var boots = new[] { 1001, 3006, 3020, 3111, 3158 };
                var removable = owner.Inventory.GetAllItems().First(i => i.ItemData.ItemId != 3340 && !boots.Contains(i.ItemData.ItemId));
                Check(prefix + "_" + label + "_real_sale_for_group_test", owner.Shop.HandleItemSellRequest(owner.Inventory.GetItemSlot(removable)), removable.ItemData.ItemId);
                owner.Stats.Gold = 100000;
                var previousGold = owner.Stats.Gold;
                var beforeGroup = owner.Inventory.GetAllItems().Select(i => i.ItemData.ItemId).OrderBy(i => i).ToArray();
                Check(prefix + "_" + label + "_second_boots_rejected_with_free_slot", !owner.Shop.HandleItemBuyRequest(1001) && owner.Stats.Gold == previousGold && beforeGroup.SequenceEqual(owner.Inventory.GetAllItems().Select(i => i.ItemData.ItemId).OrderBy(i => i)), new { gold = owner.Stats.Gold, occupiedRegularSlots = Enumerable.Range(0, 6).Count(s => owner.Inventory.GetItem((byte)s) != null) });
            }
        }
        owner.Stats.Level = 1;
        Purchase("start", plan.GetProperty("startingPurchaseIds").EnumerateArray().Select(i => i.GetInt32()).ToArray(), plan.GetProperty("startingGoldBudget").GetInt32(), false);
        owner.Stats.Level = 18;
        Purchase("late", plan.GetProperty("lategameInventoryIds").EnumerateArray().Select(i => i.GetInt32()).Append(3340).ToArray(), plan.GetProperty("lategameGoldBudget").GetInt32(), true);
        foreach (var branch in plan.GetProperty("counterbuilds").EnumerateArray())
            Purchase(branch.GetProperty("name").GetString()!, branch.GetProperty("inventoryIds").EnumerateArray().Select(i => i.GetInt32()).Append(3340).ToArray(), branch.GetProperty("goldBudget").GetInt32(), true);
        SellAll(); owner.Stats.Gold = 100000;
        var hasSmite = owner.Spells.Any(p => p.Value.SpellName.Contains("Smite", StringComparison.OrdinalIgnoreCase));
        var machete = owner.Shop.HandleItemBuyRequest(1039);
        Check(prefix + "_smite_gate", machete == hasSmite, new { hasSmite, machete });
        if (hasSmite)
        {
            Check(prefix + "_one_jungle_upgrade", owner.Shop.HandleItemBuyRequest(3707) && !owner.Inventory.HasItemWithID(1039), owner.Inventory.GetAllItems().Select(i => i.ItemData.ItemId).ToArray());
            var gold = owner.Stats.Gold;
            Check(prefix + "_second_jungle_group_rejected", !owner.Shop.HandleItemBuyRequest(3706) && owner.Stats.Gold == gold, owner.Inventory.GetAllItems().Select(i => i.ItemData.ItemId).ToArray());
        }
        SellAll();
        owner.Stats.Gold = 100000;
        Check(prefix + "_one_support_economy_item", owner.Shop.HandleItemBuyRequest(3301), 3301);
        var supportGold = owner.Stats.Gold;
        Check(prefix + "_second_support_group_rejected", !owner.Shop.HandleItemBuyRequest(3302) && owner.Stats.Gold == supportGold, owner.Inventory.GetAllItems().Select(i => i.ItemData.ItemId).ToArray());
        SellAll();
    }
    game.Stop(); completed = true;
}
catch (Exception exception) { errors.Messages.Add(exception.ToString()); Console.Error.WriteLine(exception); }
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[2]))!);
var passed = completed && failures.Count == 0 && errors.Messages.Count == 0;
File.WriteAllText(args[2], JsonSerializer.Serialize(new { schemaVersion = 1, passed_all = passed, completed, checks, failures, scriptErrors = errors.Messages, actors, buildPlanSha256, engineSha256 = Hash(typeof(Game).Assembly.Location), profilePath = Path.GetFullPath(args[0]), profileSha256 = Hash(args[0]), catalogPath = Path.GetFullPath(args[1]), catalogSha256 = Hash(args[1]), scope = "Diagnostic real-shop build purchasing, exact declared budgets, slots and Smite/exclusive groups. No legal match or strategic optimality claim." }, new JsonSerializerOptions { WriteIndented = true }));
return passed ? 0 : 1;

sealed class BuildErrorSink : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent entry) { if (entry.Level >= log4net.Core.Level.Error) Messages.Add(entry.RenderedMessage + " " + entry.GetExceptionString()); }
}
