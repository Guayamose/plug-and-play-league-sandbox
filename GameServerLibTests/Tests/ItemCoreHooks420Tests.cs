using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using System.Runtime.Serialization;
using GameServerCore.Enums;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.Content;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.Buildings.AnimatedBuildings;
using LeagueSandbox.GameServer.Players;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Inventory;
using LENet;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PacketDefinitions420;

namespace LeagueSandbox.GameServerTests.Tests
{
    [TestClass]
    [DoNotParallelize]
    public class ItemCoreHooks420Tests
    {
        [TestMethod]
        public void NamedItemTenacityUsesStrongestAndRestoresRemainingSource()
        {
            var stats = new Stats();
            var mercs = Tenacity(.35f);
            var juggernaut = Tenacity(.35f);
            var weaker = Tenacity(.2f);
            stats.AddModifier(mercs);
            stats.AddModifier(juggernaut);
            stats.AddModifier(weaker);
            Assert.AreEqual(.35f, stats.Tenacity.Total, .00001f);
            stats.RemoveModifier(mercs);
            Assert.AreEqual(.35f, stats.Tenacity.Total, .00001f);
            stats.RemoveModifier(juggernaut);
            Assert.AreEqual(.2f, stats.Tenacity.Total, .00001f);
            stats.RemoveModifier(weaker);
            Assert.AreEqual(0f, stats.Tenacity.Total, .00001f);
        }

        [TestMethod]
        public void NamedItemTenacityKeepsIndependentControlReductionAndUngroupedStats()
        {
            var stats = new Stats();
            var item = Tenacity(.35f);
            var independent = new StatsModifier { CrowdControlDurationReduction = .3f };
            independent.Tenacity.FlatBonus = .1f;
            stats.AddModifier(independent);
            stats.AddModifier(item);
            Assert.AreEqual(.45f, stats.Tenacity.Total, .00001f);
            Assert.AreEqual(.3f, stats.CrowdControlDurationReduction, .00001f);
            stats.RemoveModifier(item);
            Assert.AreEqual(.1f, stats.Tenacity.Total, .00001f);
            Assert.AreEqual(.3f, stats.CrowdControlDurationReduction, .00001f);
        }

        [TestMethod]
        public void GoldPerSecondConvertsGp10AndGreedWithoutChangingAmbientBase()
        {
            var oldInterval = GlobalData.ChampionVariables.AmbientGoldInterval;
            GlobalData.ChampionVariables.AmbientGoldInterval = 500;
            try
            {
                var stats = new Stats();
                stats.GoldPerGoldTick.BaseValue = .95f;
                var support = new StatsModifier();
                support.GoldPerSecond.FlatBonus = .2f; // 2 gold per 10 seconds.
                var greed = new StatsModifier();
                greed.GoldPerSecond.FlatBonus = .3f; // Greed rank 3: 1.5 gold per 5 seconds.
                stats.AddModifier(support);
                stats.AddModifier(greed);
                Assert.AreEqual(1.2f, stats.GoldPerGoldTick.Total, .00001f);
                Assert.AreEqual(24f, stats.GoldPerGoldTick.Total * 20, .0001f);
                stats.RemoveModifier(support);
                stats.RemoveModifier(greed);
                Assert.AreEqual(.95f, stats.GoldPerGoldTick.Total, .00001f);
                Assert.AreEqual(.95f, stats.GoldPerGoldTick.BaseValue, .00001f);
            }
            finally { GlobalData.ChampionVariables.AmbientGoldInterval = oldInterval; }
        }

        [TestMethod]
        public void GoldRuneDataRemainsCanonicalAndGrantsOneGoldPerTenSeconds()
        {
            var oldInterval = GlobalData.ChampionVariables.AmbientGoldInterval;
            GlobalData.ChampionVariables.AmbientGoldInterval = 500;
            try
            {
                var rune = new ItemData().Load(new ContentFile
                {
                    MetaData = new Dictionary<string, object> { { "Id", 5165 }, { "Name", "GoldRuneFixture" } },
                    Values = new Dictionary<string, Dictionary<string, string>>
                    { { "Data", new Dictionary<string, string> { { "rFlatGoldPer10Mod", "1" } } } }
                });
                var stats = new Stats();
                stats.AddModifier(rune);
                Assert.AreEqual(.1f, rune.GoldPerSecond.FlatBonus, .00001f);
                Assert.AreEqual(1f, stats.GoldPerGoldTick.Total * 20, .00001f);
                stats.RemoveModifier(rune);
                Assert.AreEqual(0f, stats.GoldPerGoldTick.Total, .00001f);
            }
            finally { GlobalData.ChampionVariables.AmbientGoldInterval = oldInterval; }
        }

        [TestMethod]
        public void GenericDeathPublishesNearbyAtBoundaryOnceDespiteReentrancy()
        {
            var game = new Game(0);
            Set(game, "ObjectManager", new LeagueSandbox.GameServer.ObjectManager(game));
            var packets = (PacketHandlerManager)FormatterServices.GetUninitializedObject(typeof(PacketHandlerManager));
            typeof(PacketHandlerManager).GetField("_peers", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(packets, Array.Empty<Peer>());
            Set(game, "PacketNotifier", new PacketNotifier(packets, null));
            var victim = Unit<AttackableUnit>(game, 1, Vector2.Zero);
            var killer = Unit<AttackableUnit>(game, 2, Vector2.Zero);
            var boundary = Unit<Champion>(game, 3, new Vector2(1100, 0));
            var outside = Unit<Champion>(game, 4, new Vector2(1100.1f, 0));
            var dead = Unit<Champion>(game, 5, Vector2.Zero);
            Set(dead, "IsDead", true);
            game.ObjectManager.AddChampion(boundary);
            game.ObjectManager.AddChampion(outside);
            game.ObjectManager.AddChampion(dead);
            var deaths = 0;
            var recipients = new List<Champion>();
            var data = new DeathData { Unit = victim, Killer = killer };
            ApiEventManager.OnDeath.AddListener(this, victim, d => { deaths++; victim.Die(d); });
            foreach (var champion in new[] { boundary, outside, dead })
                ApiEventManager.OnNearbyDeath.AddListener(this, champion, (c, d) =>
                { Assert.AreSame(victim, d.Unit); recipients.Add(c); });
            try
            {
                victim.Die(data);
                victim.Die(new DeathData { Unit = victim, Killer = killer });
                Assert.AreEqual(1, deaths);
                CollectionAssert.AreEqual(new[] { boundary }, recipients);
                Assert.IsTrue(victim.IsDead);
                Assert.AreEqual(0f, victim.Stats.CurrentHealth);
                // A real resurrection resets the guard, as used by inhibitors.
                Set(victim, "IsDead", false);
                victim.Die(new DeathData { Unit = victim, Killer = killer });
                Assert.AreEqual(2, deaths);
                CollectionAssert.AreEqual(new[] { boundary, boundary }, recipients);
            }
            finally { ApiEventManager.RemoveAllListenersForOwner(this); }
        }

        [TestMethod]
        public void LaneTurretLocalRewardCannotRepeatOnDuplicateDeath()
        {
            var game = DeathGame();
            var turret = Unit<LaneTurret>(game, 10, Vector2.Zero);
            Set(turret, "Team", TeamId.TEAM_PURPLE);
            Set(turret.CharData, "LocalGoldGivenOnDeath", 100f);
            Set(turret.CharData, "GlobalGoldGivenOnDeath", 50f);
            turret.Stats.Range.BaseValue = 1000;
            var killer = Unit<Champion>(game, 20, Vector2.Zero);
            Set(killer, "Team", TeamId.TEAM_BLUE);
            game.ObjectManager.AddChampion(killer);
            var death = new DeathData { Unit = turret, Killer = killer };
            // TakeDamage marks IsDead before invoking Die on the update.
            Set(turret, "IsDead", true);
            turret.Die(death);
            Assert.AreEqual(150f, killer.Stats.Gold);
            turret.Die(death);
            Assert.AreEqual(150f, killer.Stats.Gold);
        }

        [TestMethod]
        public void InhibitorRewardCannotRepeatAndNewLifeCanPayAgain()
        {
            var game = DeathGame();
            var inhibitor = Unit<Inhibitor>(game, 10, Vector2.Zero);
            var killer = Unit<Champion>(game, 20, Vector2.Zero);
            var death = new DeathData { Unit = inhibitor, Killer = killer };
            inhibitor.Die(death);
            inhibitor.Die(death);
            Assert.AreEqual(50f, killer.Stats.Gold);
            inhibitor.SetState(DampenerState.RespawningState);
            inhibitor.Die(new DeathData { Unit = inhibitor, Killer = killer });
            Assert.AreEqual(100f, killer.Stats.Gold);
        }

        [TestMethod]
        public void BaseTurretDuplicateDeathStopsBeforeItsOwnAnnouncement()
        {
            var game = DeathGame();
            var turret = Unit<BaseTurret>(game, 10, Vector2.Zero);
            var killer = Unit<AttackableUnit>(game, 20, Vector2.Zero);
            turret.Die(new DeathData { Unit = turret, Killer = killer });
            // A duplicate invocation needs no death payload: its earlier guard
            // also suppresses the subclass announcement before the base guard.
            turret.Die(null);
            Assert.IsTrue(turret.IsDead);
        }

        private static Game DeathGame()
        {
            var game = new Game(0);
            Set(game, "ObjectManager", new LeagueSandbox.GameServer.ObjectManager(game));
            Set(game, "PlayerManager", new PlayerManager(game));
            var packets = (PacketHandlerManager)FormatterServices.GetUninitializedObject(typeof(PacketHandlerManager));
            typeof(PacketHandlerManager).GetField("_peers", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(packets, Array.Empty<Peer>());
            Set(game, "PacketNotifier", new PacketNotifier(packets, null));
            return game;
        }

        [TestMethod]
        public void VisionRadiusSupportsDisableAndRestoreAndRejectsInvalidInputs()
        {
            var ward = Unit<AttackableUnit>(null, 1, Vector2.Zero);
            ward.SetVisionRadius(0);
            Assert.AreEqual(0f, ward.VisionRadius);
            ward.SetVisionRadius(1100);
            Assert.AreEqual(1100f, ward.VisionRadius);
            foreach (var radius in new[] { -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => ward.SetVisionRadius(radius));
            Assert.AreEqual(1100f, ward.VisionRadius);
        }

        private static StatsModifier Tenacity(float value)
        {
            var modifier = new StatsModifier { TenacityGroup = "ItemTenacity" };
            modifier.Tenacity.FlatBonus = value;
            return modifier;
        }

        private static T Unit<T>(Game game, uint id, Vector2 position) where T : AttackableUnit
        {
            var unit = (T)FormatterServices.GetUninitializedObject(typeof(T));
            Set(unit, "Stats", new Stats());
            Set(unit, "CharData", new CharData());
            typeof(GameObject).GetField("_visibleForPlayers", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(unit, new Dictionary<int, bool>());
            Set(unit, "NetId", id);
            Set(unit, "Position", position);
            unit.Stats.HealthPoints.BaseValue = 100;
            unit.Stats.CurrentHealth = 100;
            typeof(GameObject).GetField("_game", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(unit, game);
            return unit;
        }

        private static void Set(object target, string name, object value)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (property == null) continue;
                var setter = property.GetSetMethod(true);
                if (setter != null) setter.Invoke(target, new[] { value });
                else type.GetField("<" + name + ">k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
                return;
            }
            throw new InvalidOperationException(name);
        }
    }
}
