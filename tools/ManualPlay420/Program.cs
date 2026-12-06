using System.Globalization;
using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using GameServerCore.Packets.Handlers;
using GameServerCore.Packets.PacketDefinitions;
using GameServerCore.Packets.PacketDefinitions.Requests;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.Logging;
using LeagueSandbox.GameServer.Packets.PacketHandlers;
using LeagueSandbox.GameServer.Scripting.CSharp;
using log4net;
using log4net.Appender;
using log4net.Core;
using log4net.Repository.Hierarchy;
using PacketDefinitions420;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
return new ManualHost().Run(args);

sealed class ManualHost
{
    public const string AcceptedCore = "3AE91AEC584B9572AEAE43BFC5FC8DE091C05A6253AFD9CB8DC8AC012B9711AB";
    public const string AcceptedCatalog = "A63F985F860CD50F6E4068CA5C4E2D57A745FE14E66906D8D86400AEEE19E59D";
    readonly JsonSerializerOptions json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
    readonly ManualErrors errors = new();
    readonly ConcurrentQueue<string> pendingTelemetry = new();
    ManualTelemetryWriter writer = null!;
    Game game = null!;
    ItemCatalog catalog = null!;
    string runDirectory = "";
    int blockedPurchases, nativePurchases;
    int telemetrySamples;
    object? gameplaySnapshot;
    public int Run(string[] args)
    {
        try
        {
            var options = Parse(args);
            var configPath = Permitted(Required(options, "config"));
            var catalogPath = Permitted(Required(options, "item-catalog"));
            runDirectory = Permitted(Required(options, "run-directory"));
            if (!Directory.Exists(runDirectory)) throw new ArgumentException("Run directory must already exist.");
            writer = new ManualTelemetryWriter(runDirectory);
            var port = ushort.Parse(Required(options, "port"));
            if (port is < 63190 or > 63199) throw new ArgumentException("Manual host ports are63190..63199.");
            var seed = int.Parse(options.GetValueOrDefault("seed", "420"));
            var mode = options.GetValueOrDefault("mode", "serve");
            if (mode is not ("serve" or "probe")) throw new ArgumentException("mode must be serve or probe.");
            var maxWallSeconds = int.Parse(options.GetValueOrDefault("max-wall-seconds", "0"));
            if (maxWallSeconds < 0 || maxWallSeconds > 86400) throw new ArgumentException("max-wall-seconds must be0..86400.");
            var actualCore = Hash(typeof(Game).Assembly.Location);
            if (actualCore != AcceptedCore) throw new InvalidOperationException("Manual host requires the exact validated core binary.");
            if (Hash(catalogPath) != AcceptedCatalog) throw new InvalidOperationException("Manual host requires the exact accepted74-item catalog bytes.");
            var configText = File.ReadAllText(configPath); ValidateProfile(configText);
            catalog = ItemCatalog.Load(catalogPath);
            if (catalog.Revision < 2 || !catalog.RequiresInventoryConstraints || catalog.ItemIds.Length != 74)
                throw new ArgumentException("Manual host requires accepted revision2 strict74-item catalog.");
            catalog.ValidateRuntime(configText);
            _ = LoggerProvider.GetLogger(); errors.ActivateOptions();
            foreach (var repository in LogManager.GetAllRepositories()) if (repository is Hierarchy h) { h.Root.AddAppender(errors); h.Configured = true; }
            game = new Game(seed);
            var config = Config.LoadFromJson(game, configText);
            var packetServer = new PacketServer();
            // The pinned core has no bind-address option. Change only this new
            // PacketServer instance before InitServer opens its socket.
            var bindField = typeof(PacketServer).GetField("_serverHost", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("Pinned loopback adapter is unavailable.");
            var loopback = BitConverter.ToUInt32(IPAddress.Loopback.GetAddressBytes(), 0);
            bindField.SetValue(packetServer, loopback);
            if (!Equals(bindField.GetValue(packetServer), loopback)) throw new InvalidOperationException("Loopback binding was not applied.");
            packetServer.InitServer(port, config.Players.Select(p => p.BlowfishKey).ToArray(), game, game.RequestHandler, game.ResponseHandler);
            game.Initialize(config, packetServer);
            if (!game.IsInitialized || errors.Errors != 0) throw new InvalidOperationException("Manual game initialization failed: " + game.InitializationFailure);
            var endpoints = IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners().Where(e => e.Port == port).ToArray();
            if (endpoints.Length != 1 || !endpoints[0].Address.Equals(IPAddress.Loopback)) throw new InvalidOperationException("Manual UDP socket is not exclusively bound to127.0.0.1.");
            InstallShopGate();
            var actor = game.PlayerManager.GetPlayers().Single();
            if (!game.Map.NavigationGrid.IsWalkable(actor.Champion.Position, actor.Champion.PathfindingRadius)) throw new InvalidOperationException("Human starting position is not walkable.");
            CaptureGameplay();
            Write("ready.json", new { type = "ready", mode = "manual_network", bindAddress = "127.0.0.1", port, loopbackVerified = true,
                autoStartClient = false, clientVersion = Config.VERSION_STRING, seed, processId = Environment.ProcessId,
                playerId = actor.PlayerId, clientId = actor.ClientId, champion = actor.Champion.Model,
                clientArguments = new[] { "", "", "", $"127.0.0.1 {port} {config.Players[0].BlowfishKey} {actor.PlayerId}" },
                itemCatalog = catalog.Metadata, engineSha256 = actualCore, hostSha256 = Hash(typeof(ManualHost).Assembly.Location),
                profileSha256 = Hash(configPath), catalogSha256 = Hash(catalogPath), humanReady = !actor.IsDisconnected, started = game.IsRunning });
            if (mode == "probe") return Probe();
            QueueGameplaySample();
            var began = DateTime.UtcNow;
            Exception? monitorFailure = null;
            var monitorBusy = 0;
            using var monitor = new Timer(_ => {
                if (Interlocked.Exchange(ref monitorBusy, 1) != 0) return;
                try {
                    FlushTelemetry();
                    WriteStatus("running", bestEffort: true);
                    if (File.Exists(Path.Combine(runDirectory, "stop.request")) || maxWallSeconds > 0 && (DateTime.UtcNow - began).TotalSeconds >= maxWallSeconds || errors.Errors > 0)
                        game.SetToExit = true;
                } catch (Exception error) { Interlocked.CompareExchange(ref monitorFailure, error, null); Console.Error.WriteLine("Manual monitor: " + error.Message); game.SetToExit = true; }
                finally { Volatile.Write(ref monitorBusy, 0); }
            }, null, 0, 500);
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; game.SetToExit = true; };
            // Real native packet polling and real-time simulation. Only the
            // client's native StartGame request starts this one-human match.
            game.GameLoop();
            monitor.DisposeAsync().AsTask().GetAwaiter().GetResult();
            if (monitorFailure != null) throw new InvalidOperationException("Manual monitor failed.", monitorFailure);
            FlushTelemetry();
            WriteStatus("closed", bestEffort: true);
            return errors.Errors == 0 ? 0 : 3;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            if (runDirectory.Length > 0 && Directory.Exists(runDirectory))
                try { Write("fatal.json", new { type = "fatal", message = error.Message, errorType = error.GetType().Name }); }
                catch (Exception fatalWriteError) { Console.Error.WriteLine("Unable to write fatal.json: " + fatalWriteError); }
            return 2;
        }
        finally { if (game != null) { game.Stop(); game.SetToExit = true; } }
    }

    void InstallShopGate()
    {
        // Register appends listeners and never short-circuits. Replace exactly
        // the pinned native purchase handler; do not append an ineffective veto.
        var field = typeof(NetworkHandler<ICoreRequest>).GetField("_handlers", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var handlers = (Dictionary<Type, List<Delegate>>)field.GetValue(game.RequestHandler)!;
        var list = handlers[typeof(BuyItemRequest)];
        if (list.Count != 1 || list[0].Target is not HandleBuyItem) throw new InvalidOperationException("Unexpected native shop handler layout.");
        var native = (NetworkHandler<ICoreRequest>.MessageHandler<BuyItemRequest>)list[0];
        list[0] = (NetworkHandler<ICoreRequest>.MessageHandler<BuyItemRequest>)((clientId, request) => {
            if (request == null) return false;
            if (request.ItemID > int.MaxValue || !catalog.Allows((int)request.ItemID)) {
                Interlocked.Increment(ref blockedPurchases);
                game.PacketNotifier.NotifyS2C_SystemMessage(clientId, "unsupported_item: item is outside the accepted local74-item catalog.");
                return true;
            }
            Interlocked.Increment(ref nativePurchases);
            return native(clientId, request);
        });
    }

    int Probe()
    {
        var actor = game.PlayerManager.GetPlayers().Single(); var c = actor.Champion;
        var checks = new Dictionary<string, bool>();
        checks["waiting_for_real_human_ready_by_default"] = !game.IsRunning && actor.IsDisconnected && !actor.IsStartedClient;
        var gold = c.Stats.Gold; var inventory = c.Inventory.GetAllItems().Count();
        game.RequestHandler.OnMessage(0, new BuyItemRequest(3003));
        checks["unsupported_native_purchase_rejected_before_dispatch"] = blockedPurchases == 1 && nativePurchases == 0 && c.Stats.Gold == gold && c.Inventory.GetAllItems().Count() == inventory;
        game.RequestHandler.OnMessage(0, new BuyItemRequest(1001));
        checks["supported_native_purchase_dispatches_and_changes_inventory"] = nativePurchases == 1 && c.Inventory.GetAllItems().Any(i => i.ItemData.ItemId == 1001) && c.Stats.Gold < gold;
        game.RequestHandler.OnMessage(0, new StartGameRequest(0, 0, 0, 0));
        checks["native_human_ready_handler_starts_single_player"] = game.IsRunning && !actor.IsDisconnected;
        game.Update(1000); CaptureGameplay();
        checks["normal_resources_and_no_afk_defenses"] = c.Stats.Armor.Total < 1000 && c.Stats.MagicResist.Total < 1000 && c.Stats.CurrentMana > 0;
        checks["real_clock_advances"] = game.GameTime >= 1000;
        game.RequestHandler.OnMessage(0, new UpgradeSpellReq(0, false));
        var qManaBefore = c.Stats.CurrentMana;
        var aim = c.Position + new System.Numerics.Vector2(300, 100);
        game.RequestHandler.OnMessage(0, new CastSpellRequest(0, false, false, aim, aim, 0));
        for (var n = 0; n < 10; n++) game.Update(50);
        var qManaAfter = c.Stats.CurrentMana; var qCooldownAfter = c.Spells[0].CurrentCooldown;
        checks["native_upgrade_and_cast_spend_mana_and_cooldown"] = c.Spells[0].CastInfo.SpellLevel == 1 && qManaAfter < qManaBefore && qCooldownAfter > 0;
        var beforePosition = c.Position; var middle = game.Map.NavigationGrid.MiddleOfMap;
        game.RequestHandler.OnMessage(0, new MovementRequest(GameServerCore.Enums.OrderType.MoveTo, aim, 0, 0, false, new() { (c.Position - middle) / 2, (aim - middle) / 2 }));
        for (var n = 0; n < 20; n++) game.Update(50);
        checks["native_movement_request_changes_position"] = System.Numerics.Vector2.Distance(beforePosition, c.Position) > 100;
        CaptureGameplay();
        checks["no_engine_errors"] = errors.Errors == 0;
        FlushTelemetry(bestEffort: false);
        Write("native-handler-probe.json", new { passed = checks.Values.All(x => x), checks, engineSha256 = Hash(typeof(Game).Assembly.Location),
            itemCatalog = catalog.Metadata, graphicallyVerified = false, actualNetworkHandshakeVerified = false,
            qManaBefore, qManaAfter, qCooldownAfter,
            scope = "Initialized loopback socket and actual native shop/StartGame handlers; no graphical process or real client handshake was launched." });
        WriteStatus("probe_complete");
        return checks.Values.All(x => x) ? 0 : 1;
    }

    void WriteStatus(string phase, bool bestEffort = false)
    {
        var p = game.PlayerManager.GetPlayers().Single(); var c = p.Champion;
        var snapshot = new { phase, processId = Environment.ProcessId, game.IsInitialized, started = game.IsRunning,
            clientHandshakeReceived = p.IsStartedClient, humanReady = !p.IsDisconnected, gameTimeMs = game.GameTime,
            champion = c.Model, health = c.Stats.CurrentHealth, mana = c.Stats.CurrentMana, armor = c.Stats.Armor.Total,
            magicResist = c.Stats.MagicResist.Total, gold = c.Stats.Gold, level = c.Stats.Level,
            position = new { x = c.Position.X, y = c.Position.Y }, gameplay = Volatile.Read(ref gameplaySnapshot),
            telemetrySamples, telemetryCapped = telemetrySamples >= 10000, blockedPurchases, nativePurchases, errors = errors.Errors,
            telemetryWrites = new { writer.SkippedSnapshots, writer.BlockedJournalFlushes, pendingSamples = pendingTelemetry.Count } };
        if (bestEffort) writer.TryWriteSnapshot("status.json", JsonSerializer.Serialize(snapshot, json));
        else Write("status.json", snapshot);
    }
    void QueueGameplaySample() => game.AddGameScriptTimer(new GameScriptTimer(1, () => { CaptureGameplay(); if (telemetrySamples < 10000) QueueGameplaySample(); }));
    void CaptureGameplay()
    {
        var c = game.PlayerManager.GetPlayers().Single().Champion;
        var snapshot = new { wallUtc = DateTime.UtcNow, gameTimeMs = game.GameTime, champion = c.Model,
            position = new { x = c.Position.X, y = c.Position.Y }, health = c.Stats.CurrentHealth, mana = c.Stats.CurrentMana,
            gold = c.Stats.Gold, level = c.Stats.Level, skillPoints = c.SkillPoints, armor = c.Stats.Armor.Total,
            magicResist = c.Stats.MagicResist.Total, moveOrder = c.MoveOrder.ToString(),
            spells = c.Spells.Where(s => s.Key >= 0 && s.Key <= 13 && s.Value != null).OrderBy(s => s.Key)
                .Select(s => new { slot = s.Key, name = s.Value.SpellName, level = s.Value.CastInfo.SpellLevel,
                    cooldownSeconds = s.Value.CurrentCooldown, state = s.Value.State.ToString() }).ToArray() };
        Volatile.Write(ref gameplaySnapshot, snapshot);
        // The simulation only queues bounded samples. A mapped-folder reader
        // must never hold the game thread while disk I/O or retries complete.
        if (Interlocked.Increment(ref telemetrySamples) <= 10000)
            pendingTelemetry.Enqueue(JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) + "\n");
    }
    void FlushTelemetry(bool bestEffort = true)
    {
        var batch = pendingTelemetry.Take(100).ToArray();
        if (batch.Length == 0) return;
        var text = string.Concat(batch);
        if (bestEffort) { if (!writer.TryAppendTelemetry(text)) return; }
        else writer.AppendRequired(text);
        for (var n = 0; n < batch.Length; n++) pendingTelemetry.TryDequeue(out _);
    }
    void Write(string name, object value) => writer.WriteRequired(name, JsonSerializer.Serialize(value, json));
    static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    static string Required(Dictionary<string, string> options, string key) => options.TryGetValue(key, out var value) ? value : throw new ArgumentException("Missing --" + key);
    static Dictionary<string, string> Parse(string[] args) {
        if (args.Length % 2 != 0) throw new ArgumentException("Every option requires a value.");
        var result = new Dictionary<string, string>();
        for (var n = 0; n < args.Length; n += 2) { var key = args[n].StartsWith("--") ? args[n][2..] : ""; if (!new[] { "config", "item-catalog", "run-directory", "port", "seed", "mode", "max-wall-seconds" }.Contains(key) || !result.TryAdd(key, args[n + 1])) throw new ArgumentException("Unknown/duplicate option."); }
        return result;
    }
    static void ValidateProfile(string text) {
        using var document = JsonDocument.Parse(text); var root = document.RootElement; var players = root.GetProperty("players");
        var supported = new[] { "Garen", "Malphite", "Darius", "Amumu", "Warwick", "XinZhao", "Annie", "Brand", "Veigar", "Ezreal", "Ashe", "Tristana", "Leona", "Janna", "Blitzcrank" };
        if (players.GetArrayLength() != 1 || players[0].GetProperty("playerId").GetInt64() != 1 || !supported.Contains(players[0].GetProperty("champion").GetString())) throw new ArgumentException("Manual profile requires one reviewed human champion, playerId1.");
        var info = root.GetProperty("gameInfo");
        foreach (var flag in new[] { "MANACOSTS_ENABLED", "COOLDOWNS_ENABLED", "MINION_SPAWNS_ENABLED" }) if (!info.GetProperty(flag).GetBoolean()) throw new ArgumentException(flag + " must be true.");
        if (info.GetProperty("CHEATS_ENABLED").GetBoolean() || root.GetProperty("forcedStart").GetInt32() != 0) throw new ArgumentException("No cheats or forced start.");
        Permitted(info.GetProperty("CONTENT_PATH").GetString()!);
        var map = root.GetProperty("game"); if (map.GetProperty("map").GetInt32() != 11 || map.GetProperty("gameMode").GetString() != "CLASSIC" || map.GetProperty("dataPackage").GetString() != "LeagueSandbox-Scripts") throw new ArgumentException("Manual profile requires normal map11 CLASSIC.");
    }
    static string Permitted(string path) {
        var full = Path.GetFullPath(path); var roots = new[] { @"C:\Users\Rafa Pradillo\Desktop\lol_bots", @"C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una" };
        var root = roots.FirstOrDefault(root => full.Equals(root, StringComparison.OrdinalIgnoreCase) || full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
        if (root == null) throw new ArgumentException("Path is outside the isolated work roots.");
        var current = root;
        foreach (var part in Path.GetRelativePath(root, full).Split(Path.DirectorySeparatorChar)) {
            if (part == ".") continue; current = Path.Combine(current, part);
            if (File.Exists(current) || Directory.Exists(current))
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) throw new ArgumentException("Links/reparse points are not allowed in isolated paths.");
        }
        return full;
    }
}
sealed class ManualTelemetryWriter
{
    readonly string directory;
    long skippedSnapshots, blockedJournalFlushes;
    public long SkippedSnapshots => Interlocked.Read(ref skippedSnapshots);
    public long BlockedJournalFlushes => Interlocked.Read(ref blockedJournalFlushes);
    public ManualTelemetryWriter(string directory) => this.directory = directory;

    public void WriteRequired(string name, string text)
    {
        var path = Path.Combine(directory, name);
        File.WriteAllText(path + ".tmp", text);
        File.Move(path + ".tmp", path, true);
    }
    public bool TryWriteSnapshot(string name, string text)
    {
        var path = Path.Combine(directory, name);
        // Failure to create/write the temporary file is a real failure. Only
        // replacing an existing writable snapshot is best effort.
        File.WriteAllText(path + ".tmp", text);
        for (var attempt = 0; ; attempt++)
        {
            try { File.Move(path + ".tmp", path, true); return true; }
            catch (Exception error) when (IsBlockedReplacement(error, path))
            {
                // Sandbox mapped folders can report access denied for a
                // replace blocked by a reader that did not share delete.
                if (attempt < 2) { Thread.Sleep(10 * (attempt + 1)); continue; }
                var count = Interlocked.Increment(ref skippedSnapshots);
                if (count == 1 || count % 20 == 0) Console.Error.WriteLine($"Manual telemetry: snapshot replacement unavailable; skipped {count} snapshots. {error.Message}");
                return false;
            }
        }
    }
    public void AppendRequired(string text) => File.AppendAllText(Path.Combine(directory, "human-telemetry.jsonl"), text);
    public bool TryAppendTelemetry(string text)
    {
        for (var attempt = 0; ; attempt++)
        {
            try { AppendRequired(text); return true; }
            catch (IOException error) when (IsSharingViolation(error))
            {
                if (attempt < 2) { Thread.Sleep(10 * (attempt + 1)); continue; }
                var count = Interlocked.Increment(ref blockedJournalFlushes);
                if (count == 1 || count % 20 == 0) Console.Error.WriteLine($"Manual telemetry: journal reader blocked flush; queued samples retained ({count} blocked flushes). {error.Message}");
                return false;
            }
        }
    }
    static bool IsSharingViolation(Exception error) => error is IOException && (error.HResult & 0xFFFF) is 32 or 33;
    static bool IsBlockedReplacement(Exception error, string path)
    {
        if (IsSharingViolation(error)) return true;
        if (error is not UnauthorizedAccessException || !File.Exists(path) ||
            (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0) return false;
        // Windows can report access denied for a rename blocked by a reader.
        // The reader may close before any follow-up probe, so another access
        // check cannot reliably classify the failed rename. Once the temporary
        // snapshot exists, a non-read-only destination is best effort; bounded
        // retries and the skip counter expose persistent replacement denials.
        return true;
    }
}
sealed class ManualErrors : AppenderSkeleton {
    public long Errors;
    protected override void Append(LoggingEvent item) { if (item.Level >= Level.Error) Interlocked.Increment(ref Errors); }
}
