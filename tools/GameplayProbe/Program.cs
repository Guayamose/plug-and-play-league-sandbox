using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;

if (args.Length < 2 || args.Length > 3)
{
    Console.Error.WriteLine("Usage: GameplayProbe <config.json> <results.json> [port]");
    return 2;
}

var results = new Dictionary<string, object?>();
var failures = new List<string>();
void Check(string key, bool passed, object? observed)
{
    results[key] = new { passed, observed };
    if (!passed) failures.Add(key);
    Console.WriteLine($"PROBE {key}: {(passed ? "PASS" : "FAIL")} observed={observed}");
}

try
{
    var launcher = new GameServerLauncher(args.Length == 3 ? ushort.Parse(args[2]) : (ushort)55120, File.ReadAllText(args[0]));
    var game = launcher.game;
    if (game.Map == null || game.ObjectManager == null)
        throw new InvalidOperationException("Game server did not initialize fully; see server logs.");
    var player = game.PlayerManager.GetPlayers().Single();
    var champ = player.Champion;
    var spell = champ.Spells[0];
    if (game.Map.Id != 11 || champ.Model != "Ezreal" || spell.SpellName != "EzrealMysticShot")
        throw new InvalidOperationException("This probe requires one Ezreal on map 11.");
    spell.LevelUp();
    game.Start();

    // All three options must be active for a normal game. These checks are
    // followed by behavioral assertions, not only inspection of the flags.
    Check("mana_flag", game.Config.GameFeatures.HasFlag(FeatureFlags.EnableManaCosts), game.Config.GameFeatures.ToString());
    Check("cooldown_flag", game.Config.GameFeatures.HasFlag(FeatureFlags.EnableCooldowns), game.Config.GameFeatures.ToString());
    Check("minion_flag", game.Config.GameFeatures.HasFlag(FeatureFlags.EnableLaneMinions), game.Config.GameFeatures.ToString());

    var origin = champ.Position;
    var target = origin + new Vector2(300f, 100f);
    var initialMana = champ.Stats.CurrentMana;
    var spellCost = spell.SpellData.ManaCost[spell.CastInfo.SpellLevel] * (1 - champ.Stats.SpellCostReduction);
    var accepted = champ.CanCast(spell) && spell.Cast(target, target);
    var manaAfterCast = champ.Stats.CurrentMana;
    Check("cast_accepted", accepted, new { level = spell.CastInfo.SpellLevel, spell = spell.SpellName, state = spell.State.ToString() });
    Check("mana_consumed", accepted && spellCost > 0 && Math.Abs((initialMana - manaAfterCast) - spellCost) < 0.01f,
        new { initialMana, manaAfterCast, expectedCost = spellCost });

    var startTime = game.GameTime;
    for (int i = 0; i < 20 && spell.State != SpellState.STATE_COOLDOWN; i++) game.Update(50f);
    var cdAtStart = spell.CurrentCooldown;
    var cooldownStartTime = game.GameTime;
    Check("cooldown_starts", spell.State == SpellState.STATE_COOLDOWN && Math.Abs(cdAtStart - 6f) < 0.01f,
        new { state = spell.State.ToString(), cooldown = cdAtStart, expectedSeconds = 6 });
    var blockedDuringCooldown = !spell.Cast(target, target);
    Check("cast_blocked_during_cooldown", blockedDuringCooldown, new { state = spell.State.ToString(), remaining = spell.CurrentCooldown });
    for (int i = 0; i < 300 && spell.State != SpellState.STATE_READY; i++) game.Update(50f);
    var cooldownElapsedMs = game.GameTime - cooldownStartTime;
    Check("cooldown_expires", spell.State == SpellState.STATE_READY && Math.Abs(cooldownElapsedMs - 6000f) <= 50f,
        new { state = spell.State.ToString(), remaining = spell.CurrentCooldown, elapsedMs = cooldownElapsedMs, gameTime = game.GameTime });
    champ.Stats.CurrentMana = 0;
    Check("cast_blocked_without_mana", !spell.Cast(target, target), new { mana = champ.Stats.CurrentMana, cost = spellCost });
    champ.Stats.CurrentMana = champ.Stats.ManaPoints.Total;
    Check("cast_allowed_after_cooldown", champ.CanCast(spell) && spell.Cast(target, target), new { spell.State, champ.Stats.CurrentMana });
    Check("fixed_game_time_steps", game.GameTime > startTime && Math.Abs(game.GameTime / 50f - MathF.Round(game.GameTime / 50f)) < 0.01f, game.GameTime);

    // On map 11, first wave is scheduled at 90 s. Stop at 92 s, before
    // minions can plausibly leave the map. Count only lane minions, not camps.
    int CountLaneMinions() => game.ObjectManager.GetObjects().Values.OfType<LaneMinion>().Count();
    while (game.GameTime < 89500f) game.Update(100f);
    var before = CountLaneMinions();
    while (game.GameTime < 92000f) game.Update(100f);
    var after = CountLaneMinions();
    var byTeam = game.ObjectManager.GetObjects().Values.OfType<LaneMinion>()
        .GroupBy(x => x.Team.ToString()).ToDictionary(x => x.Key, x => x.Count());
    Check("lane_minions_spawn", before == 0 && after > 0,
        new { before, after, byTeam, gameTime = game.GameTime });
    while (game.GameTime < 95000f) game.Update(100f);
    var wave = game.ObjectManager.GetObjects().Values.OfType<LaneMinion>().ToList();
    var byBarracks = wave.GroupBy(x => x.BarracksName).ToDictionary(x => x.Key, x => x.Count());
    var expectedBarracks = new HashSet<string>
    {
        "__P_Chaos_Spawn_Barracks__R01", "__P_Chaos_Spawn_Barracks__C01", "__P_Chaos_Spawn_Barracks__L01",
        "__P_Order_Spawn_Barracks__R01", "__P_Order_Spawn_Barracks__C01", "__P_Order_Spawn_Barracks__L01"
    };
    var correctTeams = wave.Count(x => x.Team == TeamId.TEAM_BLUE) == 18
        && wave.Count(x => x.Team == TeamId.TEAM_PURPLE) == 18
        && wave.All(x => x.Team == TeamId.TEAM_BLUE
            ? x.BarracksName.StartsWith("__P_Order_") : x.BarracksName.StartsWith("__P_Chaos_"));
    Check("first_wave_all_lanes", wave.Count == 36 && expectedBarracks.SetEquals(byBarracks.Keys)
        && byBarracks.Values.All(x => x == 6) && correctTeams,
        new { total = wave.Count, byBarracks, correctTeams, gameTime = game.GameTime });
    var firstPositions = wave.ToDictionary(x => x.NetId, x => x.Position);
    while (game.GameTime < 96000f) game.Update(100f);
    var moved = game.ObjectManager.GetObjects().Values.OfType<LaneMinion>()
        .Count(x => firstPositions.TryGetValue(x.NetId, out var start) && Vector2.Distance(start, x.Position) > 1f);
    Check("lane_minions_move", moved == 36, new { moved, expected = 36, gameTime = game.GameTime });
}
catch (Exception e)
{
    failures.Add("exception");
    results["exception"] = e.ToString();
    Console.Error.WriteLine(e);
}

results["failed_checks"] = failures;
results["passed_all"] = failures.Count == 0;
File.WriteAllText(args[1], JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;
