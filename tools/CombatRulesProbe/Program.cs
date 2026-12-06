using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameServerCore.Enums;
using GameServerCore.Packets.PacketDefinitions.Requests;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.Packets.PacketHandlers;

if (args.Length < 2 || args.Length > 3)
{
    Console.Error.WriteLine("Usage: CombatRulesProbe <map11-base-config.json> <results.json> [port]");
    return 2;
}
var checks = new Dictionary<string, object?>();
var failures = new List<string>();
var owner = new object();
void Check(string name, bool ok, object observed)
{
    checks[name] = new { passed = ok, observed };
    if (!ok) failures.Add(name);
    Console.WriteLine($"COMBAT {name}: {(ok ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}");
}
try
{
    var config = JsonNode.Parse(File.ReadAllText(args[0]))!.AsObject();
    var template = config["players"]![0]!.ToJsonString();
    var players = new JsonArray();
    foreach (var (id, champion, team) in new[] { (1, "Garen", "BLUE"), (2, "Ezreal", "PURPLE") })
    {
        var player = JsonNode.Parse(template)!.AsObject();
        player["playerId"] = id;
        player["name"] = "CombatProbe" + champion;
        player["champion"] = champion;
        player["team"] = team;
        player["runes"] = new JsonObject();
        player["talents"] = new JsonObject();
        players.Add(player);
    }
    config["players"] = players;
    const int seed = 420;
    checks["scenario"] = new { seed, tickMilliseconds = 10, melee = "Garen", ranged = "Ezreal", attackDamage = 100, health = 10000 };
    var launcher = new GameServerLauncher(args.Length == 3 ? ushort.Parse(args[2]) : (ushort)55141, config.ToJsonString(), seed);
    var game = launcher.game;
    if (game.Map?.Id != 11 || game.ObjectManager == null) throw new InvalidOperationException("Map 11 did not initialize.");
    game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    game.Start();
    var garen = game.PlayerManager.GetPlayers().Single(p => p.Champion.Model == "Garen").Champion;
    var ezreal = game.PlayerManager.GetPlayers().Single(p => p.Champion.Model == "Ezreal").Champion;
    var handler = new HandleMove(game);
    var origin = game.Map.NavigationGrid.GetClosestTerrainExit(new Vector2(7000, 7000), 100);
    int User(Champion c) => game.PlayerManager.GetPlayers().Single(p => p.Champion == c).ClientId;
    Vector2 Centered(Vector2 position) => (position - game.Map.NavigationGrid.MiddleOfMap) / 2;
    bool Order(Champion champion, OrderType order, Champion? target = null) => handler.HandlePacket(User(champion),
        new MovementRequest(order, champion.Position, target?.NetId ?? 0, 0, false,
            new List<Vector2> { Centered(champion.Position), Centered(target?.Position ?? champion.Position) }));
    void Advance(float milliseconds)
    {
        var end = game.GameTime + milliseconds;
        while (game.GameTime < end) game.Update(Math.Min(10, end - game.GameTime));
    }
    bool Until(Func<bool> predicate, float limit)
    {
        var end = game.GameTime + limit;
        while (!predicate() && game.GameTime < end) game.Update(10);
        return predicate();
    }
    void Prepare(Champion attacker, Champion target, float distance)
    {
        foreach (var c in new[] { attacker, target })
        {
            c.SetTargetUnit(null, true);
            c.UpdateMoveOrder(OrderType.Hold, true);
            c.CancelAutoAttack(true, true);
            c.Stats.HealthPoints.BaseValue = 10000;
            c.Stats.CurrentHealth = 10000;
            c.Stats.HealthRegeneration.BaseValue = 0;
            c.Stats.Armor.BaseValue = 0;
            c.Stats.MagicResist.BaseValue = 0;
            c.Stats.AttackDamage.BaseValue = 100;
            c.Stats.CriticalChance.BaseValue = 0;
            c.ClearShields();
        }
        attacker.SetPosition(origin);
        target.SetPosition(game.Map.NavigationGrid.GetClosestTerrainExit(origin + new Vector2(distance, 0), target.PathfindingRadius));
        attacker.SetVisibleByTeam(target.Team);
        target.SetVisibleByTeam(attacker.Team);
        Advance(100);
    }
    foreach (var (attacker, target, distance) in new[] { (garen, ezreal, 100f), (ezreal, garen, 450f) })
    {
        Prepare(attacker, target, distance);
        var launches = new List<float>();
        var hits = new List<float>();
        var hitDamage = new List<float>();
        ApiEventManager.OnLaunchAttack.AddListener(owner, attacker, s => launches.Add(game.GameTime));
        ApiEventManager.OnTakeDamage.AddListener(owner, target, d => { hits.Add(game.GameTime); hitDamage.Add(d.HealthDamage); });
        var start = game.GameTime;
        Check(attacker.Model + "_attack_order_accepted", Order(attacker, OrderType.AttackTo, target), new { attacker.Model, distance });
        var sawMissile = false;
        var end = game.GameTime + 5000;
        while (hits.Count == 0 && game.GameTime < end)
        {
            game.Update(10);
            sawMissile |= game.ObjectManager.GetObjects().Values.OfType<SpellMissile>().Any(m => m.IsAutoAttack && m.CastInfo.Owner == attacker);
        }
        Check(attacker.Model + "_windup_and_hit", launches.Count > 0 && hits.Count > 0 && launches[0] > start && hits[0] >= launches[0],
            new { start, launches, hits, hitDamage, sawMissile, attacker.IsMelee });
        Check(attacker.Model + "_damage_numeric", hitDamage.Count == 1 && Math.Abs(hitDamage[0] - 100) < 0.01f, new { hitDamage });
        Check(attacker.Model + "_delivery_type", attacker.IsMelee ? !sawMissile : sawMissile && hits.Count > 0 && hits[0] > launches[0], new { sawMissile, launches, hits });
        attacker.SetTargetUnit(null, true);
        Order(attacker, OrderType.Stop);
        Advance(2000);
        ApiEventManager.RemoveAllListenersForOwner(owner);
    }
    // Stop enters through the packet handler while the unit is standing still,
    // specifically exercising cancellation when its waypoint path has ended.
    Prepare(garen, ezreal, 100);
    var cancelledHits = 0;
    ApiEventManager.OnTakeDamage.AddListener(owner, ezreal, d => cancelledHits++);
    Order(garen, OrderType.AttackTo, ezreal);
    var windingUp = Until(() => garen.AutoAttackSpell.State == SpellState.STATE_CASTING, 2000);
    Order(garen, OrderType.Stop);
    Advance(2000);
    Check("stop_cancels_standing_windup", windingUp && cancelledHits == 0 && garen.TargetUnit == null,
        new { windingUp, cancelledHits, target = garen.TargetUnit?.Model, order = garen.MoveOrder.ToString() });
    ApiEventManager.RemoveAllListenersForOwner(owner);

    Prepare(ezreal, garen, 450);
    ezreal.Stats.AttackSpeedFlat = 2;
    ezreal.Stats.CriticalChance.BaseValue = 1;
    var launchedCritical = new List<bool>();
    var received = new List<(float damage, string result)>();
    foreach (var spell in ezreal.Spells.Values.Where(s => s.CastInfo.IsAutoAttack))
        ApiEventManager.OnLaunchMissile.AddListener(owner, spell, (s, missile) =>
        {
            missile.SetSpeed(150);
            launchedCritical.Add(missile.IsCriticalAttack);
            ezreal.Stats.CriticalChance.BaseValue = 0;
        });
    ApiEventManager.OnTakeDamage.AddListener(owner, garen, d => received.Add((d.HealthDamage, d.DamageResultType.ToString())));
    Order(ezreal, OrderType.AttackTo, garen);
    Until(() => launchedCritical.Count >= 2, 3000);
    Order(ezreal, OrderType.Stop);
    Advance(5000);
    Check("overlapping_projectiles_preserve_critical_result", launchedCritical.Count >= 2 && launchedCritical[0] && !launchedCritical[1]
        && received.Count >= 2 && Math.Abs(received[0].damage - 200) < 0.01f && Math.Abs(received[1].damage - 100) < 0.01f,
        new { launchedCritical, received = received.Select(h => new { h.damage, h.result }) });
    ApiEventManager.RemoveAllListenersForOwner(owner);

    Prepare(garen, ezreal, 1000);
    garen.SetStatus(StatusFlags.CanMove, false);
    var rangeHits = 0;
    ApiEventManager.OnTakeDamage.AddListener(owner, ezreal, d => rangeHits++);
    Order(garen, OrderType.AttackTo, ezreal);
    Advance(2000);
    Check("out_of_range_immobile_attacker_cannot_hit", rangeHits == 0, new { rangeHits, distance = Vector2.Distance(garen.Position, ezreal.Position), range = garen.Stats.Range.Total });
    garen.SetStatus(StatusFlags.CanMove, true);
    ApiEventManager.RemoveAllListenersForOwner(owner);
    foreach (var speed in new[] { 0.5f, 1f })
    {
        Prepare(garen, ezreal, 100);
        garen.Stats.AttackSpeedFlat = speed;
        var hitTimes = new List<float>();
        ApiEventManager.OnTakeDamage.AddListener(owner, ezreal, d => hitTimes.Add(game.GameTime));
        Order(garen, OrderType.AttackTo, ezreal);
        Until(() => hitTimes.Count >= 3, 7000);
        Order(garen, OrderType.Stop);
        var intervals = hitTimes.Zip(hitTimes.Skip(1), (first, second) => second - first).ToArray();
        Check("attack_period_" + speed, intervals.Length == 2 && intervals.All(i => Math.Abs(i - 1000 / speed) <= 20),
            new { attackSpeed = garen.Stats.GetTotalAttackSpeed(), expectedPeriodMilliseconds = 1000 / speed, hitTimes, intervals });
        ApiEventManager.RemoveAllListenersForOwner(owner);
    }

    Prepare(garen, ezreal, 800);
    ApiFunctionManager.ForceMovement(garen, ezreal, "", 100, 0, 0, 0, 1.25f);
    var timedStart = garen.Position;
    var timeLimit = garen.MovementParameters;
    Advance(500);
    Check("follow_time_seconds_still_active_at_half_second", garen.MovementParameters != null && Math.Abs(Vector2.Distance(timedStart, garen.Position) - 50) < .1f,
        new { travelled = Vector2.Distance(timedStart, garen.Position), maximumSeconds = timeLimit?.FollowTravelTime, elapsedMilliseconds = timeLimit?.ElapsedTime });
    Advance(750);
    Check("follow_time_seconds_stops_at_1_25_seconds", garen.MovementParameters == null && Math.Abs(Vector2.Distance(timedStart, garen.Position) - 125) < .1f && Math.Abs(timeLimit!.ElapsedTime - 1250) < .1f,
        new { travelled = Vector2.Distance(timedStart, garen.Position), elapsedMilliseconds = timeLimit?.ElapsedTime });

    Prepare(garen, ezreal, 800);
    var interruptions = 0;
    ApiEventManager.OnMoveFailure.AddListener(owner, garen, u => interruptions++);
    ApiFunctionManager.ForceMovement(garen, ezreal, "", 1000, 0, 0, 0, 1.25f);
    Advance(50);
    var knockedUp = garen.ApplyKnockup(.2f, ezreal);
    Check("knockup_interrupts_follow_dash", knockedUp && garen.IsAirborne && garen.MovementParameters == null && interruptions == 1,
        new { knockedUp, garen.IsAirborne, interruptions });
    ApiEventManager.RemoveAllListenersForOwner(owner);
    Advance(200);
    Prepare(garen, ezreal, 800);
    using (var immunity = garen.BeginCrowdControlImmunity(CrowdControlImmunityType.Displacement))
    {
        ApiFunctionManager.ForceMovement(garen, ezreal, "", 1000, 0, 0, 0, 1.25f);
        Advance(50);
        var rejected = !garen.ApplyKnockup(.2f, ezreal);
        Check("displacement_immunity_preserves_follow_dash", rejected && garen.MovementParameters != null,
            new { rejected, active = garen.MovementParameters != null });
        Advance(1000);
    }

    Prepare(garen, ezreal, 100);
    var knockbackEnd = ezreal.Position + new Vector2(100, 0);
    var acceptedKnockback = ezreal.ApplyKnockback(knockbackEnd, .25f, garen);
    Advance(250);
    Check("knockback_duration_and_endpoint", acceptedKnockback && ezreal.MovementParameters == null && Vector2.Distance(ezreal.Position, knockbackEnd) < .1f,
        new { acceptedKnockback, distanceToEnd = Vector2.Distance(ezreal.Position, knockbackEnd) });

    var nav = game.Map.NavigationGrid;
    (Vector2 start, Vector2 end)? wall = null;
    for (float x = 2000; x < 12000 && wall == null; x += 100)
        for (float y = 2000; y < 12000 && wall == null; y += 100)
        {
            var from = new Vector2(x, y);
            var to = from + new Vector2(800, 0);
            if (nav.IsWalkable(from, garen.PathfindingRadius) && nav.IsWalkable(to, garen.PathfindingRadius)
                && nav.CastCircle(from, to, garen.PathfindingRadius)) wall = (from, to);
        }
    if (wall == null) throw new InvalidOperationException("Could not locate a wall regression segment on map 11.");
    Prepare(garen, ezreal, 1000);
    garen.SetTargetUnit(null, true);
    garen.SetPosition(wall.Value.start);
    ApiFunctionManager.ForceMovement(garen, "", wall.Value.end, 10000, 0, 0, 0,
        movementType: ForceMovementType.FIRST_WALL_HIT);
    Advance(100);
    Check("first_wall_hit_cannot_tunnel_through_terrain", garen.MovementParameters == null
        && !nav.CastCircle(wall.Value.start, garen.Position, garen.PathfindingRadius)
        && Vector2.Distance(garen.Position, wall.Value.end) > 1,
        new { start = wall.Value.start.ToString(), end = wall.Value.end.ToString(), stopped = garen.Position.ToString() });
    garen.TeleportTo(wall.Value.end);
    Check("blink_is_distinct_from_wall_blocked_dash", Vector2.Distance(garen.Position, wall.Value.end) < .1f,
        new { position = garen.Position.ToString(), end = wall.Value.end.ToString() });

    Prepare(garen, ezreal, 800);
    var successes = 0;
    var failuresOnDeath = 0;
    ApiEventManager.OnMoveSuccess.AddListener(owner, garen, u => successes++);
    ApiEventManager.OnMoveFailure.AddListener(owner, garen, u => failuresOnDeath++);
    ApiFunctionManager.ForceMovement(garen, ezreal, "", 100, 0, 0, 0, 1.25f);
    Advance(100);
    ezreal.TakeDamage(garen, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
    Advance(10);
    Check("dead_follow_target_aborts_without_success", ezreal.IsDead && garen.MovementParameters == null && successes == 0 && failuresOnDeath == 1,
        new { ezreal.IsDead, successes, failuresOnDeath });
    ApiEventManager.RemoveAllListenersForOwner(owner);
    game.Stop();
}
catch (Exception error)
{
    failures.Add("exception");
    checks["exception"] = error.ToString();
    Console.Error.WriteLine(error);
}
finally { ApiEventManager.RemoveAllListenersForOwner(owner); }
checks["failed_checks"] = failures;
checks["passed_all"] = failures.Count == 0;
File.WriteAllText(args[1], JsonSerializer.Serialize(checks, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;
