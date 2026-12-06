using System.Collections.Generic;
using System.Linq;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using System.Numerics;
using System.Reflection;
using System.Runtime.Serialization;
using GameServerCore.Domain;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.Content;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Handlers;
using LeagueSandbox.GameServer.Inventory;
using LeagueSandbox.GameServer.Scripting.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PacketDefinitions420;

namespace LeagueSandbox.GameServerTests.Tests.Items
{
    [TestClass]
    public class ShopAccessTests
    {
        private static readonly Vector2 BlueFountain = new Vector2(394.76892f, 461.57095f);
        private static readonly Vector2 PurpleFountain = new Vector2(14340.419f, 14391.075f);

        [DataTestMethod]
        [DataRow(1099f, true)]
        [DataRow(1100f, true)]
        [DataRow(1101f, false)]
        public void FountainPoolBoundaryIsCheckedForEachRequest(float offset, bool expected)
        {
            var fixture = new ShopFixture();
            SetProperty(fixture.Champion, "Position", BlueFountain + new Vector2(offset, 0));
            Assert.AreEqual(expected, fixture.Shop.IsEnabled);
            SetProperty(fixture.Champion, "Position", new Vector2(7500, 7500));
            Assert.IsFalse(fixture.Shop.IsEnabled);
            SetProperty(fixture.Champion, "Position", BlueFountain);
            Assert.IsTrue(fixture.Shop.IsEnabled);
        }

        [TestMethod]
        public void OnlyOwnFountainAllowsLivingChampionsToShop()
        {
            var fixture = new ShopFixture();
            SetProperty(fixture.Champion, "Position", PurpleFountain);
            Assert.IsFalse(fixture.Shop.IsEnabled);
            SetProperty(fixture.Champion, "Team", TeamId.TEAM_PURPLE);
            Assert.IsTrue(fixture.Shop.IsEnabled);
            SetProperty(fixture.Champion, "Position", BlueFountain);
            Assert.IsFalse(fixture.Shop.IsEnabled);
        }

        [TestMethod]
        public void RejectedBuySellAndRecipeRequestsLeaveGoldInventoryAndStatsUnchanged()
        {
            var fixture = new ShopFixture();
            Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(100));
            var component = fixture.Champion.Inventory.GetItem(0);
            var gold = fixture.Champion.Stats.Gold;
            var armor = fixture.Champion.Stats.Armor.Total;
            SetProperty(fixture.Champion, "Position", new Vector2(7500, 7500));

            Assert.IsFalse(fixture.Shop.HandleItemBuyRequest(100));
            Assert.IsFalse(fixture.Shop.HandleItemBuyRequest(101));
            Assert.IsFalse(fixture.Shop.HandleItemSellRequest(0));
            Assert.AreEqual(gold, fixture.Champion.Stats.Gold);
            Assert.AreEqual(armor, fixture.Champion.Stats.Armor.Total);
            Assert.AreSame(component, fixture.Champion.Inventory.GetItem(0));
            Assert.AreEqual(1, fixture.Champion.Inventory.GetAllItems().Count);
        }

        [TestMethod]
        public void OwnFountainAllowsRealBuyRecipeUpgradeAndSell()
        {
            var fixture = new ShopFixture();
            Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(100));
            Assert.AreEqual(900f, fixture.Champion.Stats.Gold);
            Assert.AreEqual(10f, fixture.Champion.Stats.Armor.Total);
            Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(101));
            Assert.AreEqual(850f, fixture.Champion.Stats.Gold);
            Assert.AreEqual(101, fixture.Champion.Inventory.GetItem(0).ItemData.ItemId);
            Assert.AreEqual(20f, fixture.Champion.Stats.Armor.Total);
            Assert.IsTrue(fixture.Shop.HandleItemSellRequest(0));
            Assert.AreEqual(925f, fixture.Champion.Stats.Gold);
            Assert.AreEqual(0f, fixture.Champion.Stats.Armor.Total);
            Assert.IsNull(fixture.Champion.Inventory.GetItem(0));
        }

        [TestMethod]
        public void DeadChampionCanTransactAwayFromBaseUntilRevived()
        {
            var fixture = new ShopFixture();
            SetProperty(fixture.Champion, "Position", new Vector2(7500, 7500));
            SetProperty(fixture.Champion, "IsDead", true);
            Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(100));
            Assert.IsTrue(fixture.Shop.HandleItemSellRequest(0));
            Assert.AreEqual(950f, fixture.Champion.Stats.Gold);
            SetProperty(fixture.Champion, "IsDead", false);
            Assert.IsFalse(fixture.Shop.HandleItemBuyRequest(100));
            Assert.AreEqual(950f, fixture.Champion.Stats.Gold);
        }

        [TestMethod]
        public void RequiredSummonerSpellRejectsBeforeRecipeAndGoldAreConsumed()
        {
            var fixture = new ShopFixture();
            var jungle = CreateItem(102, 50, 25);
            SetProperty(jungle, "RequiredSpellName", "SummonerSmite");
            SetProperty(jungle, "RecipeItem1", 100);
            fixture.Game.ItemManager.AddItemType(jungle);
            Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(100));
            var component = fixture.Champion.Inventory.GetItem(0);
            Assert.IsFalse(fixture.Shop.HandleItemBuyRequest(102));
            Assert.AreSame(component, fixture.Champion.Inventory.GetItem(0));
            Assert.AreEqual(900f, fixture.Champion.Stats.Gold);
            Assert.AreEqual(10f, fixture.Champion.Stats.Armor.Total);

            var spells = new Dictionary<short, Spell>();
            typeof(ObjAIBase).GetField("<Spells>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(fixture.Champion, spells);
            var smite = (Spell)FormatterServices.GetUninitializedObject(typeof(Spell));
            typeof(Spell).GetField("<SpellName>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(smite, "SummonerSmite");
            spells[6] = smite;
            Assert.IsFalse(fixture.Shop.HandleItemBuyRequest(102), "An inventory-slot spell cannot satisfy Smite.");
            spells.Remove(6);
            spells[5] = smite;
            Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(102));
            Assert.AreEqual(850f, fixture.Champion.Stats.Gold);
            Assert.AreEqual(102, fixture.Champion.Inventory.GetItem(0).ItemData.ItemId);
        }

        [TestMethod]
        public void LevelNineTrinketUpgradePreservesComponentUntilEligible()
        {
            var fixture = new ShopFixture();
            var trinket = CreateItem(102, 0, 0);
            SetProperty(trinket, "ItemGroup", "RelicBase");
            fixture.Game.ItemManager.AddItemType(trinket);
            var upgrade = CreateItem(103, 50, 0);
            SetProperty(upgrade, "ItemGroup", "RelicBase");
            SetProperty(upgrade, "RequiredLevel", 9);
            SetProperty(upgrade, "RecipeItem1", 102);
            fixture.Game.ItemManager.AddItemType(upgrade);
            Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(102));
            var component = fixture.Champion.Inventory.GetItem(6);
            fixture.Champion.Stats.Level = 8;
            Assert.IsFalse(fixture.Shop.HandleItemBuyRequest(103));
            Assert.AreSame(component, fixture.Champion.Inventory.GetItem(6));
            Assert.AreEqual(1000f, fixture.Champion.Stats.Gold);
            fixture.Champion.Stats.Level = 9;
            Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(103));
            Assert.AreEqual(103, fixture.Champion.Inventory.GetItem(6).ItemData.ItemId);
            Assert.AreEqual(950f, fixture.Champion.Stats.Gold);
        }

        [DataTestMethod]
        [DataRow("BootsNormal", "BootsEnhanced")]
        [DataRow("GoldBase", "GoldBase")]
        [DataRow("JungleItems", "JungleItems")]
        [DataRow("RelicBase", "RelicBase")]
        public void ExclusiveGroupsRejectDuplicatesButAllowRecipeUpgrade(string firstGroup, string upgradeGroup)
        {
            var fixture = new ShopFixture();
            var component = CreateItem(102, 100, 0);
            SetProperty(component, "ItemGroup", firstGroup);
            fixture.Game.ItemManager.AddItemType(component);
            var duplicate = CreateItem(103, 100, 0);
            SetProperty(duplicate, "ItemGroup", upgradeGroup);
            fixture.Game.ItemManager.AddItemType(duplicate);
            var upgrade = CreateItem(104, 50, 0);
            SetProperty(upgrade, "ItemGroup", upgradeGroup);
            SetProperty(upgrade, "RecipeItem1", 102);
            fixture.Game.ItemManager.AddItemType(upgrade);
            Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(102));
            var owned = fixture.Champion.Inventory.GetAllItems().Single();
            Assert.IsFalse(fixture.Shop.HandleItemBuyRequest(103));
            Assert.AreSame(owned, fixture.Champion.Inventory.GetAllItems().Single());
            Assert.AreEqual(900f, fixture.Champion.Stats.Gold);
            Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(104));
            Assert.AreEqual(104, fixture.Champion.Inventory.GetAllItems().Single().ItemData.ItemId);
            Assert.AreEqual(850f, fixture.Champion.Stats.Gold);
        }

        [DataTestMethod]
        [DataRow("HealthPotion", 5)]
        [DataRow("ManaPotion", 5)]
        [DataRow("GreenWards", 3)]
        [DataRow("PinkWards", 2)]
        public void ConsumableCarryLimitCountsEverySlotAndCompatibleVariant(string group, int maximum)
        {
            var fixture = new ShopFixture();
            var potion = CreateItem(102, 10, 0);
            SetProperty(potion, "ItemGroup", group);
            SetProperty(potion, "MaxStacks", maximum);
            SetProperty(potion, "Consumed", true);
            fixture.Game.ItemManager.AddItemType(potion);
            var variant = CreateItem(103, 10, 0);
            SetProperty(variant, "ItemGroup", group);
            SetProperty(variant, "MaxStacks", maximum);
            SetProperty(variant, "Consumed", true);
            fixture.Game.ItemManager.AddItemType(variant);
            fixture.Champion.Inventory.AddItemToSlot(variant, fixture.Champion, 3);
            for (var i = 1; i < maximum; i++) Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(102));
            var before = fixture.Champion.Inventory.GetAllItems().ToArray();
            var gold = fixture.Champion.Stats.Gold;
            Assert.IsFalse(fixture.Shop.HandleItemBuyRequest(102));
            Assert.IsFalse(fixture.Shop.HandleItemBuyRequest(103));
            Assert.AreEqual(gold, fixture.Champion.Stats.Gold);
            CollectionAssert.AreEqual(before, fixture.Champion.Inventory.GetAllItems().ToArray());
            Assert.AreEqual(maximum, before.Sum(item => item.StackCount));
        }

        [TestMethod]
        public void FullInventoryUsesProjectedRecipeSlotsAndCountsRepeatedStackComponents()
        {
            var fixture = new ShopFixture();
            var stacked = CreateItem(102, 10, 0);
            SetProperty(stacked, "MaxStacks", 5);
            fixture.Game.ItemManager.AddItemType(stacked);
            var upgrade = CreateItem(103, 50, 25);
            SetProperty(upgrade, "RecipeItem1", 102);
            SetProperty(upgrade, "RecipeItem2", 102);
            fixture.Game.ItemManager.AddItemType(upgrade);
            Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(102));
            Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(102));
            for (var i = 0; i < 5; i++) Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(100));
            Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(103));
            Assert.AreEqual(430f, fixture.Champion.Stats.Gold);
            Assert.AreEqual(103, fixture.Champion.Inventory.GetItem(0).ItemData.ItemId);
            Assert.AreEqual(6, fixture.Champion.Inventory.GetAllItems().Count);
            Assert.AreEqual(75f, fixture.Champion.Stats.Armor.Total);
        }

        [TestMethod]
        public void RecipeThatLeavesAStackCannotCreateAFreeSlot()
        {
            var fixture = new ShopFixture();
            var stacked = CreateItem(102, 10, 0);
            SetProperty(stacked, "MaxStacks", 5);
            fixture.Game.ItemManager.AddItemType(stacked);
            var upgrade = CreateItem(103, 50, 25);
            SetProperty(upgrade, "RecipeItem1", 102);
            fixture.Game.ItemManager.AddItemType(upgrade);
            fixture.Shop.HandleItemBuyRequest(102);
            fixture.Shop.HandleItemBuyRequest(102);
            for (var i = 0; i < 5; i++) fixture.Shop.HandleItemBuyRequest(100);
            var component = fixture.Champion.Inventory.GetItem(0);
            var gold = fixture.Champion.Stats.Gold;
            Assert.IsFalse(fixture.Shop.HandleItemBuyRequest(103));
            Assert.AreSame(component, fixture.Champion.Inventory.GetItem(0));
            Assert.AreEqual(2, component.StackCount);
            Assert.AreEqual(gold, fixture.Champion.Stats.Gold);
            Assert.AreEqual(50f, fixture.Champion.Stats.Armor.Total);
        }

        [TestMethod]
        public void ItemSaleEventSeesActualInstanceAndDoesNotFireForRecipesOrRejectedSales()
        {
            var fixture = new ShopFixture();
            fixture.Shop.HandleItemBuyRequest(100);
            var component = fixture.Champion.Inventory.GetItem(0);
            var listener = new object();
            var events = new List<int>();
            ApiEventManager.OnItemSold.AddListener(listener, fixture.Champion, (owner, id) =>
            {
                events.Add(id);
                Assert.IsTrue(owner.Inventory.GetAllItems().Any(item => item.ItemData.ItemId == id));
            });
            try
            {
                Assert.IsFalse(fixture.Shop.HandleItemSellRequest(1));
                Assert.IsFalse(fixture.Shop.HandleItemSellRequest(7));
                Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(101));
                Assert.AreEqual(0, events.Count);
                Assert.IsTrue(fixture.Shop.HandleItemSellRequest(0));
                CollectionAssert.AreEqual(new[] { 101 }, events.ToArray());
                Assert.IsNull(fixture.Champion.Inventory.GetItem(0));
                Assert.IsFalse(fixture.Shop.HandleItemSellRequest(0));
                Assert.AreEqual(1, events.Count);
            }
            finally { ApiEventManager.RemoveAllListenersForOwner(listener); }
        }

        [TestMethod]
        public void PurchaseTransfersStateFromConsumedScriptExactlyOnce()
        {
            var fixture = new ShopFixture();
            Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(100));
            var internals = (Inventory)typeof(InventoryManager).GetField("_inventory", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(fixture.Champion.Inventory);
            var source = new UpgradeScript { Charges = 2 };
            var receiver = new UpgradeScript();
            internals.ItemScripts[100] = source;
            internals.ItemScripts[101] = receiver;
            Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(101));
            Assert.IsTrue(source.Deactivated);
            Assert.AreEqual(2, receiver.Charges);
            Assert.AreEqual(1, receiver.Transfers);
            Assert.AreSame(source, receiver.Previous);
            Assert.IsFalse(internals.ItemScripts.ContainsKey(100));
        }

        [TestMethod]
        public void DoransRingDataManaRegenerationLoadsOnceAndStacksAcrossCopies()
        {
            var file = new ContentFile
            {
                MetaData = new Dictionary<string, object> { ["Id"] = "1056", ["Name"] = "Doran's Ring" },
                Values = new Dictionary<string, Dictionary<string, string>>
                {
                    ["Data"] = new Dictionary<string, string>
                    {
                        ["FlatMPRegenMod"] = "0.6", ["Price"] = "400", ["MaxStack"] = "1"
                    }
                }
            };
            var ring = new ItemData().Load(file);
            Assert.AreEqual(.6f, ring.ManaRegeneration.FlatBonus, .00001f);
            var fixture = new ShopFixture();
            fixture.Game.ItemManager.AddItemType(ring);
            var baseline = fixture.Champion.Stats.ManaRegeneration.Total;
            Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(1056));
            Assert.AreEqual(.6f, fixture.Champion.Stats.ManaRegeneration.Total - baseline, .00001f);
            Assert.IsTrue(fixture.Shop.HandleItemBuyRequest(1056));
            Assert.AreEqual(1.2f, fixture.Champion.Stats.ManaRegeneration.Total - baseline, .00001f);
            Assert.AreEqual(2, fixture.Champion.Inventory.GetAllItems().Count);
        }

        private sealed class UpgradeScript : IItemScript, IItemUpgradeState
        {
            public StatsModifier StatsModifier => null;
            public int Charges;
            public int Transfers;
            public bool Deactivated;
            public IItemScript Previous;
            public void OnDeactivate(ObjAIBase owner) { Deactivated = true; }
            public void TransferUpgradeFrom(IItemScript previous)
            {
                Previous = previous;
                Charges = ((UpgradeScript)previous).Charges;
                Transfers++;
            }
        }

        // Isolate shopping from networking, script compilation, and the game loop.
        // Transactions still use the real ItemManager, Inventory, Stats and packets;
        // no clients have vision, so packet serialization does not require a socket.
        private sealed class ShopFixture
        {
            public Champion Champion { get; }
            public Shop Shop { get; }
            public Game Game { get; }

            public ShopFixture()
            {
                var game = new Game();
                Game = game;
                var map = (MapScriptHandler)FormatterServices.GetUninitializedObject(typeof(MapScriptHandler));
                SetProperty(map, "MapScript", new ShopMapScript());
                SetProperty(game, "Map", map);

                var packetManager = (PacketHandlerManager)FormatterServices.GetUninitializedObject(typeof(PacketHandlerManager));
                var inventory = InventoryManager.CreateInventory(new PacketNotifier(packetManager, null));
                Champion = (Champion)FormatterServices.GetUninitializedObject(typeof(Champion));
                SetProperty(Champion, "Stats", new Stats { Gold = 1000 });
                SetProperty(Champion, "Inventory", inventory);
                SetProperty(Champion, "Team", TeamId.TEAM_BLUE);
                SetProperty(Champion, "Position", BlueFountain);
                typeof(GameObject).GetField("_visibleForPlayers", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(Champion, new Dictionary<int, bool>());
                Shop = Shop.CreateShop(Champion, game);
                game.ItemManager.AddItemType(CreateItem(100, 100, 10));
                var upgrade = CreateItem(101, 50, 20);
                SetProperty(upgrade, "RecipeItem1", 100);
                game.ItemManager.AddItemType(upgrade);
            }
        }

        private static ItemData CreateItem(int id, int price, float armor)
        {
            var item = new ItemData();
            SetProperty(item, "ItemId", id);
            SetProperty(item, "Price", price);
            SetProperty(item, "ItemGroup", "");
            SetProperty(item, "MaxStacks", 1);
            SetProperty(item, "SellBackModifier", 0.5f);
            item.Armor.FlatBonus = armor;
            return item;
        }

        private static void SetProperty(object target, string name, object value)
        {
            target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .SetValue(target, value);
        }

        private sealed class ShopMapScript : IMapScript
        {
            public MapScriptMetadata MapScriptMetadata { get; } = new MapScriptMetadata();
            public bool HasFirstBloodHappened { get; set; }
            public string LaneMinionAI => "";
            public Dictionary<TeamId, Dictionary<int, Dictionary<int, Vector2>>> PlayerSpawnPoints => null;
            public Dictionary<TeamId, Dictionary<MinionSpawnType, string>> MinionModels => null;
            public void Init(Dictionary<GameObjectTypes, List<MapObject>> mapObjects) { }
            public void Update(float diff) { }
            public Vector2 GetFountainPosition(TeamId team) => team == TeamId.TEAM_BLUE ? BlueFountain : PurpleFountain;
        }
    }
}
