using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameServerCore.Enums;
using GameServerCore.Packets.PacketDefinitions.Requests;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Inventory;
using LeagueSandbox.GameServer.Packets.PacketHandlers;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length < 2 || args.Length > 3) { Console.Error.WriteLine("InventoryActionTests <map11-config> <results.json> [port]"); return 2; }
var checks = new Dictionary<string, object?>();
var failed = new List<string>();
var listenerOwner = new object();
var errors = new InventoryErrorCounter();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach (var repository in log4net.LogManager.GetAllRepositories())
    if (repository is log4net.Repository.Hierarchy.Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
void Check(string key, bool ok, object observed)
{
    checks[key] = new { passed = ok, observed };
    if (!ok) failed.Add(key);
    Console.WriteLine($"INVENTORY {key}: {(ok ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}");
}
try
{
    var config = JsonNode.Parse(File.ReadAllText(args[0]))!.AsObject();
    var template = config["players"]![0]!.ToJsonString();
    var players = new JsonArray();
    foreach (var (id, team) in new[] { (1, "BLUE"), (2, "PURPLE") })
    {
        var player = JsonNode.Parse(template)!.AsObject();
        player["playerId"] = id; player["name"] = "Inventory" + id; player["champion"] = "Garen"; player["team"] = team;
        player["runes"] = new JsonObject(); player["talents"] = new JsonObject(); players.Add(player);
    }
    config["players"] = players;
    var game = new GameServerLauncher(args.Length == 3 ? ushort.Parse(args[2]) : (ushort)55148, config.ToJsonString(), 420).game;
    game.Start(); game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    var owner = game.PlayerManager.GetPlayers().First().Champion;
    var user = game.PlayerManager.GetClientInfoByChampion(owner).ClientId;
    var buy = new HandleBuyItem(game); var sell = new HandleSellItem(game); var swap = new HandleSwapItems(game); var cast = new HandleCastSpell(game);
    void Advance(float milliseconds) { while (milliseconds > 0) { var step = Math.Min(10, milliseconds); game.Update(step); milliseconds -= step; } }
    byte Slot(Item item) => owner.Inventory.GetItemSlot(item);
    byte BookSlot(Item item) => (byte)(Slot(item) + (byte)SpellSlotType.InventorySlots);
    bool Buy(int id) => buy.HandlePacket(user, new BuyItemRequest((uint)id));
    bool Sell(Item item) => sell.HandlePacket(user, new SellItemRequest(Slot(item), true));
    bool Cast(Item item) => cast.HandlePacket(user, new CastSpellRequest(BookSlot(item), false, true, owner.Position, owner.Position, 0));
    void Reset()
    {
        foreach (var item in owner.Inventory.GetAllItems().ToArray()) owner.Inventory.RemoveItem(item, owner, item.StackCount);
        foreach (var buff in owner.GetBuffs().Where(b => b.Name == "YoumuusGhostblade" || b.Name == "RegenerationPotion").ToArray()) buff.DeactivateBuff();
        owner.SetPosition(game.Map.MapScript.GetFountainPosition(owner.Team));
        owner.Stats.Gold = 100000; Advance(10);
    }
    Reset();
    var baselineDamage = owner.Stats.AttackDamage.Total;
    var baselinePenetration = owner.Stats.ArmorPenetration.Total;
    var baselineCdr = owner.Stats.CooldownReduction.Total;
    var type = game.ItemManager.GetItemType(3142);
    var gold = owner.Stats.Gold;
    Check("buy_first_active", Buy(3142), new { type.ItemId, type.SpellName });
    var first = owner.Inventory.GetItem(0);
    var firstSpell = owner.Spells[6];
    Check("buy_second_active", Buy(3142), new { type.ItemId });
    var second = owner.Inventory.GetItem(1);
    var secondSpell = owner.Spells[7];
    Check("duplicate_purchase_stats_and_gold", Math.Abs(gold - owner.Stats.Gold - 2 * type.TotalPrice) < .01f
        && Math.Abs(owner.Stats.AttackDamage.Total - baselineDamage - 2 * type.AttackDamage.FlatBonus) < .01f,
        new { spent = gold - owner.Stats.Gold, expected = 2 * type.TotalPrice, addedAttackDamage = owner.Stats.AttackDamage.Total - baselineDamage });
    Check("duplicate_actives_are_independent_instances", !ReferenceEquals(firstSpell, secondSpell) && !ReferenceEquals(firstSpell.Script, secondSpell.Script)
        && firstSpell.SpellName == type.SpellName && secondSpell.SpellName == type.SpellName
        && firstSpell.CastInfo.SpellSlot == 6 && secondSpell.CastInfo.SpellSlot == 7 && firstSpell.CastInfo.Owner == owner && secondSpell.CastInfo.Owner == owner,
        new { firstSlot = firstSpell.CastInfo.SpellSlot, secondSlot = secondSpell.CastInfo.SpellSlot, sameSpell = ReferenceEquals(firstSpell, secondSpell) });
    Check("cast_second_duplicate_only", Cast(second), new { slot = Slot(second) }); Advance(500);
    Check("second_cast_does_not_cool_down_first", secondSpell.CurrentCooldown > 0 && firstSpell.State == SpellState.STATE_READY && firstSpell.CurrentCooldown == 0,
        new { firstSpell.CurrentCooldown, secondCooldown = secondSpell.CurrentCooldown, firstState = firstSpell.State.ToString(), secondState = secondSpell.State.ToString() });
    Check("cast_first_while_second_cools", Cast(first), new { slot = Slot(first) }); Advance(500);
    Check("both_actives_resolve_real_casts", firstSpell.CurrentCooldown > 0 && secondSpell.CurrentCooldown > 0 && owner.HasBuff("YoumuusGhostblade"),
        new { firstSpell.CurrentCooldown, secondCooldown = secondSpell.CurrentCooldown, activeBuff = owner.HasBuff("YoumuusGhostblade") });

    firstSpell.SetCooldown(7.25f); secondSpell.SetCooldown(19.5f);
    var firstCooldownBeforeSwap = firstSpell.CurrentCooldown;
    var secondCooldownBeforeSwap = secondSpell.CurrentCooldown;
    typeof(Spell).GetProperty("CurrentAmmo")!.SetValue(firstSpell, 0);
    var firstState = firstSpell.State; var secondState = secondSpell.State;
    var statsBeforeSwap = owner.Stats.AttackDamage.Total;
    Check("handler_swap_active_into_empty_slot", swap.HandlePacket(user, new SwapItemsRequest(0, 4)), new { });
    Check("empty_swap_moves_identity_state_and_slot", owner.Inventory.GetItem(4) == first && owner.Inventory.GetItem(0) == null
        && owner.Spells[10] == firstSpell && firstSpell.CastInfo.SpellSlot == 10 && firstSpell.State == firstState && firstSpell.CurrentAmmo == 0
        && Math.Abs(firstSpell.CurrentCooldown - firstCooldownBeforeSwap) < .001f && owner.Stats.GetSpellEnabled(10) && !owner.Stats.GetSpellEnabled(6),
        new { slot = Slot(first), bookSlot = firstSpell.CastInfo.SpellSlot, firstSpell.CurrentAmmo, firstSpell.CurrentCooldown });
    Check("handler_swap_duplicates", swap.HandlePacket(user, new SwapItemsRequest(4, 1)), new { });
    Check("duplicate_swap_preserves_both_cooldowns_and_owners", owner.Spells[7] == firstSpell && owner.Spells[10] == secondSpell
        && firstSpell.CastInfo.SpellSlot == 7 && secondSpell.CastInfo.SpellSlot == 10 && firstSpell.CurrentAmmo == 0
        && Math.Abs(firstSpell.CurrentCooldown - firstCooldownBeforeSwap) < .001f && Math.Abs(secondSpell.CurrentCooldown - secondCooldownBeforeSwap) < .001f
        && secondSpell.State == secondState && firstSpell.CastInfo.Owner == owner && secondSpell.CastInfo.Owner == owner,
        new { firstSlot = firstSpell.CastInfo.SpellSlot, secondSlot = secondSpell.CastInfo.SpellSlot, firstCooldown = firstSpell.CurrentCooldown, secondCooldown = secondSpell.CurrentCooldown });
    owner.Inventory.SwapItems(4, 2);
    Check("direct_manager_swap_uses_bound_owner", Slot(second) == 2 && owner.Spells[8] == secondSpell && secondSpell.CastInfo.SpellSlot == 8
        && owner.Stats.AttackDamage.Total == statsBeforeSwap, new { itemSlot = Slot(second), bookSlot = secondSpell.CastInfo.SpellSlot });
    var inventoryBeforeInvalid = owner.Inventory.GetAllItems().ToArray();
    bool Rejected(Func<bool> request) { try { return !request(); } catch { return false; } }
    Check("invalid_trinket_and_unknown_peer_swaps_rejected", Rejected(() => swap.HandlePacket(user, new SwapItemsRequest(1, 6))) && Rejected(() => swap.HandlePacket(9999, new SwapItemsRequest(1, 2)))
        && inventoryBeforeInvalid.SequenceEqual(owner.Inventory.GetAllItems()), new { itemCount = owner.Inventory.GetAllItems().Count });

    var activeCallbacks = 0;
    ApiEventManager.OnUpdateStats.AddListener(firstSpell.Script, owner, (u, diff) => activeCallbacks++);
    ApiEventManager.OnUpdateStats.Publish(owner, 1);
    Check("active_listener_fixture_is_live", activeCallbacks == 1, new { activeCallbacks });
    var internals = typeof(InventoryManager).GetField("_inventory", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner.Inventory) as Inventory;
    var passive = internals!.ItemScripts[3142];
    var passiveCallbacks = 0;
    ApiEventManager.OnUpdateStats.AddListener(passive, owner, (u, diff) => passiveCallbacks++);
    var soldSlot = BookSlot(first);
    Check("sell_one_duplicate", Sell(first), new { soldSlot });
    ApiEventManager.OnUpdateStats.Publish(owner, 1);
    Check("sold_active_deactivated_and_listener_removed", activeCallbacks == 1 && owner.Spells[soldSlot].SpellName == "BaseSpell"
        && !owner.Stats.GetSpellEnabled(soldSlot), new { activeCallbacks, slotSpell = owner.Spells[soldSlot].SpellName });
    Check("remaining_duplicate_retains_unique_passive", passiveCallbacks == 1 && internals.ItemScripts.ContainsKey(3142)
        && owner.Stats.ArmorPenetration.Total > baselinePenetration, new { passiveCallbacks, penetration = owner.Stats.ArmorPenetration.Total });
    Check("sell_last_duplicate", Sell(second), new { });
    ApiEventManager.OnUpdateStats.Publish(owner, 1);
    Check("last_sale_cleans_passive_listener_and_item_stats", passiveCallbacks == 1 && !internals.ItemScripts.ContainsKey(3142)
        && Math.Abs(owner.Stats.AttackDamage.Total - baselineDamage) < .01f && Math.Abs(owner.Stats.ArmorPenetration.Total - baselinePenetration) < .01f
        && Math.Abs(owner.Stats.CooldownReduction.Total - baselineCdr) < .01f,
        new { passiveCallbacks, attackDamage = owner.Stats.AttackDamage.Total, penetration = owner.Stats.ArmorPenetration.Total, cdr = owner.Stats.CooldownReduction.Total });
    Check("repurchase_creates_fresh_active", Buy(3142) && owner.Spells[6] != firstSpell && owner.Spells[6] != secondSpell
        && owner.Spells[6].CurrentCooldown == 0 && owner.Spells[6].CurrentAmmo == 1, new { cooldown = owner.Spells[6].CurrentCooldown, ammo = owner.Spells[6].CurrentAmmo });

    Reset();
    Check("buy_two_stacked_consumables", Buy(2003) && Buy(2003) && owner.Inventory.GetItem(0).StackCount == 2, new { stacks = owner.Inventory.GetItem(0)?.StackCount });
    var potion = owner.Inventory.GetItem(0);
    var potionSlotBefore = Slot(potion);
    Check("stacked_consumable_request_accepted", Cast(potion), new { slot = potionSlotBefore }); Advance(500);
    Check("one_use_consumes_exactly_one_stack", owner.Inventory.GetItem(0) == potion && potion.StackCount == 1 && owner.HasBuff("RegenerationPotion"),
        new { stacks = owner.Inventory.GetItem(0)?.StackCount, buff = owner.HasBuff("RegenerationPotion") });
    Reset(); Buy(2003);
    var otherPotion = owner.Inventory.GetItem(0);
    // The explicit placement API builds two distinct same-name consumable instances.
    var requestedPotion = owner.Inventory.AddItemToSlot(game.ItemManager.GetItemType(2003), owner, 3).Key;
    Check("separate_consumable_slots_have_separate_actives", owner.Spells[6] != owner.Spells[9] && owner.Spells[9].CastInfo.SpellSlot == 9, new { });
    Check("consume_requested_slot_three", Cast(requestedPotion), new { }); Advance(500);
    Check("same_name_consumption_keeps_other_slot", owner.Inventory.GetItem(0) == otherPotion && otherPotion.StackCount == 1 && owner.Inventory.GetItem(3) == null
        && owner.Spells[9].SpellName == "BaseSpell" && !owner.Stats.GetSpellEnabled(9), new { otherStacks = otherPotion.StackCount, requestedSlotEmpty = owner.Inventory.GetItem(3) == null });
    Check("consumed_cast_does_not_leave_owner_locked", owner.GetCastSpell() == null && owner.CanCast(owner.Spells[0]), new { casting = owner.GetCastSpell()?.SpellName });

    Reset();
    for (var i = 0; i < 6; i++) if (!Buy(3142)) throw new Exception("Could not fill six ordinary inventory slots.");
    var fullGold = owner.Stats.Gold;
    var fullDamage = owner.Stats.AttackDamage.Total;
    var fullItems = owner.Inventory.GetAllItems().ToArray();
    var fullSpells = Enumerable.Range(6, 6).Select(i => owner.Spells[(short)i]).ToArray();
    Check("full_inventory_buy_has_no_side_effects", !Buy(3142) && owner.Stats.Gold == fullGold && owner.Stats.AttackDamage.Total == fullDamage
        && fullItems.SequenceEqual(owner.Inventory.GetAllItems()) && fullSpells.SequenceEqual(Enumerable.Range(6, 6).Select(i => owner.Spells[(short)i])),
        new { count = fullItems.Length, gold = owner.Stats.Gold, attackDamage = owner.Stats.AttackDamage.Total });
    Reset(); owner.Stats.Gold = type.TotalPrice - 1;
    var poorGold = owner.Stats.Gold; var poorDamage = owner.Stats.AttackDamage.Total;
    Check("insufficient_gold_buy_has_no_side_effects", !Buy(3142) && owner.Stats.Gold == poorGold && owner.Stats.AttackDamage.Total == poorDamage
        && owner.Inventory.GetAllItems().Count == 0, new { gold = owner.Stats.Gold, count = owner.Inventory.GetAllItems().Count });
    Check("empty_active_slot_cannot_cast", !cast.HandlePacket(user, new CastSpellRequest(6, false, true, owner.Position, owner.Position, 0)), new { });
    Reset();
    var upgrade = new StatsModifier { HealthPotionUpgradeItemId = 2010 };
    var goldBeforeUpgrade = owner.Stats.Gold;
    owner.AddStatModifier(upgrade);
    Check("potion_upgrade_source_does_not_grant_free_items", owner.Inventory.GetAllItems().Count == 0 && owner.Stats.Gold == goldBeforeUpgrade,
        new { count = owner.Inventory.GetAllItems().Count, gold = owner.Stats.Gold });
    var healthPotionPrice = game.ItemManager.GetItemType(2003).TotalPrice;
    Check("potion_purchase_upgrades_at_original_price", Buy(2003) && owner.Inventory.GetItem(0)?.ItemData.ItemId == 2010
        && Math.Abs(goldBeforeUpgrade - owner.Stats.Gold - healthPotionPrice) < .001f,
        new { item = owner.Inventory.GetItem(0)?.ItemData.ItemId, spent = goldBeforeUpgrade - owner.Stats.Gold, healthPotionPrice });
    var upgradedItem = owner.Inventory.GetItem(0);
    var biscuitGold = owner.Stats.Gold;
    Check("hidden_biscuits_cannot_be_bought_directly", !Buy(2010) && !Buy(2009) && owner.Inventory.GetItem(0) == upgradedItem
        && owner.Inventory.GetAllItems().Count == 1 && owner.Stats.Gold == biscuitGold,
        new { gold = owner.Stats.Gold, count = owner.Inventory.GetAllItems().Count });
    owner.RemoveStatModifier(upgrade);
    Reset();
    Check("removing_upgrade_source_restores_plain_potion", Buy(2003) && owner.Inventory.GetItem(0)?.ItemData.ItemId == 2003,
        new { item = owner.Inventory.GetItem(0)?.ItemData.ItemId });
    game.Stop();
    Check("no_runtime_errors", errors.Messages.Count == 0, errors.Messages);
}
catch (Exception error) { failed.Add("exception"); checks["exception"] = error.ToString(); Console.Error.WriteLine(error); }
finally { ApiEventManager.RemoveAllListenersForOwner(listenerOwner); }
checks["failed_checks"] = failed;
checks["passed_all"] = failed.Count == 0;
checks["game_server_lib_sha256"] = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(Game).Assembly.Location)));
File.WriteAllText(args[1], JsonSerializer.Serialize(checks, new JsonSerializerOptions { WriteIndented = true }));
return failed.Count == 0 ? 0 : 1;

sealed class InventoryErrorCounter : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new List<string>();
    protected override void Append(log4net.Core.LoggingEvent loggingEvent)
    {
        if (loggingEvent.Level >= log4net.Core.Level.Error) Messages.Add(loggingEvent.RenderedMessage + " " + loggingEvent.GetExceptionString());
    }
}
