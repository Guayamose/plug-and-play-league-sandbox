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
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length < 3) { Console.Error.WriteLine("FinishedAttackItemTests <config> <results> <port> [pd|sheen|q|bt]"); return 2; }
var checks = new Dictionary<string, object>(); var failures = new List<string>();
var errors = new FinishedAttackErrorCounter();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach (var repo in log4net.LogManager.GetAllRepositories())
    if (repo is log4net.Repository.Hierarchy.Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
void Check(string key, bool ok, object observed) { checks[key] = new { passed = ok, observed }; if (!ok) failures.Add(key); Console.WriteLine($"FINISHEDATTACK {key} {(ok ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}"); }
bool Near(float a, float b, float tolerance = .05f) => Math.Abs(a - b) <= tolerance;
var scenario = args.Length > 3 ? args[3] : "pd";
var model = args.Length > 4 ? args[4] : "Ezreal";
try
{
    var config = JsonNode.Parse(File.ReadAllText(args[0]), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })!;
    var template = config["players"]![0]!.ToJsonString(); var roster = new JsonArray();
    foreach (var (id, champion, team) in new[] { (1, model, "BLUE"), (2, "Ashe", "PURPLE"), (3, "Garen", "BLUE") })
    {
        var player = JsonNode.Parse(template)!; player["playerId"] = id; player["name"] = "JungleItem" + id;
        player["champion"] = champion; player["team"] = team; player["runes"] = new JsonObject(); player["talents"] = new JsonObject();
        player["summoner1"] = id == 1 ? "SummonerSmite" : "SummonerHeal"; player["summoner2"] = "SummonerFlash";
        roster.Add(player);
    }
    config["players"] = roster; config["gameInfo"]!["MINION_SPAWNS_ENABLED"] = false;
    var launcher = new GameServerLauncher(ushort.Parse(args[2]), config.ToJsonString(), 420); var game = launcher.game; game.Start();
    game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    var champions = game.PlayerManager.GetPlayers().Select(p => p.Champion).ToArray();
    var owner = champions[0]; var enemy = champions[1]; var ally = champions[2];
    void Set(Stat stat, float value) { stat.BaseValue = value; stat.BaseBonus = 0; stat.FlatBonus = 0; stat.PercentBonus = 0; stat.PercentBaseBonus = 0; }
    void Fixture(ObjAIBase unit)
    {
        unit.PauseAI(true); unit.SetTargetUnit(null, true); unit.UpdateMoveOrder(OrderType.Hold, false);
        Set(unit.Stats.HealthPoints, 10000); Set(unit.Stats.ManaPoints, 10000); Set(unit.Stats.HealthRegeneration, 0); Set(unit.Stats.ManaRegeneration, 0);
        Set(unit.Stats.Armor, 0); Set(unit.Stats.MagicResist, 0); Set(unit.Stats.AttackDamage, 100); Set(unit.Stats.AbilityPower, 0); Set(unit.Stats.CriticalChance, 0);
        Set(unit.Stats.ArmorPenetration, 0); Set(unit.Stats.CooldownReduction, 0); Set(unit.Stats.AttackSpeedMultiplier, 1); Set(unit.Stats.Tenacity, 0);
        unit.Stats.CurrentHealth = 10000; unit.Stats.CurrentMana = 10000;
        foreach (var s in unit.Spells.Where(kv => kv.Key < 4).Select(kv => kv.Value)) s.SetLevel(0);
    }
    foreach (var c in champions) { Fixture(c); c.Stats.Gold = 30000; }
    void Advance(float ms) { var until = game.GameTime + ms; while (game.GameTime < until) game.Update(Math.Min(25, until - game.GameTime)); }
    void Hold(ObjAIBase unit) { unit.SetSpellToCast(null, Vector2.Zero); unit.SetTargetUnit(null, true); unit.UpdateMoveOrder(OrderType.Hold, false); unit.CancelAutoAttack(true, true); }
    void Field() { owner.TeleportTo(new Vector2(7000, 7000)); enemy.TeleportTo(new Vector2(7200, 7000)); ally.TeleportTo(new Vector2(7100, 7100)); Advance(100); }
    bool Buy(int id, Champion? purchaser = null)
    {
        var who = purchaser ?? owner; Hold(who); who.TeleportTo(game.Map.MapScript.GetFountainPosition(who.Team));
        return who.Shop.HandleItemBuyRequest(id);
    }
    bool Sell(int id)
    {
        Hold(owner); owner.TeleportTo(game.Map.MapScript.GetFountainPosition(owner.Team));
        var item = owner.Inventory.GetAllItems().First(i => i.ItemData.ItemId == id);
        return owner.Shop.HandleItemSellRequest(owner.Inventory.GetItemSlot(item));
    }
    void Attack(ObjAIBase attacker, AttackableUnit victim)
    {
        Hold(attacker); var hits = 0; var listener = new object();
        ApiEventManager.OnHitUnit.AddListener(listener, attacker, (DamageData hit) => { if (hit.Target == victim) hits++; }, true);
        attacker.SetTargetUnit(victim, true); attacker.UpdateMoveOrder(OrderType.AttackTo, false);
        for (var i = 0; i < 500 && hits == 0; i++) game.Update(10);
        Hold(attacker); ApiEventManager.RemoveAllListenersForOwner(listener);
        Check("real_attack_" + checks.Count, hits == 1, hits);
    }
    bool Ready() => owner.GetBuffsWithName("Sheen420Ready").Any(buff => !buff.Elapsed());
    void CastW()
    {
        Hold(owner); var spell = owner.Spells[1]; spell.SetLevel(1); spell.SetCooldown(0, true);
        var at = owner.Position + new Vector2(0, 900);
        Check("real_w_" + checks.Count, spell.Cast(at, at, null), spell.SpellName); Advance(300); Hold(owner);
    }
    float DamageFromAttack()
    {
        var hp = enemy.Stats.CurrentHealth; Attack(owner, enemy); return hp - enemy.Stats.CurrentHealth;
    }
    float AttackInterval()
    {
        Hold(owner); var times = new List<float>(); var observer = new object();
        ApiEventManager.OnHitUnit.AddListener(observer, owner, (DamageData hit) => { if (hit.Target == enemy) times.Add(game.GameTime); });
        owner.SetTargetUnit(enemy, true); owner.UpdateMoveOrder(OrderType.AttackTo, false);
        for (var i = 0; i < 1000 && times.Count < 2; i++) game.Update(10);
        Hold(owner); ApiEventManager.RemoveAllListenersForOwner(observer);
        Check("cadence_real_hits_" + checks.Count, times.Count == 2, times);
        return times.Count == 2 ? times[1] - times[0] : 0;
    }
    if (scenario == "pd")
    {
        Set(owner.Stats.MoveSpeed, 300);
        var gold = owner.Stats.Gold; Check("pd_buy2800", Buy(3046) && Near(gold - owner.Stats.Gold, 2800), owner.Stats.Gold);
        Check("pd_base_stats", Near(owner.Stats.AttackSpeedMultiplier.Total, 1.5f) && Near(owner.Stats.CriticalChance.Total, .3f) && Near(owner.Stats.MoveSpeed.PercentBonus, .05f), new { attackSpeed = owner.Stats.AttackSpeedMultiplier.Total, crit = owner.Stats.CriticalChance.Total, ms = owner.Stats.MoveSpeed.PercentBonus });
        Field(); var overlap = new Vector2(7000, 7000); owner.SetPosition(overlap); enemy.SetPosition(overlap + new Vector2(10, 0));
        var before = owner.Position; owner.OnCollision(enemy);
        Check("pd_ghost_real_collision_bypass", owner.Status.HasFlag(StatusFlags.Ghosted) && owner.Position == before, new { owner.Status, owner.Position });
        Field(); var fasterInterval = AttackInterval();
        Check("pd_duplicate_base_stats_stack", Buy(3046) && Near(owner.Stats.AttackSpeedMultiplier.Total, 2) && Near(owner.Stats.CriticalChance.Total, .6f), owner.Stats.AttackSpeedMultiplier.Total);
        Check("pd_unique_single_ghost", owner.GetBuffsWithName("PhantomDancer420Ghost").Count == 1, owner.GetBuffsWithName("PhantomDancer420Ghost").Count);
        Check("pd_first_sale_retains_ghost", Sell(3046) && owner.Status.HasFlag(StatusFlags.Ghosted) && Near(owner.Stats.AttackSpeedMultiplier.Total, 1.5f), owner.Status);
        var sellGold = owner.Stats.Gold; Check("pd_last_sale1960_cleans_stats", Sell(3046) && Near(owner.Stats.Gold - sellGold, 1960) && !owner.Status.HasFlag(StatusFlags.Ghosted) && Near(owner.Stats.AttackSpeedMultiplier.Total, 1) && Near(owner.Stats.CriticalChance.Total, 0) && Near(owner.Stats.MoveSpeed.PercentBonus, 0), owner.Stats.Gold);
        Field(); owner.SetPosition(overlap); enemy.SetPosition(overlap + new Vector2(10, 0)); before = owner.Position; owner.OnCollision(enemy);
        Check("pd_sale_restores_actual_collision", Vector2.Distance(owner.Position, before) > 10, new { before, owner.Position });
        Field(); var baseInterval = AttackInterval();
        Check("pd_actual_attack_cadence_50percent_faster", fasterInterval > 0 && Near(baseInterval / fasterInterval, 1.5f, .03f), new { fasterInterval, baseInterval });
    }
    else if (scenario == "sheen" || scenario == "q")
    {
        var gold = owner.Stats.Gold; Check("sheen_buy1200", Buy(3057) && Near(gold - owner.Stats.Gold, 1200), owner.Stats.Gold);
        Check("sheen_base_stats", Near(owner.Stats.AbilityPower.Total, 25) && Near(owner.Stats.ManaPoints.Total, 10200), new { ap = owner.Stats.AbilityPower.Total, mana = owner.Stats.ManaPoints.Total });
        Check("bonus_ad_component", Buy(1036), owner.Stats.AttackDamage.Total); Field();
        if (scenario == "sheen")
        {
            Check("unprimed_basic110", Near(DamageFromAttack(), 110), enemy.Stats.CurrentHealth);
            CastW(); Check("sheen_cast_arms", Ready(), owner.Status);
            Check("sheen_basic210_base_ad_only", Near(DamageFromAttack(), 210) && !Ready(), enemy.Stats.CurrentHealth);
            CastW(); Check("sheen_1500ms_cooldown_does_not_arm", !Ready(), game.GameTime);
            Advance(1600); CastW(); Check("sheen_cooldown_recovers", Ready(), game.GameTime);
            Advance(10100); Check("sheen_ten_second_expiry", !Ready() && Near(DamageFromAttack(), 110), enemy.Stats.CurrentHealth);
            Check("second_sheen", Buy(3057), owner.Inventory.GetAllItems().Count); Field(); Advance(1600); CastW();
            Check("sheen_unique_proc_with_two_copies210", Near(DamageFromAttack(), 210), enemy.Stats.CurrentHealth);
            Advance(1600); CastW(); Check("first_sheen_sale_keeps_proc", Sell(3057) && Ready(), owner.Stats.AbilityPower.Total);
            var sellGold = owner.Stats.Gold; Check("last_sheen_sale840_removes_primed", Sell(3057) && !Ready() && Near(owner.Stats.Gold - sellGold, 840) && Near(owner.Stats.AbilityPower.Total, 0) && Near(owner.Stats.ManaPoints.Total, 10000), owner.Stats.Gold);
            Field(); Check("sale_stops_future_arms", !Ready() && Near(DamageFromAttack(), 110), enemy.Stats.CurrentHealth); CastW(); Check("sale_detaches_cast_listener", !Ready(), owner.Status);
        }
        else
        {
            var q = owner.Spells[0]; q.SetLevel(1); q.SetCooldown(0, true);
            var expected = 35 + owner.Stats.AttackDamage.Total * q.SpellData.AttackDamageCoefficient + owner.Stats.AbilityPower.Total * q.SpellData.MagicDamageCoefficient + 100;
            var hp = enemy.Stats.CurrentHealth;
            Check("ezreal_q_real_cast", q.Cast(enemy.Position, enemy.Position, null), q.SpellName); Advance(1200); Hold(owner);
            Check("ezreal_q_consumes_one_spellblade", Near(hp - enemy.Stats.CurrentHealth, expected) && !Ready(), new { damage = hp - enemy.Stats.CurrentHealth, expected });
            Check("q_followup_basic_not_empowered", Near(DamageFromAttack(), 110), enemy.Stats.CurrentHealth);
        }
    }
    else if (scenario == "bt")
    {
        Check("bt_buy80ad20ls", Buy(3072) && Near(owner.Stats.AttackDamage.Total, 180) && Near(owner.Stats.LifeSteal.Total, .2f), new { ad = owner.Stats.AttackDamage.Total, ls = owner.Stats.LifeSteal.Total }); Field();
        owner.Stats.CurrentHealth = 9000; Attack(owner, enemy);
        Check("bt_native_lifesteal36_no_shield_while_injured", Near(owner.Stats.CurrentHealth, 9036) && Near(owner.GetShieldAmount(), 0), new { owner.Stats.CurrentHealth, shield = owner.GetShieldAmount() });
        owner.Stats.CurrentHealth = 9990; Attack(owner, enemy);
        Check("bt_only_excess26_to_shield", Near(owner.Stats.CurrentHealth, 10000) && Near(owner.GetShieldAmount(), 26), owner.GetShieldAmount());
        Attack(owner, enemy); Check("bt_level1_cap50", Near(owner.GetShieldAmount(), 50), owner.GetShieldAmount());
        owner.TakeDamage(enemy, 20, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
        Check("bt_real_shield_absorbs", Near(owner.GetShieldAmount(), 30) && Near(owner.Stats.CurrentHealth, 10000), owner.GetShieldAmount());
        Advance(24900); Check("bt_no_decay_before25sec", Near(owner.GetShieldAmount(), 30), owner.GetShieldAmount());
        Advance(1100); Check("bt_candidate_decay5_persec_after25", Near(owner.GetShieldAmount(), 25, .15f), owner.GetShieldAmount());
        Attack(owner, enemy); var current = owner.GetShieldAmount(); Advance(2000); Check("bt_combat_resets_decay", Near(owner.GetShieldAmount(), current), owner.GetShieldAmount());
        Check("bt_second_copy_unique_lifesteal", Buy(3072) && Near(owner.Stats.LifeSteal.Total, .2f) && Near(owner.Stats.AttackDamage.Total, 260), owner.Stats.LifeSteal.Total);
        Check("bt_first_sale_retains_unique", Sell(3072) && Near(owner.Stats.LifeSteal.Total, .2f), owner.Stats.LifeSteal.Total);
        var otherShield = owner.AddShield(15, 60); var saleGold = owner.Stats.Gold;
        Check("bt_last_sale2450_removes_owned_shield_stats", Sell(3072) && Near(owner.Stats.Gold - saleGold, 2450) && Near(owner.Stats.LifeSteal.Total, 0) && Near(owner.Stats.AttackDamage.Total, 100) && Near(owner.GetShieldAmount(), 15), new { shield = owner.GetShieldAmount(), owner.Stats.Gold });
        owner.RemoveShield(otherShield); Field(); Attack(owner, enemy); Check("bt_sale_detaches_overheal", Near(owner.GetShieldAmount(), 0), owner.GetShieldAmount());
    }
    else throw new ArgumentException("Unknown case " + scenario);
}
catch (Exception e) { failures.Add("exception"); checks["exception"] = new { passed = false, observed = e.ToString() }; }
Check("no_script_errors", errors.Messages.Count == 0, errors.Messages);
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
var engineAssemblyPath = typeof(Game).Assembly.Location;
var engineSha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(engineAssemblyPath))).ToLowerInvariant();
File.WriteAllText(args[1], JsonSerializer.Serialize(new { champion = model, scenario, passed_all = failures.Count == 0, failures, checks, engineAssemblyPath, engineSha256 }, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;
sealed class FinishedAttackErrorCounter : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent log) { if (log.Level >= log4net.Core.Level.Error) Messages.Add(log.RenderedMessage + " " + log.GetExceptionString()); }
}
