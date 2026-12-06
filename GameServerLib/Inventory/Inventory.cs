using System;
using System.Collections.Generic;
using System.Linq;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.Logging;
using log4net;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;

namespace LeagueSandbox.GameServer.Inventory
{
    public class Inventory
    {
        private const byte TRINKET_SLOT = 6;
        private const byte BASE_INVENTORY_SIZE = 7; // Includes trinket
        private const byte EXTRA_INVENTORY_SIZE = 7;
        private const byte RUNE_INVENTORY_SIZE = 30;
        private InventoryManager _owner;
        private static ILog _logger = LoggerProvider.GetLogger();
        public Dictionary<int, IItemScript> ItemScripts = new Dictionary<int, IItemScript>();
        public Item[] Items { get; }

        public Inventory(InventoryManager owner)
        {
            _owner = owner;
            Items = new Item[BASE_INVENTORY_SIZE + EXTRA_INVENTORY_SIZE + RUNE_INVENTORY_SIZE];
        }

        public Item[] GetBaseItems()
        {
            return Items.Take(BASE_INVENTORY_SIZE).ToArray();
        }

        internal bool CanInsertAfterRecipe(ItemData item, IReadOnlyList<Item> recipeComponents)
        {
            if (item == null || recipeComponents == null) return false;
            var remaining = Items.Select(i => i?.StackCount ?? 0).ToArray();
            foreach (var component in recipeComponents)
            {
                var slot = Array.IndexOf(Items, component);
                if (slot < 0 || slot >= BASE_INVENTORY_SIZE || remaining[slot] == 0) return false;
                remaining[slot]--;
            }
            string ExclusiveGroup(ItemData data)
            {
                if (data.IsBoots || (data.ItemGroup ?? "").StartsWith("Boots", StringComparison.OrdinalIgnoreCase)) return "Boots";
                if (string.Equals(data.ItemGroup, "GoldBase", StringComparison.OrdinalIgnoreCase)) return "GoldBase";
                if (string.Equals(data.ItemGroup, "JungleItems", StringComparison.OrdinalIgnoreCase)) return "JungleItems";
                return null;
            }
            var group = ExclusiveGroup(item);
            if (group != null)
                for (var slot = 0; slot < BASE_INVENTORY_SIZE; slot++)
                    if (remaining[slot] > 0 && ExclusiveGroup(Items[slot].ItemData) == group) return false;

            if (string.Equals(item.ItemGroup, "RelicBase", StringComparison.OrdinalIgnoreCase)) return remaining[TRINKET_SLOT] == 0;
            if (item.MaxStacks > 1)
            {
                // MaxStack is also the carry limit. Count split slots and the
                // shared health-potion group (ordinary potions and biscuits).
                var carried = 0;
                for (var slot = 0; slot < TRINKET_SLOT; slot++)
                {
                    if (remaining[slot] == 0) continue;
                    var data = Items[slot].ItemData;
                    if (data.ItemId == item.ItemId || (item.Consumed && data.Consumed
                        && !string.IsNullOrEmpty(item.ItemGroup)
                        && string.Equals(data.ItemGroup, item.ItemGroup, StringComparison.OrdinalIgnoreCase)))
                        carried += remaining[slot];
                }
                if (carried >= item.MaxStacks) return false;
                for (var slot = 0; slot < TRINKET_SLOT; slot++)
                    if (remaining[slot] > 0 && Items[slot].ItemData.ItemId == item.ItemId) return remaining[slot] < item.MaxStacks;
            }
            for (var slot = 0; slot < TRINKET_SLOT; slot++) if (remaining[slot] == 0) return true;
            return false;
        }

        public Item AddItem(ItemData item, ObjAIBase owner)
        {
            if (string.Equals(item.ItemGroup, "RelicBase", StringComparison.OrdinalIgnoreCase))
            {
                return AddTrinketItem(item, owner);
            }

            var result = item.MaxStacks > 1 ? AddStackingItem(item) : AddNewItem(item);
            // A failed insertion must not grant stats or activate a passive. The
            // item must exist before its active spell and passive are installed.
            if (result != null && owner != null) LoadOwnerStats(item, owner, result);
            return result;
        }

        public Item SetItemToSlot(ItemData item, ObjAIBase owner, byte slot)
        {
            if (string.Equals(item.ItemGroup, "RelicBase", StringComparison.OrdinalIgnoreCase))
            {
                return AddTrinketItem(item, owner);
            }

            if (slot >= Items.Length) throw new ArgumentOutOfRangeException(nameof(slot));
            if (Items[slot] != null) return null;
            var result = SetItem(slot, item);
            if (owner != null) LoadOwnerStats(item, owner, result);
            return result;
        }

        private void LoadOwnerStats(ItemData item, ObjAIBase owner, Item instance)
        {
            owner.AddStatModifier(item);

            if (!string.IsNullOrEmpty(item.SpellName))
            {
                owner.SetSpell(item.SpellName, (byte)(GetItemSlot(instance) + (byte)SpellSlotType.InventorySlots), true);
            }

            //Checks if the item's script was already loaded before
            if (!ItemScripts.ContainsKey(item.ItemId))
            {
                //Loads the Script
                ItemScripts.Add(item.ItemId, CSharpScriptEngine.CreateObjectStatic<IItemScript>("ItemPassives", $"ItemID_{item.ItemId}") ?? new ItemScriptEmpty());
                try
                {
                    ItemScripts[item.ItemId].OnActivate(owner);
                }
                catch(Exception e)
                {
                    _logger.Error(null, e);
                }
            }
        }

        public Item SetExtraItem(byte slot, ItemData item)
        {
            if (slot < BASE_INVENTORY_SIZE)
            {
                throw new Exception("Invalid extra item slot—must be greater than base inventory size!");
            }

            return SetItem(slot, item);
        }

        private Item SetItem(byte slot, ItemData item)
        {
            Items[slot] = Item.CreateFromType(item);
            return Items[slot];
        }

        public Item GetItem(byte slot)
        {
            return slot < Items.Length ? Items[slot] : null;
        }

        public Item GetItem(string name, bool isItemName = false)
        {
            if (name != null)
            {
                for (byte i = 0; i < Items.Length; i++)
                {
                    if (Items[i] != null)
                    {
                        if (isItemName)
                        {
                            if (name == Items[i].ItemData.Name)
                            {
                                return Items[i];
                            };
                        }
                        else if (name == Items[i].ItemData.SpellName)
                        {
                            return Items[i];
                        }
                    }
                }
            }
            return null;
        }

        public void RemoveItem(byte slot, ObjAIBase owner, int stacksToRemove = 1, bool force = false)
        {
            if (stacksToRemove <= 0)
            {
                throw new Exception("Stacks to be Removed can't be a negative number!");
            }

            if (Items[slot] == null) return;
            var removedItem = Items[slot];
            var itemID = removedItem.ItemData.ItemId;
            int finalStacks = Items[slot].StackCount - stacksToRemove;

            if (owner != null)
            {
                var removed = force ? Items[slot].StackCount : Math.Min(stacksToRemove, Items[slot].StackCount);
                for (var i = 0; i < removed; i++) owner.RemoveStatModifier(Items[slot].ItemData);
            }

            if (finalStacks <= 0 || force)
            {
                if (Items[slot] == null)
                    return;

                Items[slot] = null;
                if (owner != null && slot < BASE_INVENTORY_SIZE)
                {
                    owner.Stats.SetSpellEnabled((byte)(slot + (byte)SpellSlotType.InventorySlots), false);
                    if (!string.IsNullOrEmpty(removedItem.ItemData.SpellName))
                    {
                        var spellSlot = (byte)(slot + (byte)SpellSlotType.InventorySlots);
                        var removedSpell = owner.Spells[spellSlot];
                        _owner.RemoveItemSpell(removedItem, () =>
                        {
                            if (owner.Spells[spellSlot] == removedSpell) owner.SetSpell("BaseSpell", spellSlot, false);
                        });
                    }
                }

                if (!HasItemWithID(itemID) && ItemScripts.ContainsKey(itemID))
                {
                    var script = ItemScripts[itemID];
                    ItemScripts.Remove(itemID);
                    if (owner != null)
                    {
                        try
                        {
                            script.OnDeactivate(owner);
                        }
                        catch(Exception e)
                        {
                            _logger.Error(null, e);
                        }
                        if (script.StatsModifier != null)
                        {
                            owner.RemoveStatModifier(script.StatsModifier);
                        }
                    }
                    ApiEventManager.RemoveAllListenersForOwner(script);
                }

            }
            else
            {
                Items[slot].SetStacks(finalStacks);
            }
        }

        public bool HasItemWithID(int ItemID)
        {
            foreach (var item in Items)
            {
                if (item != null && ItemID == item.ItemData.ItemId)
                {
                    return true;
                }
            }
            return false;
        }

        public byte GetItemSlot(Item item)
        {
            for (byte i = 0; i < Items.Length; i++)
            {
                if (Items[i] != item)
                {
                    continue;
                }

                return i;
            }

            throw new Exception("Specified item doesn't exist in the inventory!");
        }

        public void SwapItems(byte slot1, byte slot2, ObjAIBase owner = null)
        {
            if (slot1 >= 6 || slot2 >= 6)
                throw new ArgumentOutOfRangeException("Only ordinary inventory slots can be swapped.");
            if (slot1 == TRINKET_SLOT || slot2 == TRINKET_SLOT)
            {
                throw new Exception("Can't swap to or from the trinket slot");
            }

            if (owner != null && (owner.Spells == null
                || !owner.Spells.TryGetValue((byte)(slot1 + (byte)SpellSlotType.InventorySlots), out var first)
                || !owner.Spells.TryGetValue((byte)(slot2 + (byte)SpellSlotType.InventorySlots), out var second)
                || first == null || second == null || first.CastInfo.IsAutoAttack || second.CastInfo.IsAutoAttack))
                throw new InvalidOperationException("Inventory spell slots must be valid before swapping items.");

            var buffer = Items[slot1];
            Items[slot1] = Items[slot2];
            Items[slot2] = buffer;
            if (owner != null && slot1 != slot2)
            {
                var spellSlot1 = (byte)(slot1 + (byte)SpellSlotType.InventorySlots);
                var spellSlot2 = (byte)(slot2 + (byte)SpellSlotType.InventorySlots);
                owner.SwapSpells(spellSlot1, spellSlot2);
                owner.Spells[spellSlot1].CastInfo.SpellSlot = spellSlot1;
                owner.Spells[spellSlot2].CastInfo.SpellSlot = spellSlot2;
            }
        }

        private Item AddTrinketItem(ItemData item, ObjAIBase owner)
        {
            if (Items[TRINKET_SLOT] != null)
            {
                return null;
            }

            var itemResult = SetItem(TRINKET_SLOT, item);
            if (owner != null) LoadOwnerStats(item, owner, itemResult);

            return itemResult;
        }

        private Item AddStackingItem(ItemData item)
        {
            for (var i = 0; i < BASE_INVENTORY_SIZE; i++)
            {
                if (Items[i] == null)
                {
                    continue;
                }

                if (item.ItemId != Items[i].ItemData.ItemId)
                {
                    continue;
                }

                if (Items[i].IncrementStackCount())
                {
                    return Items[i];
                }

                return null;
            }
            return AddNewItem(item);
        }
        private Item AddNewItem(ItemData item)
        {
            for (var i = 0; i < BASE_INVENTORY_SIZE; i++)
            {
                if (i == TRINKET_SLOT)
                {
                    continue;
                }

                if (Items[i] != null)
                {
                    continue;
                }

                return SetItem((byte)i, item);
            }

            return null;
        }
    }
}
