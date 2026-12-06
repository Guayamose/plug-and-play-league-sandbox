using System.Collections.Generic;
using LeagueSandbox.GameServer.API;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LeagueSandbox.GameServerTests.Tests
{
    [TestClass]
    [DoNotParallelize]
    public class ApiEventReentrancyTests
    {
        [TestMethod]
        public void NestedPublishRestoresSourceAndDataForRemainingOuterListeners()
        {
            var dispatcher = new ApiEventManager.Dispatcher<string, int>();
            var seen = new List<string>();
            dispatcher.AddListener(this, "outer", (source, data) => seen.Add(source + ":" + data));
            dispatcher.AddListener(this, "inner", (source, data) => seen.Add(source + ":" + data));
            dispatcher.AddListener(this, "outer", (_, __) => dispatcher.Publish("inner", 20));
            dispatcher.Publish("outer", 10);
            CollectionAssert.AreEqual(new[] { "inner:20", "outer:10" }, seen);
            dispatcher.RemoveListener(this);
        }

        [TestMethod]
        public void NestedDataOnlyPublishRestoresOuterDamageObject()
        {
            var dispatcher = new ApiEventManager.DataOnlyDispatcher<string, object>();
            var outerDamage = new object();
            var innerDamage = new object();
            var seen = new List<object>();
            dispatcher.AddListener(this, "outer", data => seen.Add(data));
            dispatcher.AddListener(this, "inner", data => seen.Add(data));
            dispatcher.AddListener(this, "outer", _ => dispatcher.Publish("inner", innerDamage));
            dispatcher.Publish("outer", outerDamage);
            CollectionAssert.AreEqual(new[] { innerDamage, outerDamage }, seen);
            dispatcher.RemoveListener(this);
        }

        [TestMethod]
        public void NestedSourceOnlyPublishRestoresOuterSource()
        {
            var dispatcher = new ApiEventManager.Dispatcher<string>();
            var seen = new List<string>();
            dispatcher.AddListener(this, "outer", seen.Add);
            dispatcher.AddListener(this, "inner", seen.Add);
            dispatcher.AddListener(this, "outer", _ => dispatcher.Publish("inner"));
            dispatcher.Publish("outer");
            CollectionAssert.AreEqual(new[] { "inner", "outer" }, seen);
            dispatcher.RemoveListener(this);
        }

        [TestMethod]
        public void NestedConditionPublishRestoresOuterContextAndKeepsIndependentResult()
        {
            var dispatcher = new ApiEventManager.ConditionDispatcher<string, int>();
            var seen = new List<string>();
            var innerResult = true;
            dispatcher.AddListener(this, "outer", (source, data) => { seen.Add(source + ":" + data); return true; });
            dispatcher.AddListener(this, "inner", (source, data) => { seen.Add(source + ":" + data); return false; });
            dispatcher.AddListener(this, "outer", (_, __) => { innerResult = dispatcher.Publish("inner", 20); return true; });
            var outerResult = dispatcher.Publish("outer", 10);
            Assert.IsFalse(innerResult);
            Assert.IsTrue(outerResult);
            CollectionAssert.AreEqual(new[] { "inner:20", "outer:10" }, seen);
            dispatcher.RemoveListener(this);
        }
    }
}
