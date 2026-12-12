using System.Globalization;
using System.Numerics;
using System.Text.Json;
using GameServerCore.Enums;
using GameServerCore.NetInfo;
using GameServerCore.Packets.PacketDefinitions.Requests;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.Logging;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using log4net;
using log4net.Appender;
using log4net.Core;
using log4net.Repository.Hierarchy;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
// Large actor batches otherwise go through many small console writes.
using var protocol = new StreamWriter(Console.OpenStandardOutput(), new System.Text.UTF8Encoding(false), 65536);
Console.SetOut(Console.Error); // Includes scripts and third-party console logging.
return new Worker(protocol, protocol.BaseStream).Run(args);

sealed class Worker
{
    readonly TextWriter output;
    readonly Stream? stdout;
    readonly System.Buffers.ArrayBufferWriter<byte> encoded = new(65536);
    Utf8JsonWriter? writer;
    readonly JsonSerializerOptions json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    readonly ErrorCounter errors = new();
    Game game = null!;
    StreamWriter? trace;
    StreamWriter? telemetry;
    long stepSequence;
    ItemCatalog? itemCatalog;
    List<ClientInfo> players = null!;
    bool started, initialized, invalid, truncated, terminated;
    string? invalidReason;
    int exceptions, seed, maxTicks = 200;
    float fixedStep = 50, episodeMax = 1800000;
    public Worker(TextWriter output) => this.output = output;
    public Worker(TextWriter output, Stream stdout) : this(output) => this.stdout = stdout;

    public int Run(string[] args)
    {
        try
        {
            var options = ParseOptions(args);
            var configText = File.ReadAllText(Need(options, "config"));
            ValidateConfig(configText);
            if (options.TryGetValue("item-catalog", out var catalogPath)) itemCatalog = ItemCatalog.Load(catalogPath);
            itemCatalog?.ValidateRuntime(configText);
            seed = int.Parse(Need(options, "seed"), CultureInfo.InvariantCulture);
            var port = ushort.Parse(Need(options, "port"), CultureInfo.InvariantCulture);
            Require(port > 0, "Port must be 1..65535.");
            if (options.TryGetValue("fixed-step-ms", out var dt)) fixedStep = float.Parse(dt, CultureInfo.InvariantCulture);
            if (options.TryGetValue("episode-max-ms", out var limit)) episodeMax = float.Parse(limit, CultureInfo.InvariantCulture);
            Require(float.IsFinite(fixedStep) && fixedStep >= 1 && fixedStep <= 250, "fixed-step-ms must be finite, 1..250.");
            Require(float.IsFinite(episodeMax) && episodeMax >= fixedStep && episodeMax <= 7200000, "episode-max-ms must be finite, fixedStep..7200000.");
            Require(Math.Abs(episodeMax / fixedStep - MathF.Round(episodeMax / fixedStep)) < 0.001f, "Episode duration must be an integer number of fixed ticks.");
            if (options.TryGetValue("trace", out var path)) trace = new StreamWriter(Path.GetFullPath(path), false) { AutoFlush = true };
            if (options.TryGetValue("telemetry", out var telemetryPath)) telemetry = new StreamWriter(Path.GetFullPath(telemetryPath), false) { AutoFlush = true };
            using var traceConfig = JsonDocument.Parse(configText, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
            Trace(new { kind = "configuration", seed, port, fixedStep, episodeMax, config = traceConfig.RootElement });
            _ = LoggerProvider.GetLogger();
            errors.ActivateOptions();
            foreach (var repository in LogManager.GetAllRepositories())
            {
                if (repository is Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
            }
            game = new GameServerLauncher(port, configText, seed).game;
            if (!game.IsInitialized)
                throw new StartupFailureException(game.InitializationFailure ?? "Engine did not finish initialization.");
            Require(game.Map != null && game.ObjectManager != null && game.PlayerManager != null, "Engine initialization incomplete.");
            players = game.PlayerManager!.GetPlayers();
            Require(players.Count > 0, "Engine created no players.");
            // ValidateRuntime has already verified the full Content fingerprint
            // for revision 2. Unpinned and interactive runs keep live lookups.
            if (itemCatalog is { Revision: >= 2 })
                game.Config.ContentManager.CacheVerifiedSpellLookups();
            // These actors are actively controlled through JSONL. Leaving the
            // network constructor's disconnected default grants fountain AFK
            // defenses that persist after moving away. No network peer is faked.
            foreach (var player in players)
            {
                player.IsDisconnected = false;
                var champion = player.Champion;
                var nav = game.Map!.NavigationGrid;
                // Some legacy map11 team slots overlap terrain for a champion's
                // pathfinding radius. Correct only invalid startup positions,
                // once, before observation/update; keep them near their spawn.
                if (!nav.IsWalkable(champion.Position, champion.PathfindingRadius))
                {
                    var corrected = nav.GetClosestTerrainExit(champion.Position, champion.PathfindingRadius);
                    Require(Vector2.DistanceSquared(corrected, champion.Position) <= 1000 * 1000
                        && nav.IsWalkable(corrected, champion.PathfindingRadius), "No nearby walkable starting position for actor.");
                    champion.SetPosition(corrected);
                }
            }
            if (itemCatalog != null && itemCatalog.ItemIds.Any(id => game.ItemManager.SafeGetItemType(id) == null))
                throw new StartupFailureException("Accepted item catalog references unavailable engine content.");
            CheckErrors();
            Telemetry(new { kind = "metadata", privileged = true, schema = 1, mode = "diagnostic", contentValidated = false, seed, fixedStepMs = fixedStep, episodeMaxMs = episodeMax, itemCatalog = itemCatalog?.Metadata });
            RecordWorld("initialized");
            Emit(new { type = "ready", protocol = 1, mode = "diagnostic", contentValidated = false, seed, fixedStepMs = fixedStep,
                episodeMaxMs = episodeMax, itemCatalog = itemCatalog?.Metadata, capabilities = new { batchObservations = true, indexedUnitsV1 = true, visibleProjectiles = true,
                    visibleParticles = true, visibleUnitState = true, combatCues = true, publicBuffs = true,
                    rawTelemetryFileEnabled = telemetry != null }, roster = Roster(), status = Status() });
            while (true)
            {
                string? line;
                try { line = ReadBoundedLine(Console.In, 65536); }
                catch (ArgumentException e) { Emit(new { type = "error", code = "invalid_request", message = e.Message, status = Status() }); continue; }
                if (line == null) break;
                object? id = null;
                bool engineCall = false;
                try
                {
                    using var document = JsonDocument.Parse(line, new JsonDocumentOptions { MaxDepth = 20 });
                    var request = document.RootElement;
                    Require(request.ValueKind == JsonValueKind.Object, "Request must be an object.");
                    if (request.TryGetProperty("id", out var requestId)) { Require(requestId.ValueKind is JsonValueKind.String or JsonValueKind.Number or JsonValueKind.Null, "Invalid request id."); id = requestId.Clone(); }
                    Trace(new { kind = "command", request });
                    var op = Text(request, "op");
                    if (op == "close") { Emit(new { id, type = "closed", status = Status() }); break; }
                    if (op == "init")
                    {
                        Require(!initialized && !started, "init is a single handshake; reset requires a new process.");
                        var observers = Observers(request);
                        initialized = true;
                        engineCall = true;
                        EmitObservation(id, "initialized", observers, new() { ["mode"] = "diagnostic", ["contentValidated"] = false, ["seed"] = seed, ["itemCatalog"] = itemCatalog?.Metadata, ["roster"] = Roster() });
                    }
                    else if (op == "observe")
                    {
                        var observers = Observers(request); engineCall = true;
                        EmitObservation(id, "observation", observers);
                    }
                    else if (op == "diagnostic_rng")
                    {
                        Require(!started, "diagnostic_rng is permitted only before start, outside policy actions.");
                        var count = Int(request.GetProperty("count")); Require(count is >= 1 and <= 16, "count must be 1..16.");
                        engineCall = true;
                        Emit(new { id, type = "diagnostic_rng", draws = Enumerable.Range(0, count).Select(_ => game.Random.Next()).ToArray(), consumesEngineRandom = true });
                    }
                    else if (op == "start")
                    {
                        Require(initialized && !started && !invalid, "start requires init and a fresh valid episode.");
                        var observers = Observers(request); // Validate before mutation.
                        engineCall = true;
                        started = true;
                        game.Start();
                        CheckErrors();
                        RecordWorld("started");
                        EmitObservation(id, "started", observers);
                    }
                    else if (op == "step")
                    {
                        Require(started && !invalid && !truncated && !terminated, "step requires a running valid episode.");
                        var observers = Observers(request);
                        int ticks = request.TryGetProperty("ticks", out var t) ? Int(t) : 1;
                        Require(ticks >= 1 && ticks <= maxTicks, "ticks must be 1..200.");
                        var actions = ValidateActions(request); // Validate the entire batch before dispatching anything.
                        engineCall = true;
                        stepSequence++;
                        var results = new List<object>(actions.Count);
                        foreach (var action in actions)
                        {
                            results.Add(Apply(action));
                            CheckErrors();
                            if (invalid) break;
                        }
                        Telemetry(new { kind = "action_batch", privileged = true, stepSequence, gameTimeMs = game.GameTime, actions = results });
                        var advanced = 0;
                        for (int n = 0; n < ticks && !invalid; n++)
                        {
                            if (game.GameTime + fixedStep > episodeMax + 0.01f) { truncated = true; break; }
                            game.Update(fixedStep);
                            advanced++;
                            CheckErrors();
                            terminated = game.IsMatchEnded || !game.IsRunning || game.SetToExit;
                            if (!terminated && game.GameTime >= episodeMax - 0.01f) truncated = true;
                            RecordWorld("tick");
                            if (terminated || truncated) break;
                        }
                        EmitObservation(id, "stepped", observers, new() { ["stepSequence"] = stepSequence, ["ticksAdvanced"] = advanced, ["actions"] = results });
                    }
                    else throw new ArgumentException("Unknown op. Use init/start/step/observe/close; reset requires a new process.");
                }
                catch (Exception e) when (!engineCall)
                {
                    Emit(new { id, type = "error", code = e is RequestFailureException failure ? failure.Code : "invalid_request", message = e.Message, status = Status() });
                }
                catch (Exception e)
                {
                    exceptions++;
                    invalid = true;
                    invalidReason = "engine_exception";
                    Console.Error.WriteLine(e);
                    Emit(new { id, type = "error", code = "engine_exception", message = e.GetType().Name, status = Status() });
                }
            }
            RecordWorld("closed");
            return invalid ? 3 : 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            var code = e is StartupFailureException || game != null && !game.IsInitialized ? "startup_failure" : "initialization_failed";
            invalid = true; invalidReason = code;
            Emit(new { type = "fatal", code, message = e.Message, initializationFailure = game?.InitializationFailure, status = Status() });
            return 2;
        }
        finally { game?.Stop(); trace?.Dispose(); telemetry?.Dispose(); }
    }

    object Status() => new { isInitialized = game?.IsInitialized ?? false, started, terminated, truncated, invalid, invalidReason, winner = game?.WinningTeam.HasValue == true ? (int?)game.WinningTeam.Value : null, gameTimeMs = game?.GameTime ?? 0,
        errorStats = new { errors = errors.Errors, warnings = errors.Warnings, exceptions, diagnosticLines = errors.Lines, suppressedLines = errors.Suppressed } };
    object[] Roster() => players.Select(p => (object)new { clientId = p.ClientId, playerId = p.PlayerId, team = (int)p.Team, champion = p.Champion.Model, netId = p.Champion.NetId }).ToArray();
    (bool Batch, List<ClientInfo> Players, bool Indexed) Observers(JsonElement request)
    {
        bool indexed = request.TryGetProperty("unitEncoding", out var encoding);
        if (indexed)
            Require(encoding.ValueKind == JsonValueKind.String && encoding.GetString() == "index-v1" &&
                request.TryGetProperty("clientIds", out _), "unitEncoding requires index-v1 with clientIds.");
        if (!request.TryGetProperty("clientIds", out var ids)) return (false, new() { Client(request) }, false);
        Require(!request.TryGetProperty("clientId", out _), "Use clientId or clientIds, not both.");
        Require(ids.ValueKind == JsonValueKind.Array && ids.GetArrayLength() >= 1 && ids.GetArrayLength() <= players.Count, "clientIds must contain 1..playerCount IDs.");
        var selected = new List<ClientInfo>(); var seen = new HashSet<int>();
        foreach (var id in ids.EnumerateArray())
        {
            var actor = Int(id); Require(actor >= 0 && actor < players.Count && seen.Add(actor), "Invalid or duplicate observer clientId.");
            selected.Add(players[actor]);
        }
        return (true, selected, indexed);
    }
    void EmitObservation(object? id, string type, (bool Batch, List<ClientInfo> Players, bool Indexed) observers, Dictionary<string, object?>? extra = null)
    {
        var response = extra ?? new Dictionary<string, object?>();
        response["id"] = id; response["type"] = type; response["status"] = Status();
        if (observers.Batch)
        {
            var frame = new ObservationFrame(game, Roster(), observers.Indexed);
            response["observations"] = observers.Players.Select(p => ProjectView(p, frame)).ToArray();
            if (observers.Indexed) response["unitTableV1"] = frame.Table;
        }
        else response["observation"] = Observe(observers.Players[0]);
        Emit(response);
    }
    void Telemetry(object record) => telemetry?.WriteLine(JsonSerializer.Serialize(record, json));
    void RecordWorld(string phase)
    {
        if (telemetry == null) return;
        Telemetry(new { kind = "world_snapshot", privileged = true, phase, stepSequence, gameTimeMs = game.GameTime, episode = Status(),
            units = game.ObjectManager.SnapshotObjects().OfType<AttackableUnit>().OrderBy(u => u.NetId).Select(u => new
            {
                netId = u.NetId, team = (int)u.Team, model = u.Model, kind = u.GetType().Name, position = XY(u.Position),
                health = u.Stats.CurrentHealth, maxHealth = u.Stats.HealthPoints.Total, mana = u.Stats.CurrentMana, maxMana = u.Stats.ManaPoints.Total,
                gold = u.Stats.Gold, experience = u.Stats.Experience, level = u.Stats.Level, dead = u.IsDead, status = u.Status.ToString(),
                counters = u is Champion champion ? Counters(champion) : null,
                targetNetId = (u as ObjAIBase)?.TargetUnit?.NetId,
                spells = (u as ObjAIBase)?.Spells.Where(s => s.Key >= 0 && s.Key <= 13 && s.Value != null).OrderBy(s => s.Key)
                    .Select(s => new { slot = s.Key, name = s.Value.SpellName, rank = s.Value.CastInfo.SpellLevel, cooldownSeconds = s.Value.CurrentCooldown, state = s.Value.State.ToString() }).ToArray()
            }).ToArray() });
    }
    // One read-only snapshot per response. No ordering, visibility or cast
    // target decisions survive the current call or cross an observer boundary.
    sealed class ObservationFrame
    {
        public readonly AttackableUnit[] Units;
        public readonly SpellMissile[] Missiles;
        public readonly Particle[] Particles;
        public readonly object[] Roster;
        public readonly List<object>? Table;
        readonly Dictionary<(uint, TeamId, bool, PublicCastCue?), object> projections;
        readonly Dictionary<TeamId, bool?[]> teamSight = new(2);

        public ObservationFrame(Game game, object[] roster, bool indexed)
        {
            var objects = game.ObjectManager.SnapshotObjects();
            Units = objects.OfType<AttackableUnit>().OrderBy(u => u.NetId).ToArray();
            Missiles = objects.OfType<SpellMissile>().ToArray();
            Particles = objects.OfType<Particle>().ToArray();
            Roster = roster;
            projections = new(Units.Length);
            if (indexed) Table = new(Units.Length);
        }

        // A frame spans just one synchronous projection. Ordinary teammates
        // share sight, but private units, self and nearsight are player-specific.
        // Always resolve cast redaction separately for each observer.
        public List<object> VisibleUnits(Game game, ClientInfo p)
        {
            var observer = p.Champion;
            bool?[]? shared = null;
            if (!observer.Status.HasFlag(StatusFlags.NearSighted)
                && !teamSight.TryGetValue(observer.Team, out shared))
                teamSight[observer.Team] = shared = new bool?[Units.Length];

            var result = new List<object>(Units.Length);
            for (int i = 0; i < Units.Length; i++)
            {
                var unit = Units[i];
                bool visible;
                if (shared == null || unit == observer || unit is Minion { VisibilityOwner: not null })
                    visible = game.ObjectManager.PlayerHasVisionOn(observer, unit);
                else
                    visible = shared[i] ??= game.ObjectManager.PlayerHasVisionOn(observer, unit);
                if (visible) result.Add(Unit(game, p, unit));
            }
            return result;
        }

        object Unit(Game game, ClientInfo p, AttackableUnit u)
        {
            // Callers filter visibility first. Of the fields below, only the
            // targetability flag and redacted cast depend on the observer.
            bool targetable = u.Status.HasFlag(StatusFlags.Targetable) && u.GetIsTargetableToTeam(p.Team);
            var cast = CombatObservation.VisibleCast(game, p.Champion, u);
            var key = (u.NetId, p.Team, targetable, cast);
            if (projections.TryGetValue(key, out var known)) return known;
            var row = new { netId = u.NetId, team = (int)u.Team, model = u.Model, kind = u.GetType().Name, position = XY(u.Position),
                direction = new { x = u.Direction.X, y = u.Direction.Y, z = u.Direction.Z }, status = u.Status.ToString(),
                targetableToObserver = targetable, buffs = CombatObservation.Buffs(u), cast,
                shields = new { universal = u.GetShieldAmount(ShieldType.Universal), physical = u.GetShieldAmount(ShieldType.Physical), magical = u.GetShieldAmount(ShieldType.Magical) }, health = u.Stats.CurrentHealth,
                maxHealth = u.Stats.HealthPoints.Total, mana = u.Stats.CurrentMana, maxMana = u.Stats.ManaPoints.Total, level = u.Stats.Level, dead = u.IsDead };
            object projection = Table == null ? row : Table.Count;
            Table?.Add(row);
            projections.Add(key, projection);
            return projection;
        }
    }

    object Observe(ClientInfo p) => ProjectView(p, new ObservationFrame(game, Roster(), false));

    object ProjectView(ClientInfo p, ObservationFrame frame)
    {
        var c = p.Champion;
        var visible = frame.VisibleUnits(game, p);
        return new { clientId = p.ClientId, gameTimeMs = game.GameTime, roster = frame.Roster,
            self = new { netId = c.NetId, position = XY(c.Position), direction = new { x = c.Direction.X, y = c.Direction.Y, z = c.Direction.Z }, health = c.Stats.CurrentHealth, maxHealth = c.Stats.HealthPoints.Total,
                mana = c.Stats.CurrentMana, maxMana = c.Stats.ManaPoints.Total, gold = c.Stats.Gold, experience = c.Stats.Experience, level = c.Stats.Level, skillPoints = c.SkillPoints, dead = c.IsDead,
                counters = Counters(c), status = c.Status.ToString(), moveOrder = c.MoveOrder.ToString(),
                buffs = CombatObservation.Buffs(c), combat = CombatObservation.Own(game, c),
                attackDamage = c.Stats.AttackDamage.Total, abilityPower = c.Stats.AbilityPower.Total, armor = c.Stats.Armor.Total,
                magicResist = c.Stats.MagicResist.Total, range = c.Stats.Range.Total, moveSpeed = c.Stats.MoveSpeed.Total,
                attackSpeed = c.Stats.GetTotalAttackSpeed(), criticalChance = c.Stats.CriticalChance.Total, cooldownReduction = c.Stats.EffectiveCooldownReduction,
                shields = c.Shields.Where(s => !s.IsExpired).Select(s => new { type = s.Type.ToString(), amount = s.RemainingAmount, durationSeconds = s.RemainingDuration }).ToArray(),
                inventory = c.Inventory.GetAllItems().Select(i => new { slot = c.Inventory.GetItemSlot(i), itemId = i.ItemData.ItemId, count = i.StackCount,
                    scriptCharges = OwnItemCharges(c, i.ItemData.ItemId) }).OrderBy(i => i.slot).ToArray(),
                spells = c.Spells.Where(s => s.Key >= 0 && s.Key <= 13 && s.Value != null).OrderBy(s => s.Key).Select(s => new { slot = s.Key, name = s.Value.SpellName,
                    level = s.Value.CastInfo.SpellLevel, cooldownSeconds = s.Value.CurrentCooldown, state = s.Value.State.ToString(), toggle = s.Value.Toggle,
                    ammo = s.Value.CurrentAmmo, ammoCooldownSeconds = s.Value.CurrentAmmoCooldown }).ToArray() }, visibleUnits = visible,
            visibleProjectiles = VisibleEffects.Snapshot(game, p.Champion, frame.Missiles), visibleParticles = VisibleEffects.ParticleSnapshot(game, p.Champion, frame.Particles) };
    }

    static object Counters(Champion c) => new { kills = c.ChampStats.Kills, deaths = c.ChampStats.Deaths, assists = c.ChampStats.Assists,
        minionsKilled = c.ChampStats.MinionsKilled, neutralMinionsKilled = c.ChampStats.NeutralMinionsKilled,
        turretsKilled = c.ChampStats.TurretsKilled, barracksKilled = c.ChampStats.BarracksKilled, wardsKilled = c.ChampStats.WardsKilled };

    static int? OwnItemCharges(Champion c, int itemId)
    {
        // These loaded scripts explicitly expose their owner's charge count. Do
        // not serialize arbitrary script objects or infer charges from stack size.
        if (itemId is not (2045 or 2049 or 3301 or 3302 or 3303 or 3096 or 3097 or 3098 or 3069 or 3092 or 3401)) return null;
        var inventory = (LeagueSandbox.GameServer.Inventory.Inventory?)typeof(LeagueSandbox.GameServer.Inventory.InventoryManager)
            .GetField("_inventory", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(c.Inventory);
        if (inventory == null || !inventory.ItemScripts.TryGetValue(itemId, out var script)) return null;
        var property = script.GetType().GetProperty("Charges");
        return property?.PropertyType == typeof(int) ? (int?)property.GetValue(script) : null;
    }

    List<ActionCommand> ValidateActions(JsonElement request)
    {
        var result = new List<ActionCommand>();
        if (!request.TryGetProperty("actions", out var actions)) return result;
        Require(actions.ValueKind == JsonValueKind.Array && actions.GetArrayLength() <= players.Count, "actions must be an array with at most one action per actor.");
        var seen = new HashSet<int>();
        foreach (var a in actions.EnumerateArray())
        {
            Require(a.ValueKind == JsonValueKind.Object, "Action must be an object.");
            var p = Client(a, true);
            Require(seen.Add(p.ClientId), "Duplicate actor action.");
            var kind = Text(a, "type");
            Require(kind is "noop" or "move" or "stop" or "attack" or "cast" or "upgrade" or "buy" or "sell", "Unknown action type.");
            var command = new ActionCommand(p, kind);
            if (kind is "move" or "cast") command.Position = Point(a.GetProperty("position"));
            if (kind == "cast") command.End = a.TryGetProperty("endPosition", out var end) ? Point(end) : command.Position;
            if (kind is "cast" or "upgrade" or "sell")
            {
                var slot = Int(a.GetProperty("slot"));
                Require(slot >= 0 && slot <= (kind == "upgrade" ? 3 : kind == "sell" ? 6 : 13), "Invalid slot.");
                Require(kind != "cast" || p.Champion.Spells.TryGetValue((short)slot, out var spell) && spell != null, "Unavailable spell slot.");
                command.Slot = (byte)slot;
            }
            if (kind == "buy")
            {
                var item = Int(a.GetProperty("itemId"));
                Require(item > 0 && item < 5000 && game.ItemManager.SafeGetItemType(item) != null, "Invalid itemId.");
                if (itemCatalog != null && !itemCatalog.Allows(item))
                    throw new RequestFailureException("unsupported_item", "Item is not included in the accepted runtime catalog.");
                command.Item = (uint)item;
            }
            if (kind == "attack" || kind == "cast" && a.TryGetProperty("targetNetId", out _))
            {
                Require(a.GetProperty("targetNetId").TryGetUInt32(out var target), "Invalid target.");
                if (target != 0 || kind == "attack")
                {
                    var unit = game.ObjectManager.GetObjectById(target) as AttackableUnit;
                    var retainedTurret = kind == "cast" ? game.ObjectManager.GetTurretById(target) : null;
                    bool retainedAnchor = retainedTurret != null && p.Champion.Spells[(short)command.Slot].AllowsRetainedAllyTurret(retainedTurret);
                    if (unit == null && retainedAnchor) unit = retainedTurret;
                    Require(unit != null && (retainedAnchor || game.ObjectManager.PlayerHasVisionOn(p.Champion, unit)), "Target unavailable.");
                    command.Target = unit;
                }
            }
            result.Add(command);
        }
        return result;
    }

    object Apply(ActionCommand a)
    {
        var p = a.Player;
        var c = p.Champion;
        bool handlerAccepted = false;
        // A no-op dispatches no game callback and no tick runs inside Apply.
        // The two identical spell, inventory and path snapshots can be skipped.
        var before = a.Kind == "noop" ? null : CaptureActionState(c);
        switch (a.Kind)
        {
            case "noop": handlerAccepted = true; break;
            case "move": handlerAccepted = game.RequestHandler.OnMessage(p.ClientId, Move(OrderType.MoveTo, c.Position, a.Position, 0)); break;
            case "stop": handlerAccepted = game.RequestHandler.OnMessage(p.ClientId, new MovementRequest(OrderType.Stop, c.Position, 0, 0, false, new List<Vector2>())); break;
            case "attack": handlerAccepted = game.RequestHandler.OnMessage(p.ClientId, Move(OrderType.AttackTo, c.Position, a.Target!.Position, a.Target.NetId)); break;
            case "cast": handlerAccepted = game.RequestHandler.OnMessage(p.ClientId, new CastSpellRequest(a.Slot, a.Slot is 4 or 5, false, a.Position, a.End, a.Target?.NetId ?? 0)); break;
            case "upgrade": handlerAccepted = game.RequestHandler.OnMessage(p.ClientId, new UpgradeSpellReq(a.Slot, false)); break;
            case "buy": handlerAccepted = game.RequestHandler.OnMessage(p.ClientId, new BuyItemRequest(a.Item)); break;
            case "sell": handlerAccepted = game.RequestHandler.OnMessage(p.ClientId, new SellItemRequest(a.Slot, true)); break;
        }
        var changed = before != null && !before.SameAs(CaptureActionState(c));
        // Movement and shop handlers can return true for a no-op. Report facts separately.
        return new { clientId = p.ClientId, type = a.Kind, dispatched = true, handlerAccepted, immediateStateChanged = changed,
            outcome = a.Kind == "noop" ? "noop" : changed ? "state_changed" : "no_immediate_change" };
    }
    MovementRequest Move(OrderType order, Vector2 from, Vector2 to, uint target)
    {
        var middle = game.Map.NavigationGrid.MiddleOfMap;
        return new MovementRequest(order, to, target, 0, false, new List<Vector2> { (from - middle) / 2, (to - middle) / 2 });
    }
    static ActionStateSnapshot CaptureActionState(Champion c) => new(
        ActionPosition(c.Position), c.MoveOrder, c.TargetUnit?.NetId,
        ActionFloatBits(c.Stats.CurrentMana), ActionFloatBits(c.Stats.Gold), c.SkillPoints,
        c.Waypoints.Select(ActionPosition).ToArray(),
        c.Spells.Where(s => s.Value != null).Select(s => new ActionSpellState(
            s.Key, s.Value.State, ActionFloatBits(s.Value.CurrentCooldown), s.Value.CastInfo.SpellLevel)).ToArray(),
        c.Inventory.GetAllItems().Select(i => new ActionItemState(i.ItemData.ItemId, i.StackCount)).ToArray());

    static ActionPositionState ActionPosition(Vector2 position) => new(ActionFloatBits(position.X), ActionFloatBits(position.Y));
    static int ActionFloatBits(float value)
    {
        // JSON rejected nonfinite values and distinguished -0 from +0. Preserve both rules.
        if (!float.IsFinite(value))
            _ = JsonSerializer.Serialize(value); // Preserve the serializer's exception for invalid state.
        return BitConverter.SingleToInt32Bits(value);
    }

    readonly record struct ActionPositionState(int XBits, int YBits);
    readonly record struct ActionSpellState(short Slot, SpellState State, int CooldownBits, byte Level);
    readonly record struct ActionItemState(int ItemId, int StackCount);
    sealed record ActionStateSnapshot(ActionPositionState Position, OrderType MoveOrder, uint? Target,
        int ManaBits, int GoldBits, byte SkillPoints, ActionPositionState[] Path,
        ActionSpellState[] Spells, ActionItemState[] Items)
    {
        public bool SameAs(ActionStateSnapshot other) =>
            Position == other.Position && MoveOrder == other.MoveOrder && Target == other.Target &&
            ManaBits == other.ManaBits && GoldBits == other.GoldBits && SkillPoints == other.SkillPoints &&
            Path.SequenceEqual(other.Path) && Spells.SequenceEqual(other.Spells) && Items.SequenceEqual(other.Items);
    }
    void CheckErrors() { if (errors.Errors > 0) { invalid = true; invalidReason = errors.Errors >= 100 ? "engine_error_budget" : "engine_logged_error"; } }
    ClientInfo Client(JsonElement request, bool required = false)
    {
        var client = request.TryGetProperty("clientId", out var id) ? Int(id) : required ? throw new ArgumentException("clientId required.") : 0;
        Require(client >= 0 && client < players.Count, "Invalid clientId.");
        return players[client];
    }
    static object XY(Vector2 p) => new { x = p.X, y = p.Y };
    static Vector2 Point(JsonElement p)
    {
        Require(p.ValueKind == JsonValueKind.Object, "Position must be {x,y}.");
        var x = p.GetProperty("x").GetSingle(); var y = p.GetProperty("y").GetSingle();
        Require(float.IsFinite(x) && float.IsFinite(y) && x >= 0 && y >= 0 && x <= 16000 && y <= 16000, "Coordinates must be finite world units in [0,16000].");
        return new Vector2(x, y);
    }
    static int Int(JsonElement value) { Require(value.TryGetInt32(out var n), "Expected integer."); return n; }
    static string Text(JsonElement request, string key) { var v = request.GetProperty(key); Require(v.ValueKind == JsonValueKind.String, $"{key} must be string."); return v.GetString()!; }
    static void Require(bool test, string message) { if (!test) throw new ArgumentException(message); }
    void Emit(object response)
    {
        if (stdout != null && trace == null)
        {
            // Commit a complete JSON line in one write. Failed serialization
            // must leave no partial line in the pipe before the error reply.
            encoded.Clear();
            if (writer == null) writer = new Utf8JsonWriter(encoded);
            else writer.Reset(encoded);
            JsonSerializer.Serialize(writer, response, json);
            writer.Flush();
            encoded.GetSpan(1)[0] = (byte)'\n';
            encoded.Advance(1);
            stdout.Write(encoded.WrittenSpan);
            stdout.Flush();
            return;
        }
        var line = JsonSerializer.Serialize(response, json);
        output.WriteLine(line);
        output.Flush();
        // Keep the existing trace schema while serializing each response once.
        if (trace != null)
            trace.WriteLine("{\"kind\":\"response\",\"response\":" + line + "}");
    }
    void Trace(object record) { trace?.WriteLine(JsonSerializer.Serialize(record, json)); }
    static Dictionary<string, string> ParseOptions(string[] args)
    {
        Require(args.Length % 2 == 0, "Usage: --config file --seed N --port N [--fixed-step-ms 50] [--episode-max-ms 1800000] [--trace file] [--telemetry file] [--item-catalog file]");
        var result = new Dictionary<string, string>();
        for (int n = 0; n < args.Length; n += 2) { Require(args[n].StartsWith("--"), "Expected --option."); var key = args[n][2..]; Require(new[] { "config", "seed", "port", "fixed-step-ms", "episode-max-ms", "trace", "telemetry", "item-catalog" }.Contains(key) && result.TryAdd(key, args[n + 1]), "Unknown or duplicate option."); }
        return result;
    }
    static string Need(Dictionary<string, string> args, string name) => args.TryGetValue(name, out var value) ? value : throw new ArgumentException($"Missing --{name}.");
    static void ValidateConfig(string text)
    {
        using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        var root = doc.RootElement;
        var game = root.GetProperty("game"); var info = root.GetProperty("gameInfo");
        Require(Int(game.GetProperty("map")) == 11 && Text(game, "gameMode") == "CLASSIC", "Only map11 CLASSIC is supported.");
        foreach (var flag in new[] { "COOLDOWNS_ENABLED", "MANACOSTS_ENABLED", "MINION_SPAWNS_ENABLED" }) Require(info.GetProperty(flag).ValueKind == JsonValueKind.True, $"{flag} must be true.");
        Require(info.GetProperty("CHEATS_ENABLED").ValueKind == JsonValueKind.False, "CHEATS_ENABLED must be false.");
        var players = root.GetProperty("players"); Require(players.ValueKind == JsonValueKind.Array && players.GetArrayLength() is >= 1 and <= 10, "Diagnostic profile requires 1..10 players.");
        var ids = new HashSet<long>(); int blue = 0, purple = 0;
        foreach (var player in players.EnumerateArray())
        {
            Require(player.GetProperty("playerId").TryGetInt64(out var id) && id > 0 && ids.Add(id), "Player IDs must be unique positive integers.");
            var team = Text(player, "team").ToUpperInvariant(); Require(team is "BLUE" or "PURPLE", "Invalid team.");
            if (team == "BLUE") blue++; else purple++;
            Require(!string.IsNullOrWhiteSpace(Text(player, "champion")), "Champion required.");
        }
        Require(blue <= 5 && purple <= 5, "At most five players per team.");
        Require(players.GetArrayLength() != 10 || blue == 5 && purple == 5, "Ten-player profile must be 5v5.");
    }
    static string? ReadBoundedLine(TextReader reader, int maximum)
    {
        var buffer = new System.Text.StringBuilder(); bool overflow = false; int next;
        while ((next = reader.Read()) >= 0 && next != '\n') { if (buffer.Length < maximum) buffer.Append((char)next); else overflow = true; }
        if (overflow) throw new ArgumentException("Request exceeds 65536 characters.");
        return next < 0 && buffer.Length == 0 ? null : buffer.ToString().TrimEnd('\r');
    }
}
sealed class ActionCommand
{
    public ClientInfo Player; public string Kind; public Vector2 Position, End; public byte Slot; public uint Item; public AttackableUnit? Target;
    public ActionCommand(ClientInfo player, string kind) { Player = player; Kind = kind; }
}
sealed class ErrorCounter : AppenderSkeleton
{
    public long Errors, Warnings, Lines, Suppressed;
    protected override void Append(LoggingEvent item)
    {
        if (item.Level >= Level.Error) Errors++;
        else if (item.Level >= Level.Warn) Warnings++;
        else return;
        // No event/message collections; bounded diagnostic output, unbounded counters only.
        if (Lines++ < 100) Console.Error.WriteLine($"{item.Level}: {item.RenderedMessage} {item.GetExceptionString()}");
        else Suppressed++;
    }
}
sealed class StartupFailureException : Exception
{
    public StartupFailureException(string message) : base(message) { }
}
