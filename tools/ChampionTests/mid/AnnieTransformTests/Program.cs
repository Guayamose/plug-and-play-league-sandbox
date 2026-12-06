using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using GameServerCore.Enums;
using GameServerCore.Packets.PacketDefinitions.Requests;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length != 5) { Console.Error.WriteLine("AnnieTransformTests <Content> <result> <port> <expected-core-sha256> <rank2|rank3>"); return 2; }
var checks = new Dictionary<string, object>();
var failures = new List<string>();
var errors = new ErrorCapture();
var scenario = args[4];
var core = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(Game).Assembly.Location)));
Game? game = null;
void Check(string name, bool pass, object observed) { checks[name] = new { passed = pass, observed }; if (!pass) failures.Add(name); Console.WriteLine($"ANNIE_TRANSFORM {name} {(pass ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}"); }
try
{
    if (scenario is not ("rank2" or "rank3")) throw new ArgumentException("Unknown scenario");
    Check("approved_core_loaded", string.Equals(core, args[3], StringComparison.OrdinalIgnoreCase), core);
    _ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
    foreach (var repository in log4net.LogManager.GetAllRepositories())
        if (repository is log4net.Repository.Hierarchy.Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
    var config = JsonSerializer.Serialize(new
    {
        players = new[] { "Annie", "Garen" }.Select((name, i) => new { playerId = i + 1, blowfishKey = "17BLOhi6KZsTtldTsizvHg==", rank = "DIAMOND", name = "Transform" + i, champion = name, team = i == 0 ? "BLUE" : "PURPLE", skin = 0, summoner1 = "SummonerHeal", summoner2 = "SummonerFlash", ribbon = 0, icon = 0, runes = new Dictionary<string, int>(), talents = new Dictionary<string, int>() }),
        game = new { map = 11, gameMode = "CLASSIC", dataPackage = "LeagueSandbox-Scripts" },
        gameInfo = new { MANACOSTS_ENABLED = true, COOLDOWNS_ENABLED = true, CHEATS_ENABLED = false, MINION_SPAWNS_ENABLED = false, CONTENT_PATH = Path.GetFullPath(args[0]), IS_DAMAGE_TEXT_GLOBAL = false }, forcedStart = 60
    });
    game = new GameServerLauncher(ushort.Parse(args[2]), config, 420).game;
    game.Start(); game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    var players = game.PlayerManager.GetPlayers().ToArray();
    var annie = players[0].Champion; var enemy = players[1].Champion;
    foreach (var player in players) { player.Champion.PauseAI(true); player.Champion.SetTargetUnit(null, true); player.Champion.UpdateMoveOrder(OrderType.Hold, false); }
    annie.SetPosition(new Vector2(7000, 7000)); enemy.SetPosition(new Vector2(7850, 7000));
    void Advance(float ms) { while (ms > 0) { var step = Math.Min(25, ms); game.Update(step); ms -= step; } }
    bool Until(Func<bool> predicate, float ms) { while (!predicate() && ms > 0) { Advance(25); ms -= 25; } return predicate(); }
    void GainLevel(byte level)
    {
        // Normal XP/level-up path, controlled award; no direct level or stat assignment.
        annie.AddExperience(game.Map.MapData.ExpCurve[level - 2] - annie.Stats.Experience, false);
    }
    bool UpgradeR() => game.RequestHandler.OnMessage(annie.ClientId, new UpgradeSpellReq(3, false));
    bool CastR(Vector2 position)
    {
        var spell = annie.Spells[3];
        var accepted = game.RequestHandler.OnMessage(annie.ClientId, new CastSpellRequest(3, false, false, position, position, 0));
        if (accepted)
        {
            Until(() => spell.State != SpellState.STATE_CASTING, 1000);
            // A zero-cooldown Guide still transitions COOLDOWN -> READY on
            // the next normal update. Separate legal requests by that tick.
            Advance(25);
        }
        return accepted;
    }
    bool Canonical(Spell spell) => spell.CastInfo.SpellSlot == 3 && !annie.Spells.Any(entry => entry.Key != 3 && ReferenceEquals(entry.Value, spell));
    Advance(100); GainLevel(6);
    var beforeLearning = annie.SkillPoints;
    Check("level6_R1_handler_upgrade", annie.Stats.Level == 6 && UpgradeR() && annie.SkillPoints == beforeLearning - 1 && annie.Spells[3].CastInfo.SpellLevel == 1,
        new { annie.Stats.Level, beforeLearning, after = annie.SkillPoints, rank = annie.Spells[3].CastInfo.SpellLevel });
    var original = annie.Spells[3];
    var prototypes = annie.Spells.Where(entry => entry.Key >= (short)SpellSlotType.ExtraSlots && entry.Value.SpellName == "InfernalGuardianGuide")
        .Select(entry => (entry.Key, spell: entry.Value, rank: entry.Value.CastInfo.SpellLevel, internalSlot: entry.Value.CastInfo.SpellSlot)).ToArray();
    Check("extra_guide_prototype_present", prototypes.Length > 0, prototypes.Select(p => new { slot = p.Key, rank = p.rank, p.internalSlot }).ToArray());
    Check("R1_real_handler_cast", CastR(new Vector2(7150, 7000)), new { original.SpellName });
    Check("live_pet_and_transformed_R", Until(() => annie.GetPet() != null && annie.Spells[3].SpellName == "InfernalGuardianGuide", 1000),
        new { pet = annie.GetPet()?.Model, spell = annie.Spells[3].SpellName });
    var pet = annie.GetPet() ?? throw new Exception("Tibbers not created");
    var guide = annie.Spells[3]; var guideObservedAt = game.GameTime;
    Check("guide_owns_canonical_slot3", Canonical(guide) && !ReferenceEquals(guide, original) && guide.CastInfo.SpellLevel == 1,
        new { slot = guide.CastInfo.SpellSlot, rank = guide.CastInfo.SpellLevel, aliases = annie.Spells.Where(entry => ReferenceEquals(entry.Value, guide)).Select(entry => entry.Key).ToArray() });
    Check("independent_rank1_cooldown120", Math.Abs(original.CurrentCooldown - 120) < .05f && Math.Abs(annie.Stats.EffectiveCooldownReduction) < .001f,
        new { original.CurrentCooldown, annie.Stats.EffectiveCooldownReduction });
    void UpgradeWhileGuiding(byte level, byte expectedRank)
    {
        GainLevel(level); var points = annie.SkillPoints;
        var accepted = UpgradeR();
        Check("level" + level + "_real_upgrade_spends_one", accepted && annie.SkillPoints == points - 1 && annie.Spells[3].CastInfo.SpellLevel == expectedRank,
            new { accepted, annie.Stats.Level, pointsBefore = points, pointsAfter = annie.SkillPoints, rank = annie.Spells[3].CastInfo.SpellLevel });
        Check("level" + level + "_same_live_pet_and_canonical_guide", ReferenceEquals(annie.GetPet(), pet) && !pet.IsDead && annie.Spells[3].SpellName == "InfernalGuardianGuide" && Canonical(annie.Spells[3]),
            new { pet.IsDead, petRemoved = pet.IsToRemove(), slot = annie.Spells[3].CastInfo.SpellSlot, spell = annie.Spells[3].SpellName });
        var start = pet.Position; var destination = new Vector2(7350, 7200);
        Check("level" + level + "_Guide_handler_move", CastR(destination), new { destination = destination.ToString() });
        Check("level" + level + "_Guide_moves_pet", Until(() => Vector2.Distance(start, pet.Position) > 15, 1000) && (pet.MoveOrder == OrderType.PetHardMove || pet.Waypoints.Count > 1),
            new { start = start.ToString(), end = pet.Position.ToString(), pet.MoveOrder, waypoints = pet.Waypoints.Count });
        // The ordinary AI movement tick can normalize the requested PetHardAttack
        // into AttackTo while retaining its target. Check the effective command.
        Check("level" + level + "_Guide_handler_attack", CastR(enemy.Position) && pet.TargetUnit == enemy && (pet.MoveOrder == OrderType.PetHardAttack || pet.MoveOrder == OrderType.AttackTo),
            new { target = pet.TargetUnit?.NetId, expectedTarget = enemy.NetId, pet.MoveOrder, aiState = pet.GetAIState() });
        // Real move command cancels the just-tested attack before a kill can add uncontrolled XP.
        Check("level" + level + "_Guide_handler_stop_attack", CastR(new Vector2(7150, 7350)) && pet.TargetUnit == null, new { target = pet.TargetUnit?.NetId, pet.MoveOrder });
    }
    UpgradeWhileGuiding(11, 2);
    if (scenario == "rank3") UpgradeWhileGuiding(16, 3);
    enemy.SetPosition(new Vector2(10000, 10000)); Advance(25);
    var expectedRank = scenario == "rank3" ? 3 : 2;
    Check("extra_prototype_not_mutated", prototypes.All(p => p.spell.CastInfo.SpellLevel == p.rank && p.spell.CastInfo.SpellSlot == p.internalSlot),
        prototypes.Select(p => new { slot = p.Key, beforeRank = p.rank, afterRank = p.spell.CastInfo.SpellLevel, internalSlot = p.spell.CastInfo.SpellSlot }).ToArray());
    Check("pet_expires_through_world_updates", Until(() => annie.GetPet() == null, 46000), new { elapsed = game.GameTime - guideObservedAt });
    var restored = annie.Spells[3];
    Check("original_R_restored_with_upgraded_rank", restored.SpellName == "InfernalGuardian" && restored.CastInfo.SpellLevel == expectedRank && Canonical(restored) && !ReferenceEquals(restored, guide) && (pet.IsDead || pet.IsToRemove()),
        new { restored.SpellName, restored.CastInfo.SpellLevel, restored.CastInfo.SpellSlot, pet.IsDead, petRemoved = pet.IsToRemove() });
    var elapsedSeconds = (game.GameTime - guideObservedAt) / 1000;
    var expectedRemaining = 120 - elapsedSeconds; // Initial rank1 cast, not the upgraded rank's fresh CD.
    Check("original_cast_cooldown_elapsed_once", Math.Abs(restored.CurrentCooldown - expectedRemaining) < .10f && Math.Abs(restored.GetCooldown() - (expectedRank == 2 ? 100 : 80)) < .01f,
        new { restored.CurrentCooldown, expectedRemaining, elapsedSeconds, newRankFullCooldown = restored.GetCooldown() });
    var beforeSecond = restored.CurrentCooldown; Advance(1000);
    Check("restored_cooldown_ticks_once", Math.Abs(beforeSecond - restored.CurrentCooldown - 1) < .02f, new { beforeSecond, after = restored.CurrentCooldown });
}
catch (Exception error) { failures.Add("exception"); checks["exception"] = error.ToString(); Console.Error.WriteLine(error); }
finally { game?.Stop(); }
Check("no_script_errors", errors.Errors.Count == 0, errors.Errors);
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1], JsonSerializer.Serialize(new { scenario, fixture = "Controlled XP awards through AddExperience; real upgrade/cast request handlers, normal stats/items/pages. Positions and paused AI are preparation. Not a complete match.", engineSha256 = core, passed_all = failures.Count == 0, failures, checks }, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;

sealed class ErrorCapture : log4net.Appender.AppenderSkeleton
{
    public List<string> Errors { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent item) { if (item.Level >= log4net.Core.Level.Error) Errors.Add(item.RenderedMessage + " " + item.GetExceptionString()); }
}
