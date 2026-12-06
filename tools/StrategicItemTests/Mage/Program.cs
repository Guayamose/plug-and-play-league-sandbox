using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameServerCore.Enums;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length != 3) { Console.Error.WriteLine("StrategicMageItemTests <config> <results> <port>"); return 2; }
var checks = new Dictionary<string, object>(); var failures = new List<string>(); var errors = new ErrorSink();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach (var repo in log4net.LogManager.GetAllRepositories())
    if (repo is log4net.Repository.Hierarchy.Hierarchy h) { h.Root.AddAppender(errors); h.Configured = true; }
void Check(string name, bool pass, object observed) { checks[name] = new { passed = pass, observed }; if (!pass) failures.Add(name); Console.WriteLine($"MAGE {name} {(pass ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}"); }
bool Near(float x, float y, float tolerance = .025f) => Math.Abs(x - y) <= tolerance;
try
{
    var config = JsonNode.Parse(File.ReadAllText(args[0]))!;
    var template = config["players"]![0]!.ToJsonString(); var players = new JsonArray();
    foreach (var (id, model, team) in new[] { (1, "Annie", "BLUE"), (2, "Ashe", "PURPLE"), (3, "Garen", "BLUE") })
    {
        var p = JsonNode.Parse(template)!; p["playerId"] = id; p["name"] = "StrategicMage" + id;
        p["champion"] = model; p["team"] = team; p["runes"] = new JsonObject(); p["talents"] = new JsonObject(); players.Add(p);
    }
    config["players"] = players; config["gameInfo"]!["MINION_SPAWNS_ENABLED"] = false;
    var game = new GameServerLauncher(ushort.Parse(args[2]), config.ToJsonString(), 420).game;
    if (!game.IsInitialized) throw new Exception(game.InitializationFailure);
    game.Start(); game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    var actors = game.PlayerManager.GetPlayers().Select(p => p.Champion).ToArray();
    var owner = actors[0]; var target = actors[1]; var ally = actors[2];
    void Set(Stat s, float value) { s.BaseValue = value; s.BaseBonus = 0; s.FlatBonus = 0; s.PercentBonus = 0; s.PercentBaseBonus = 0; }
    foreach (var a in actors)
    {
        a.PauseAI(true); a.SetTargetUnit(null, true); a.UpdateMoveOrder(OrderType.Hold, false);
        Set(a.Stats.HealthPoints, 1000); Set(a.Stats.ManaPoints, 1000); Set(a.Stats.HealthRegeneration, 0); Set(a.Stats.ManaRegeneration, 10);
        Set(a.Stats.Armor, 0); Set(a.Stats.MagicResist, 0); Set(a.Stats.AbilityPower, 0); Set(a.Stats.CooldownReduction, 0);
        Set(a.Stats.Tenacity, 0); a.Stats.CurrentHealth = 1000; a.Stats.CurrentMana = 1000; a.Stats.Gold = 30000;
        for (short i = 0; i < 4; i++) a.Spells[i].SetLevel(0);
    }
    void Advance(float ms) { var end = game.GameTime + ms; while (game.GameTime < end) game.Update(Math.Min(10, end - game.GameTime)); }
    void Field() { owner.TeleportTo(new Vector2(7000, 7000)); target.TeleportTo(new Vector2(7200, 7000)); ally.TeleportTo(new Vector2(7000, 7200)); Advance(10); }
    bool Buy(int id) { owner.TeleportTo(game.Map.MapScript.GetFountainPosition(owner.Team)); return owner.Shop.HandleItemBuyRequest(id); }
    bool Sell(int id) { owner.TeleportTo(game.Map.MapScript.GetFountainPosition(owner.Team)); var item = owner.Inventory.GetAllItems().First(i => i.ItemData.ItemId == id); return owner.Shop.HandleItemSellRequest(owner.Inventory.GetItemSlot(item)); }
    bool Wounded(AttackableUnit who) => who.GetBuffsWithName("Morellonomicon420Wounds").Any(b => !b.Elapsed());
    void ClearWounds(AttackableUnit who) { foreach (var b in who.GetBuffsWithName("Morellonomicon420Wounds").ToArray()) ApiFunctionManager.RemoveBuff(b); Advance(10); }
    float lastHit = 0;
    var observer = new object(); ApiEventManager.OnDealDamage.AddListener(observer, owner, (DamageData d) => { if (d.Target == target) lastHit = game.GameTime; });
    void Q(float hp)
    {
        ClearWounds(target); target.Stats.CurrentHealth = hp; Field(); var q = owner.Spells[0]; q.SetLevel(1); q.SetCooldown(0, true); lastHit = 0;
        Check("real_q_cast_" + checks.Count, q.Cast(target.Position, target.Position, target), q.SpellName);
        for (var i = 0; i < 200 && lastHit == 0; i++) Advance(10);
        Check("real_q_damage144_" + checks.Count, lastHit > 0 && Near(hp - target.Stats.CurrentHealth, 144), new { damage = hp - target.Stats.CurrentHealth, lastHit });
    }
    var gold = owner.Stats.Gold;
    Check("morello_shop2100", Buy(3165) && Near(gold - owner.Stats.Gold, 2100), new { spent = gold - owner.Stats.Gold });
    Check("morello_stats80ap20cdr100basempregen", Near(owner.Stats.AbilityPower.Total, 80) && Near(owner.Stats.CooldownReduction.Total, .2f) && Near(owner.Stats.ManaRegeneration.Total, 20), new { ap = owner.Stats.AbilityPower.Total, cdr = owner.Stats.CooldownReduction.Total, regen = owner.Stats.ManaRegeneration.Total });
    Field(); owner.Stats.CurrentMana = 500; var mana = owner.Stats.CurrentMana; Advance(1000);
    Check("morello_real_mana_regen20_per_second", Near(owner.Stats.CurrentMana - mana, 20, .1f), owner.Stats.CurrentMana - mana);
    Q(544); Check("threshold_exact40_no_wounds", Near(target.Stats.CurrentHealth, 400) && !Wounded(target), target.Stats.CurrentHealth);
    Q(543); Check("magic_hit_crossing_below40_applies", Near(target.Stats.CurrentHealth, 399) && Wounded(target), target.Stats.CurrentHealth);
    var hp = target.Stats.CurrentHealth; target.TakeHeal(ally, 100);
    Check("wounds_external_heal50percent", Near(target.Stats.CurrentHealth - hp, 50), target.Stats.CurrentHealth - hp);
    hp = target.Stats.CurrentHealth; target.TakeHeal(target, 100);
    Check("wounds_self_heal50percent", Near(target.Stats.CurrentHealth - hp, 50), target.Stats.CurrentHealth - hp);
    Set(target.Stats.HealthRegeneration, 10); hp = target.Stats.CurrentHealth; Advance(1000);
    Check("wounds_natural_regeneration50percent", Near(target.Stats.CurrentHealth - hp, 5, .15f), target.Stats.CurrentHealth - hp); Set(target.Stats.HealthRegeneration, 0);
    Advance(Math.Max(0, lastHit + 3990 - game.GameTime));
    Check("wounds_remain_before4seconds", Wounded(target), new { age = game.GameTime - lastHit });
    Advance(30); hp = target.Stats.CurrentHealth; target.TakeHeal(ally, 100);
    Check("wounds_expire_after4seconds_restore_heal", !Wounded(target) && Near(target.Stats.CurrentHealth - hp, 100), new { age = game.GameTime - lastHit, heal = target.Stats.CurrentHealth - hp });
    target.Stats.CurrentHealth = 300; target.TakeDamage(owner, 10, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_ATTACK, false);
    Check("physical_damage_does_not_apply", !Wounded(target), target.Stats.CurrentHealth);
    target.TakeDamage(owner, 10, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
    Check("true_damage_does_not_apply", !Wounded(target), target.Stats.CurrentHealth);
    ally.Stats.CurrentHealth = 300; ally.TakeDamage(owner, 10, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
    Check("allied_magic_damage_does_not_apply", !Wounded(ally), ally.Stats.CurrentHealth);
    var minion = new Minion(game, null!, new Vector2(7100, 7000), "Blue_Minion_Basic", "MorelloMinion", team: TeamId.TEAM_PURPLE);
    Set(minion.Stats.HealthPoints, 1000); minion.Stats.CurrentHealth = 300; game.ObjectManager.AddObject(minion);
    minion.TakeDamage(owner, 10, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
    Check("minion_magic_damage_does_not_apply", !Wounded(minion), minion.Stats.CurrentHealth);
    Check("second_copy_stacks_stats_and_cdr", Buy(3165) && Near(owner.Stats.AbilityPower.Total, 160) && Near(owner.Stats.CooldownReduction.Total, .4f) && Near(owner.Stats.ManaRegeneration.Total, 30), new { ap = owner.Stats.AbilityPower.Total, cdr = owner.Stats.CooldownReduction.Total, regen = owner.Stats.ManaRegeneration.Total });
    Field(); target.Stats.CurrentHealth = 300; target.TakeDamage(owner, 10, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
    hp = target.Stats.CurrentHealth; target.TakeHeal(ally, 100);
    Check("two_copies_unique_wounds50percent", Wounded(target) && Near(target.Stats.CurrentHealth - hp, 50), target.Stats.CurrentHealth - hp);
    Check("first_sale_retains_stats_and_trigger", Sell(3165) && Near(owner.Stats.AbilityPower.Total, 80) && Near(owner.Stats.CooldownReduction.Total, .2f), new { ap = owner.Stats.AbilityPower.Total, cdr = owner.Stats.CooldownReduction.Total });
    Field(); ClearWounds(target); target.Stats.CurrentHealth = 300; target.TakeDamage(owner, 10, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
    Check("first_sale_still_triggers", Wounded(target), target.Stats.CurrentHealth);
    var refund = owner.Stats.Gold; Check("last_sale1470_restores_stats", Sell(3165) && Near(owner.Stats.Gold - refund, 1470) && Near(owner.Stats.AbilityPower.Total, 0) && Near(owner.Stats.CooldownReduction.Total, 0) && Near(owner.Stats.ManaRegeneration.Total, 10), new { refund = owner.Stats.Gold - refund, cdr = owner.Stats.CooldownReduction.Total });
    Field(); ClearWounds(target); target.Stats.CurrentHealth = 300; target.TakeDamage(owner, 10, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
    Check("last_sale_detaches_trigger", !Wounded(target), target.Stats.CurrentHealth);
    Check("upgrade_codex_purchase", Buy(3108), owner.Stats.Gold); var before = owner.Stats.Gold;
    Check("upgrade_codex_to_morello1280", Buy(3165) && !owner.Inventory.HasItemWithID(3108) && Near(before - owner.Stats.Gold, 1280) && Near(owner.Stats.AbilityPower.Total, 80) && Near(owner.Stats.CooldownReduction.Total, .2f), new { spent = before - owner.Stats.Gold, ap = owner.Stats.AbilityPower.Total, cdr = owner.Stats.CooldownReduction.Total });
    target.TeleportTo(game.Map.MapScript.GetFountainPosition(target.Team));
    Check("counterbuild_spirit_visage_real_purchase", target.Shop.HandleItemBuyRequest(3065), target.Stats.Gold);
    Field(); ClearWounds(target); target.Stats.CurrentHealth = 300;
    target.TakeDamage(owner, 10, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
    hp = target.Stats.CurrentHealth; target.TakeHeal(target, 100);
    Check("morello_visage_selfheal_composes_60", Wounded(target) && Near(target.Stats.CurrentHealth - hp, 60), target.Stats.CurrentHealth - hp);
    hp = target.Stats.CurrentHealth; target.TakeHeal(ally, 100);
    Check("morello_visage_externalheal_remains50", Near(target.Stats.CurrentHealth - hp, 50), target.Stats.CurrentHealth - hp);
    ApiEventManager.RemoveAllListenersForOwner(observer);
}
catch (Exception e) { failures.Add("exception"); checks["exception"] = new { passed = false, observed = e.ToString() }; }
Check("no_script_errors", errors.Messages.Count == 0, errors.Messages);
var engineAssemblyPath = typeof(Game).Assembly.Location;
var engineSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(engineAssemblyPath))).ToLowerInvariant();
var referencePath = Path.GetFullPath("tools/StrategicItemTests/Mage/sources/riot-3165-4.20.1.json");
var referenceSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(referencePath))).ToLowerInvariant();
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1], JsonSerializer.Serialize(new { family = "strategic-mage", itemIds = new[] {3165}, passed_all = failures.Count == 0, failures, checks, engineAssemblyPath, engineSha256, referencePath, referenceSha256,
    expectedItemStats = new[] { new { id = 3165, officialGold = 2100, officialSellGold = 1470, expectedStatDelta = new Dictionary<string, float> { ["AbilityPower.Total"] = 80, ["CooldownReduction.Total"] = .2f, ["ManaRegeneration.PercentBaseBonus"] = 1 } } } }, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;
sealed class ErrorSink : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent log) { if (log.Level >= log4net.Core.Level.Error) Messages.Add(log.RenderedMessage + " " + log.GetExceptionString()); }
}
