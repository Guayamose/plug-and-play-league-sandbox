using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.Logging;
using log4net;
using log4net.Repository.Hierarchy;

if (args.Length < 2 || args.Length > 3) return 2;
var checks = new Dictionary<string, object?>();
var failures = new List<string>();
var errors = new SharedErrorCounter();
var effectiveProfilePath = Path.GetFullPath(args[1]) + ".profile.json";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
string Hash(string path) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
void Check(string name, bool passed, object observed)
{
    checks[name] = new { passed, observed };
    if (!passed) failures.Add(name);
    Console.WriteLine($"SHARED {name}: {(passed ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}");
}
bool Near(float left, float right) => Math.Abs(left - right) < .02f;
try
{
    _ = LoggerProvider.GetLogger();
    errors.ActivateOptions();
    foreach (var repository in LogManager.GetAllRepositories())
        if (repository is Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
    var config = JsonNode.Parse(File.ReadAllText(args[0]), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })!.AsObject();
    var template = config["players"]![0]!.ToJsonString();
    var players = new JsonArray();
    var content = config["gameInfo"]!["CONTENT_PATH"]!.GetValue<string>();
    var scalingRune = Directory.GetFiles(Path.Combine(content, "LeagueSandbox-Default", "Items"), "*.json", SearchOption.AllDirectories)
        .Select(p => JsonNode.Parse(File.ReadAllText(p))!)
        .First(p => int.Parse(p["MetaData"]!["Id"]!.ToString()) >= 5000 &&
            p["Values"]!["Data"]?["rFlatSpellBlockModPerLevel"] != null &&
            float.Parse(p["Values"]!["Data"]!["rFlatSpellBlockModPerLevel"]!.ToString(), System.Globalization.CultureInfo.InvariantCulture) > 0);
    var runeId = int.Parse(scalingRune["MetaData"]!["Id"]!.ToString());
    var runeGrowth = float.Parse(scalingRune["Values"]!["Data"]!["rFlatSpellBlockModPerLevel"]!.ToString(), System.Globalization.CultureInfo.InvariantCulture);
    foreach (var (id, model, team) in new[] { (1, "Ezreal", "BLUE"), (2, "Ashe", "BLUE"), (3, "Garen", "PURPLE") })
    {
        var player = JsonNode.Parse(template)!;
        player["playerId"] = id; player["name"] = "Shared" + id; player["champion"] = model; player["team"] = team;
        player["summoner1"] = "SummonerHeal"; player["summoner2"] = "SummonerFlash";
        player["runes"] = id == 1 ? new JsonObject { ["1"] = runeId } : new JsonObject();
        player["talents"] = id == 2 ? new JsonObject { ["4312"] = 3, ["4132"] = 1, ["4113"] = 4 } : new JsonObject();
        players.Add(player);
    }
    config["players"] = players;
    File.WriteAllText(effectiveProfilePath, config.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    var launcher = new GameServerLauncher(args.Length == 3 ? ushort.Parse(args[2]) : (ushort)55147, config.ToJsonString(), 420);
    var game = launcher.game;
    game.Start();
    var champions = game.PlayerManager.GetPlayers().OrderBy(p => p.ClientId).Select(p => p.Champion).ToArray();
    var caster = champions[0]; var ally = champions[1]; var enemy = champions[2];
    Check("rune_linear_growth_initial_level", Near(caster.Stats.MagicResist.FlatBonus, runeGrowth * caster.Stats.Level), new { runeId, runeGrowth, caster.Stats.Level, bonus = caster.Stats.MagicResist.FlatBonus });
    caster.LevelUp(true);
    Check("rune_growth_replaced_after_levelup", Near(caster.Stats.MagicResist.FlatBonus, runeGrowth * caster.Stats.Level), new { caster.Stats.Level, bonus = caster.Stats.MagicResist.FlatBonus });
    var origin = game.Map.NavigationGrid.GetClosestTerrainExit(new Vector2(7000, 7000), 100);
    caster.TeleportTo(origin.X, origin.Y); ally.TeleportTo(origin.X + 50, origin.Y); enemy.TeleportTo(origin.X + 100, origin.Y);
    Check("mastery_fleet_of_foot", Near(ally.Stats.MoveSpeed.PercentBonus, .015f), ally.Stats.MoveSpeed.PercentBonus);
    Check("mastery_martial_mastery", Near(ally.Stats.AttackDamage.FlatBonus, 4), ally.Stats.AttackDamage.FlatBonus);
    Check("mastery_sorcery", Near(ally.Stats.CooldownReduction.Total, .05f), ally.Stats.CooldownReduction.Total);

    Spell Invoke(string name, AttackableUnit? target = null)
    {
        var spell = new Spell(game, caster, name, (byte)SpellSlotType.SummonerSpellSlots);
        spell.SetLevel(1);
        spell.Script.OnSpellPreCast(caster, spell, target!, target?.Position ?? caster.Position, caster.Position);
        return spell;
    }
    foreach (var champion in champions) { champion.Stats.ManaPoints.BaseValue = 1000; champion.Stats.CurrentMana = 0; champion.Stats.HealthPoints.BaseValue = 10000; champion.Stats.CurrentHealth = 5000; }
    Invoke("SummonerMana");
    Check("clarity_allies_once", Near(caster.Stats.CurrentMana, 400) && Near(ally.Stats.CurrentMana, 400) && Near(enemy.Stats.CurrentMana, 0), new { casterMana = caster.Stats.CurrentMana, allyMana = ally.Stats.CurrentMana, enemyMana = enemy.Stats.CurrentMana });
    var beforeEnemy = enemy.Stats.CurrentHealth;
    Invoke("SummonerHeal", enemy);
    var heal = 75 + 15 * caster.Stats.Level;
    Check("heal_enemy_target_is_not_healed", Near(enemy.Stats.CurrentHealth, beforeEnemy), new { beforeEnemy, after = enemy.Stats.CurrentHealth });
    Check("heal_caster_and_one_ally_use_caster_level", Near(caster.Stats.CurrentHealth, 5000 + heal) && Near(ally.Stats.CurrentHealth, 5000 + heal), new { heal, casterHealth = caster.Stats.CurrentHealth, allyHealth = ally.Stats.CurrentHealth });
    enemy.Stats.Armor.BaseValue = 0;
    Invoke("SummonerExhaust", enemy);
    var before = caster.Stats.CurrentHealth;
    caster.Stats.Armor.BaseValue = 0; caster.Stats.Armor.FlatBonus = 0;
    caster.TakeDamage(enemy, 100, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
    Check("exhaust_outgoing_damage", Near(before - caster.Stats.CurrentHealth, 60), before - caster.Stats.CurrentHealth);
    enemy.RemoveBuffsWithName("SummonerExhaustDebuff");
    before = caster.Stats.CurrentHealth;
    caster.TakeDamage(enemy, 100, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
    Check("exhaust_listener_removed", Near(before - caster.Stats.CurrentHealth, 100), before - caster.Stats.CurrentHealth);
    before = enemy.Stats.CurrentHealth;
    Invoke("SummonerDot", enemy);
    Check("ignite_grievous_wounds", Near(enemy.Stats.HealingReceivedMultiplier, .5f), enemy.Stats.HealingReceivedMultiplier);
    enemy.GetBuffWithName("SummonerDot").Update(5000);
    Check("ignite_exact_five_ticks_coarse_update", Near(before - enemy.Stats.CurrentHealth, 50 + 20 * caster.Stats.Level), new { damage = before - enemy.Stats.CurrentHealth, expected = 50 + 20 * caster.Stats.Level });
    Check("ignite_reduction_expires", Near(enemy.Stats.HealingReceivedMultiplier, 1), enemy.Stats.HealingReceivedMultiplier);
    before = caster.Stats.CurrentHealth;
    Invoke("SummonerBarrier");
    caster.TakeDamage(enemy, 100, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
    Check("barrier_absorbs_damage", Near(caster.Stats.CurrentHealth, before), new { before, after = caster.Stats.CurrentHealth });
    caster.ClearShields();

    var minion = new Minion(game, null!, origin, "Blue_Minion_Basic", "SharedSmite", team: TeamId.TEAM_PURPLE);
    minion.Stats.HealthPoints.BaseValue = 2000; minion.Stats.CurrentHealth = 2000;
    caster.Stats.Level = 12; Invoke("SummonerSmite", minion);
    Check("smite_level12", Near(minion.Stats.CurrentHealth, 1280), minion.Stats.CurrentHealth);
    before = enemy.Stats.CurrentHealth; Invoke("SummonerSmite", enemy);
    Check("base_smite_rejects_champion_damage", Near(before, enemy.Stats.CurrentHealth), new { before, after = enemy.Stats.CurrentHealth });

    void ClearItems() { for (byte slot = 0; slot < 6; slot++) if (caster.Inventory.GetItem(slot) != null) caster.Inventory.RemoveItem(slot, caster); }
    ClearItems();
    var baseAd = caster.Stats.AttackDamage.Total;
    for (var i = 0; i < 6; i++) caster.Inventory.AddItem(game.ItemManager.GetItemType(1036), caster);
    var fullAd = caster.Stats.AttackDamage.Total;
    var rejected = caster.Inventory.AddItem(game.ItemManager.GetItemType(1036), caster);
    Check("full_inventory_does_not_grant_stats", !rejected.Value && Near(caster.Stats.AttackDamage.Total, fullAd) && Near(fullAd - baseAd, 60), new { rejected = !rejected.Value, baseAd, fullAd, after = caster.Stats.AttackDamage.Total });
    ClearItems(); Check("item_stats_removed", Near(caster.Stats.AttackDamage.Total, baseAd), new { baseAd, after = caster.Stats.AttackDamage.Total });
    var crit = caster.Stats.CriticalDamage.Total;
    caster.Inventory.AddItem(game.ItemManager.GetItemType(3031), caster);
    caster.Inventory.AddItem(game.ItemManager.GetItemType(3031), caster);
    Check("infinity_edge_unique_passive", Near(caster.Stats.CriticalDamage.Total - crit, .5f), caster.Stats.CriticalDamage.Total);
    caster.Inventory.RemoveItem((byte)0, caster);
    Check("unique_passive_survives_one_copy_removed", Near(caster.Stats.CriticalDamage.Total - crit, .5f), caster.Stats.CriticalDamage.Total);
    ClearItems(); Check("unique_passive_removed_with_last_copy", Near(caster.Stats.CriticalDamage.Total, crit), caster.Stats.CriticalDamage.Total);
    var ap = caster.Stats.AbilityPower.Total;
    caster.Inventory.AddItem(game.ItemManager.GetItemType(3089), caster);
    Check("rabadon_amplifies_base_and_item_ap", Near(caster.Stats.AbilityPower.Total, (ap + 120) * 1.3f), new { before = ap, after = caster.Stats.AbilityPower.Total });
    ClearItems();
    caster.Inventory.AddItem(game.ItemManager.GetItemType(3142), caster);
    var youmuuItem=caster.Inventory.GetItem("YoumusBlade");
    var youmuuSlot=(byte)(caster.Inventory.GetItemSlot(youmuuItem)+(byte)SpellSlotType.InventorySlots);
    var youmuu=caster.Spells[youmuuSlot];
    var beforeMs=caster.Stats.MoveSpeed.PercentBonus;
    var beforeAs=caster.Stats.AttackSpeedMultiplier.Total;
    youmuu.Script.OnSpellPreCast(caster,youmuu,caster,caster.Position,caster.Position);
    Check("literal_active_youmuu_grants_haste_and_additive_as",Near(caster.Stats.MoveSpeed.PercentBonus-beforeMs,.2f)&&Near(caster.Stats.AttackSpeedMultiplier.Total-beforeAs,.4f),new{moveSpeedDelta=caster.Stats.MoveSpeed.PercentBonus-beforeMs,attackSpeedDelta=caster.Stats.AttackSpeedMultiplier.Total-beforeAs});
    caster.GetBuffWithName("YoumuusGhostblade").Update(6000);
    Check("literal_active_youmuu_expires",Near(caster.Stats.MoveSpeed.PercentBonus,beforeMs)&&Near(caster.Stats.AttackSpeedMultiplier.Total,beforeAs),new{beforeMs,afterMs=caster.Stats.MoveSpeed.PercentBonus,beforeAs,afterAs=caster.Stats.AttackSpeedMultiplier.Total});
    ClearItems();
    caster.Inventory.AddItem(game.ItemManager.GetItemType(2003), caster);
    var potion = caster.Spells[(byte)SpellSlotType.InventorySlots];
    potion.Script.OnSpellPreCast(caster, potion, caster, caster.Position, caster.Position);
    Check("potion_installed_and_consumed", caster.HasBuff("RegenerationPotion") && caster.Inventory.GetItem((byte)0) == null, new { hasBuff = caster.HasBuff("RegenerationPotion"), slotEmpty = caster.Inventory.GetItem((byte)0) == null });
    Check("summoner_cooldown_ignores_item_cdr", !Invoke("SummonerBarrier").Script.ScriptMetadata.CooldownIsAffectedByCDR, "metadata false");
    ITalentScript Mastery(int id, ObjAIBase owner, byte rank)
    {
        var script = CSharpScriptEngine.CreateObjectStatic<ITalentScript>("Talents", "Talent_" + id)!;
        if (script == null) throw new InvalidOperationException("Missing mastery " + id);
        script.OnActivate(owner, rank); return script;
    }
    Mastery(4124, ally, 1);
    ally.Stats.CurrentHealth = 100; ally.Stats.CurrentMana = 100;
    ApiEventManager.OnKillUnit.Publish(ally, new DeathData { Killer = ally, Unit = minion });
    Check("feast_heals_and_restores_mana", Near(ally.Stats.CurrentHealth, 103) && Near(ally.Stats.CurrentMana, 101), new { ally.Stats.CurrentHealth, ally.Stats.CurrentMana });
    Mastery(4211, ally, 2);
    ally.Stats.Armor.BaseValue = 0; ally.Stats.Armor.FlatBonus = 0;
    var hit = new DamageData { Attacker = enemy, Target = ally, Damage = 100, PostMitigationDamage = 100, DamageType = DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource = DamageSource.DAMAGE_SOURCE_ATTACK, IsAutoAttack = true };
    before = ally.Stats.CurrentHealth;
    ally.TakeDamage(hit, false);
    Check("block_reduces_champion_attacks", Near(before - ally.Stats.CurrentHealth, 98), before - ally.Stats.CurrentHealth);
    ally.Stats.CurrentHealth = 1000;
    Mastery(4154, ally, 1);
    ally.Stats.AbilityPower.BaseValue = 100;
    minion.Stats.MagicResist.BaseValue = 0;
    hit = new DamageData { Attacker = ally, Target = minion, IsAutoAttack = true, DamageResultType = DamageResultType.RESULT_CRITICAL };
    before = minion.Stats.CurrentHealth;
    ApiEventManager.OnHitUnit.Publish(ally, hit);
    Check("arcane_blade_onhit", Near(before - minion.Stats.CurrentHealth, 5), before - minion.Stats.CurrentHealth);
    var attackSpeed = ally.Stats.AttackSpeedMultiplier.Total;
    Mastery(4151, ally, 1);
    for (var i = 0; i < 3; i++) ally.AutoAttackHit(minion,true);
    Check("frenzy_three_crit_stacks", Near(ally.Stats.AttackSpeedMultiplier.Total - attackSpeed, .15f), new { attackSpeed, after = ally.Stats.AttackSpeedMultiplier.Total });
    for(var i=0;i<299;i++)game.Update(10);
    Check("frenzy_persists_before_actual_3s",Near(ally.Stats.AttackSpeedMultiplier.Total-attackSpeed,.15f),ally.Stats.AttackSpeedMultiplier.Total);
    game.Update(10);
    Check("frenzy_expires", Near(ally.Stats.AttackSpeedMultiplier.Total, attackSpeed), ally.Stats.AttackSpeedMultiplier.Total);
    caster.Stats.AttackDamage.BaseValue = 100; caster.Stats.AttackDamage.FlatBonus = 20;
    Mastery(4142, caster, 3);
    for (var i = 0; i < 5; i++) ApiEventManager.OnUpdateStats.Publish(caster, 1);
    Check("warlord_does_not_feed_back_on_itself", Near(caster.Stats.AttackDamage.FlatBonus, 21), caster.Stats.AttackDamage.FlatBonus);
    caster.Inventory.AddItem(game.ItemManager.GetItemType(1036), caster);
    ApiEventManager.OnUpdateStats.Publish(caster, 1);
    Check("warlord_tracks_item_ad", Near(caster.Stats.AttackDamage.FlatBonus, 31.5f), caster.Stats.AttackDamage.FlatBonus);
    ClearItems();
    caster.Stats.Armor.BaseValue = 100; caster.Stats.Armor.FlatBonus = 20;
    caster.Stats.MagicResist.BaseValue = 100; caster.Stats.MagicResist.FlatBonus = 20;
    Mastery(4213, caster, 2);
    for (var i = 0; i < 5; i++) ApiEventManager.OnUpdateStats.Publish(caster, 1);
    Check("enchanted_armor_only_bonus_resists", Near(caster.Stats.Armor.Total, 121) && Near(caster.Stats.MagicResist.Total, 121), new { armor = caster.Stats.Armor.Total, mr = caster.Stats.MagicResist.Total });
    game.Stop();
}
catch (Exception exception) { failures.Add("exception"); checks["exception"] = exception.ToString(); Console.Error.WriteLine(exception); }
Check("no_script_runtime_errors", errors.Messages.Count == 0, errors.Messages);
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1], JsonSerializer.Serialize(new { checks, failures, passed = failures.Count == 0, engineSha256 = Hash(typeof(Game).Assembly.Location), effectiveProfilePath, effectiveProfileSha256 = File.Exists(effectiveProfilePath) ? Hash(effectiveProfilePath) : null, seed = 420, port = args.Length == 3 ? ushort.Parse(args[2]) : (ushort)55147, note = "Direct script/unit/inventory probe; network cast validation and the full shared catalog are not certified." }, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;

sealed class SharedErrorCounter : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent entry)
    {
        if (entry.Level >= log4net.Core.Level.Error) Messages.Add(entry.RenderedMessage + " " + entry.GetExceptionString());
    }
}
