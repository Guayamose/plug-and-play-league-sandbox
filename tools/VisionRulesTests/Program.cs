using System.Numerics;
using System.Reflection;
using System.Text.Json;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.Content.Navigation;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;

if (args.Length < 3 || args.Length > 4)
{
    Console.Error.WriteLine("Usage: VisionRulesTests <map11-config.json> <results.json> <case> [port]"); return 2;
}
var results = new Dictionary<string, object?>();
var failures = new List<string>();
void Check(string name, bool passed, object? observed = null)
{
    results[name] = new { passed, observed };
    if (!passed) failures.Add(name);
    Console.WriteLine($"VISION {name}: {(passed ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}");
}
try
{
    var game = new GameServerLauncher(args.Length > 3 ? ushort.Parse(args[3]) : (ushort)55138, File.ReadAllText(args[0]), 113).game;
    if (game.Map?.Id != 11 || game.ObjectManager == null) throw new InvalidOperationException("Initialized Map11 required.");
    var manager = game.ObjectManager;
    var nav = game.Map.NavigationGrid;
    var blue = game.PlayerManager.GetPlayers().Where(p => p.Team == TeamId.TEAM_BLUE).Select(p => p.Champion).ToArray();
    var purple = game.PlayerManager.GetPlayers().Where(p => p.Team == TeamId.TEAM_PURPLE).Select(p => p.Champion).ToArray();
    if (blue.Length < 2 || purple.Length < 2) throw new InvalidOperationException("Requires two champions on each team.");
    var observer = blue[0]; var ally = blue[1]; var enemy = purple[0]; var neighbor = purple[1];
    var providers = (Dictionary<TeamId, List<GameObject>>)typeof(ObjectManager).GetField("_visionProviders", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(manager)!;
    void ClearProviders() { foreach (var list in providers.Values) list.Clear(); }
    void Observe(GameObject source) { manager.AddVisionProvider(source, TeamId.TEAM_BLUE); }
    bool Seen(GameObject target) => manager.PlayerHasVisionOn(observer, target);
    void Positions(Vector2 from, Vector2 to) { observer.SetPosition(from, false); enemy.SetPosition(to, false); }
    bool Open(NavigationGridCell? cell) => cell != null && nav.IsWalkable(cell.GetCenter(), translate: false) && !cell.HasFlag(NavigationGridCellFlags.HAS_GRASS);
    Vector2 World(NavigationGridCell cell) => nav.TranslateFromNavGrid(cell.Locator);
    (Vector2 from, Vector2 to) FindOpenPair(int distanceCells = 4)
    {
        foreach (var cell in nav.Cells)
        {
            if (!Open(cell)) continue;
            var other = nav.GetCell((short)(cell.Locator.X + distanceCells), cell.Locator.Y);
            if (!Open(other)) continue;
            var from = World(cell); var to = World(other!);
            if (!nav.CastRay(from, to, checkVisible: true)) return (from, to);
        }
        throw new InvalidOperationException("No open real-grid fixture found.");
    }
    (Vector2 outside, Vector2 inside, Vector2 deeper) FindBrush()
    {
        foreach (var cell in nav.Cells)
        {
            if (cell == null || !cell.HasFlag(NavigationGridCellFlags.HAS_GRASS) || !nav.IsWalkable(cell.GetCenter(), translate: false)) continue;
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var outside = nav.GetCell((short)(cell.Locator.X + dx), (short)(cell.Locator.Y + dy));
                var deeper = nav.GetCell((short)(cell.Locator.X - dx), (short)(cell.Locator.Y - dy));
                if (Open(outside) && deeper != null && deeper.HasFlag(NavigationGridCellFlags.HAS_GRASS)
                    && nav.IsWalkable(deeper.GetCenter(), translate: false)) return (World(outside!), World(cell), World(deeper));
            }
        }
        throw new InvalidOperationException("No real brush boundary fixture found.");
    }
    var open = FindOpenPair();
    Positions(open.from, open.to);
    neighbor.SetPosition(open.to + new Vector2(20, 0), false);
    ClearProviders(); Observe(observer);
    switch (args[2])
    {
        case "range":
            Check("enemy_inside_radius_visible", Seen(enemy));
            Positions(open.from, open.from + new Vector2(observer.VisionRadius + 1, 0));
            Check("enemy_outside_radius_hidden", !Seen(enemy));
            enemy.SetPosition(open.from, false);
            Check("coincident_positions_do_not_nan", Seen(enemy));
            break;
        case "teams":
            Check("blue_sees_enemy_from_blue_provider", manager.TeamHasVisionOn(TeamId.TEAM_BLUE, enemy));
            Check("purple_does_not_share_blue_provider", !manager.TeamHasVisionOn(TeamId.TEAM_PURPLE, observer));
            ClearProviders();
            Check("own_champion_visible_without_providers", manager.TeamHasVisionOn(TeamId.TEAM_BLUE, ally));
            Check("enemy_hidden_without_providers", !Seen(enemy));
            break;
        case "wall":
        {
            var found = false;
            foreach (var cell in nav.Cells.Where(Open))
            {
                var other = nav.GetCell((short)(cell.Locator.X + 8), cell.Locator.Y);
                if (!Open(other)) continue;
                var from = World(cell); var to = World(other!);
                if (!nav.CastRay(from, to, checkVisible: true)) continue;
                Positions(from, to); found = true; break;
            }
            if (!found) throw new InvalidOperationException("No wall fixture found.");
            Check("terrain_blocks_sight", !Seen(enemy), new { from = new { observer.Position.X, observer.Position.Y }, to = new { enemy.Position.X, enemy.Position.Y } });
            var reveal = new Region(game, TeamId.TEAM_BLUE, observer.Position, visionRadius: 1100, revealStealth: true);
            Check("area_true_sight_does_not_see_through_walls", !Seen(enemy));
            break;
        }
        case "brush":
        {
            var brush = FindBrush(); Positions(brush.outside, brush.inside);
            Check("outside_cannot_see_inside_brush", !Seen(enemy));
            observer.SetPosition(brush.deeper, false);
            Check("same_brush_sees_inside", Seen(enemy));
            enemy.SetPosition(brush.outside, false);
            Check("inside_can_see_outside_brush", Seen(enemy));
            break;
        }
        case "brush_boundary":
        {
            var brush = FindBrush();
            var hiddenCenter = brush.inside + Vector2.Normalize(brush.outside - brush.inside) * nav.CellSize * 0.49f;
            Positions(brush.outside, hiddenCenter);
            Check("collision_radius_does_not_move_hidden_center_out_of_brush", !Seen(enemy));
            break;
        }
        case "brush_across":
        {
            var found = false;
            foreach (var cell in nav.Cells.Where(Open))
            {
                var next = nav.GetCell((short)(cell.Locator.X + 1), cell.Locator.Y);
                if (next == null || !next.HasFlag(NavigationGridCellFlags.HAS_GRASS)
                    || !nav.IsWalkable(next.GetCenter(), translate: false)) continue;
                for (var offset = 2; offset <= 18; offset++)
                {
                    var end = nav.GetCell((short)(cell.Locator.X + offset), cell.Locator.Y);
                    if (end == null || !nav.IsWalkable(end.GetCenter(), translate: false)) break;
                    if (!Open(end)) continue;
                    Positions(World(cell), World(end)); found = true; break;
                }
                if (found) break;
            }
            if (!found) throw new InvalidOperationException("No across-brush fixture found.");
            Check("brush_does_not_occlude_open_ground_beyond", Seen(enemy));
            break;
        }
        case "separate_brush":
        {
            // A controlled two-brush microfixture in an otherwise open real-map
            // rectangle. Its open margin prevents a connection outside the fixture.
            NavigationGridCell? anchor = null;
            foreach (var cell in nav.Cells.Where(Open))
            {
                var allOpen = true;
                for (var dx = 0; dx < 12 && allOpen; dx++)
                    for (var dy = 0; dy < 7; dy++)
                        if (!Open(nav.GetCell((short)(cell.Locator.X + dx), (short)(cell.Locator.Y + dy)))) { allOpen = false; break; }
                if (allOpen) { anchor = cell; break; }
            }
            if (anchor == null) throw new InvalidOperationException("No open rectangle for separate-brush microfixture.");
            for (var dx = 2; dx <= 9; dx++)
                for (var dy = 2; dy <= 4; dy++)
                    if (dx <= 4 || dx >= 7)
                    {
                        var cell = nav.GetCell((short)(anchor.Locator.X + dx), (short)(anchor.Locator.Y + dy));
                        cell.SetFlags(cell.Flags | NavigationGridCellFlags.HAS_GRASS);
                    }
            var first = nav.GetCell((short)(anchor.Locator.X + 3), (short)(anchor.Locator.Y + 3));
            var second = nav.GetCell((short)(anchor.Locator.X + 8), (short)(anchor.Locator.Y + 3));
            Positions(World(first), World(second));
            Check("separate_brushes_do_not_share_sight", !Seen(enemy));
            enemy.SetPosition(World(nav.GetCell((short)(anchor.Locator.X + 4), (short)(anchor.Locator.Y + 3))), false);
            Check("same_brush_still_shares_sight", Seen(enemy));
            break;
        }
        case "ward":
        {
            ClearProviders();
            var ward = new Minion(game, observer, open.from, "SightWard", "VisionFixture", team: TeamId.TEAM_BLUE, isWard: true, ignoreCollision: true);
            manager.AddObject(ward);
            Check("live_ward_grants_team_sight", Seen(enemy));
            var originalRadius = ward.VisionRadius;
            ward.SetVisionRadius(0);
            Check("zero_ward_radius_disables_sight", !Seen(enemy));
            ward.SetVisionRadius(originalRadius);
            Check("restored_ward_radius_restores_sight", Seen(enemy));
            typeof(AttackableUnit).GetProperty(nameof(AttackableUnit.IsDead))!.SetValue(ward, true);
            Check("dead_ward_does_not_grant_sight", !Seen(enemy));
            typeof(AttackableUnit).GetProperty(nameof(AttackableUnit.IsDead))!.SetValue(ward, false);
            var hiddenWard = new Minion(game, enemy, open.to, "SightWard", "HiddenWardFixture", team: TeamId.TEAM_PURPLE, isWard: true);
            manager.AddObject(hiddenWard); hiddenWard.SetStatus(StatusFlags.Stealthed, true);
            Check("ordinary_ward_cannot_detect_stealthed_ward", !Seen(hiddenWard));
            var trueSight = new Region(game, TeamId.TEAM_BLUE, open.from, visionRadius: 1100, revealStealth: true);
            Check("true_sight_detects_stealthed_ward", Seen(hiddenWard));
            trueSight.SetToRemove();
            Check("removing_true_sight_hides_ward_again", !Seen(hiddenWard));
            var visibleWard = new Minion(game, enemy, open.to, "VisionWard", "VisibleWardFixture", team: TeamId.TEAM_PURPLE, isWard: true);
            manager.AddObject(visibleWard);
            Check("visible_ward_detected_by_normal_sight", Seen(visibleWard));
            ward.SetToRemove();
            Check("removed_ward_stops_providing_sight", !Seen(visibleWard));
            break;
        }
        case "stealth":
            enemy.SetStatus(StatusFlags.Stealthed, true);
            Check("ordinary_sight_cannot_detect_stealth", !Seen(enemy));
            Check("own_team_knows_stealthed_ally", manager.TeamHasVisionOn(TeamId.TEAM_PURPLE, enemy));
            enemy.SetStatus(StatusFlags.Stealthed, false);
            Check("leaving_stealth_restores_sight", Seen(enemy));
            break;
        case "reveal":
        {
            enemy.SetStatus(StatusFlags.Stealthed, true);
            var region = new Region(game, TeamId.TEAM_BLUE, open.from, visionRadius: 1100, revealStealth: true);
            Check("true_sight_detects_stealth", Seen(enemy));
            region.SetToRemove();
            Check("removing_reveal_hides_stealth_immediately", !Seen(enemy));
            break;
        }
        case "specific":
        case "specific_zero":
        {
            ClearProviders();
            var marker = ApiFunctionManager.AddUnitPerceptionBubble(enemy, args[2] == "specific_zero" ? 0 : 500, 0, TeamId.TEAM_BLUE, false, enemy);
            Check("specific_marker_assigns_target", marker.VisionTarget == enemy);
            Check("specific_target_visible", Seen(enemy));
            Check("specific_marker_does_not_reveal_neighbor", !Seen(neighbor));
            enemy.SetStatus(StatusFlags.Stealthed, true);
            Check("normal_specific_reveal_does_not_detect_stealth", !Seen(enemy));
            break;
        }
        case "follow":
        {
            ClearProviders();
            var marker = ApiFunctionManager.AddUnitPerceptionBubble(enemy, 1, 0, TeamId.TEAM_BLUE, false, enemy);
            enemy.SetPosition(open.from, false); marker.Update(0);
            Check("bound_region_follows_target", marker.Position == enemy.Position && Seen(enemy));
            typeof(AttackableUnit).GetProperty(nameof(AttackableUnit.IsDead))!.SetValue(enemy, true);
            Check("bound_dead_source_stops_providing_sight", !Seen(enemy));
            break;
        }
        case "expiration":
        {
            ClearProviders();
            var region = new Region(game, TeamId.TEAM_BLUE, open.from, visionRadius: 1100, lifetime: 5);
            for (var i = 0; i < 49; i++) region.Update(100);
            Check("region_active_before_deadline", Seen(enemy) && !region.IsToRemove());
            region.Update(100);
            Check("region_expires_at_exact_5s", region.IsToRemove() && !Seen(enemy), region.GetTimeAlive());
            break;
        }
        case "removed":
            observer.SetToRemove();
            Check("removed_provider_stops_immediately", !Seen(enemy));
            Check("removed_object_hidden", !manager.TeamHasVisionOn(TeamId.TEAM_BLUE, observer));
            break;
        case "team_change":
        {
            ClearProviders();
            var region = new Region(game, TeamId.TEAM_BLUE, open.from, visionRadius: 1100);
            Check("original_team_has_region_vision", Seen(enemy));
            region.SetTeam(TeamId.TEAM_PURPLE);
            Check("changed_region_no_longer_shares_with_old_team", !Seen(enemy));
            region.SetTeam(TeamId.TEAM_NEUTRAL);
            Check("neutral_region_shares_with_both_teams", Seen(enemy) && manager.TeamHasVisionOn(TeamId.TEAM_PURPLE, observer));
            Observe(region); Observe(region);
            Check("provider_registration_is_idempotent", providers[TeamId.TEAM_BLUE].Count(p => p == region) == 1);
            region.SetToRemove();
            Check("removed_neutral_region_does_not_leak", !Seen(enemy));
            break;
        }
        case "near_sighted":
        {
            var far = FindOpenPair(4);
            observer.SetPosition(far.from + new Vector2(3000, 0), false);
            ally.SetPosition(far.from, false); enemy.SetPosition(far.to, false);
            ClearProviders(); Observe(ally);
            Check("shared_ally_vision_available_normally", Seen(enemy));
            observer.SetStatus(StatusFlags.NearSighted, true);
            Check("near_sight_removes_shared_vision", !Seen(enemy));
            observer.SetStatus(StatusFlags.NearSighted, false);
            Check("clearing_near_sight_restores_shared_vision", Seen(enemy));
            break;
        }
        case "private":
        {
            var ward = new Minion(game, observer, open.from, "SightWard", "PrivateVisionFixture",
                team: TeamId.TEAM_BLUE, isWard: true, visibilityOwner: observer);
            manager.AddObject(ward);
            Check("private_minion_visible_to_owner", Seen(ward));
            Check("private_minion_hidden_from_other_players_and_team", !manager.PlayerHasVisionOn(ally, ward)
                && !manager.PlayerHasVisionOn(enemy, ward) && !manager.TeamHasVisionOn(TeamId.TEAM_BLUE, ward));
            var particle = new Particle(game, observer, null, enemy.Position, "VisionFixture", teamOnly: TeamId.TEAM_BLUE, unitOnly: observer);
            Check("private_particle_owner_sees", Seen(particle));
            Check("private_particle_teammate_cannot_see", !manager.PlayerHasVisionOn(ally, particle));
            Check("private_particle_enemy_cannot_see", !manager.PlayerHasVisionOn(enemy, particle));
            Check("private_particle_not_exposed_via_team_query", !manager.TeamHasVisionOn(TeamId.TEAM_BLUE, particle));
            break;
        }
        case "particles":
        {
            var particle = new Particle(game, enemy, enemy, enemy, "VisionFixture");
            enemy.SetStatus(StatusFlags.Stealthed, true);
            Check("attached_particle_does_not_expose_hidden_enemy", !Seen(particle));
            enemy.SetStatus(StatusFlags.Stealthed, false);
            Check("attached_particle_visible_with_visible_enemy", Seen(particle));
            break;
        }
        case "turret":
        {
            var turret = manager.GetObjects().Values.OfType<BaseTurret>().Where(t => t.Team == TeamId.TEAM_PURPLE)
                .OrderByDescending(t => Vector2.DistanceSquared(t.Position, observer.Position)).First();
            Check("enemy_turret_public_render_flag_is_not_live_sight", !Seen(turret) && !manager.TeamHasVisionOn(TeamId.TEAM_BLUE, turret));
            Check("own_turret_remains_known", manager.TeamHasVisionOn(TeamId.TEAM_PURPLE, turret));
            break;
        }
        case "bounds":
            Check("right_column_does_not_wrap_to_next_row", nav.GetCell((short)nav.CellCountX, 0) == null);
            Check("top_row_out_of_bounds", nav.GetCell(0, (short)nav.CellCountY) == null);
            Check("nan_ray_is_blocked", nav.CastRay(new Vector2(float.NaN, 0), open.to, checkVisible: true));
            Check("infinite_destination_is_blocked", nav.CastRay(open.from, new Vector2(float.PositiveInfinity, 0), checkVisible: true));
            Check("same_cell_ray_is_finite_and_visible", !nav.CastRay(open.from, open.from, checkVisible: true));
            break;
        default: throw new ArgumentException("Unknown case: " + args[2]);
    }
}
catch (Exception e) { failures.Add("exception"); results["exception"] = e.ToString(); Console.Error.WriteLine(e); }
results["case"] = args[2]; results["failed_checks"] = failures; results["passed_all"] = failures.Count == 0;
File.WriteAllText(args[1], JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;
