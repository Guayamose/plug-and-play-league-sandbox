using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.Content;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Handlers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LeagueSandbox.GameServerTests.Tests
{
    [TestClass]
    [DoNotParallelize]
    public class ChampionLifecycleTests
    {
        private static Champion Fixture(Game game, TeamId team, uint netId)
        {
            var champion = (Champion)FormatterServices.GetUninitializedObject(typeof(Champion));
            Set(champion, "Stats", new Stats());
            Set(champion, "ChampStats", new ChampionStats());
            Set(champion, "Team", team);
            Set(champion, "NetId", netId);
            Field(champion, "_game", game);
            Field(champion, "_assistContributors", new Dictionary<Champion, float>());
            Field(champion, "_supportContributors", new Dictionary<Champion, float>());
            return champion;
        }

        private static void Time(Game game, float ms) => Set(game, "GameTime", ms);
        private static List<Champion> Assists(Champion victim, Champion killer) =>
            (List<Champion>)typeof(Champion).GetMethod("GetAssistContributors", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(victim, new object[] { killer });

        [TestMethod]
        public void InvalidExperienceCannotCorruptProgression()
        {
            var champion = Fixture(new Game(0), TeamId.TEAM_BLUE, 1);
            champion.Stats.Experience = 123;
            foreach (var amount in new[] { -1f, 0f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                champion.AddExperience(amount, false);
            Assert.AreEqual(123f, champion.Stats.Experience);
        }

        [TestMethod]
        public void GoldCreditsUpdateWalletAndLifetimeEarnedWithoutCountingDebits()
        {
            var champion = Fixture(new Game(0), TeamId.TEAM_BLUE, 1);
            champion.AddGold(null, 300, false);
            champion.AddGold(null, 150, false);
            champion.AddGold(null, -50, false);
            Assert.AreEqual(400f, champion.Stats.Gold);
            Assert.AreEqual(450f, champion.ChampStats.GoldEarned);
        }

        [TestMethod]
        public void AssistWindowIncludesBoundaryExcludesStaleAndDeduplicates()
        {
            var game = new Game(0);
            var killer = Fixture(game, TeamId.TEAM_BLUE, 1);
            var contributor = Fixture(game, TeamId.TEAM_BLUE, 2);
            var victim = Fixture(game, TeamId.TEAM_PURPLE, 3);
            victim.RecordAssistContribution(contributor);
            victim.RecordAssistContribution(contributor);
            victim.RecordAssistContribution(killer);
            victim.RecordAssistContribution(victim);
            Time(game, GlobalData.ChampionVariables.TimerForAssist * 1000f);
            CollectionAssert.AreEqual(new[] { contributor }, Assists(victim, killer));
            Time(game, game.GameTime + 1);
            Assert.AreEqual(0, Assists(victim, killer).Count);
        }

        [TestMethod]
        public void SupportHealsAndCyclesResolveOnceAndExpire()
        {
            var game = new Game(0);
            var killer = Fixture(game, TeamId.TEAM_BLUE, 1);
            var support = Fixture(game, TeamId.TEAM_BLUE, 2);
            var enemy = Fixture(game, TeamId.TEAM_PURPLE, 4);
            var victim = Fixture(game, TeamId.TEAM_PURPLE, 3);
            killer.RecordSupportContribution(support);
            support.RecordSupportContribution(killer);
            killer.RecordSupportContribution(enemy);
            CollectionAssert.AreEqual(new[] { support }, Assists(victim, killer));
            Time(game, GlobalData.ChampionVariables.TimerForAssist * 1000f + 1);
            Assert.AreEqual(0, Assists(victim, killer).Count);
        }

        [DataTestMethod]
        [DataRow(0f, 0.25f)]
        [DataRow(90000f, 0.25f)]
        [DataRow(195000f, 0.375f)]
        [DataRow(300000f, 0.5f)]
        [DataRow(1200000f, 0.5f)]
        [DataRow(2100000f, 0.8f)]
        public void AssistPoolUsesPinnedHistoricalTimeSchedule(float ms, float expected)
        {
            var game = new Game(0);
            Time(game, ms);
            var champion = Fixture(game, TeamId.TEAM_BLUE, 1);
            var ratio = (float)typeof(Champion).GetMethod("GetAssistGoldRatio", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(champion, Array.Empty<object>());
            Assert.AreEqual(expected, ratio, 0.0001f);
        }

        [DataTestMethod]
        [DataRow(1, 0f, 7500f)]
        [DataRow(18, 0f, 50000f)]
        [DataRow(1, 2100000f, 7500f)]
        [DataRow(1, 2130000f, 7650f)]
        [DataRow(18, 2850000f, 75000f)]
        public void RespawnUsesLevelOneAtIndexZeroAndLoadedScaling(int level, float ms, float expected)
        {
            var game = new Game(0);
            Time(game, ms);
            var map = (MapScriptHandler)FormatterServices.GetUninitializedObject(typeof(MapScriptHandler));
            var data = new MapData(11)
            {
                DeathScalingStartSeconds = 2100, DeathScalingIncrementSeconds = 30,
                DeathScalingPercentIncrease = 0.02f, DeathScalingPercentCap = 1.5f
            };
            for (var i = 1; i <= 18; i++) data.DeathTimes.Add(5 + 2.5f * i);
            Set(map, "MapData", data);
            Set(game, "Map", map);
            var champion = Fixture(game, TeamId.TEAM_BLUE, 1);
            champion.Stats.Level = (byte)level;
            Assert.AreEqual(expected, champion.GetRespawnDelayMilliseconds(), 0.01f);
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

        private static void Field(object target, string name, object value)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field == null) continue;
                field.SetValue(target, value);
                return;
            }
            throw new InvalidOperationException(name);
        }
    }
}
