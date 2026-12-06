using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using GameServerCore.Enums;
using GameServerCore.Packets.PacketDefinitions.Requests;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.Content.Navigation;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.Logging;
using log4net;
using log4net.Appender;
using log4net.Core;
using log4net.Repository.Hierarchy;

if (args.Length < 3) { Console.Error.WriteLine("VisionItemTests <config> <result.json> <case> [port]"); return 2; }
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var checks = new Dictionary<string, object>(); var failures = new List<string>();
void Check(string name, bool passed, object? value = null) { checks[name] = new { passed, value }; if (!passed) failures.Add(name); Console.WriteLine($"VISIONITEM {name}: {passed} {JsonSerializer.Serialize(value)}"); }
LoggerProvider.GetLogger();
var sink = new ErrorSink(); sink.ActivateOptions(); var logging = (Hierarchy)LogManager.GetRepository(Assembly.GetEntryAssembly());
logging.Root.AddAppender(sink); logging.Root.Level = Level.Warn; logging.Configured = true;
try
{
    var game = new GameServerLauncher(args.Length > 3 ? ushort.Parse(args[3]) : (ushort)55490, File.ReadAllText(args[0]), 420).game;
    game.Start(); game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    var actor = game.PlayerManager.GetPlayers().First(p => p.Team == TeamId.TEAM_BLUE).Champion;
    var ally = game.PlayerManager.GetPlayers().Where(p => p.Team == TeamId.TEAM_BLUE).Skip(1).First().Champion;
    var enemy = game.PlayerManager.GetPlayers().First(p => p.Team == TeamId.TEAM_PURPLE).Champion;
    var nav = game.Map.NavigationGrid;
    var cells = nav.Cells.Where(c => c != null && nav.IsWalkable(c.GetCenter(), translate: false) && !c.HasFlag(NavigationGridCellFlags.HAS_GRASS)
        && nav.TranslateFromNavGrid(c.Locator).X > 6000 && nav.TranslateFromNavGrid(c.Locator).X < 9000
        && nav.TranslateFromNavGrid(c.Locator).Y > 6000 && nav.TranslateFromNavGrid(c.Locator).Y < 9000).ToArray();
    var cell = cells.First(c => { var n = nav.GetCell((short)(c.Locator.X + 4), c.Locator.Y); return n != null && nav.IsWalkable(n.GetCenter(), translate: false) && !n.HasFlag(NavigationGridCellFlags.HAS_GRASS) && !nav.CastRay(nav.TranslateFromNavGrid(c.Locator), nav.TranslateFromNavGrid(n.Locator), true); });
    Vector2 point = nav.TranslateFromNavGrid(cell.Locator);
    Vector2 nearby = nav.TranslateFromNavGrid(nav.GetCell((short)(cell.Locator.X + 4), cell.Locator.Y)!.Locator);
    // Isolate item mechanics from map turrets/monsters; nearby tower combat can
    // otherwise kill an orb target or a swept ward during a lifetime assertion.
    foreach (var unit in game.ObjectManager.GetObjects().Values.OfType<ObjAIBase>()) unit.PauseAI(true);
    foreach (var champion in game.PlayerManager.GetPlayers().Select(p => p.Champion)) { champion.PauseAI(true); champion.SetStatus(StatusFlags.Invulnerable, true); champion.SetPosition(new Vector2(7000, 7000), false); champion.Stats.Gold = 100000; }
    void Step(float ms) { while (ms > .001f) { var dt = Math.Min(25, ms); game.Update(dt); ms -= dt; } }
    void Isolate() { var providers = (Dictionary<TeamId, List<GameObject>>)typeof(ObjectManager).GetField("_visionProviders", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(game.ObjectManager)!; foreach (var list in providers.Values) list.Clear(); }
    void Field() { actor.SetPosition(point, false); ally.SetPosition(new Vector2(7000, 7000), false); enemy.SetPosition(nearby, false); }
    byte Buy(int id, Champion? buyer = null)
    {
        buyer ??= actor; var old = buyer.Position; buyer.SetPosition(game.Map.MapScript.GetFountainPosition(buyer.Team), false);
        bool success = buyer.Shop.HandleItemBuyRequest(id); Check("buy_" + id + "_" + checks.Count, success); buyer.SetPosition(old, false);
        var item = Enumerable.Range(0, 7).Select(i => buyer.Inventory.GetItem((byte)i)).FirstOrDefault(i => i?.ItemData.ItemId == id); return item == null ? (byte)255 : buyer.Inventory.GetItemSlot(item);
    }
    bool RejectedInShop(int id)
    {
        var old = actor.Position; actor.SetPosition(game.Map.MapScript.GetFountainPosition(actor.Team), false);
        var rejected = !actor.Shop.HandleItemBuyRequest(id); actor.SetPosition(old, false); return rejected;
    }
    bool Cast(byte slot, Vector2? at = null, Champion? caster = null) { caster ??= actor; var pos = at ?? point; return game.RequestHandler.OnMessage(caster.ClientId, new CastSpellRequest((byte)(slot + (byte)SpellSlotType.InventorySlots), false, false, pos, pos, 0)); }
    Minion[] Wards(Champion? owner = null) { owner ??= actor; return game.ObjectManager.GetObjects().Values.OfType<Minion>().Where(w => w.IsWard && w.Owner == owner && !w.IsToRemove() && !w.IsDead).ToArray(); }
    object State() { var asm = actor.Spells[(byte)SpellSlotType.InventorySlots].Script.GetType().Assembly; var type = asm.GetType("VisionItems420.WardItems")!; return type.GetMethod("State")!.Invoke(null, new object[] { actor })!; }
    int Charges() { var state = State(); return (int)state.GetType().GetField("Charges")!.GetValue(state)!; }
    void Level9() { while (actor.Stats.Level < 9) actor.LevelUp(true); }
    void Diagnostic(string phase) => Console.WriteLine("VISIONDIAG " + JsonSerializer.Serialize(new {
        phase, cellSize = nav.CellSize, pointX = point.X, pointY = point.Y, distance = Vector2.Distance(point, nearby),
        actorX = actor.Position.X, actorY = actor.Position.Y, actorDead = actor.IsDead,
        enemyX = enemy.Position.X, enemyY = enemy.Position.Y, enemyDead = enemy.IsDead,
        wards = game.ObjectManager.GetObjects().Values.OfType<Minion>().Where(w => w.IsWard).Select(w => new { w.NetId, w.Team, x = w.Position.X, y = w.Position.Y, w.VisionRadius, w.IsDead, removed = w.IsToRemove() }).ToArray(),
        regions = game.ObjectManager.GetObjects().Values.OfType<Region>().Where(r => r.VisionRadius != 800).Select(r => new { r.NetId, r.Team, x = r.Position.X, y = r.Position.Y, r.VisionRadius, target = r.VisionTarget?.NetId, bound = r.CollisionUnit?.NetId, distanceToBound = r.CollisionUnit == null ? 0 : Vector2.Distance(r.Position, r.CollisionUnit.Position), r.RevealsStealth, removed = r.IsToRemove() }).ToArray()
    }));
    Field(); Step(50);
    switch (args[2])
    {
        case "green": case "pink":
        {
            bool pink = args[2] == "pink"; byte slot = Buy(pink ? 2043 : 2044); Isolate();
            Check("real_request_cast", Cast(slot)); Step(25); var ward = Wards().Single();
            Check("correct_model_hp", ward.Model == (pink ? "VisionWard" : "SightWard") && ward.Stats.CurrentHealth == (pink ? 5 : 3), new { ward.Model, ward.Stats.CurrentHealth });
            Check("consumed_only_one", actor.Inventory.GetItem(slot) == null);
            Check("ward_grants_team_fow", game.ObjectManager.PlayerHasVisionOn(actor, enemy));
            Step(1100); game.ObjectManager.AddVisionProvider(enemy, enemy.Team);
            Check("pink_visible_green_stealthed", game.ObjectManager.PlayerHasVisionOn(enemy, ward) == pink);
            enemy.SetStatus(StatusFlags.Stealthed, true);
            Check("only_pink_true_sight", game.ObjectManager.PlayerHasVisionOn(actor, enemy) == pink);
            enemy.SetStatus(StatusFlags.Stealthed, false);
            ward.TakeDamage(enemy, 1000, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
            Check("spell_damage_immune", ward.Stats.CurrentHealth == (pink ? 5 : 3));
            enemy.AutoAttackHit(ward, true); Check("crit_removes_one_hp", ward.Stats.CurrentHealth == (pink ? 4 : 2));
            for (int i = 0; i < (pink ? 4 : 2); i++) enemy.AutoAttackHit(ward); Step(50);
            Check("destroyed_after_attack_count", ward.IsDead && ward.IsToRemove());
            Check("destroyed_ward_loses_fow", !game.ObjectManager.PlayerHasVisionOn(actor, enemy));
            break;
        }
        case "limits":
        {
            var slot = Buy(2049); Isolate();
            for (int i = 0; i < 4; i++) { Check("sightstone_cast_" + i, Cast(slot)); Step(550); }
            Check("shared_green_limit_three", Wards().Length == 3);
            Check("charges_exhausted", Charges() == 0 && !Cast(slot), Charges());
            actor.SetPosition(game.Map.MapScript.GetFountainPosition(actor.Team), false); Step(25);
            Check("shop_refills_four", Charges() == 4, Charges()); Field();
            var greenSlot = Buy(2044); Check("consumable_cross_source_cast", Cast(greenSlot)); Step(25);
            Check("cross_source_limit_three", Wards().Length == 3);
            var pinkSlot = Buy(2043); Check("pink_cast1", Cast(pinkSlot)); Step(550); pinkSlot = Buy(2043); Check("pink_cast2", Cast(pinkSlot)); Step(25);
            Check("independent_pink_one_green_three", Wards().Count(w => w.Model == "VisionWard") == 1 && Wards().Length == 4);
            break;
        }
        case "ruby":
        {
            var slot = Buy(2049); Check("sightstone_initial_four", Charges() == 4); slot = Buy(2045);
            Check("upgrade_ruby_five_and_hp", Charges() == 5 && actor.Inventory.HasItemWithID(2045) && !actor.Inventory.HasItemWithID(2049), Charges());
            for (int i = 0; i < 5; i++) { Check("ruby_cast_" + i, Cast(slot)); Step(550); }
            Check("ruby_exhausted", Charges() == 0 && !Cast(slot));
            actor.SetPosition(game.Map.MapScript.GetFountainPosition(actor.Team), false); Step(25); Check("ruby_refills_five", Charges() == 5); break;
        }
        case "expiry":
        {
            var slot = Buy(2044); Isolate(); Check("cast", Cast(slot)); Step(25); var ward = Wards().Single(); Step(179900);
            Check("green_alive_before180", !ward.IsToRemove()); Step(100); Check("green_expires180", ward.IsToRemove()); break;
        }
        case "yellow": case "yellow9": case "greatergreen": case "greaterpink":
        {
            bool nine = args[2] != "yellow"; if (nine) Level9();
            int id = args[2] == "greatergreen" ? 3361 : args[2] == "greaterpink" ? 3362 : 3340;
            var slot = Buy(id); Check("dedicated_trinket_slot", slot == 6);
            Check("initial30_blocks", !Cast(slot)); Step(30000); Isolate(); Check("after30_cast", Cast(slot)); Step(25); var ward = Wards().Single();
            Check("cooldown_blocks", !Cast(slot));
            Check("trinket_uses_local_ward_model", ward.Model == (id == 3362 ? "VisionWard" : "YellowTrinket"), new {ward.Model, ward.VisionRadius});
            float duration = id == 3362 ? 200 : id == 3361 ? 180 : nine ? 120 : 60;
            Step(duration * 1000 - 100); Check("trinket_ward_lives_until_boundary", !ward.IsToRemove());
            Step(100); Check("trinket_duration", id == 3362 ? !ward.IsToRemove() : ward.IsToRemove());
            break;
        }
        case "sweep": case "oracle":
        {
            bool oracle = args[2] == "oracle"; if (oracle) Level9(); var slot = Buy(oracle ? 3364 : 3341); var enemySlot = Buy(2044, enemy);
            Isolate(); Check("enemy_ward_cast", Cast(enemySlot, point, enemy)); Step(1100); var ward = Wards(enemy).Single();
            Check("enemy_ward_initial_vision", game.ObjectManager.PlayerHasVisionOn(enemy, actor));
            Step(30000); Check("sweep_real_cast", Cast(slot)); Step(25);
            Check("sweep_reveals_ward", game.ObjectManager.PlayerHasVisionOn(actor, ward));
            Check("sweep_disables_enemy_fow", ward.VisionRadius == 0 && !game.ObjectManager.PlayerHasVisionOn(enemy, actor), ward.VisionRadius);
            enemy.SetStatus(StatusFlags.Stealthed, true);
            Check("oracle_only_reveals_stealth_champion", game.ObjectManager.PlayerHasVisionOn(actor, enemy) == oracle);
            Step(6100); Check("sweep_restores_ward", ward.VisionRadius == 1100);
            if (oracle) { Check("oracle_true_sight_remains10", game.ObjectManager.PlayerHasVisionOn(actor, enemy)); Step(4000); Check("oracle_expires", !game.ObjectManager.PlayerHasVisionOn(actor, enemy)); }
            break;
        }
        case "orb": case "farsight":
        {
            bool upgraded = args[2] == "farsight"; if (upgraded) Level9(); var slot = Buy(upgraded ? 3363 : 3342); Step(30000); Isolate();
            Check("orb_cast", Cast(slot)); Step(25);
            Diagnostic("orb_after_cast");
            Check("orb_no_ward", Wards().Length == 0); Check("orb_reveals_champion", game.ObjectManager.PlayerHasVisionOn(actor, enemy));
            enemy.SetStatus(StatusFlags.Stealthed, true); Check("orb_not_true_sight", !game.ObjectManager.PlayerHasVisionOn(actor, enemy)); enemy.SetStatus(StatusFlags.Stealthed, false);
            Step(2100); Check("champion_reveal_survives_area", game.ObjectManager.PlayerHasVisionOn(actor, enemy)); Step(3000); Check("orb_reveal_expires", !game.ObjectManager.PlayerHasVisionOn(actor, enemy));
            break;
        }
        case "overlap":
        {
            var first = Buy(3341); var second = Buy(3341, ally); var enemySlot = Buy(2044, enemy);
            ally.SetPosition(point, false); Isolate();
            Check("enemy_ward_cast", Cast(enemySlot, point, enemy)); Step(30000);
            var ward = Wards(enemy).Single();
            Check("first_sweep", Cast(first)); Step(3000);
            Check("second_sweep", Cast(second, point, ally)); Step(3100);
            Diagnostic("overlap_after_first_expiry");
            Check("first_expired_second_keeps_disabled", ward.VisionRadius == 0 && game.ObjectManager.PlayerHasVisionOn(actor, ward), ward.VisionRadius);
            Step(3000);
            Check("last_expiry_restores_original_radius", ward.VisionRadius == 1100, ward.VisionRadius);
            Check("last_expiry_removes_true_sight", !game.ObjectManager.PlayerHasVisionOn(actor, ward));
            break;
        }
        case "sweep9": case "orb9":
        {
            bool sweep = args[2] == "sweep9"; var slot = Buy(sweep ? 3341 : 3342); Step(30000);
            var spell = actor.Spells[(byte)(slot + (byte)SpellSlotType.InventorySlots)];
            Check("base_range", spell.GetCurrentCastRange() == (sweep ? 400 : 2500), spell.GetCurrentCastRange());
            Level9(); Step(25);
            Check("level9_range", spell.GetCurrentCastRange() == (sweep ? 600 : 3500), spell.GetCurrentCastRange());
            Check("level9_cast", Cast(slot)); Step(25);
            Check("cooldown_not_early", !Cast(slot)); Step(sweep ? 59800 : 119800);
            Check("cooldown_still_blocked", !Cast(slot)); Step(200);
            Check("cooldown_elapsed_cast", Cast(slot));
            break;
        }
        case "ordered_attack":
        {
            var slot = Buy(2043); Check("cast_pink", Cast(slot)); Step(25); var ward = Wards().Single();
            enemy.PauseAI(false); enemy.SetPosition(point + new Vector2(80, 0), false);
            Check("attack_order_accepted", game.RequestHandler.OnMessage(enemy.ClientId,
                new MovementRequest(OrderType.AttackTo, ward.Position, ward.NetId, 0, false, new List<Vector2> { enemy.Position, ward.Position })));
            Step(1000); Check("ordered_attack_removes_single_hp", ward.Stats.CurrentHealth == 4, ward.Stats.CurrentHealth);
            Step(10000); Diagnostic("ordered_after11s"); Check("ordered_attacks_kill_ward", ward.IsDead && ward.IsToRemove(), new { ward.Stats.CurrentHealth, ward.IsDead, removed = ward.IsToRemove(), enemyOrder = enemy.MoveOrder.ToString(), enemyTarget = enemy.TargetUnit?.NetId }); break;
        }
        case "inventory":
        {
            var green = Buy(2044); Buy(2044); Buy(2044);
            Check("green_stack_three", actor.Inventory.GetItem(green)?.StackCount == 3);
            Check("fourth_green_rejected", RejectedInShop(2044));
            Check("stack_cast", Cast(green)); Step(25); Check("stack_only_one_consumed", actor.Inventory.GetItem(green)?.StackCount == 2);
            var pink = Buy(2043); Buy(2043); Check("pink_stack_two", actor.Inventory.GetItem(pink)?.StackCount == 2);
            Check("third_pink_rejected", RejectedInShop(2043));
            var yellow = Buy(3340); Check("trinket_slot6", yellow == 6);
            actor.SetPosition(game.Map.MapScript.GetFountainPosition(actor.Team), false);
            Check("second_trinket_rejected", !actor.Shop.HandleItemBuyRequest(3342));
            Check("upgrade_level1_rejected", !actor.Shop.HandleItemBuyRequest(3361)); break;
        }
        case "sale_lock":
        {
            var slot = Buy(3340); Step(31000); actor.SetPosition(game.Map.MapScript.GetFountainPosition(actor.Team), false);
            Check("sell_trinket", actor.Shop.HandleItemSellRequest(slot)); slot = Buy(3342); Field();
            Check("sale_blocks120", !Cast(slot)); Step(119900); Check("sale_still_blocked", !Cast(slot)); Step(150);
            Check("sale_lock_expires", Cast(slot)); break;
        }
        case "upgrade":
        {
            var slot = Buy(3340); actor.SetPosition(game.Map.MapScript.GetFountainPosition(actor.Team), false);
            Check("upgrade_under9_rejected", !actor.Shop.HandleItemBuyRequest(3361) && actor.Inventory.HasItemWithID(3340)); Field();
            Step(30000); Check("base_cast_before_upgrade", Cast(slot)); Step(25); Level9(); slot = Buy(3361);
            Check("upgrade_preserves_slot_and_recipe", slot == 6 && !actor.Inventory.HasItemWithID(3340));
            Check("upgrade_keeps_existing_cooldown", !Cast(slot)); Step(120000);
            Check("upgrade_does_not_add_sale_lock", Cast(slot)); break;
        }
        case "players":
        {
            var aSlot = Buy(2049); var bSlot = Buy(2049, ally); ally.SetPosition(nearby, false);
            for (int i = 0; i < 4; i++) { Check("a_cast_" + i, Cast(aSlot)); Check("b_cast_" + i, Cast(bSlot, nearby, ally)); Step(550); }
            Check("each_player_keeps_three", Wards(actor).Length == 3 && Wards(ally).Length == 3);
            break;
        }
        default: throw new ArgumentException(args[2]);
    }
    Check("no_engine_errors", sink.Errors == 0, sink.Messages); game.Stop();
}
catch (Exception error) { failures.Add("exception"); checks["exception"] = error.ToString(); Console.Error.WriteLine(error); }
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1], JsonSerializer.Serialize(new { scenario = args[2], librarySha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(Game).Assembly.Location))), passed_all = failures.Count == 0 && checks.Count > 0, failures, checks }, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;
sealed class ErrorSink : AppenderSkeleton
{
    public int Errors; public readonly List<string> Messages = new();
    protected override void Append(LoggingEvent entry) { if (entry.Level >= Level.Error || entry.ExceptionObject != null) { Errors++; if (Messages.Count < 30) Messages.Add(entry.RenderedMessage + " " + entry.ExceptionObject); } }
}
