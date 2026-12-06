using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.Content;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LeagueSandbox.GameServerTests.Tests
{
    [TestClass]
    [DoNotParallelize]
    public class ChampionSpellProgressionTests
    {
        [DataTestMethod]
        [DataRow(1, 0, 1)]
        [DataRow(5, 3, 0)]
        [DataRow(10, 3, 1)]
        [DataRow(15, 3, 2)]
        [DataRow(18, 0, 5)]
        [DataRow(18, 3, 3)]
        [DataRow(18, 0, 6)]
        [DataRow(18, 0, 255)]
        public void RejectedUpgradePreservesPointRankManaCostAndEvents(int level, int slot, int rank)
        {
            var champion = CreateChampion((byte)level);
            var spell = AddSpell(champion, (byte)slot, (byte)rank);
            champion.Stats.ManaCost[slot] = 44;
            var events = 0;
            ApiEventManager.OnLevelUpSpell.AddListener(this, spell, _ => events++);
            try
            {
                Assert.IsNull(champion.LevelUpSpell((byte)slot));
                Assert.AreEqual((byte)1, champion.SkillPoints);
                Assert.AreEqual((byte)rank, spell.CastInfo.SpellLevel);
                Assert.AreEqual(44f, champion.Stats.ManaCost[slot]);
                Assert.AreEqual(0, events);
            }
            finally
            {
                ApiEventManager.OnLevelUpSpell.RemoveListener(this);
            }
        }

        [DataTestMethod]
        [DataRow(1, 0, 0)]
        [DataRow(3, 1, 1)]
        [DataRow(9, 2, 4)]
        [DataRow(6, 3, 0)]
        [DataRow(11, 3, 1)]
        [DataRow(16, 3, 2)]
        public void AllowedUpgradeSpendsOnePointUpdatesRankAndManaAndPublishesOnce(int level, int slot, int rank)
        {
            var champion = CreateChampion((byte)level);
            var spell = AddSpell(champion, (byte)slot, (byte)rank);
            spell.SpellData.ManaCost[rank + 1] = 75;
            var events = 0;
            byte pointsAtEvent = 255;
            ApiEventManager.OnLevelUpSpell.AddListener(this, spell, _ =>
            {
                events++;
                pointsAtEvent = champion.SkillPoints;
            });
            try
            {
                Assert.AreSame(spell, champion.LevelUpSpell((byte)slot));
                Assert.AreEqual((byte)0, champion.SkillPoints);
                Assert.AreEqual((byte)(rank + 1), spell.CastInfo.SpellLevel);
                Assert.AreEqual(75f, champion.Stats.ManaCost[slot]);
                Assert.AreEqual(1, events);
                Assert.AreEqual((byte)0, pointsAtEvent);

                Assert.IsNull(champion.LevelUpSpell((byte)slot));
                Assert.AreEqual((byte)0, champion.SkillPoints);
                Assert.AreEqual((byte)(rank + 1), spell.CastInfo.SpellLevel);
                Assert.AreEqual(1, events);
            }
            finally
            {
                ApiEventManager.OnLevelUpSpell.RemoveListener(this);
            }
        }

        [DataTestMethod]
        [DataRow(4)]
        [DataRow(5)]
        [DataRow(6)]
        [DataRow(13)]
        [DataRow(63)]
        [DataRow(64)]
        [DataRow(255)]
        public void NonAbilitySlotIsRejectedEvenWhenSpellExists(int slot)
        {
            var champion = CreateChampion(18);
            var spell = AddSpell(champion, (byte)slot, 0);

            Assert.IsNull(champion.LevelUpSpell((byte)slot));
            Assert.AreEqual((byte)1, champion.SkillPoints);
            Assert.AreEqual((byte)0, spell.CastInfo.SpellLevel);
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void MissingOrNullAbilityPreservesPoint(bool nullEntry)
        {
            var champion = CreateChampion(18);
            if (nullEntry)
            {
                champion.Spells[0] = null;
            }

            Assert.IsNull(champion.LevelUpSpell(0));
            Assert.AreEqual((byte)1, champion.SkillPoints);
        }

        [TestMethod]
        public void UpgradeWithoutPointsPreservesRank()
        {
            var champion = CreateChampion(18);
            champion.SkillPoints = 0;
            var spell = AddSpell(champion, 0, 0);

            Assert.IsNull(champion.LevelUpSpell(0));
            Assert.AreEqual((byte)0, champion.SkillPoints);
            Assert.AreEqual((byte)0, spell.CastInfo.SpellLevel);
        }

        [TestMethod]
        public void RejectedUltimateLeavesPointAvailableForBasicAbility()
        {
            var champion = CreateChampion(1);
            AddSpell(champion, 3, 0);
            var basic = AddSpell(champion, 0, 0);

            Assert.IsNull(champion.LevelUpSpell(3));
            Assert.AreSame(basic, champion.LevelUpSpell(0));
            Assert.AreEqual((byte)0, champion.SkillPoints);
            Assert.AreEqual((byte)1, basic.CastInfo.SpellLevel);
        }

        [TestMethod]
        public void RankCapComesFromChampionData()
        {
            var champion = CreateChampion(18);
            champion.CharData.MaxLevels[0] = 3;
            var spell = AddSpell(champion, 0, 3);

            Assert.IsNull(champion.LevelUpSpell(0));
            Assert.AreEqual((byte)1, champion.SkillPoints);
            Assert.AreEqual((byte)3, spell.CastInfo.SpellLevel);
        }

        [TestMethod]
        public void MissingNextRankRequirementPreservesPoint()
        {
            var champion = CreateChampion(18);
            champion.CharData.SpellsUpLevels[0] = new[] { 1 };
            var spell = AddSpell(champion, 0, 1);

            Assert.IsNull(champion.LevelUpSpell(0));
            Assert.AreEqual((byte)1, champion.SkillPoints);
            Assert.AreEqual((byte)1, spell.CastInfo.SpellLevel);
        }

        // Progression uses only these domain fields. Bypass server constructors to
        [TestMethod]
        public void MisboundExtraSpellCannotCrashOrSpendAnAbilityPoint()
        {
            var champion = CreateChampion(11);
            var guide = AddSpell(champion, 3, 1);
            guide.CastInfo.SpellSlot = 47;
            Assert.IsFalse(champion.CanLevelUpSpell(guide));
            Assert.IsNull(champion.LevelUpSpell(3));
            Assert.AreEqual((byte)1, champion.SkillPoints);
            Assert.AreEqual((byte)1, guide.CastInfo.SpellLevel);
        }

        [TestMethod]
        public void MissingAbilityRequirementRowCannotCrashOrSpendAPoint()
        {
            var champion = CreateChampion(11);
            var spell = AddSpell(champion, 3, 1);
            champion.CharData.SpellsUpLevels[3] = null;
            Assert.IsFalse(champion.CanLevelUpSpell(spell));
            Assert.IsNull(champion.LevelUpSpell(3));
            Assert.AreEqual((byte)1, champion.SkillPoints);
        }

        // Progression uses only these domain fields. Bypass server constructors to
        // exercise the real Champion, ObjAIBase and Spell logic without a map,
        // network listener, scripts or external content files.
        private static Champion CreateChampion(byte level)
        {
            var champion = (Champion)FormatterServices.GetUninitializedObject(typeof(Champion));
            SetPropertyField(typeof(AttackableUnit), champion, "CharData", new CharData());
            SetPropertyField(typeof(AttackableUnit), champion, "Stats", new Stats { Level = level });
            SetPropertyField(typeof(ObjAIBase), champion, "Spells", new Dictionary<short, Spell>());
            champion.SkillPoints = 1;
            return champion;
        }

        private static Spell AddSpell(Champion champion, byte slot, byte rank)
        {
            var spell = (Spell)FormatterServices.GetUninitializedObject(typeof(Spell));
            SetPropertyField(typeof(Spell), spell, "CastInfo", new CastInfo
            {
                Owner = champion,
                SpellSlot = slot,
                SpellLevel = rank
            });
            SetPropertyField(typeof(Spell), spell, "SpellData", new SpellData());
            champion.Spells[slot] = spell;
            return spell;
        }

        private static void SetPropertyField(System.Type declaringType, object target, string property, object value)
        {
            declaringType.GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(target, value);
        }
    }
}
