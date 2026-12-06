using GameServerCore.Enums;
using GameServerCore.Packets.Handlers;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.Chatbox;
using LeagueSandbox.GameServer.Logging;
using LeagueSandbox.GameServer.Packets;
using LeagueSandbox.GameServer.Players;
using LeagueSandbox.GameServer.Scripting.CSharp;
using log4net;
using LeagueSandbox.GameServer.Inventory;
using PacketDefinitions420;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using LeagueSandbox.GameServer.Packets.PacketHandlers;
using LeagueSandbox.GameServer.Handlers;
using GameServerCore.Packets.PacketDefinitions;
using GameServerCore.Packets.PacketDefinitions.Requests;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.Content;

namespace LeagueSandbox.GameServer
{
    /// <summary>
    /// Class that contains and manages all qualities of the game such as managers for networking and game mechanics, as well as the starting, pausing, and stopping of the game.
    /// </summary>
    public class Game
    {
        // Crucial Game Vars
        private PacketServer _packetServer;
        private List<GameScriptTimer> _gameScriptTimers;

        // Function Vars
        private static ILog _logger = LoggerProvider.GetLogger();
        private float _nextSyncTime = 10 * 1000;
        protected const double REFRESH_RATE = 1000.0 / 60.0; // GameLoop called 60 times a second.
        private HandleStartGame _gameStartHandler;
        private bool _serverExitScheduled;

        // Server

        /// <summary>
        /// Whether the server is running or not. Usually true after the network loop has started via GameServerLauncher.
        /// </summary>
        public bool IsRunning { get; private set; }
        /// <summary>
        /// Whether or not the game has been paused (via a chat command usually).
        /// </summary>
        public bool IsPaused { get; set; }
        /// <summary>
        /// Time until the game unpauses (if paused).
        /// </summary>
        public long PauseTimeLeft { get; private set; }
        /// <summary>
        /// Whether or not the game is set as finished (and thus whether the server should close).
        /// </summary>
        public bool SetToExit { get; set; }

        /// <summary>
        /// Match result, available as soon as the map declares a winner. Stopping
        /// the server alone does not declare a winner.
        /// </summary>
        public TeamId? WinningTeam { get; private set; }
        public bool IsMatchEnded => WinningTeam.HasValue;
        public float? MatchEndTime { get; private set; }

        // Networking

        /// <summary>
        /// Time since the game has started. Mostly used for networking to sync up players with the server.
        /// </summary>
        public float GameTime { get; private set; }
        /// <summary>
        /// Handler for request packets sent by game clients.
        /// </summary>
        public NetworkHandler<ICoreRequest> RequestHandler { get; }
        /// <summary>
        /// Handler for response packets sent by the server to game clients.
        /// </summary>
        public NetworkHandler<ICoreRequest> ResponseHandler { get; }
        /// <summary>
        /// Interface containing all function related packets (except handshake) which are sent by the server to game clients.
        /// </summary>
        public PacketNotifier PacketNotifier { get; private set; }

        // Game

        /// <summary>
        /// Interface containing all (public) functions used by ObjectManager. ObjectManager manages GameObjects, their properties, and their interactions such as being added, removed, colliding with other objects or terrain, vision, teams, etc.
        /// </summary>
        public ObjectManager ObjectManager { get; private set; }
        /// <summary>
        /// Interface for all protection related functions.
        /// Protection is a mechanic which determines whether or not a unit is targetable.
        /// </summary>
        public ProtectionManager ProtectionManager { get; private set; }
        /// <summary>
        /// Contains all map related game settings such as collision handler, navigation grid, announcer events, and map properties. Doubles as a Handler/Manager for all MapScripts.
        /// </summary>
        public MapScriptHandler Map { get; private set; }
        /// <summary>
        /// Class containing all information about the game's configuration such as game content location, map spawn points, whether cheat commands are enabled, etc.
        /// </summary>
        public Config Config { get; protected set; }
        /// <summary>
        /// Class which manages items of players.
        /// </summary>
        public ItemManager ItemManager { get; private set; }
        /// <summary>
        /// Class which manages all chat based commands.
        /// </summary>
        internal ChatCommandManager ChatCommandManager { get; private set; }
        /// <summary>
        /// Interface of functions used to identify players or their properties (such as their champion).
        /// </summary>
        public PlayerManager PlayerManager { get; private set; }
        /// <summary>
        /// Manager for all unique identifiers used by GameObjects.
        /// </summary>
        internal NetworkIdManager NetworkIdManager { get; private set; }
        /// <summary>
        /// Class that compiles and loads all scripts which will be used for the game (ex: spells, items, AI, maps, etc).
        /// </summary>
        internal CSharpScriptEngine ScriptEngine { get; private set; }
        public bool IsInitialized { get; private set; }
        public string InitializationFailure { get; private set; }
        public IReadOnlyList<ScriptCompilationReport> ScriptCompilationReports => ScriptEngine.CompilationReports;
        public SpellScriptIntegrityReport SpellIntegrity => ScriptEngine.SpellIntegrity;

        /// <summary>Declare only capabilities required by this game before initializing it.</summary>
        public void ConfigureSpellIntegrity(SpellScriptIntegrityProfile profile)
        {
            if (IsInitialized) throw new InvalidOperationException("Configure spell integrity before initializing the game.");
            ScriptEngine.SpellIntegrity = new SpellScriptIntegrityReport(profile ?? throw new ArgumentNullException(nameof(profile)));
        }

        internal FileSystemWatcher ScriptsHotReloadWatcher { get; private set; }

        /// <summary>
        /// Random source shared by this game's units. A seed reproduces engine random
        /// draws for the same update and action order; scripts must also use this source.
        /// This does not isolate the static scripting APIs between game instances.
        /// </summary>
        public Random Random { get; }
        public int? RandomSeed { get; }

        /// <summary>
        /// Instantiates all game managers and handlers.
        /// </summary>
        public Game() : this((int?)null)
        {
        }

        public Game(int seed) : this((int?)seed)
        {
        }

        private Game(int? seed)
        {
            RandomSeed = seed;
            Random = seed.HasValue ? new Random(seed.Value) : new Random();
            _gameScriptTimers = new List<GameScriptTimer>();
            ItemManager = new ItemManager();
            ChatCommandManager = new ChatCommandManager(this);
            NetworkIdManager = new NetworkIdManager();
            PlayerManager = new PlayerManager(this);
            ScriptEngine = new CSharpScriptEngine();
            RequestHandler = new NetworkHandler<ICoreRequest>();
            ResponseHandler = new NetworkHandler<ICoreRequest>();
        }

        /// <summary>
        /// Sets up all managers and config specific settings like players.
        /// </summary>
        /// <param name="config">Game configuration file. Usually from GameInfo.json.</param>
        /// <param name="server">Server networking instance.</param>
        public void Initialize(Config config, PacketServer server)
        {
            IsInitialized = false;
            InitializationFailure = null;
            try
            {
                _logger.Info("Loading Config.");
                Config = config;
                // Package loading rejects any compilation error before creating map or player objects.
                Config.LoadContent(this);
                ScriptEngine.SpellIntegrity = ScriptEngine.AuditSpellScripts(SpellIntegrity.Profile, name =>
                {
                    try { Config.ContentManager.GetSpellData(name); return true; }
                    catch (ContentNotFoundException) { return false; }
                });
                SpellIntegrity.ValidateStrict();
                _gameScriptTimers = new List<GameScriptTimer>();
                ChatCommandManager.LoadCommands();
                Map = new MapScriptHandler(this);
                _packetServer = server;
                PacketNotifier = new PacketNotifier(_packetServer.PacketHandlerManager, Map.NavigationGrid);
                ObjectManager = new ObjectManager(this);
                ProtectionManager = new ProtectionManager(this);
                ApiGameEvents.SetGame(this);
                ApiMapFunctionManager.SetGame(this, Map as MapScriptHandler);
                ApiFunctionManager.SetGame(this);
                ApiEventManager.SetGame(this);
                IsRunning = false;
                Map.Init();
                PauseTimeLeft = 30 * 60;
                InitializePacketHandlers();
                _logger.Info("Add players");
                foreach (var p in Config.Players)
                {
                    _logger.Info("Player " + p.Name + " Added: " + p.Champion);
                    PlayerManager.AddPlayer(p);
                }
                if (PlayerManager.GetPlayers().Count != Config.Players.Count)
                    throw new InvalidOperationException("Player initialization produced an incomplete roster.");
                // Required scripts can fail during construction/activation even after successful compilation.
                SpellIntegrity.ValidateStrict();
                IsInitialized = true;
                _logger.Info("Game is ready.");
            }
            catch (Exception error)
            {
                IsRunning = false;
                InitializationFailure = error.Message;
                throw;
            }
        }

        /// <summary>
        /// Registers Request Handlers for each request packet.
        /// </summary>
        public void InitializePacketHandlers()
        {
            // maybe use reflection, the problem is that Register is generic and so it needs to know its type at
            // compile time, maybe just use interface and in runetime figure out the type - and again there is
            // a problem with passing generic delegate to non-generic function, if we try to only constraint the
            // argument to interface ICoreRequest we will get an error cause our generic handlers use generic type
            // even with where statement that doesn't work
            RequestHandler.Register<AttentionPingRequest>(new HandleAttentionPing(this).HandlePacket);
            RequestHandler.Register<AutoAttackOptionRequest>(new HandleAutoAttackOption(this).HandlePacket);
            RequestHandler.Register<BlueTipClickedRequest>(new HandleBlueTipClicked(this).HandlePacket);
            RequestHandler.Register<BuyItemRequest>(new HandleBuyItem(this).HandlePacket);
            RequestHandler.Register<CastSpellRequest>(new HandleCastSpell(this).HandlePacket);
            RequestHandler.Register<ChatMessageRequest>(new HandleChatBoxMessage(this).HandlePacket);
            RequestHandler.Register<ClickRequest>(new HandleClick(this).HandlePacket);
            RequestHandler.Register<SpellChargeUpdateReq>(new HandleSpellChargeUpdateReq(this).HandlePacket);
            RequestHandler.Register<EmotionPacketRequest>(new HandleEmotion(this).HandlePacket);
            RequestHandler.Register<ExitRequest>(new HandleExit(_packetServer.PacketHandlerManager).HandlePacket);
            RequestHandler.Register<SyncSimTimeRequest>(new HandleSyncSimTime(this).HandlePacket);
            RequestHandler.Register<PingLoadInfoRequest>(new HandleLoadPing(this).HandlePacket);
            RequestHandler.Register<LockCameraRequest>(new HandleLockCamera(this).HandlePacket);
            RequestHandler.Register<JoinTeamRequest>(new HandleJoinTeam(this).HandlePacket);
            RequestHandler.Register<MovementRequest>(new HandleMove(this).HandlePacket);
            RequestHandler.Register<MoveConfirmRequest>(new HandleMoveConfirm(this).HandlePacket);
            RequestHandler.Register<PauseRequest>(new HandlePauseReq(this).HandlePacket);
            RequestHandler.Register<QueryStatusRequest>(new HandleQueryStatus(this).HandlePacket);
            RequestHandler.Register<QuestClickedRequest>(new HandleQuestClicked(this).HandlePacket);
            RequestHandler.Register<ScoreboardRequest>(new HandleScoreboard(this).HandlePacket);
            RequestHandler.Register<SellItemRequest>(new HandleSellItem(this).HandlePacket);
            RequestHandler.Register<UpgradeSpellReq>(new HandleUpgradeSpellReq(this).HandlePacket);
            RequestHandler.Register<SpawnRequest>(new HandleSpawn(this).HandlePacket);

            _gameStartHandler = new HandleStartGame(this);
            RequestHandler.Register<StartGameRequest>(_gameStartHandler.HandlePacket);

            RequestHandler.Register<ReplicationConfirmRequest>(new HandleStatsConfirm(this).HandlePacket);
            RequestHandler.Register<SurrenderRequest>(new HandleSurrender(this).HandlePacket);
            RequestHandler.Register<SwapItemsRequest>(new HandleSwapItems(this).HandlePacket);
            RequestHandler.Register<SynchVersionRequest>(new HandleSync(this).HandlePacket);
            RequestHandler.Register<UnpauseRequest>(new HandleUnpauseReq(this).HandlePacket);
            RequestHandler.Register<UseObjectRequest>(new HandleUseObject(this).HandlePacket);
            RequestHandler.Register<ViewRequest>(new HandleView(this).HandlePacket);
        }

        /// <summary>
        /// Enables or disables the hot reloading of scripts. Used only for development.
        /// </summary>
        public void EnableHotReload(bool status)
        {
            string scriptsPath = Config.ContentManager.ContentPath;

            void ScriptsChanged(object _, FileSystemEventArgs ea)
            {
                // Disable raising events to avoid triggering LoadScripts() many times in a row after the first event
                ScriptsHotReloadWatcher.EnableRaisingEvents = false;
                ChatCommandManager.SendDebugMsgFormatted(DebugMsgType.INFO, LoadScripts() ? "Scripts reloaded." : "Scripts failed to reload.");
                ScriptsHotReloadWatcher.EnableRaisingEvents = true;
            }

            if (status && ScriptsHotReloadWatcher == null)
            {
                ScriptsHotReloadWatcher = new FileSystemWatcher
                {
                    Path = scriptsPath,
                    IncludeSubdirectories = true,
                    EnableRaisingEvents = true,
                    NotifyFilter = NotifyFilters.LastWrite,
                    Filter = "*.*",
                };
                ScriptsHotReloadWatcher.Changed += ScriptsChanged;
            }
            else
            {
                ScriptsHotReloadWatcher.Changed -= ScriptsChanged;
                ScriptsHotReloadWatcher = null;
            }
        }

        /// <summary>
        /// Loads the scripts contained in every content package.
        /// </summary>
        /// <returns>Whether all scripts were loaded successfully or not.</returns>
        public bool LoadScripts()
        {
            bool scriptLoadingResults = Config.ContentManager.LoadScripts();

            if (scriptLoadingResults)
            {
                foreach (var unit in ObjectManager.GetObjects().Values)
                {
                    if (unit is ObjAIBase obj)
                    {
                        if (obj.Spells.ContainsKey((int)SpellSlotType.PassiveSpellSlot))
                        {
                            obj.LoadCharScript(obj.Spells[(int)SpellSlotType.PassiveSpellSlot]);
                        }
                        else
                        {
                            obj.LoadCharScript();
                        }
                        obj.GetBuffs().ForEach(buff => buff.LoadScript());
                        obj.Spells.Values.ToList().ForEach(spell => spell.LoadScript());
                    }
                }
            }

            return scriptLoadingResults;
        }

        public bool CheckIfAllPlayersLeft()
        {
            var players = PlayerManager.GetPlayers(false);
            // The number of those who are disconnected and not even loads.
            var count = players.Count(p => !p.IsStartedClient && p.IsDisconnected);
            Console.WriteLine($"The number of disconnected players {count}/{players.Count}");
            if(count == players.Count)
            {
                _logger.Info("All players have left the server. It's lonely here :(");
                SetToExit = true;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Function which initiates ticking of the game's logic.
        /// </summary>
        public void GameLoop()
        {
            double refreshRate = REFRESH_RATE;
            double timeout = 0;

            Stopwatch lastMapDurationWatch = new Stopwatch();
            
            bool wasNotPaused = true;
            bool firstCycle = true;
            
            float timeToForcedStart = Config.ForcedStart;

            while (!SetToExit)
            {
                double lastSleepDuration = lastMapDurationWatch.Elapsed.TotalMilliseconds;
                lastMapDurationWatch.Restart();
                
                float deltaTime = (float)lastSleepDuration;
                if(firstCycle)
                {
                    firstCycle = false;
                    // To avoid Update(0)
                    deltaTime = (float)refreshRate;
                }

                if (IsPaused)
                {
                    if (wasNotPaused)
                    {
                        refreshRate = 1000.0;
                        wasNotPaused = false;
                    }
                    else
                    {
                        PauseTimeLeft--;
                        if (PauseTimeLeft <= 0)
                        {
                            //TODO: fix these
                            //PacketNotifier.NotifyUnpauseGame();

                            // Pure water framing
                            var players = PlayerManager.GetPlayers();
                            var unpauser = players[0].Champion;
                            foreach (var player in players)
                            {
                                PacketNotifier.NotifyResumePacket(unpauser, player, false);
                            }
                            Unpause();
                        }
                    }
                }

                if (!IsPaused)
                {
                    refreshRate = REFRESH_RATE;
                    wasNotPaused = true;

                    if(!IsRunning && timeToForcedStart > 0)
                    {
                        if(timeToForcedStart <= deltaTime && !CheckIfAllPlayersLeft())
                        {
                            _logger.Info($"Patience is over. The game will start earlier.");
                            _gameStartHandler.ForceStart();
                        }
                        timeToForcedStart -= deltaTime;
                    }

                    if (IsRunning)
                    {
                        Update(deltaTime);
                    }
                    else
                    {
                        // EndGame stops world updates before its delayed server exit.
                        UpdateStoppedGameTimers(deltaTime);
                    }
                }

                double lastUpdateDuration = lastMapDurationWatch.Elapsed.TotalMilliseconds;
                double oversleep = lastSleepDuration - timeout;
                timeout = Math.Max(0, refreshRate - lastUpdateDuration - oversleep);
                
                _packetServer.NetLoop((uint)timeout);
            }
        }

        /// <summary>
        /// Function called every tick of the game.
        /// </summary>
        /// <param name="diff">Number of milliseconds since this tick occurred.</param>
        public void Update(float diff)
        {
            if (float.IsNaN(diff) || float.IsInfinity(diff) || diff <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(diff), "Tick duration must be finite and positive milliseconds.");
            }
            // This section dictates the priority of updates.
            GameTime += diff;
            // Collision
            Map.Update(diff);
            // Objects
            ObjectManager.Update(diff);
            // Protection (TODO: Move this into ObjectManager).
            ProtectionManager.Update(diff);
            ChatCommandManager.GetCommands().ForEach(command => command.Update(diff));
            UpdateGameScriptTimers(diff);

            // By default, synchronize the game time between server and clients every 10 seconds
            _nextSyncTime += diff;
            if (_nextSyncTime >= 10 * 1000)
            {
                PacketNotifier.NotifySynchSimTimeS2C(GameTime);
                _nextSyncTime = 0;
            }
        }

        /// <summary>
        /// Adds a timer to the list of timers so that it ticks with the game.
        /// </summary>
        /// <param name="timer">Timer instance.</param>
        public void AddGameScriptTimer(GameScriptTimer timer)
        {
            _gameScriptTimers.Add(timer);
        }

        private void UpdateStoppedGameTimers(float diff)
        {
            // Waiting for clients must not consume timers registered during setup.
            // Only the post-match/server-exit countdown runs with the world stopped.
            if (IsMatchEnded || _serverExitScheduled)
            {
                UpdateGameScriptTimers(diff);
            }
        }

        private void UpdateGameScriptTimers(float diff)
        {
            // A callback may cancel another timer or schedule a new one. New timers
            // begin on the next tick; a cancelled timer cannot fire later in this tick.
            foreach (var timer in _gameScriptTimers.ToArray())
            {
                if (_gameScriptTimers.Contains(timer) && !timer.IsDead())
                {
                    timer.Update(diff);
                }
            }
            _gameScriptTimers.RemoveAll(timer => timer.IsDead());
        }

        /// <summary>
        /// Removes a timer from the list of timers which causes it to become inactive.
        /// </summary>
        /// <param name="timer">Timer instance.</param>
        public void RemoveGameScriptTimer(GameScriptTimer timer)
        {
            _gameScriptTimers.Remove(timer);
        }

        /// <summary>
        /// Function to set the game as running. Allows the game loop to start.
        /// </summary>
        public void Start()
        {
            if (!IsInitialized)
                throw new InvalidOperationException("Cannot start an incompletely initialized game. " + InitializationFailure);
            try
            {
                SpellIntegrity.ValidateStrict();
                IsRunning = true;
                Map.MapScript.OnMatchStart();
            }
            catch(Exception e)
            {
                IsRunning = false;
                IsInitialized = false;
                InitializationFailure = "Match start failed: " + e.Message;
                _logger.Error(null, e);
                throw;
            }
        }

        /// <summary>
        /// Function to set the game as not running. Prevents the game loop from continuing.
        /// </summary>
        public void Stop()
        {
            IsRunning = false;
        }

        /// <summary>
        /// Records the first match result. Repeated end notifications cannot change it.
        /// </summary>
        public bool TryEndMatch(TeamId losingTeam)
        {
            if (losingTeam != TeamId.TEAM_BLUE && losingTeam != TeamId.TEAM_PURPLE)
            {
                throw new ArgumentOutOfRangeException(nameof(losingTeam), "A match must end with a blue or purple team losing.");
            }
            if (IsMatchEnded)
            {
                return false;
            }

            WinningTeam = losingTeam == TeamId.TEAM_BLUE ? TeamId.TEAM_PURPLE : TeamId.TEAM_BLUE;
            MatchEndTime = GameTime;
            return true;
        }

        /// <summary>
        /// Temporarily prevents the game loop from continuing and notifies players.
        /// </summary>
        public void Pause()
        {
            if (PauseTimeLeft <= 0)
            {
                return;
            }
            IsPaused = true;
            foreach (var player in PlayerManager.GetPlayers(false))
            {
                PacketNotifier.NotifyPausePacket(player, (int)PauseTimeLeft, true);
            }
        }

        /// <summary>
        /// Releases the game loop from a temporary pause.
        /// </summary>
        public void Unpause()
        {
            IsPaused = false;
        }

        /// <summary>
        /// Unused function meant to get the instances of a specific type who rely on Game as a parameter.
        /// </summary>
        /// <returns>List of instances of type T.</returns>
        private static List<T> GetInstances<T>(Game g)
        {
            return Assembly.GetCallingAssembly()
                .GetTypes()
                .Where(t => t.BaseType == typeof(T))
                .Select(t => (T)Activator.CreateInstance(t, g)).ToList();
        }

        /// <summary>
        /// Prepares to close the Game after 10 seconds of timer updates.
        /// </summary>
        public void SetGameToExit()
        {
            if (_serverExitScheduled || SetToExit) return;
            _serverExitScheduled = true;
            _logger.Info("Game is over. Game Server will exit in 10 seconds.");
            AddGameScriptTimer(new GameScriptTimer(10f, () => SetToExit = true));
        }
    }
}
