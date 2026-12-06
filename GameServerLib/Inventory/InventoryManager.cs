using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.Logging;
using log4net;
using PacketDefinitions420;

namespace LeagueSandbox.GameServer.Inventory
{
    public class InventoryManager
    {
        private readonly PacketNotifier _packetNotifier;
        private readonly Inventory _inventory;
        private ObjAIBase _unitOwner;
        private ItemUseScope _itemUse;
        private static ILog _logger = LoggerProvider.GetLogger();

        private InventoryManager(PacketNotifier packetNotifier)
        {
            _packetNotifier = packetNotifier;
            _inventory = new Inventory(this);
        }

        public KeyValuePair<Item, bool> AddItem(ItemData itemData, ObjAIBase owner = null)
        {
            BindOwner(owner);
            owner = owner ?? _unitOwner;
            var item = _inventory.AddItem(itemData, owner);

            if (item == null)
            {
                return KeyValuePair.Create(item, false);
            }

            if (owner != null && item != null)
            {
                //This packet seems to break when buying more than 3 of one of the 250Gold elixirs
                _packetNotifier.NotifyBuyItem(owner, item);
            }
            return KeyValuePair.Create(item, true);
        }

        /// <summary>Resolves purchase-only transformations before inserting an item.</summary>
        public KeyValuePair<Item, bool> AddPurchasedItem(ItemData itemData, ObjAIBase owner = null, IEnumerable<IItemScript> upgradeSources = null)
        {
            itemData = ResolvePurchasedItem(itemData, owner ?? _unitOwner);
            if (itemData == null) return new KeyValuePair<Item, bool>(null, false);
            BindOwner(owner);
            owner = owner ?? _unitOwner;
            var result = AddItem(itemData, owner);
            if (result.Value && upgradeSources != null && _inventory.ItemScripts.TryGetValue(itemData.ItemId, out var activated)
                && activated is IItemUpgradeState receiver)
            {
                foreach (var previous in upgradeSources)
                    if (previous != null && previous != activated) receiver.TransferUpgradeFrom(previous);
            }
            return result;
        }

        private ItemData ResolvePurchasedItem(ItemData requested, ObjAIBase owner)
        {
            if (requested == null || !requested.InStore) return null;
            if (requested.ItemId == 2003 && owner != null && owner.Stats.HealthPotionUpgradeItemId > 0)
                return ApiFunctionManager.GetItemData(owner.Stats.HealthPotionUpgradeItemId);
            return requested;
        }

        public bool CanPurchase(ItemData requested, ObjAIBase owner, IReadOnlyList<Item> recipeComponents)
        {
            owner = owner ?? _unitOwner;
            var resolved = ResolvePurchasedItem(requested, owner);
            if (resolved == null || owner == null || owner.Stats.Level < Math.Max(requested.RequiredLevel, resolved.RequiredLevel)) return false;
            bool HasRequiredSpell(string required)
            {
                if (string.IsNullOrEmpty(required)) return true;
                if (owner.Spells == null) return false;
                for (short slot = (short)SpellSlotType.SummonerSpellSlots; slot < (short)SpellSlotType.InventorySlots; slot++)
                    if (owner.Spells.TryGetValue(slot, out var spell) && spell != null && string.Equals(spell.SpellName, required, StringComparison.OrdinalIgnoreCase)) return true;
                return false;
            }
            return HasRequiredSpell(requested.RequiredSpellName) && HasRequiredSpell(resolved.RequiredSpellName)
                && _inventory.CanInsertAfterRecipe(resolved, recipeComponents);
        }

        internal IItemScript[] CaptureUpgradeSources(IEnumerable<Item> recipeComponents)
        {
            return recipeComponents.Select(item => _inventory.ItemScripts.GetValueOrDefault(item.ItemData.ItemId))
                .Where(script => script != null).Distinct().ToArray();
        }

        public KeyValuePair<Item, bool> AddItemToSlot(ItemData itemData, ObjAIBase owner, byte slot)
        {
            BindOwner(owner);
            owner = owner ?? _unitOwner;
            var item = _inventory.SetItemToSlot(itemData, owner, slot);

            if (item == null)
            {
                return KeyValuePair.Create(item, false);
            }

            if (owner != null && item != null)
            {
                //This packet seems to break when buying more than 3 of one of the 250Gold elixirs
                _packetNotifier.NotifyBuyItem(owner, item);
            }

            return KeyValuePair.Create(item, true);
        }

        public Item SetExtraItem(byte slot, ItemData item)
        {
            return _inventory.SetExtraItem(slot, item);
        }

        public Item GetItem(byte slot)
        {
            return _inventory.GetItem(slot);
        }

        public Item GetItem(string itemSpellName)
        {
            // Legacy item scripts resolve their item by name during PreCast.
            // Keep that lookup attached to the exact requested item instance.
            if (_itemUse != null && _itemUse.Item.ItemData.SpellName == itemSpellName)
                return _inventory.Items.Contains(_itemUse.Item) ? _itemUse.Item : null;
            return _inventory.GetItem(itemSpellName);
        }

        private void BindOwner(ObjAIBase owner)
        {
            if (owner == null) return;
            if (_unitOwner != null && _unitOwner != owner) throw new InvalidOperationException("An inventory cannot belong to two units.");
            _unitOwner = owner;
        }

        internal IDisposable BeginItemUse(byte slot)
        {
            var item = _inventory.GetItem(slot);
            if (item == null) throw new InvalidOperationException("An empty inventory slot cannot be used.");
            return _itemUse = new ItemUseScope(this, item, _itemUse);
        }

        internal void RemoveItemSpell(Item item, Action remove)
        {
            for (var use = _itemUse; use != null; use = use.Previous)
            {
                if (use.Item != item) continue;
                use.Cleanup += remove;
                return;
            }
            remove();
        }

        private sealed class ItemUseScope : IDisposable
        {
            private InventoryManager _manager;
            public Item Item { get; }
            public ItemUseScope Previous { get; }
            public Action Cleanup;
            public ItemUseScope(InventoryManager manager, Item item, ItemUseScope previous)
            { _manager = manager; Item = item; Previous = previous; }
            public void Dispose()
            {
                if (_manager == null) return;
                _manager._itemUse = Previous;
                _manager = null;
                Cleanup?.Invoke();
            }
        }
        public List<Item> GetAllItems(bool includeRunes = false, bool includeRecallItem = false)
        {
            List<Item> toReturn = new List<Item>(_inventory.Items.ToList());
            if (!includeRecallItem)
            {
                toReturn.RemoveAt(7);
            }
            toReturn.RemoveAll(x => x == null);
            if (!includeRunes)
            {
                toReturn.RemoveAll(x => x.ItemData.ItemId >= 5000);
            }

            return toReturn;
        }

        public bool HasItemWithID(int ItemID)
        {
            return _inventory.HasItemWithID(ItemID);
        }

        public bool RemoveItem(byte slot, ObjAIBase owner = null, int stacksToRemove = 1)
        {
            BindOwner(owner);
            owner = owner ?? _unitOwner;
            if (slot >= _inventory.Items.Length) return false;
            var item = _inventory.Items[slot];
            if (item == null)
            {
                return false;
            }

            _inventory.RemoveItem(slot, owner, stacksToRemove);

            if (owner != null)
            {
                item = _inventory.Items[slot];

                byte stacks = 0;
                if (item != null)
                {
                    stacks = (byte)item.StackCount;
                }

                _packetNotifier.NotifyRemoveItem(owner, slot, stacks);
            }

            return true;
        }
        public bool RemoveItem(Item item, ObjAIBase owner = null, int stacksToRemove = 1)
        {
            if (item == null || !_inventory.Items.Contains(item)) return false;
            var slot = _inventory.GetItemSlot(item);
            return RemoveItem(slot, owner, stacksToRemove);
        }
        public byte GetItemSlot(Item item)
        {
            return _inventory.GetItemSlot(item);
        }

        public void SwapItems(byte slot1, byte slot2, ObjAIBase owner = null)
        {
            BindOwner(owner);
            _inventory.SwapItems(slot1, slot2, owner ?? _unitOwner);
        }

        public bool TrySwapItems(byte slot1, byte slot2, ObjAIBase owner = null)
        {
            if (slot1 >= 6 || slot2 >= 6) return false;
            var unit = owner ?? _unitOwner;
            if (unit != null && (unit.Spells == null
                || !unit.Spells.TryGetValue((byte)(slot1 + (byte)SpellSlotType.InventorySlots), out var first)
                || !unit.Spells.TryGetValue((byte)(slot2 + (byte)SpellSlotType.InventorySlots), out var second)
                || first == null || second == null || first.CastInfo.IsAutoAttack || second.CastInfo.IsAutoAttack)) return false;
            SwapItems(slot1, slot2, owner);
            return true;
        }

        public List<Item> GetAvailableItems(IEnumerable<ItemData> items)
        {
            var tempInv = new List<Item>(_inventory.GetBaseItems());
            var remaining = tempInv.Select(item => item?.StackCount ?? 0).ToArray();
            return GetAvailableItemsRecursive(tempInv, remaining, items);
        }

        private static List<Item> GetAvailableItemsRecursive(List<Item> inventoryState, int[] remaining, IEnumerable<ItemData> items)
        {
            var result = new List<Item>();
            foreach (var component in items)
            {
                if (component == null)
                {
                    continue;
                }
                var idx = -1;
                for (var slot = 0; slot < inventoryState.Count; slot++)
                {
                    if (remaining[slot] > 0 && inventoryState[slot].ItemData.ItemId == component.ItemId)
                    {
                        idx = slot;
                        break;
                    }
                }
                if (idx == -1)
                {
                    result = result.Concat(GetAvailableItemsRecursive(inventoryState, remaining, component.Recipe.GetItems())).ToList();
                }
                else
                {
                    result.Add(inventoryState[idx]);
                    // A recipe can consume several units from the same stack.
                    remaining[idx]--;
                }
            }
            return result;
        }

        public static InventoryManager CreateInventory(PacketNotifier packetNotifier)
        {
            return new InventoryManager(packetNotifier);
        }

        public IEnumerator GetEnumerator()
        {
            return _inventory.Items.GetEnumerator();
        }

        public void OnUpdate(float diff)
        {
            foreach (var item in _inventory.ItemScripts.ToArray())
            {
                if (!_inventory.ItemScripts.TryGetValue(item.Key, out var current) || current != item.Value) continue;
                try
                {
                    item.Value.OnUpdate(diff);
                }
                catch(Exception e)
                {
                    _logger.Error(null, e);
                }
            }
        }
    }
}
