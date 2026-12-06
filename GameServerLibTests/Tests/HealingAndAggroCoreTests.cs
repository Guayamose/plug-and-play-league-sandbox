using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using System.Runtime.Serialization;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.Content;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Inventory;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LENet;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PacketDefinitions420;

namespace LeagueSandbox.GameServerTests.Tests
{
    [TestClass]
    [DoNotParallelize]
    public class HealingAndAggroCoreTests
    {
        private (float Radius, float Melee, float Ranged, float Turret) _oldRadii;
        [TestInitialize]
        public void PinCallForHelpRadii()
        {
            var c = GlobalData.CallForHelpVariables;
            _oldRadii = (c.Radius, c.MeleeRadius, c.RangedRadius, c.TurretRadius);
            c.Radius = 800; c.MeleeRadius = 420; c.RangedRadius = 170; c.TurretRadius = 1;
        }
        [TestCleanup]
        public void RestoreGlobals()
        {
            var c = GlobalData.CallForHelpVariables;
            c.Radius = _oldRadii.Radius; c.MeleeRadius = _oldRadii.Melee;
            c.RangedRadius = _oldRadii.Ranged; c.TurretRadius = _oldRadii.Turret;
            ApiEventManager.RemoveAllListenersForOwner(this);
        }

        [TestMethod]
        public void HealingAmplificationUsesSourceIdentityAndStrongestSurvivingSource()
        {
            var unit = Unit<AttackableUnit>();
            // Value-equal objects are independent sources, as two different buffs are.
            var first = new EqualSource();
            var second = new EqualSource();
            unit.Stats.AddHealingAmplification(first, .2f);
            unit.Stats.AddHealingAmplification(second, .1f);
            HealFrom100(unit, unit, 100, 220);
            unit.Stats.AddHealingAmplification(first, .15f);
            HealFrom100(unit, unit, 100, 215);
            unit.Stats.RemoveHealingAmplification(first);
            unit.Stats.RemoveHealingAmplification(first);
            HealFrom100(unit, unit, 100, 210);
            unit.Stats.RemoveHealingAmplification(second);
            HealFrom100(unit, unit, 100, 200);
        }

        [TestMethod]
        public void AmplificationComposesWithGrievousWoundsSelfHealingAndAllyHeals()
        {
            var unit = Unit<AttackableUnit>();
            var ally = Unit<AttackableUnit>();
            unit.Stats.AddHealingAmplification(this, .2f);
            var self = new StatsModifier { LowHealthSelfHealingBonus = .1f };
            var wounds = new StatsModifier { HealingReductionPercent = .5f };
            var weakerWounds = new StatsModifier { HealingReductionPercent = .4f };
            unit.AddStatModifier(self);
            unit.AddStatModifier(wounds);
            unit.AddStatModifier(weakerWounds);
            HealFrom100(unit, unit, 100, 166); // 100 * 1.2 * .5 * 1.1.
            HealFrom100(unit, ally, 100, 160); // Ally heal gets Visage and GW, not self-only mastery.
            unit.RemoveStatModifier(wounds);
            HealFrom100(unit, unit, 100, 179.2f);
            unit.RemoveStatModifier(weakerWounds);
            HealFrom100(unit, unit, 100, 232);
            unit.Stats.CurrentHealth = 950;
            unit.TakeHeal(ally, 100);
            Assert.AreEqual(1000f, unit.Stats.CurrentHealth);
        }

        [TestMethod]
        public void HistoricalSelfOnlyAmplificationExcludesAllyHealsAndFallsBackByContext()
        {
            var unit = Unit<AttackableUnit>();
            var ally = Unit<AttackableUnit>();
            var externalAmplifier = new object();
            unit.Stats.AddHealingAmplification(this, .2f, true);
            HealFrom100(unit, ally, 100, 200);
            HealFrom100(unit, unit, 100, 220);
            unit.Stats.AddHealingAmplification(externalAmplifier, .1f);
            HealFrom100(unit, ally, 100, 210);
            HealFrom100(unit, unit, 100, 220);
            unit.AddStatModifier(new StatsModifier { HealingReductionPercent = .5f });
            HealFrom100(unit, ally, 100, 155);
            HealFrom100(unit, unit, 100, 160);
            unit.Stats.RemoveHealingAmplification(this);
            HealFrom100(unit, unit, 100, 155);
        }

        [TestMethod]
        public void AmplificationCoversRegenerationLifestealAndSingleTargetSpellVamp()
        {
            var unit = Unit<AttackableUnit>();
            unit.Stats.AddHealingAmplification(this, .2f, true);
            unit.AddStatModifier(new StatsModifier { HealingReductionPercent = .5f, LowHealthSelfHealingBonus = .1f });
            unit.Stats.CurrentHealth = 100;
            unit.Stats.HealthRegeneration.BaseValue = 10;
            unit.Stats.Update(1000);
            Assert.AreEqual(106.6f, unit.Stats.CurrentHealth, .0001f);
            unit.Stats.LifeSteal.BaseValue = .2f;
            Unit<AttackableUnit>().TakeDamage(unit, 100, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_ATTACK, false);
            Assert.AreEqual(119.8f, unit.Stats.CurrentHealth, .0001f);
            unit.Stats.SpellVamp.BaseValue = .3f;
            Unit<AttackableUnit>().TakeDamage(unit, 100, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
            Assert.AreEqual(139.6f, unit.Stats.CurrentHealth, .0001f);
        }

        [TestMethod]
        public void DeathCannotReceiveAmplifiedHealingAndRemovalWhileDeadIsSafe()
        {
            var unit = Unit<AttackableUnit>();
            unit.Stats.AddHealingAmplification(this, .2f);
            unit.Stats.HealthRegeneration.BaseValue = 100;
            unit.Stats.CurrentHealth = 0;
            Set(unit, "IsDead", true);
            unit.TakeHeal(unit, 100);
            unit.Stats.Update(1000);
            Assert.AreEqual(0f, unit.Stats.CurrentHealth);
            Set(unit, "IsDead", false);
            HealFrom100(unit, unit, 100, 220); // Equipped passive survives a life transition.
            Set(unit, "IsDead", true);
            unit.Stats.CurrentHealth = 0;
            unit.Stats.RemoveHealingAmplification(this);
            Set(unit, "IsDead", false);
            HealFrom100(unit, unit, 100, 200);
        }

        [TestMethod]
        public void InvalidAmplifiersCannotPoisonTheCurrentHealingMultiplier()
        {
            var stats = new Stats();
            stats.AddHealingAmplification(this, .2f);
            foreach (var amount in new[] { -.1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => stats.AddHealingAmplification(this, amount));
            Assert.ThrowsException<ArgumentNullException>(() => stats.AddHealingAmplification(null, .2f));
            Assert.AreEqual(1.2f, stats.HealingReceivedMultiplier, .0001f);
        }

        [TestMethod]
        public void AttackSpeedSlowFamiliesUseStrongestThenMultiplyAndRestoreAfterRemoval()
        {
            var stats = new Stats { AttackSpeedFlat = .625f };
            stats.AttackSpeedMultiplier.PercentBaseBonus = .5f;
            var heart = new object(); var duplicateHeart = new object(); var coldSteel = new object();
            stats.AddAttackSpeedReduction(heart, "FrozenHeart", .15f);
            stats.AddAttackSpeedReduction(duplicateHeart, "FrozenHeart", .1f);
            stats.AddAttackSpeedReduction(coldSteel, "ColdSteel", .15f);
            Assert.AreEqual(.67734375f, stats.GetTotalAttackSpeed(), .00001f); // .625 * 1.5 * .85 * .85.
            stats.RemoveAttackSpeedReduction(heart);
            Assert.AreEqual(.7171875f, stats.GetTotalAttackSpeed(), .00001f); // Surviving 10% aura.
            stats.RemoveAttackSpeedReduction(duplicateHeart);
            stats.RemoveAttackSpeedReduction(coldSteel);
            stats.RemoveAttackSpeedReduction(coldSteel);
            Assert.AreEqual(.9375f, stats.GetTotalAttackSpeed(), .00001f);
        }

        [TestMethod]
        public void AttackSpeedSlowUpdatesNativeReplicationForAllFourUnitTypes()
        {
            var hero = Unit<Champion>();
            var minion = Unit<Minion>();
            var lane = Unit<LaneMinion>();
            var turret = Unit<BaseTurret>();
            var units = new AttackableUnit[] { hero, minion, lane, turret };
            var replications = new Replication[] { new ReplicationHero(hero), new ReplicationMinion(minion), new ReplicationLaneMinion(lane), new ReplicationAITurret(turret) };
            var fields = new[] { 19, 15, 15, 10 };
            for (var i = 0; i < units.Length; i++)
            {
                units[i].Stats.AttackSpeedFlat = .625f;
                units[i].Stats.AddAttackSpeedReduction(this, "FrozenHeart", .15f);
                replications[i].Update();
                Assert.AreEqual(.85f, BitConverter.Int32BitsToSingle((int)replications[i].Values[1, fields[i]].Value), .00001f);
                Assert.AreEqual(.53125f, units[i].Stats.GetTotalAttackSpeed(), .00001f);
                units[i].Stats.RemoveAttackSpeedReduction(this);
                replications[i].Update();
                Assert.AreEqual(1f, BitConverter.Int32BitsToSingle((int)replications[i].Values[1, fields[i]].Value), .00001f);
            }
        }

        [TestMethod]
        public void MorelloAndLocketOrdinaryCdrStackPerCopyRespectCapAndRemoveCleanly()
        {
            var stats = new Stats();
            var firstMorello = Item(3165);
            var secondMorello = Item(3165);
            var firstLocket = Item(3190, "-0.1");
            var secondLocket = Item(3190, "-0.1");
            stats.AddModifier(firstMorello);
            stats.AddModifier(secondMorello);
            Assert.AreEqual(.4f, stats.CooldownReduction.Total, .00001f);
            stats.AddModifier(firstLocket);
            stats.AddModifier(secondLocket);
            Assert.AreEqual(.6f, stats.CooldownReduction.Total, .00001f);
            Assert.AreEqual(.4f, stats.EffectiveCooldownReduction, .00001f);
            stats.RemoveModifier(firstMorello);
            stats.RemoveModifier(secondMorello);
            Assert.AreEqual(.2f, stats.CooldownReduction.Total, .00001f);
            stats.RemoveModifier(firstLocket);
            stats.RemoveModifier(secondLocket);
            Assert.AreEqual(0f, stats.CooldownReduction.Total, .00001f);
            // Frozen Heart remains a UNIQUE script modifier, not per-copy data CDR.
            Assert.AreEqual(0f, Item(3110, "-0.2").CooldownReduction.FlatBonus, .00001f);
        }

        [TestMethod]
        public void SpiritVisageCdrStacksPerCopyWhileHealingAmplificationRemainsUnique()
        {
            var stats = new Stats();
            var first = Item(3065);
            var second = Item(3065);
            stats.AddModifier(first);
            stats.AddModifier(second);
            stats.AddHealingAmplification(first, .2f, true);
            stats.AddHealingAmplification(second, .2f, true);
            Assert.AreEqual(.2f, stats.CooldownReduction.Total, .00001f);
            Assert.AreEqual(1.2f, stats.GetHealingReceivedMultiplier(true), .00001f);
            stats.RemoveModifier(first);
            stats.RemoveHealingAmplification(first);
            Assert.AreEqual(.1f, stats.CooldownReduction.Total, .00001f);
            Assert.AreEqual(1.2f, stats.GetHealingReceivedMultiplier(true), .00001f);
            stats.RemoveModifier(second);
            stats.RemoveHealingAmplification(second);
            Assert.AreEqual(0f, stats.CooldownReduction.Total, .00001f);
            Assert.AreEqual(1f, stats.GetHealingReceivedMultiplier(true), .00001f);
        }

        private static ItemData Item(int id, string genericCooldownMod = null)
        {
            var data = new Dictionary<string, string>();
            if (genericCooldownMod != null) data.Add("PercentCooldownMod", genericCooldownMod);
            return new ItemData().Load(new ContentFile
            {
                MetaData = new Dictionary<string, object> { { "Id", id }, { "Name", "CdrFixture" } },
                Values = new Dictionary<string, Dictionary<string, string>> { { "Data", data } }
            });
        }

        [TestMethod]
        public void ZeroCancelledImmuneDeadAllyAndUnattributedDamageNeverCallForHelp()
        {
            var game = GameFixture();
            var victim = Unit<ObjAIBase>(game, 1);
            var enemy = Unit<AttackableUnit>(game, 2, TeamId.TEAM_PURPLE);
            var responder = Responder<LaneMinion>(game, 3);
            var recorder = (RecordingAI)responder.AIScript;
            Hit(victim, enemy, 0);
            Hit(victim, enemy, -10);
            victim.SetStatus(StatusFlags.Invulnerable, true);
            Hit(victim, enemy, 100);
            victim.SetStatus(StatusFlags.Invulnerable, false);
            ApiEventManager.OnPreTakeDamage.AddListener(this, victim, d => d.PostMitigationDamage = 0);
            Hit(victim, enemy, 100);
            ApiEventManager.RemoveAllListenersForOwner(this);
            Set(victim, "IsDead", true);
            Hit(victim, enemy, 100);
            Set(victim, "IsDead", false);
            Hit(victim, Unit<AttackableUnit>(game, 4), 10);
            Hit(victim, null, 10);
            Assert.AreEqual(0, recorder.Calls.Count);
        }

        [TestMethod]
        public void ShieldAndLethalHealthDamageAreSuccessfulAggression()
        {
            var game = GameFixture();
            var victim = Unit<ObjAIBase>(game, 1);
            var enemy = Unit<AttackableUnit>(game, 2, TeamId.TEAM_PURPLE);
            var responder = Responder<LaneMinion>(game, 3);
            var recorder = (RecordingAI)responder.AIScript;
            victim.AddShield(100, 5);
            var shielded = Hit(victim, enemy, 50);
            Assert.AreEqual(0f, shielded.HealthDamage);
            Assert.AreEqual(50f, shielded.AbsorbedDamage);
            Assert.AreEqual(1, recorder.Calls.Count);
            victim.ClearShields();
            victim.Stats.CurrentHealth = 10;
            Hit(victim, enemy, 20);
            Assert.IsTrue(victim.IsDead);
            Assert.AreEqual(2, recorder.Calls.Count);
        }

        [TestMethod]
        public void LaneMinionsHearAttacksWhileTurretsAlsoHearSpellsAndDots()
        {
            var game = GameFixture();
            var victim = Unit<ObjAIBase>(game, 1);
            var enemy = Unit<AttackableUnit>(game, 2, TeamId.TEAM_PURPLE);
            var lane = Responder<LaneMinion>(game, 3);
            var turret = Responder<BaseTurret>(game, 4);
            Hit(victim, enemy, 10, DamageSource.DAMAGE_SOURCE_ATTACK);
            Hit(victim, enemy, 10, DamageSource.DAMAGE_SOURCE_SPELL);
            Hit(victim, enemy, 10, DamageSource.DAMAGE_SOURCE_PERIODIC);
            Assert.AreEqual(1, ((RecordingAI)lane.AIScript).Calls.Count);
            Assert.AreEqual(3, ((RecordingAI)turret.AIScript).Calls.Count);
        }

        [TestMethod]
        public void PetAggressionKeepsLaneClassificationButAttributesTurretAggroToOwner()
        {
            var game = GameFixture();
            var victim = Unit<ObjAIBase>(game, 1);
            var owner = Unit<Champion>(game, 2, TeamId.TEAM_PURPLE);
            var pet = Unit<Pet>(game, 3, TeamId.TEAM_PURPLE);
            Set(pet, "Owner", owner);
            var lane = Responder<LaneMinion>(game, 4);
            var turret = Responder<BaseTurret>(game, 5);
            Hit(victim, pet, 10);
            Assert.AreSame(pet, ((RecordingAI)lane.AIScript).Calls[0].Attacker);
            Assert.AreSame(owner, ((RecordingAI)turret.AIScript).Calls[0].Attacker);
        }

        [TestMethod]
        public void CallForHelpUsesResponderAttackRangeAndConfiguredHearingRadius()
        {
            var game = GameFixture();
            var victim = Unit<ObjAIBase>(game, 1);
            victim.Stats.AcquisitionRange.BaseValue = 10000; // Victim acquisition must not expand responders.
            var enemy = Unit<AttackableUnit>(game, 2, TeamId.TEAM_PURPLE);
            Set(enemy, "Position", new Vector2(600, 0));
            var responder = Responder<LaneMinion>(game, 3);
            responder.IsMelee = true;
            responder.Stats.Range.BaseValue = 125;
            var recorder = (RecordingAI)responder.AIScript;
            Hit(victim, enemy, 10);
            Assert.AreEqual(0, recorder.Calls.Count); // 125 + 420 < 600.
            responder.Stats.Range.BaseValue = 200;
            Hit(victim, enemy, 10);
            Assert.AreEqual(1, recorder.Calls.Count); // 200 + 420 > 600.
            Set(responder, "Position", new Vector2(800, 0));
            Set(enemy, "Position", new Vector2(800, 0));
            Hit(victim, enemy, 10);
            Assert.AreEqual(2, recorder.Calls.Count); // Hearing boundary included.
            Set(responder, "Position", new Vector2(800.1f, 0));
            Set(enemy, "Position", new Vector2(800.1f, 0));
            Hit(victim, enemy, 10);
            Assert.AreEqual(2, recorder.Calls.Count);
        }

        [TestMethod]
        public void MetadataAndAliveTeamRequirementsFilterRespondersIndividually()
        {
            var game = GameFixture();
            var victim = Unit<ObjAIBase>(game, 1);
            var enemy = Unit<AttackableUnit>(game, 2, TeamId.TEAM_PURPLE);
            var enabled = Responder<LaneMinion>(game, 3);
            var disabled = Responder<LaneMinion>(game, 4);
            disabled.AIScript.AIScriptMetaData.HandlesCallsForHelp = false;
            var dead = Responder<LaneMinion>(game, 5);
            Set(dead, "IsDead", true);
            var otherTeam = Responder<LaneMinion>(game, 6);
            Set(otherTeam, "Team", TeamId.TEAM_PURPLE);
            Hit(victim, enemy, 10);
            Assert.AreEqual(1, ((RecordingAI)enabled.AIScript).Calls.Count);
            Assert.AreEqual(0, ((RecordingAI)disabled.AIScript).Calls.Count);
            Assert.AreEqual(0, ((RecordingAI)dead.AIScript).Calls.Count);
            Assert.AreEqual(0, ((RecordingAI)otherTeam.AIScript).Calls.Count);
        }

        private static void HealFrom100(AttackableUnit target, AttackableUnit caster, float amount, float expected)
        {
            target.Stats.CurrentHealth = 100;
            target.TakeHeal(caster, amount);
            Assert.AreEqual(expected, target.Stats.CurrentHealth, .0001f);
        }
        private static DamageData Hit(AttackableUnit target, AttackableUnit source, float amount, DamageSource kind = DamageSource.DAMAGE_SOURCE_ATTACK) =>
            target.TakeDamage(source, amount, DamageType.DAMAGE_TYPE_TRUE, kind, false);
        private static Game GameFixture()
        {
            var game = new Game(0);
            Set(game, "ObjectManager", new LeagueSandbox.GameServer.ObjectManager(game));
            var config = (Config)FormatterServices.GetUninitializedObject(typeof(Config));
            Set(config, "IsDamageTextGlobal", true);
            Set(game, "Config", config);
            var packets = (PacketHandlerManager)FormatterServices.GetUninitializedObject(typeof(PacketHandlerManager));
            typeof(PacketHandlerManager).GetField("_peers", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(packets, Array.Empty<Peer>());
            Set(game, "PacketNotifier", new PacketNotifier(packets, null));
            return game;
        }
        private static T Responder<T>(Game game, uint id) where T : ObjAIBase
        {
            var unit = Unit<T>(game, id);
            unit.Stats.Range.BaseValue = 775;
            Set(unit, "AIScript", new RecordingAI());
            var objects = (Dictionary<uint, GameObject>)typeof(LeagueSandbox.GameServer.ObjectManager)
                .GetField("_objects", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(game.ObjectManager);
            objects.Add(id, unit);
            return unit;
        }
        private static T Unit<T>(Game game = null, uint id = 1, TeamId team = TeamId.TEAM_BLUE) where T : AttackableUnit
        {
            var unit = (T)FormatterServices.GetUninitializedObject(typeof(T));
            Set(unit, "Stats", new Stats());
            Set(unit, "CharData", new CharData());
            Set(unit, "NetId", id);
            Set(unit, "Team", team);
            Set(unit, "Position", Vector2.Zero);
            unit.Stats.HealthPoints.BaseValue = 1000;
            unit.Stats.CurrentHealth = 1000;
            typeof(AttackableUnit).GetField("_shields", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(unit, new List<DamageShield>());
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
        private sealed class EqualSource
        {
            public override bool Equals(object obj) => obj is EqualSource;
            public override int GetHashCode() => 0;
        }
        private sealed class RecordingAI : IAIScript
        {
            public AIScriptMetaData AIScriptMetaData { get; set; } = new AIScriptMetaData { HandlesCallsForHelp = true };
            public List<(AttackableUnit Attacker, AttackableUnit Victim)> Calls { get; } = new List<(AttackableUnit, AttackableUnit)>();
            public void OnCallForHelp(AttackableUnit attacker, AttackableUnit victim) => Calls.Add((attacker, victim));
        }
    }
}
