using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameServerCore.Enums;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length != 3) { Console.Error.WriteLine("FinishedTankItemTests <config> <results> <port>"); return 2; }
var checks = new Dictionary<string, object>(); var failures = new List<string>();
var errors = new ErrorCounter();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach (var repo in log4net.LogManager.GetAllRepositories())
    if (repo is log4net.Repository.Hierarchy.Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
void Check(string key, bool ok, object observed) { checks[key] = new { passed = ok, observed }; if (!ok) failures.Add(key); Console.WriteLine($"TANK420 {key} {(ok ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}"); }
bool Near(float a, float b, float tolerance = .001f) => Math.Abs(a - b) <= tolerance;
try
{
    var config = JsonNode.Parse(File.ReadAllText(args[0]), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })!;
    var template = config["players"]![0]!.ToJsonString(); var roster = new JsonArray();
    foreach (var (id, model, team) in new[] { (1, "Malphite", "BLUE"), (2, "Ashe", "PURPLE"), (3, "Garen", "BLUE") })
    {
        var player = JsonNode.Parse(template)!; player["playerId"] = id; player["name"] = "TankItem" + id;
        player["champion"] = model; player["team"] = team; player["runes"] = new JsonObject(); player["talents"] = new JsonObject();
        roster.Add(player);
    }
    config["players"] = roster; config["gameInfo"]!["MINION_SPAWNS_ENABLED"] = false;
    var launcher = new GameServerLauncher(ushort.Parse(args[2]), config.ToJsonString(), 420); var game = launcher.game; game.Start();
    game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    var champions = game.PlayerManager.GetPlayers().Select(p => p.Champion).ToArray();
    var owner = champions[0]; var enemy = champions[1]; var ally = champions[2];
    void Set(Stat stat, float value) { stat.BaseValue = value; stat.BaseBonus = 0; stat.FlatBonus = 0; stat.PercentBonus = 0; stat.PercentBaseBonus = 0; }
    void Hold(ObjAIBase unit) { unit.SetSpellToCast(null, Vector2.Zero); unit.SetTargetUnit(null, true); unit.UpdateMoveOrder(OrderType.Hold, false); unit.CancelAutoAttack(true, true); }
    foreach (var c in champions)
    {
        c.PauseAI(true); Hold(c); Set(c.Stats.HealthPoints, 100000); Set(c.Stats.HealthRegeneration, 0); Set(c.Stats.ManaPoints, 10000);
        Set(c.Stats.Armor, 0); Set(c.Stats.MagicResist, 0); Set(c.Stats.CooldownReduction, 0); Set(c.Stats.AttackSpeedMultiplier, 1);
        c.Stats.CurrentHealth = c.Stats.HealthPoints.Total; c.Stats.CurrentMana = c.Stats.ManaPoints.Total; c.Stats.Gold = 30000;
        foreach (var spell in c.Spells.Where(kv => kv.Key < 4).Select(kv => kv.Value)) spell.SetLevel(0);
    }
    void Advance(float ms) { var until = game.GameTime + ms; while (game.GameTime < until) game.Update(Math.Min(25, until - game.GameTime)); }
    bool Buy(Champion who, int id) { Hold(who); who.TeleportTo(game.Map.MapScript.GetFountainPosition(who.Team)); return who.Shop.HandleItemBuyRequest(id); }
    bool Sell(Champion who, int id)
    {
        Hold(who); who.TeleportTo(game.Map.MapScript.GetFountainPosition(who.Team));
        var item = who.Inventory.GetAllItems().First(i => i.ItemData.ItemId == id);
        return who.Shop.HandleItemSellRequest(who.Inventory.GetItemSlot(item));
    }
    void Field(float sourceDistance = 400, float allyDistance = 400)
    {
        Hold(owner); Hold(enemy); Hold(ally);
        enemy.TeleportTo(new Vector2(7000, 7000)); owner.TeleportTo(new Vector2(7000 + sourceDistance, 7000)); ally.TeleportTo(new Vector2(7000, 7000 + allyDistance)); Advance(100);
    }
    // Champion kills legitimately grant levels; normalize their base AS growth out of aura checks.
    float Speed() => enemy.Stats.AttackSpeedMultiplier.Total / (1 + enemy.Stats.AttackSpeedMultiplier.PercentBaseBonus);
    float AttackPeriod()
    {
        Hold(enemy); var times = new List<float>(); var listener = new object();
        ApiEventManager.OnHitUnit.AddListener(listener, enemy, (DamageData hit) => { if (hit.Target == owner) times.Add(game.GameTime); });
        enemy.SetTargetUnit(owner, true); enemy.UpdateMoveOrder(OrderType.AttackTo, false);
        var deadline = game.GameTime + 12000; while (times.Count < 4 && game.GameTime < deadline) Advance(10);
        Hold(enemy); ApiEventManager.RemoveAllListenersForOwner(listener);
        Check("real_attack_hits_" + checks.Count, times.Count == 4, times);
        return times.Count == 4 ? (times[3] - times[1]) / 2 : 0;
    }

    Field(); var baselinePeriod = AttackPeriod();
    Check("glacial_shroud_component", Buy(owner, 3024), owner.Stats.Gold);
    var gold = owner.Stats.Gold;
    Check("frozenheart_upgrade1500", Buy(owner, 3110) && !owner.Inventory.HasItemWithID(3024) && Near(gold - owner.Stats.Gold, 1500), owner.Stats.Gold);
    Check("finished_stats", Near(owner.Stats.Armor.Total, 100) && Near(owner.Stats.ManaPoints.Total, 10400) && Near(owner.Stats.CooldownReduction.Total, .2f), new { armor = owner.Stats.Armor.Total, mana = owner.Stats.ManaPoints.Total, cdr = owner.Stats.CooldownReduction.Total });
    Field();
    Check("near_enemy_15percent", Near(Speed(), .85f) && enemy.HasBuff("FrozenHeart420Aura"), Speed());
    Check("friendly_unaffected", Near(ally.Stats.AttackSpeedMultiplier.Total, 1) && Near(owner.Stats.AttackSpeedMultiplier.Total, 1), new { ally = ally.Stats.AttackSpeedMultiplier.Total, owner = owner.Stats.AttackSpeedMultiplier.Total });
    var slowedPeriod = AttackPeriod();
    Check("real_attack_period_matches15percent", baselinePeriod > 0 && Math.Abs(slowedPeriod / baselinePeriod - 1f / .85f) < .04f, new { baselinePeriod, slowedPeriod });
    Field(699); Check("inside_radius699", Near(Speed(), .85f), Speed());
    Field(701); Check("outside_radius701", Near(Speed(), 1) && !enemy.HasBuff("FrozenHeart420Aura"), Speed());
    Check("duplicate_purchase", Buy(owner, 3110), owner.Inventory.GetAllItems().Count);
    Field(); Check("duplicate_stats_unique_cdr_aura", Near(owner.Stats.Armor.Total, 200) && Near(owner.Stats.ManaPoints.Total, 10800) && Near(owner.Stats.CooldownReduction.Total, .2f) && Near(Speed(), .85f), new { armor = owner.Stats.Armor.Total, mana = owner.Stats.ManaPoints.Total, cdr = owner.Stats.CooldownReduction.Total, speed = Speed() });
    Check("second_source_purchase", Buy(ally, 3110), ally.Stats.Gold); Field();
    Check("two_sources_do_not_stack", Near(Speed(), .85f) && enemy.GetBuffsWithName("FrozenHeart420Aura").Count(b => !b.Elapsed()) == 1, Speed());
    Sell(owner, 3110); Field(); Check("duplicate_sale_keeps_unique_effect", Near(Speed(), .85f) && Near(owner.Stats.CooldownReduction.Total, .2f), Speed());
    Sell(owner, 3110); Field(); Check("one_source_sale_keeps_other_aura", Near(Speed(), .85f) && Near(owner.Stats.Armor.Total, 0) && Near(owner.Stats.CooldownReduction.Total, 0), Speed());
    Field(400, 701); Check("remaining_source_outside_cleans", Near(Speed(), 1), Speed());
    Field(); var sellGold = ally.Stats.Gold; Check("last_source_sell1715", Sell(ally, 3110) && Near(ally.Stats.Gold - sellGold, 1715), ally.Stats.Gold); Advance(25);
    Check("last_sale_cleans_immediately", Near(Speed(), 1) && !enemy.HasBuff("FrozenHeart420Aura"), Speed());
    Buy(owner, 3110); Buy(ally, 3110); Field();
    owner.TakeDamage(enemy, 200000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Advance(25);
    Check("source_death_keeps_other_source", owner.IsDead && Near(Speed(), .85f), new { owner.IsDead, speed = Speed() });
    ally.TakeDamage(enemy, 200000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Advance(25);
    Check("all_sources_dead_remove_aura", ally.IsDead && Near(Speed(), 1) && !enemy.HasBuff("FrozenHeart420Aura"), new { ally.IsDead, speed = Speed() });
    var respawnDeadline = game.GameTime + 40000; while ((owner.IsDead || ally.IsDead) && game.GameTime < respawnDeadline) Advance(100);
    Check("actual_respawn", !owner.IsDead && !ally.IsDead, game.GameTime); Field();
    Check("respawn_reapplies_one_aura", Near(Speed(), .85f) && Near(owner.Stats.CooldownReduction.Total, .2f), Speed());
    enemy.TakeDamage(owner, 200000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Advance(25);
    Check("target_death_removes_debuff", enemy.IsDead && Near(Speed(), 1), new { enemy.IsDead, speed = Speed() });
    respawnDeadline = game.GameTime + 40000; while (enemy.IsDead && game.GameTime < respawnDeadline) Advance(100);
    Field(); Check("target_respawn_reapplies", !enemy.IsDead && Near(Speed(), .85f), new { enemy.IsDead, speed = Speed() });
}
catch (Exception e) { failures.Add("exception"); checks["exception"] = new { passed = false, observed = e.ToString() }; }
Check("no_script_errors", errors.Messages.Count == 0, errors.Messages);
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
var loadedLibrary = typeof(Game).Assembly.Location;
var librarySha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(loadedLibrary)));
File.WriteAllText(args[1], JsonSerializer.Serialize(new { item = 3110, loadedLibrary, librarySha256, passed_all = failures.Count == 0, failures, checks }, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;

sealed class ErrorCounter : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent log) { if (log.Level >= log4net.Core.Level.Error) Messages.Add(log.RenderedMessage + " " + log.GetExceptionString()); }
}
