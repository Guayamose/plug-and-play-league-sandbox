using System.Collections.Generic;
using System.Globalization;
using GameServerCore.Enums;
using LeagueSandbox.GameServer.Content;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LeagueSandbox.GameServerTests.Tests
{
    [TestClass]
    public class ContentIntegerPrecisionTests
    {
        private static ContentFile FileWith(string value)
        {
            return new ContentFile { MetaData = new Dictionary<string, object> { ["Name"] = "SummonerTeleport" },
                Values = new Dictionary<string, Dictionary<string, string>>
            {
                ["SpellData"] = new Dictionary<string, string> { ["Flags"] = value }
            }};
        }

        [DataTestMethod]
        [DataRow("201500676", 201500676)]
        [DataRow("16777217", 16777217)]
        [DataRow("2147483647", int.MaxValue)]
        [DataRow("2147483648", int.MinValue)]
        [DataRow("4294967295", -1)]
        [DataRow("-2147483648", int.MinValue)]
        [DataRow("-1", -1)]
        [DataRow("1.0", 1)]
        [DataRow("201500676.0", 201500676)]
        [DataRow("2147483648.0", int.MinValue)]
        [DataRow("4294967295.0", -1)]
        [DataRow("2.01500676e8", 201500676)]
        [DataRow("1,234.0", 1234)]
        [DataRow("3.9", 3)]
        [DataRow("-3.9", -3)]
        public void IntegersAndMasksPreserveEveryBit(string text, int expected)
        {
            Assert.AreEqual(expected, FileWith(text).GetInt("SpellData", "Flags", 17));
        }

        [DataTestMethod]
        [DataRow("invalid")]
        [DataRow("")]
        [DataRow("NaN")]
        [DataRow("Infinity")]
        [DataRow("1e100")]
        [DataRow("4294967296")]
        [DataRow("-2147483649")]
        public void InvalidAndOutOfRangeValuesKeepTheFallback(string text)
        {
            Assert.AreEqual(17, FileWith(text).GetInt("SpellData", "Flags", 17));
        }

        [TestMethod]
        public void MissingValuesKeepTheExactFallback()
        {
            Assert.AreEqual(16777217, new ContentFile().GetInt("Missing", "Flags", 16777217));
        }

        [TestMethod]
        public void ParsingIsInvariantEvenWhenTheThreadUsesSpanishCulture()
        {
            var old = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("es-ES");
                Assert.AreEqual(201500676, FileWith("201500676.0").GetInt("SpellData", "Flags"));
                Assert.AreEqual(1, FileWith("1.0").GetInt("SpellData", "Flags"));
            }
            finally { CultureInfo.CurrentCulture = old; }
        }

        [TestMethod]
        public void TeleportRetainsInstantCastWhenLoadingSpellData()
        {
            var spell = new SpellData().Load(FileWith("201500676"));
            Assert.AreEqual((SpellDataFlags)201500676, spell.Flags);
            Assert.IsTrue(spell.Flags.HasFlag(SpellDataFlags.InstantCast));
        }
    }
}
