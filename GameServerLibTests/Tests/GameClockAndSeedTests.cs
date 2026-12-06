using System;
using System.Collections.Generic;
using System.Reflection;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.Scripting.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LeagueSandbox.GameServerTests.Tests
{
    [TestClass]
    public class GameClockAndSeedTests
    {
        // Exercise the clock without loading content or opening a network host.
        private static void TickTimers(Game game, float milliseconds)
        {
            typeof(Game).GetMethod("UpdateGameScriptTimers", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(game, new object[] { milliseconds });
        }

        [TestMethod]
        public void ExplicitSeedReplaysRandomSequenceIncludingZero()
        {
            foreach (var seed in new[] { 0, 17, -37 })
            {
                var first = new Game(seed);
                var replay = new Game(seed);
                var expected = new Random(seed);
                Assert.AreEqual(seed, first.RandomSeed.Value);
                for (var i = 0; i < 100; i++)
                {
                    var draw = first.Random.Next();
                    Assert.AreEqual(expected.Next(), draw);
                    Assert.AreEqual(draw, replay.Random.Next());
                }
            }
        }

        [TestMethod]
        public void DefaultConstructorPreservesUnseededMode()
        {
            var game = new Game();
            Assert.IsNull(game.RandomSeed);
            Assert.IsNotNull(game.Random);
        }

        [TestMethod]
        public void DifferentSeedsProduceDifferentSequences()
        {
            var first = new Game(10);
            var second = new Game(11);
            var differs = false;
            for (var i = 0; i < 100; i++)
            {
                differs |= first.Random.Next() != second.Random.Next();
            }
            Assert.IsTrue(differs);
        }

        [TestMethod]
        public void TimersUseSecondsAndFireOnceAtDeadline()
        {
            var game = new Game(1);
            var fired = 0;
            game.AddGameScriptTimer(new GameScriptTimer(1f, () => fired++));
            TickTimers(game, 500f);
            Assert.AreEqual(0, fired);
            TickTimers(game, 500f);
            Assert.AreEqual(1, fired);
            TickTimers(game, 500f);
            Assert.AreEqual(1, fired);
        }

        [TestMethod]
        public void FiveSecondTimerFiresOnFiftiethHundredMillisecondTick()
        {
            var fired = 0;
            var timer = new GameScriptTimer(5f, () => fired++);
            for (var tick = 0; tick < 49; tick++)
            {
                timer.Update(100f);
            }
            Assert.AreEqual(0, fired);
            timer.Update(100f);
            Assert.AreEqual(1, fired);
            Assert.AreEqual(5f, timer.GetCurrentTime());
            Assert.AreEqual(100.0, timer.GetPercentageFinished());
            timer.Update(100f);
            Assert.AreEqual(1, fired);
        }

        [TestMethod]
        public void FractionalMillisecondTicksRespectDecimalSecondDeadline()
        {
            var fired = 0;
            var timer = new GameScriptTimer(0.1f, () => fired++);
            for (var tick = 0; tick < 399; tick++)
            {
                timer.Update(0.25f);
            }
            Assert.AreEqual(0, fired);
            timer.Update(0.25f);
            Assert.AreEqual(1, fired);
            Assert.AreEqual(0.1f, timer.GetCurrentTime());
        }

        [TestMethod]
        public void TimerSeekRemainsInSeconds()
        {
            var fired = 0;
            var timer = new GameScriptTimer(1.5f, () => fired++);
            timer.SetTimeTo(1.25f);
            Assert.AreEqual(1.25f, timer.GetCurrentTime());
            timer.Update(249f);
            Assert.AreEqual(0, fired);
            timer.Update(1f);
            Assert.AreEqual(1, fired);
        }

        [TestMethod]
        public void CallbackCanAddRemoveItselfAndCancelLaterTimer()
        {
            var game = new Game(1);
            var events = new List<string>();
            var cancelled = new GameScriptTimer(0, () => events.Add("cancelled"));
            GameScriptTimer first = null;
            first = new GameScriptTimer(0, () =>
            {
                events.Add("first");
                game.RemoveGameScriptTimer(first);
                game.RemoveGameScriptTimer(cancelled);
                game.AddGameScriptTimer(new GameScriptTimer(0, () => events.Add("new")));
            });
            game.AddGameScriptTimer(first);
            game.AddGameScriptTimer(cancelled);

            TickTimers(game, 50f);
            CollectionAssert.AreEqual(new[] { "first" }, events);
            TickTimers(game, 50f);
            CollectionAssert.AreEqual(new[] { "first", "new" }, events);
            TickTimers(game, 50f);
            CollectionAssert.AreEqual(new[] { "first", "new" }, events);
        }

        [TestMethod]
        public void TimerEndedWithoutCallbackCannotFireLaterInSameTick()
        {
            var game = new Game(1);
            var fired = 0;
            var cancelled = new GameScriptTimer(0, () => fired++);
            game.AddGameScriptTimer(new GameScriptTimer(0, cancelled.EndTimerWithoutCallback));
            game.AddGameScriptTimer(cancelled);
            TickTimers(game, 50f);
            Assert.AreEqual(0, fired);
        }

        [TestMethod]
        public void DelayedExitUsesTenSecondsOfTimerTimeEvenAfterStop()
        {
            var game = new Game(1);
            game.Stop();
            game.SetGameToExit();
            Assert.IsFalse(game.SetToExit);
            TickTimers(game, 5000f);
            Assert.IsFalse(game.SetToExit);
            Assert.AreEqual(0f, game.GameTime);
            TickTimers(game, 5000f);
            Assert.IsTrue(game.SetToExit);
            Assert.AreEqual(0f, game.GameTime);
        }

        [TestMethod]
        public void InvalidTickDoesNotAdvanceGameTime()
        {
            var game = new Game(1);
            foreach (var diff in new[] { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => game.Update(diff));
                Assert.AreEqual(0f, game.GameTime);
            }
        }

        [TestMethod]
        public void FirstMatchResultRecordsWinnerAndTimestampOnce()
        {
            var game = new Game(1);
            typeof(Game).GetProperty(nameof(Game.GameTime)).SetValue(game, 1234f);
            Assert.IsFalse(game.IsMatchEnded);
            Assert.IsNull(game.WinningTeam);
            Assert.IsNull(game.MatchEndTime);

            Assert.IsTrue(game.TryEndMatch(TeamId.TEAM_BLUE));
            Assert.IsTrue(game.IsMatchEnded);
            Assert.AreEqual(TeamId.TEAM_PURPLE, game.WinningTeam.Value);
            Assert.AreEqual(1234f, game.MatchEndTime.Value);
            Assert.IsFalse(game.SetToExit);

            typeof(Game).GetProperty(nameof(Game.GameTime)).SetValue(game, 9999f);
            Assert.IsFalse(game.TryEndMatch(TeamId.TEAM_BLUE));
            Assert.IsFalse(game.TryEndMatch(TeamId.TEAM_PURPLE));
            Assert.AreEqual(TeamId.TEAM_PURPLE, game.WinningTeam.Value);
            Assert.AreEqual(1234f, game.MatchEndTime.Value);
        }

        [TestMethod]
        public void PurpleLossRecordsBlueWinnerAndStoppingAloneHasNoWinner()
        {
            var game = new Game(1);
            game.Stop();
            Assert.IsFalse(game.IsMatchEnded);
            Assert.IsNull(game.WinningTeam);
            Assert.IsTrue(game.TryEndMatch(TeamId.TEAM_PURPLE));
            Assert.AreEqual(TeamId.TEAM_BLUE, game.WinningTeam.Value);
        }

        [TestMethod]
        public void InvalidLosingTeamDoesNotRecordResult()
        {
            var game = new Game(1);
            foreach (var team in new[] { TeamId.TEAM_UNKNOWN, TeamId.TEAM_NEUTRAL, TeamId.TEAM_ALL })
            {
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => game.TryEndMatch(team));
                Assert.IsFalse(game.IsMatchEnded);
                Assert.IsNull(game.MatchEndTime);
            }
        }
    }
}
