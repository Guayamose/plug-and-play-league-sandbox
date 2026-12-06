using System;
using System.Collections.Generic;
using System.Reflection;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.Content;
using LeagueSandbox.GameServer.Scripting.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LeagueSandbox.GameServerTests.Tests
{
    [TestClass]
    public class SimulationIntegrityTests
    {
        [TestMethod]
        public void UnitCategoriesDoNotInventChampionsOrLargeMonsters()
        {
            var lane = UnitTag.Minion | UnitTag.Minion_Lane | UnitTag.Minion_Lane_Siege;
            Assert.IsTrue(lane.HasFlag(UnitTag.Minion));
            Assert.IsTrue(lane.HasFlag(UnitTag.Minion_Lane_Siege));
            Assert.IsFalse(lane.HasFlag(UnitTag.Champion));
            Assert.IsFalse(lane.HasFlag(UnitTag.Monster_Large));
            var monster = UnitTag.Monster | UnitTag.Monster_Large;
            Assert.IsTrue(monster.HasFlag(UnitTag.Monster));
            Assert.IsFalse(monster.HasFlag(UnitTag.Monster_Epic));
            Assert.IsFalse(UnitTag.None.HasFlag(UnitTag.Champion));
        }

        [TestMethod]
        public void LoadingUnitTagsSupportsSeparatorsAndDoesNotRetainPreviousCategories()
        {
            var file = new ContentFile
            {
                MetaData = new Dictionary<string, object> { { "Name", "CategoryFixture" } },
                Values = new Dictionary<string, Dictionary<string, string>>
                {
                    { "Data", new Dictionary<string, string> { { "UnitTags", "Monster| Monster_Large |UnknownTag" } } }
                }
            };
            var data = new CharData().Load(file);
            Assert.IsTrue(data.UnitTags.HasFlag(UnitTag.Monster_Large));
            Assert.IsFalse(data.UnitTags.HasFlag(UnitTag.Champion));
            file.Values["Data"]["UnitTags"] = "Champion";
            data.Load(file);
            Assert.AreEqual(UnitTag.Champion, data.UnitTags);
            file.Values["Data"]["UnitTags"] = "UnknownTag";
            data.Load(file);
            Assert.AreEqual(UnitTag.None, data.UnitTags);
        }

        [TestMethod]
        public void ImmediateCompletionIsSafeAgainstReentrancyAndLaterTicks()
        {
            var calls = 0;
            GameScriptTimer timer = null;
            timer = new GameScriptTimer(1f, () => { calls++; timer.EndTimerNow(); });
            timer.EndTimerNow();
            timer.EndTimerNow();
            timer.Update(1000f);
            Assert.AreEqual(1, calls);
            Assert.IsTrue(timer.IsDead());
        }

        [TestMethod]
        public void CancellationCannotBeUndoneByImmediateCompletion()
        {
            var calls = 0;
            var timer = new GameScriptTimer(1f, () => calls++);
            timer.EndTimerWithoutCallback();
            timer.EndTimerNow();
            timer.Update(1000f);
            Assert.AreEqual(0, calls);
        }

        [TestMethod]
        public void ZeroDelayIsFiniteAndFiresOnceOnNextUpdate()
        {
            var calls = 0;
            var timer = new GameScriptTimer(0f, () => calls++);
            Assert.AreEqual(0.0, timer.GetPercentageFinished());
            timer.Update(50f);
            Assert.AreEqual(1, calls);
            Assert.AreEqual(100.0, timer.GetPercentageFinished());
            timer.EndTimerNow();
            Assert.AreEqual(1, calls);
        }

        [TestMethod]
        public void InvalidTimerInputsCannotPoisonTheSimulationClock()
        {
            foreach (var duration in new[] { -1f, float.NaN, float.PositiveInfinity })
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => new GameScriptTimer(duration, () => { }));
            Assert.ThrowsException<ArgumentNullException>(() => new GameScriptTimer(1f, null));
            var timer = new GameScriptTimer(1f, () => { });
            foreach (var tick in new[] { -1f, float.NaN, float.PositiveInfinity })
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => timer.Update(tick));
            Assert.AreEqual(0f, timer.GetCurrentTime());
        }

        [TestMethod]
        public void WaitingForClientsDoesNotConsumeSetupTimers()
        {
            var game = new Game(7);
            var calls = 0;
            game.AddGameScriptTimer(new GameScriptTimer(1f, () => calls++));
            AdvanceStopped(game, 10000f);
            Assert.AreEqual(0, calls);
            Assert.AreEqual(0f, game.GameTime);
            game.SetGameToExit();
            AdvanceStopped(game, 1000f);
            Assert.AreEqual(1, calls);
            Assert.IsFalse(game.SetToExit);
            game.SetGameToExit();
            AdvanceStopped(game, 9000f);
            Assert.IsTrue(game.SetToExit);
        }

        private static void AdvanceStopped(Game game, float milliseconds)
        {
            typeof(Game).GetMethod("UpdateStoppedGameTimers", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(game, new object[] { milliseconds });
        }
    }
}
