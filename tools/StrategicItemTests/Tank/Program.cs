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
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length != 4) { Console.Error.WriteLine("Tank <config> <results> <port> <randuin|visage>"); return 2; }
var checks = new Dictionary<string, object>(); var failures = new List<string>();
var errors = new ErrorCounter();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach (var repo in log4net.LogManager.GetAllRepositories())
    if (repo is log4net.Repository.Hierarchy.Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
void Check(string name, bool pass, object observed)
{ checks.Add(name, new { passed = pass, observed }); if (!pass) failures.Add(name); Console.WriteLine($"TANK420 {name} {(pass ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}"); }
bool Near(float observed, float expected, float tolerance = .025f) => Math.Abs(observed - expected) <= tolerance;
var itemId = args[3] == "randuin" ? 3143 : 3065;
var referencePath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0]))!, "sources", "riot-selected-4.20.1.json");
var reference = JsonNode.Parse(File.ReadAllText(referencePath))!;
var itemReference = reference["data"]![itemId.ToString()]!;
var itemStats = itemReference["stats"]!;
var expectedItemStats = new { health = itemStats["FlatHPPoolMod"]!.GetValue<float>(), armor = itemStats["FlatArmorMod"]?.GetValue<float>() ?? 0,
    magicResist = itemStats["FlatSpellBlockMod"]?.GetValue<float>() ?? 0, baseHealthRegen = itemId == 3065 ? 1f : 0f, cooldownReduction = itemId == 3065 ? .1f : 0f };
var expectedGold = new { total = itemReference["gold"]!["total"]!.GetValue<float>(), combine = itemReference["gold"]!["base"]!.GetValue<float>(), sell = itemReference["gold"]!["sell"]!.GetValue<float>() };
try
{
    var config = JsonNode.Parse(File.ReadAllText(args[0]), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })!;
    var template = config["players"]![0]!.ToJsonString(); var roster = new JsonArray();
    foreach (var (id, model, team) in new[] { (1, "Malphite", "BLUE"), (2, "Ashe", "PURPLE"), (3, "Ezreal", "BLUE") })
    {
        var player = JsonNode.Parse(template)!; player["playerId"] = id; player["name"] = "StrategicTank" + id;
        player["champion"] = model; player["team"] = team; player["runes"] = new JsonObject(); player["talents"] = new JsonObject();
        player["summoner1"] = "SummonerHeal"; player["summoner2"] = "SummonerFlash"; roster.Add(player);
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
        Set(c.Stats.ManaRegeneration, 0); Set(c.Stats.Armor, 0); Set(c.Stats.MagicResist, 0); Set(c.Stats.CooldownReduction, 0);
        Set(c.Stats.AttackSpeedMultiplier, 1); Set(c.Stats.AttackDamage, 100); Set(c.Stats.CriticalChance, 0); Set(c.Stats.Tenacity, 0);
        Set(c.Stats.LifeSteal, 0); Set(c.Stats.SpellVamp, 0); Set(c.Stats.MoveSpeed, 300);
        c.Stats.CalculateTrueMoveSpeed();
        c.Stats.CurrentHealth = c.Stats.HealthPoints.Total; c.Stats.CurrentMana = c.Stats.ManaPoints.Total; c.Stats.Gold = 100000;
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
    void Field(float distance = 200)
    {
        foreach (var c in champions) Hold(c);
        owner.TeleportTo(new Vector2(7000, 7000)); enemy.TeleportTo(new Vector2(7000 + distance, 7000)); ally.TeleportTo(new Vector2(7000, 7300)); Advance(100);
    }
    Spell Active(Champion who, int id)
    { var item = who.Inventory.GetAllItems().First(i => i.ItemData.ItemId == id); return who.Spells[(short)(6 + who.Inventory.GetItemSlot(item))]; }
    void Attack(ObjAIBase attacker, AttackableUnit victim)
    {
        Hold(attacker); var hits = 0; var listener = new object();
        ApiEventManager.OnTakeDamage.AddListener(listener, victim, (DamageData hit) => { if (hit.Attacker == attacker && hit.IsAutoAttack) hits++; });
        attacker.SetTargetUnit(victim, true); attacker.UpdateMoveOrder(OrderType.AttackTo, false);
        for (var n = 0; n < 800 && hits == 0; n++) game.Update(10);
        Hold(attacker); ApiEventManager.RemoveAllListenersForOwner(listener);
        Check("real_attack_" + checks.Count, hits == 1, hits);
    }
    float Speed() => enemy.Stats.AttackSpeedMultiplier.Total / (1 + enemy.Stats.AttackSpeedMultiplier.PercentBaseBonus);
    float AttackPeriod(AttackableUnit victim)
    {
        Hold(enemy); var times = new List<float>(); var listener = new object();
        ApiEventManager.OnTakeDamage.AddListener(listener, victim, (DamageData hit) => { if (hit.Attacker == enemy && hit.IsAutoAttack) times.Add(game.GameTime); });
        enemy.SetTargetUnit(victim, true); enemy.UpdateMoveOrder(OrderType.AttackTo, false);
        var deadline = game.GameTime + 8000; while (times.Count < 4 && game.GameTime < deadline) Advance(10);
        Hold(enemy); ApiEventManager.RemoveAllListenersForOwner(listener);
        Check("cadence_real_hits_" + checks.Count, times.Count == 4, times);
        return times.Count == 4 ? (times[3] - times[1]) / 2 : 0;
    }
    float Heal(AttackableUnit source, float amount)
    { owner.Stats.CurrentHealth = 50000; owner.TakeHeal(source, amount); return owner.Stats.CurrentHealth - 50000; }
    if (itemId == 3065) Set(owner.Stats.HealthRegeneration, 10);
    var gold = owner.Stats.Gold;
    Check("shop_direct_total", Buy(owner, itemId) && Near(gold - owner.Stats.Gold, expectedGold.total), owner.Stats.Gold);
    Check("independent_flat_item_stats", Near(owner.Stats.HealthPoints.Total, 100000 + expectedItemStats.health)
        && Near(owner.Stats.Armor.Total, expectedItemStats.armor) && Near(owner.Stats.MagicResist.Total, expectedItemStats.magicResist),
        new { hp = owner.Stats.HealthPoints.Total, armor = owner.Stats.Armor.Total, mr = owner.Stats.MagicResist.Total, expectedItemStats });
    if (itemId == 3143)
    {
        // Keep attack intervals below Cold Steel's lifetime, so cadence measures a sustained debuff.
        Field(); Set(enemy.Stats.AttackSpeedMultiplier, 2);
        var basePeriod = AttackPeriod(ally); var slowedPeriod = AttackPeriod(owner);
        Check("real_attack_cadence_reduced15percent", basePeriod > 0 && Math.Abs(slowedPeriod / basePeriod - 1f / .85f) < .04f, new { basePeriod, slowedPeriod });
        Advance(1050); Set(enemy.Stats.AttackSpeedMultiplier, 1);
        Field(); Attack(enemy, owner);
        Check("basic_attack_triggers15percent", Near(Speed(), .85f) && enemy.HasBuff("RanduinColdSteel420"), Speed());
        Check("coldsteel_no_movement_slow", Near(enemy.Stats.GetTrueMoveSpeed(), 300), enemy.Stats.GetTrueMoveSpeed());
        Advance(1050); Check("coldsteel_one_second_expires", Near(Speed(), 1) && !enemy.HasBuff("RanduinColdSteel420"), Speed());
        owner.TakeDamage(enemy, 100, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
        Check("spell_does_not_trigger", Near(Speed(), 1), Speed());
        owner.TakeDamage(enemy, 0, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_ATTACK, DamageResultType.RESULT_MISS);
        Check("miss_does_not_trigger", Near(Speed(), 1), Speed());
        Check("duplicate_purchase", Buy(owner, 3143), owner.Stats.Gold); Field();
        Attack(enemy, owner); Check("duplicate_proc_unique", Near(Speed(), .85f) && enemy.GetBuffsWithName("RanduinColdSteel420").Count(b => !b.Elapsed()) == 1, Speed());
        Advance(1050); Check("duplicate_buff_cleanup", Near(Speed(), 1), Speed());
        var spell = Active(owner, 3143); Set(owner.Stats.CooldownReduction, .4f);
        Field(499); var start = game.GameTime;
        Check("active_real_cast", spell.Cast(owner.Position, owner.Position, null), spell.SpellName); Advance(100);
        Check("active_enemy35percent_ally_unchanged", enemy.HasBuff("RanduinActiveSlow420") && Near(enemy.Stats.GetTrueMoveSpeed(), 195) && Near(ally.Stats.GetTrueMoveSpeed(), 300), new { enemy = enemy.Stats.GetTrueMoveSpeed(), ally = ally.Stats.GetTrueMoveSpeed() });
        Check("active_does_not_reduce_attack_speed", Near(Speed(), 1), Speed());
        Check("active_60sec_ignores_championcdr", spell.CurrentCooldown > 59 && spell.CurrentCooldown <= 60, spell.CurrentCooldown);
        Check("active_recast_cooldown_rejected", !spell.Cast(owner.Position, owner.Position, null), spell.CurrentCooldown);
        var copySpells = owner.Inventory.GetAllItems().Where(i => i.ItemData.ItemId == 3143).Select(i => owner.Spells[(short)(6 + owner.Inventory.GetItemSlot(i))]).ToArray();
        Check("active_duplicate_shared_cooldown", copySpells.All(s => s.CurrentCooldown > 59), copySpells.Select(s => s.CurrentCooldown).ToArray());
        Advance(2450); Check("active_scaled_duration_still_slow", enemy.HasBuff("RanduinActiveSlow420"), game.GameTime - start);
        Advance(400); Check("active_scaled_duration_expires", !enemy.HasBuff("RanduinActiveSlow420") && Near(enemy.Stats.GetTrueMoveSpeed(), 300), game.GameTime - start);
        Field(501); spell.SetCooldown(0, true); Check("active_outside_cast", spell.Cast(owner.Position, owner.Position, null), spell.CurrentCooldown); Advance(100);
        Check("outside500_unaffected", !enemy.HasBuff("RanduinActiveSlow420") && Near(enemy.Stats.GetTrueMoveSpeed(), 300), enemy.Stats.GetTrueMoveSpeed());
        Sell(owner, 3143); Field(); Attack(enemy, owner); Check("first_sale_keeps_passive", Near(Speed(), .85f), Speed()); Advance(1050);
        Check("frozenheart_cross_purchase", Buy(owner, 3110), owner.Stats.Gold); Field(); Attack(enemy, owner);
        Check("crossfamily_15percent_slows_multiply", Near(Speed(), .7225f), Speed());
        Advance(1050); Check("coldsteel_expiry_keeps_frozenheart", Near(Speed(), .85f), Speed());
        Sell(owner, 3110); Field();
        gold = owner.Stats.Gold; Check("last_sale_gold_and_stats", Sell(owner, 3143) && Near(owner.Stats.Gold - gold, expectedGold.sell) && Near(owner.Stats.Armor.Total, 0) && Near(owner.Stats.HealthPoints.Total, 100000), owner.Stats.Gold);
        Field(); Attack(enemy, owner); Check("last_sale_removes_listener", Near(Speed(), 1), Speed());
        Buy(owner, 3082); Buy(owner, 1011); gold = owner.Stats.Gold;
        Check("recipe_consumption_combine800", Buy(owner, 3143) && !owner.Inventory.HasItemWithID(3082) && !owner.Inventory.HasItemWithID(1011) && Near(gold - owner.Stats.Gold, expectedGold.combine), owner.Stats.Gold);
        Field(); owner.TakeDamage(enemy, 200000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Advance(25);
        Check("wearer_actual_death", owner.IsDead, owner.IsDead);
        var deadline = game.GameTime + 45000; while (owner.IsDead && game.GameTime < deadline) Advance(100);
        Check("wearer_actual_respawn", !owner.IsDead, owner.IsDead); Field(); Attack(enemy, owner);
        Check("respawn_passive_single_application", Near(Speed(), .85f) && enemy.GetBuffsWithName("RanduinColdSteel420").Count(b => !b.Elapsed()) == 1, Speed());
    }
    else
    {
        Field();
        Check("base_regen100percent_and_cdr10", Near(owner.Stats.HealthRegeneration.Total, 20) && Near(owner.Stats.CooldownReduction.Total, .1f), new { regen = owner.Stats.HealthRegeneration.Total, cdr = owner.Stats.CooldownReduction.Total });
        Check("self_heal_amplified120", Near(Heal(owner, 100), 120), owner.Stats.CurrentHealth);
        Check("external_heal_not_amplified_before513", Near(Heal(ally, 100), 100), owner.Stats.CurrentHealth);
        owner.Stats.CurrentHealth = 50000; var hp = owner.Stats.CurrentHealth; Advance(1000);
        Check("natural_regen_24_per_second", Near(owner.Stats.CurrentHealth - hp, 24, .05f), owner.Stats.CurrentHealth - hp);
        owner.Stats.HealthRegeneration.BaseValue = 0; owner.Stats.CurrentHealth = 50000; Set(owner.Stats.LifeSteal, .2f);
        Attack(owner, enemy); Check("native_lifesteal24", Near(owner.Stats.CurrentHealth - 50000, 24), owner.Stats.CurrentHealth - 50000);
        owner.Stats.CurrentHealth = 50000; Set(owner.Stats.SpellVamp, .2f);
        enemy.TakeDamage(owner, 100, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
        Check("native_spellvamp24", Near(owner.Stats.CurrentHealth - 50000, 24), owner.Stats.CurrentHealth - 50000);
        var grievous = new StatsModifier { HealingReductionPercent = .5f }; owner.AddStatModifier(grievous);
        Check("grievous_wounds420_multiplicative60", Near(Heal(owner, 100), 60), owner.Stats.CurrentHealth); owner.RemoveStatModifier(grievous);
        Check("health_potion_purchase", Buy(owner, 2003), owner.Stats.Gold); Field(); owner.Stats.CurrentHealth = 50000;
        var potion = Active(owner, 2003); Check("health_potion_real_cast", potion.Cast(owner.Position, owner.Position, null), potion.SpellName); Advance(15100);
        Check("potion_regeneration_amplified174to180", owner.Stats.CurrentHealth >= 50174 && owner.Stats.CurrentHealth <= 50180.05f, owner.Stats.CurrentHealth - 50000);
        Check("second_copy_buy", Buy(owner, 3065), owner.Stats.Gold); Field();
        Check("duplicate_unique_heal_ordinary_cdr20", Near(Heal(owner, 100), 120) && Near(owner.Stats.CooldownReduction.Total, .2f), new { owner.Stats.CurrentHealth, cdr = owner.Stats.CooldownReduction.Total });
        owner.Stats.HealthRegeneration.BaseValue = 10;
        Check("duplicate_ordinary_stats_stack", Near(owner.Stats.HealthPoints.Total, 100800) && Near(owner.Stats.MagicResist.Total, 110) && Near(owner.Stats.HealthRegeneration.Total, 30), new { hp = owner.Stats.HealthPoints.Total, mr = owner.Stats.MagicResist.Total, regen = owner.Stats.HealthRegeneration.Total });
        owner.Stats.HealthRegeneration.BaseValue = 0;
        Check("first_sale_retains_amp_and_cdr10", Sell(owner, 3065) && Near(Heal(owner, 100), 120) && Near(owner.Stats.CooldownReduction.Total, .1f), new { owner.Stats.CurrentHealth, cdr = owner.Stats.CooldownReduction.Total });
        Field(); owner.Stats.CurrentHealth = owner.Stats.HealthPoints.Total - 1; owner.TakeHeal(owner, 100);
        Check("amplified_heal_clamped_maxhp", Near(owner.Stats.CurrentHealth, owner.Stats.HealthPoints.Total), owner.Stats.CurrentHealth);
        owner.TakeDamage(enemy, 200000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Advance(25);
        Check("actual_death", owner.IsDead, owner.IsDead);
        var deadline = game.GameTime + 45000; while (owner.IsDead && game.GameTime < deadline) Advance(100);
        Check("actual_respawn_amp_survives", !owner.IsDead && Near(Heal(owner, 100), 120), owner.Stats.CurrentHealth);
        gold = owner.Stats.Gold; Check("last_sale_gold_and_cleanup", Sell(owner, 3065) && Near(owner.Stats.Gold - gold, expectedGold.sell) && Near(Heal(owner, 100), 100) && Near(owner.Stats.CooldownReduction.Total, 0) && Near(owner.Stats.MagicResist.Total, 0), owner.Stats.Gold);
        Buy(owner, 3211); Buy(owner, 3067); gold = owner.Stats.Gold;
        Check("recipe_consumption_combine700", Buy(owner, 3065) && !owner.Inventory.HasItemWithID(3211) && !owner.Inventory.HasItemWithID(3067) && Near(gold - owner.Stats.Gold, expectedGold.combine), owner.Stats.Gold);
        Check("kindlegem_cdr_not_double", Near(owner.Stats.CooldownReduction.Total, .1f) && Near(Heal(owner, 100), 120), owner.Stats.CooldownReduction.Total);
        // Cross-system diagnostic only: this does not add 3072 to the accepted catalog.
        Set(owner.Stats.LifeSteal, 0); Set(enemy.Stats.Armor, 0); // Remove armor growth from the actual earlier kill.
        Check("bloodthirster_diagnostic_purchase", Buy(owner, 3072), owner.Stats.Gold); Field();
        owner.Stats.CurrentHealth = 50000; var shieldBefore = owner.GetShieldAmount(); Attack(owner, enemy);
        Check("bloodthirster_visage_injured_nativeheal43point2", Near(owner.Stats.CurrentHealth - 50000, 43.2f) && Near(owner.GetShieldAmount(), shieldBefore), new { heal = owner.Stats.CurrentHealth - 50000, shieldDelta = owner.GetShieldAmount() - shieldBefore });
        owner.Stats.CurrentHealth = owner.Stats.HealthPoints.Total - 10; shieldBefore = owner.GetShieldAmount(); Attack(owner, enemy);
        Check("bloodthirster_visage_excess_shield33point2", Near(owner.GetShieldAmount() - shieldBefore, 33.2f) && Near(owner.Stats.CurrentHealth, owner.Stats.HealthPoints.Total), new { shieldDelta = owner.GetShieldAmount() - shieldBefore, owner.Stats.CurrentHealth });
        Check("bloodthirster_sale_preserves_visage", Sell(owner, 3072) && Near(Heal(owner, 100), 120), owner.Stats.CurrentHealth);
    }
}
catch (Exception e) { failures.Add("exception"); checks["exception"] = new { passed = false, observed = e.ToString() }; }
Check("no_script_errors", errors.Messages.Count == 0, errors.Messages);
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
var engineAssemblyPath = typeof(Game).Assembly.Location;
var engineSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(engineAssemblyPath)));
File.WriteAllText(args[1], JsonSerializer.Serialize(new { family = "strategic-tank", itemIds = new[] { itemId }, engineAssemblyPath, engineSha256,
    referencePath, referenceSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(referencePath))), expectedItemStats, expectedGold,
    passed_all = failures.Count == 0, failures, checks }, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;

sealed class ErrorCounter : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent log) { if (log.Level >= log4net.Core.Level.Error) Messages.Add(log.RenderedMessage + " " + log.GetExceptionString()); }
}
