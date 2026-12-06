using System.Linq;
using System.Numerics;
using LeagueSandbox.GameServer.API;
using GameServerCore.Enums;
using LeagueSandbox.GameServer.Content;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;

namespace LeagueSandbox.GameServer.Inventory
{
    public class Shop
    {
        private readonly Champion _owner;
        private readonly Game _game;

        public const byte ITEM_ACTIVE_OFFSET = 6;

        // Purchase preflight: slots, stack/carry limits, Boots/GoldBase/JungleItems/
        // RelicBase exclusivity, required summoner spell and required level.
        public const string InventoryConstraintsContract = "map11-shop-4.20-v1";

        /// <summary>
        /// Whether the owner can transact at their team's fountain, or while dead.
        /// Re-evaluate at request time so movement cannot leave stale shop access.
        /// </summary>
        public bool IsEnabled
        {
            get
            {
                if (_owner.Team != TeamId.TEAM_BLUE && _owner.Team != TeamId.TEAM_PURPLE)
                {
                    return false;
                }

                if (_owner.IsDead)
                {
                    return true;
                }

                if (_game.Map?.MapScript == null)
                {
                    return false;
                }

                // Use the map's existing fountain pool data. This is an
                // approximation of the pre-4.21 shop area, not its original polygon.
                var radius = GlobalData.SpawnPointVariables.RegenRadius;
                var fountain = _game.Map.MapScript.GetFountainPosition(_owner.Team);
                return radius > 0 && Vector2.DistanceSquared(_owner.Position, fountain) <= radius * radius;
            }
        }

        private Shop(Champion owner, Game game)
        {
            _owner = owner;
            _game = game;
        }

        public bool HandleItemSellRequest(byte slotId)
        {
            if (!IsEnabled || slotId > 6)
            {
                return false;
            }

            var inventory = _owner.Inventory;
            var i = inventory.GetItem(slotId);
            if (i == null)
            {
                return false;
            }

            // Retain the data multiplier: historical Data Dragon sell values do
            // not follow one verified integer-rounding rule across items.
            var sellPrice = i.TotalPrice * i.ItemData.SellBackModifier;
            // Publish while the sold instance and its passive listener still
            // exist. Recipe consumption deliberately does not publish a sale.
            ApiEventManager.OnItemSold.Publish(_owner, i.ItemData.ItemId);
            _owner.AddGold(null, sellPrice, false);

            inventory.RemoveItem(i, _owner);
            return true;
        }

        public bool HandleItemBuyRequest(int itemId)
        {
            if (!IsEnabled)
            {
                return false;
            }

            var itemTemplate = _game.ItemManager.SafeGetItemType(itemId);
            if (itemTemplate == null || !itemTemplate.InStore)
            {
                return false;
            }

            var stats = _owner.Stats;
            var inventory = _owner.Inventory;
            var price = itemTemplate.TotalPrice;
            var ownedItems = inventory.GetAvailableItems(itemTemplate.Recipe.GetItems());
            price -= ownedItems.Sum(item => item.ItemData.TotalPrice);
            // All rejections precede consumption of a recipe component, gold,
            // stats, scripts, or active spell state.
            if (stats.Gold < price || !inventory.CanPurchase(itemTemplate, _owner, ownedItems))
            {
                return false;
            }

            var upgradeSources = inventory.CaptureUpgradeSources(ownedItems);
            foreach (var component in ownedItems) inventory.RemoveItem(inventory.GetItemSlot(component), _owner);
            if (!inventory.AddPurchasedItem(itemTemplate, _owner, upgradeSources).Value)
                throw new System.InvalidOperationException("A validated item purchase could not be committed.");

            _owner.AddGold(null, -price, false);
            return true;
        }

        public static Shop CreateShop(Champion owner, Game game)
        {
            return new Shop(owner, game);
        }
    }
}
