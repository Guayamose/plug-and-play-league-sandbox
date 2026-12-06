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
if (args.Length < 3) { Console.Error.WriteLine("JungleItemTests <config> <results> <port> [buy|machete|blue|devourer|stats|smite|respawn|upgrade] [Amumu|Warwick|XinZhao]"); return 2; }
var checks = new Dictionary<string, object>(); var failures = new List<string>();
var errors = new JungleItemErrorCounter();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach (var repo in log4net.LogManager.GetAllRepositories())
    if (repo is log4net.Repository.Hierarchy.Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
void Check(string key, bool ok, object observed) { checks[key] = new { passed = ok, observed }; if (!ok) failures.Add(key); Console.WriteLine($"JUNGLEITEM {key} {(ok ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}"); }
bool Near(float a, float b, float tolerance = .05f) => Math.Abs(a - b) <= tolerance;
var scenario = args.Length > 3 ? args[3] : "buy";
var model = args.Length > 4 ? args[4] : "XinZhao";
try
{
    var config = JsonNode.Parse(File.ReadAllText(args[0]), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })!;
    var template = config["players"]![0]!.ToJsonString(); var roster = new JsonArray();
    foreach (var (id, champion, team) in new[] { (1, model, "BLUE"), (2, "Ashe", "PURPLE"), (3, "Janna", "BLUE") })
    {
        var player = JsonNode.Parse(template)!; player["playerId"] = id; player["name"] = "JungleItem" + id;
        player["champion"] = champion; player["team"] = team; player["runes"] = new JsonObject(); player["talents"] = new JsonObject();
        player["summoner1"] = id == 1 ? "SummonerSmite" : "SummonerHeal"; player["summoner2"] = "SummonerFlash";
        roster.Add(player);
    }
    config["players"] = roster; config["gameInfo"]!["MINION_SPAWNS_ENABLED"] = false;
    var launcher = new GameServerLauncher(ushort.Parse(args[2]), config.ToJsonString(), 420); var game = launcher.game; game.Start();
    // These are active simulated players. Disconnected clients receive the
    // ordinary fountain AFK protection, which would invalidate combat fixtures.
    foreach (var player in game.PlayerManager.GetPlayers()) player.IsDisconnected = false;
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
        // Death rewards/events are processed on the victim's next update.
        // This is especially visible when the ranged attacker updates last.
        Advance(50);
        Check("real_attack_" + checks.Count, hits == 1, hits);
    }
    byte campNumber = 90;
    Monster Monster(string monsterModel = "SRU_Gromp")
    {
        var at = owner.Position + new Vector2(100, 0);
        var camp = ApiMapFunctionManager.CreateJungleCamp(new Vector3(at.X, 0, at.Y), campNumber++, TeamId.TEAM_NEUTRAL, "Camp", 999999);
        var monster = ApiMapFunctionManager.CreateJungleMonster("JungleItemFixture" + campNumber, monsterModel, at, Vector3.UnitX, camp);
        game.ObjectManager.AddObject(monster); Fixture(monster); monster.SetPosition(at); Advance(100); return monster;
    }
    int Stacks() => owner.GetBuffWithName("Jungle420DevourerCounter") is Buff counter && !counter.Elapsed() ? counter.StackCount : -1;

    if (scenario == "buy")
    {
        var noSmiteGold = ally.Stats.Gold;
        Check("requires_smite_no_mutation", !Buy(1039, ally) && Near(ally.Stats.Gold, noSmiteGold) && !ally.Inventory.HasItemWithID(1039), ally.Stats.Gold);
        var gold = owner.Stats.Gold;
        Check("machete_buy400", Buy(1039) && Near(gold - owner.Stats.Gold, 400), owner.Stats.Gold);
        var duplicateGold = owner.Stats.Gold;
        Check("jungle_group_unique", !Buy(1039) && Near(owner.Stats.Gold, duplicateGold) && owner.Inventory.GetAllItems().Count(i => i.ItemData.ItemGroup == "JungleItems") == 1, owner.Stats.Gold);
        Check("stalker_upgrade350", Buy(3706) && !owner.Inventory.HasItemWithID(1039) && Near(gold - owner.Stats.Gold, 750), owner.Stats.Gold);
        Check("brutalizer_component", Buy(3134), owner.Stats.AttackDamage.Total);
        Check("warrior_upgrade_total2250", Buy(3707) && !owner.Inventory.HasItemWithID(3706) && !owner.Inventory.HasItemWithID(3134) && Near(gold - owner.Stats.Gold, 2250), owner.Stats.Gold);
        Check("warrior_stats_replace_components", Near(owner.Stats.AttackDamage.Total, 145) && Near(owner.Stats.CooldownReduction.Total, .1f) && Near(owner.Stats.ArmorPenetration.FlatBonus, 10), new { owner.Stats.AttackDamage.Total, cdr = owner.Stats.CooldownReduction.Total, pen = owner.Stats.ArmorPenetration.Total });
        var saleGold = owner.Stats.Gold; Check("warrior_sell1575", Sell(3707) && Near(owner.Stats.Gold - saleGold, 1575), owner.Stats.Gold);
        Check("sale_cleans_stats", Near(owner.Stats.AttackDamage.Total, 100) && Near(owner.Stats.CooldownReduction.Total, 0) && Near(owner.Stats.ArmorPenetration.Total, 0), owner.Stats.AttackDamage.Total);
        var before = owner.Stats.Gold; Buy(1039); Check("machete_sell160", Sell(1039) && Near(owner.Stats.Gold, before - 240), owner.Stats.Gold);
        Check("full_inventory_fixture", Buy(1039) && Buy(1036) && Buy(1036) && Buy(1036) && Buy(1036) && Buy(1036), owner.Inventory.GetAllItems().Count);
        var fullGold = owner.Stats.Gold; owner.Stats.Gold = 0;
        Check("full_inventory_insufficient_gold_reject_atomic", !Buy(3710) && Near(owner.Stats.Gold, 0) && owner.Inventory.HasItemWithID(1039), owner.Inventory.GetAllItems().Select(i => i.ItemData.ItemId));
        owner.Stats.Gold = fullGold;
        Check("full_inventory_upgrade_reuses_component_slot", Buy(3706) && !owner.Inventory.HasItemWithID(1039) && Near(fullGold - owner.Stats.Gold, 350), owner.Inventory.GetAllItems().Select(i => i.ItemData.ItemId));
    }
    else if (scenario is "machete" or "blue")
    {
        var id = scenario == "machete" ? 1039 : 3706; var damage = id == 1039 ? 30f : 45f; var hpRegen = id == 1039 ? 7f : 10f; var mpRegen = id == 1039 ? 3f : 5f;
        Check("buy", Buy(id), id); Field(); var monster = Monster(); owner.Stats.CurrentHealth = 1000; owner.Stats.CurrentMana = 100;
        float burn = 0; int ticks = 0; var observer = new object();
        ApiEventManager.OnTakeDamage.AddListener(observer, monster, (DamageData hit) => { if (hit.DamageSource == DamageSource.DAMAGE_SOURCE_PERIODIC && hit.Attacker == owner) { burn += hit.HealthDamage; ticks++; } });
        Attack(owner, monster); var expected = monster.Stats.GetPostMitigationDamage(damage, DamageType.DAMAGE_TYPE_MAGICAL, owner);
        var hp = owner.Stats.CurrentHealth; var mp = owner.Stats.CurrentMana;
        Check("combat_regen_stats", Near(owner.Stats.HealthRegeneration.Total, hpRegen) && Near(owner.Stats.ManaRegeneration.Total, mpRegen), new { hp = owner.Stats.HealthRegeneration.Total, mp = owner.Stats.ManaRegeneration.Total });
        Advance(1000); Check("combat_regen_resource", Near(owner.Stats.CurrentHealth - hp, hpRegen) && Near(owner.Stats.CurrentMana - mp, mpRegen), new { health = owner.Stats.CurrentHealth - hp, mana = owner.Stats.CurrentMana - mp });
        Advance(1100); Check("monster_burn_two_seconds", Near(burn, expected) && ticks == 4, new { burn, expected, ticks });
        Advance(1100); Check("combat_grace_expires", Near(owner.Stats.HealthRegeneration.Total, 0) && Near(owner.Stats.ManaRegeneration.Total, 0), new { hp = owner.Stats.HealthRegeneration.Total, mp = owner.Stats.ManaRegeneration.Total });
        Attack(monster, owner); Check("incoming_monster_activates_regen", Near(owner.Stats.HealthRegeneration.Total, hpRegen), owner.Stats.HealthRegeneration.Total);
        Check("sell_stops_regen_immediately", Sell(id) && Near(owner.Stats.HealthRegeneration.Total, 0) && Near(owner.Stats.ManaRegeneration.Total, 0), owner.Stats.HealthRegeneration.Total);
    }
    else if (scenario == "upgrade")
    {
        Check("machete_buy", Buy(1039), owner.Stats.Gold); Field();
        var monster = Monster(); Attack(owner, monster); Advance(1000);
        Check("machete_combat_active", Near(owner.Stats.HealthRegeneration.Total, 7), owner.Stats.HealthRegeneration.Total);
        Check("upgrade_preserves_remaining_combat", Buy(3706) && Near(owner.Stats.HealthRegeneration.Total, 10) && Near(owner.Stats.ManaRegeneration.Total, 5), new { hp = owner.Stats.HealthRegeneration.Total, mp = owner.Stats.ManaRegeneration.Total });
        Advance(1500); Check("upgrade_does_not_restart_grace", Near(owner.Stats.HealthRegeneration.Total, 10), owner.Stats.HealthRegeneration.Total);
        Advance(600); Check("upgrade_original_grace_expires", Near(owner.Stats.HealthRegeneration.Total, 0), owner.Stats.HealthRegeneration.Total);
        Field(); monster.SetPosition(owner.Position + new Vector2(100, 0)); Attack(owner, monster);
        Check("warrior_upgrade_keeps_combat", Buy(3707) && Near(owner.Stats.HealthRegeneration.Total, 10), owner.Stats.HealthRegeneration.Total);
        Check("sell_cleans_transferred_combat", Sell(3707) && Near(owner.Stats.HealthRegeneration.Total, 0), owner.Stats.HealthRegeneration.Total);
    }
    else if (scenario == "stats")
    {
        Check("juggernaut_buy", Buy(3709), owner.Stats.Gold);
        Check("juggernaut_stats", Near(owner.Stats.HealthPoints.Total, 10500) && Near(owner.Stats.CooldownReduction.Total, .1f) && Near(owner.Stats.Tenacity.Total, .35f), new { hp = owner.Stats.HealthPoints.Total, cdr = owner.Stats.CooldownReduction.Total, tenacity = owner.Stats.Tenacity.Total });
        Check("merc_treads_buy", Buy(3111), owner.Stats.Gold);
        Check("named_tenacity_does_not_stack", Near(owner.Stats.Tenacity.Total, .35f), owner.Stats.Tenacity.Total);
        Field(); ApiFunctionManager.AddBuff("Stun", 2, 1, enemy.Spells[0], owner, enemy); Advance(1200);
        Check("tenacity_stun_present_before1300", owner.HasBuff("Stun"), owner.Status); Advance(125);
        Check("tenacity_stun_expires1300", !owner.HasBuff("Stun"), owner.Status);
        Check("juggernaut_sale_keeps_other_tenacity", Sell(3709) && Near(owner.Stats.Tenacity.Total, .35f) && Near(owner.Stats.HealthPoints.Total, 10000), new { hp = owner.Stats.HealthPoints.Total, tenacity = owner.Stats.Tenacity.Total });
        Check("last_tenacity_sale_cleans", Sell(3111) && Near(owner.Stats.Tenacity.Total, 0), owner.Stats.Tenacity.Total);
    }
    else if (scenario is "devourer" or "respawn")
    {
        if (scenario == "devourer") Check("devourer_recipe_components", Buy(3706) && Buy(1042) && Buy(1042), owner.Inventory.GetAllItems().Select(i => i.ItemData.ItemId));
        Check("devourer_buy", Buy(3710), owner.Stats.Gold);
        Check("devourer_stats_counter_zero", Near(owner.Stats.AttackSpeedMultiplier.Total, 1.5f) && Stacks() == 0, new { owner.Stats.AttackSpeedMultiplier.Total, stacks = Stacks() }); Field();
        float proc = 0; var observer = new object();
        ApiEventManager.OnTakeDamage.AddListener(observer, enemy, (DamageData hit) => { if (hit.Attacker == owner && hit.DamageType == DamageType.DAMAGE_TYPE_MAGICAL && hit.DamageSource == DamageSource.DAMAGE_SOURCE_PROC && hit.Damage >= 40) proc += hit.Damage; });
        Attack(owner, enemy); Check("devourer_base40_onhit", Near(proc, 40), proc);
        var large = Monster(); large.Stats.CurrentHealth = 100; owner.Stats.AttackDamage.BaseValue = 20000; var gold = owner.Stats.Gold; var goldReward = large.Stats.GoldGivenOnDeath.Total;
        Attack(owner, large); Check("large_monster_adds1", Stacks() == 1, Stacks());
        Check("monster_gold_is_server_reward", large.IsDead && goldReward > 0 && Near(owner.Stats.Gold - gold, goldReward), new { gain = owner.Stats.Gold - gold, goldReward });
        var small = Monster("SRU_MurkwolfMini"); small.Stats.CurrentHealth = 100; Attack(owner, small); Check("small_monster_no_stack", Stacks() == 1, Stacks());
        enemy.SetPosition(owner.Position + new Vector2(100, 0)); enemy.Stats.CurrentHealth = 10000; Advance(100); Attack(owner, enemy);
        Check("champion_kill_adds2", enemy.IsDead && Stacks() == 3, new { enemy.IsDead, stacks = Stacks() });
        while (enemy.IsDead && game.GameTime < 60000) Advance(100);
        Check("enemy_respawn_real_ticks", !enemy.IsDead, game.GameTime); Field(); owner.Stats.AttackDamage.BaseValue = 100; enemy.Stats.CurrentHealth = 10000;
        var previousProc = proc; Attack(owner, enemy); Check("devourer_stacks_increase_onhit", Near(proc - previousProc, 43), proc - previousProc);
        ally.Stats.AttackDamage.BaseValue = 20000; ally.SetPosition(enemy.Position + new Vector2(100, 0)); Advance(100); Attack(ally, enemy);
        Check("champion_assist_adds2", enemy.IsDead && Stacks() == 5, Stacks());
        if (scenario == "respawn")
        {
            while (enemy.IsDead && game.GameTime < 90000) Advance(100);
            Field(); enemy.Stats.AttackDamage.BaseValue = 20000; owner.Stats.CurrentHealth = 10000; Attack(enemy, owner);
            Check("death_keeps_devourer_counter", owner.IsDead && Stacks() == 5 && owner.Inventory.HasItemWithID(3710), new { owner.IsDead, stacks = Stacks() });
            var limit = game.GameTime + 30000; while (owner.IsDead && game.GameTime < limit) Advance(100);
            Check("respawn_keeps_item_stats_and_stacks", !owner.IsDead && Stacks() == 5 && Near(owner.Stats.AttackSpeedMultiplier.Total, 1.5f), new { owner.IsDead, stacks = Stacks(), speed = owner.Stats.AttackSpeedMultiplier.Total });
        }
        var sellGold = owner.Stats.Gold; var preSaleSpeed = owner.Stats.AttackSpeedMultiplier.Total;
        Check("devourer_sale1575", Sell(3710) && Near(owner.Stats.Gold - sellGold, 1575), owner.Stats.Gold);
        Check("devourer_sale_cleans_counter_stats", Stacks() == -1 && Near(owner.Stats.AttackSpeedMultiplier.Total, preSaleSpeed - .5f), new { stacks = Stacks(), speed = owner.Stats.AttackSpeedMultiplier.Total, expected = preSaleSpeed - .5f });
        Check("repurchase_resets_stacks", Buy(3710) && Stacks() == 0, Stacks());
    }
    else if (scenario == "smite")
    {
        var smite = owner.Spells[4]; var same = smite;
        owner.Stats.CooldownReduction.BaseValue = .4f;
        Set(enemy.Stats.MagicResist, 1000); Set(enemy.Stats.Armor, 1000);
        Check("smite_fixture_single_not_5_1_charges", smite.SpellData.MaxAmmo == 1 && smite.CurrentAmmo == 1, new { smite.SpellData.MaxAmmo, smite.CurrentAmmo });
        foreach (var id in new[] { 3706, 3707, 3709, 3710 })
        {
            Check("blue_buy_" + id, Buy(id), id); Field(); owner.Stats.Level = 1; enemy.Stats.CurrentHealth = 10000; smite.SetCooldown(0, true);
            var speed = owner.Stats.GetTrueMoveSpeed(); var enemySpeed = enemy.Stats.GetTrueMoveSpeed(); var enemyHp = enemy.Stats.CurrentHealth;
            var beforeInvalid = smite.CurrentCooldown;
            Check("blue_ally_rejected_without_cooldown_" + id, !smite.Cast(ally.Position, ally.Position, ally) && Near(smite.CurrentCooldown, beforeInvalid), smite.CurrentCooldown);
            Check("blue_champion_cast_" + id, owner.CanCast(smite) && smite.Cast(enemy.Position, enemy.Position, enemy), smite.SpellName); Advance(50);
            Check("blue_damage_slow_" + id, Near(enemyHp - enemy.Stats.CurrentHealth, 28) && Near(enemy.Stats.GetTrueMoveSpeed(), enemySpeed * .5f) && Near(owner.Stats.GetTrueMoveSpeed(), speed), new { damage = enemyHp - enemy.Stats.CurrentHealth, moveSpeed = enemy.Stats.GetTrueMoveSpeed(), expected = enemySpeed * .5f });
            Check("blue_cooldown_blocks_repeat_" + id, Near(smite.CurrentCooldown, 89.95f) && !smite.Cast(enemy.Position, enemy.Position, enemy), smite.CurrentCooldown);
            var remaining = smite.CurrentCooldown; Sell(id);
            Check("sale_preserves_same_smite_cooldown_" + id, ReferenceEquals(same, owner.Spells[4]) && Near(remaining, owner.Spells[4].CurrentCooldown), owner.Spells[4].CurrentCooldown);
            Advance(1900); Check("blue_slow_present_before_two_seconds_" + id, Near(enemy.Stats.GetTrueMoveSpeed(), enemySpeed * .5f), enemy.Stats.GetTrueMoveSpeed());
            Advance(200); Check("blue_slow_expires_two_seconds_" + id, Near(enemy.Stats.GetTrueMoveSpeed(), enemySpeed), enemy.Stats.GetTrueMoveSpeed());
            smite.SetCooldown(0, true); Field(); var hp = enemy.Stats.CurrentHealth;
            Check("base_cannot_smite_champion_" + id, !smite.Cast(enemy.Position, enemy.Position, enemy) && Near(enemy.Stats.CurrentHealth, hp) && Near(smite.CurrentCooldown, 0) && smite.CurrentAmmo == 1, smite.SpellName);
        }
        Buy(3706); Field(); owner.Stats.Level = 18; enemy.Stats.CurrentHealth = 10000; smite.SetCooldown(0, true); smite.Cast(enemy.Position, enemy.Position, enemy); Advance(50);
        Check("blue_level18_true164", Near(10000 - enemy.Stats.CurrentHealth, 164), 10000 - enemy.Stats.CurrentHealth);
        Sell(3706); Buy(1039); Field(); owner.Stats.Level = 1; var monster = Monster(); smite.SetCooldown(0, true);
        var monsterHp = monster.Stats.CurrentHealth;
        Check("base_monster_smite", owner.CanCast(smite) && smite.Cast(monster.Position, monster.Position, monster), smite.SpellName); Advance(50);
        Check("base_monster_damage390", Near(monsterHp - monster.Stats.CurrentHealth, 390), monsterHp - monster.Stats.CurrentHealth);
        var cooldownBeforeUpgrade = smite.CurrentCooldown;
        Check("purchase_preserves_live_cooldown", Buy(3706) && ReferenceEquals(smite, owner.Spells[4]) && Near(cooldownBeforeUpgrade, smite.CurrentCooldown), smite.CurrentCooldown);
        Check("enchant_preserves_live_cooldown", Buy(3709) && ReferenceEquals(smite, owner.Spells[4]) && Near(cooldownBeforeUpgrade, smite.CurrentCooldown), smite.CurrentCooldown);
        Field(); enemy.Stats.AttackDamage.BaseValue = 20000; owner.Stats.CurrentHealth = 100;
        var deathHits = new List<object>(); var deathObserver = new object();
        ApiEventManager.OnTakeDamage.AddListener(deathObserver, owner, (DamageData hit) => deathHits.Add(new { hit.Damage, hit.PostMitigationDamage, hit.HealthDamage, hit.DamageType, hit.DamageResultType }));
        Attack(enemy, owner); ApiEventManager.RemoveAllListenersForOwner(deathObserver);
        Check("smite_death_keeps_spell_and_cooldown", owner.IsDead && ReferenceEquals(smite, owner.Spells[4]) && smite.CurrentCooldown > 80, new { owner.IsDead, hp = owner.Stats.CurrentHealth, armor = owner.Stats.Armor.Total, attackerDamage = enemy.Stats.AttackDamage.Total, cooldown = smite.CurrentCooldown, deathHits });
        var deadline = game.GameTime + 30000; while (owner.IsDead && game.GameTime < deadline) Advance(100);
        Check("smite_respawn_keeps_cooldown", !owner.IsDead && ReferenceEquals(smite, owner.Spells[4]) && smite.CurrentCooldown > 50, smite.CurrentCooldown);
    }
    else throw new ArgumentException("Unknown case " + scenario);
}
catch (Exception e) { failures.Add("exception"); checks["exception"] = new { passed = false, observed = e.ToString() }; }
Check("no_script_errors", errors.Messages.Count == 0, errors.Messages);
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
var engineSha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(typeof(Game).Assembly.Location))).ToLowerInvariant();
File.WriteAllText(args[1], JsonSerializer.Serialize(new { champion = model, scenario, engineSha256, passed_all = failures.Count == 0, failures, checks }, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;

sealed class JungleItemErrorCounter : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent log) { if (log.Level >= log4net.Core.Level.Error) Messages.Add(log.RenderedMessage + " " + log.GetExceptionString()); }
}
