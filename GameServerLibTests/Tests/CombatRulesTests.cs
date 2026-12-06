using System;
using System.Collections.Generic;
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
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LeagueSandbox.GameServerTests.Tests
{
    [TestClass]
    [DoNotParallelize]
    public class CombatRulesTests
    {
        [DataTestMethod]
        [DataRow(100, 50f)]
        [DataRow(0, 100f)]
        [DataRow(-50, 133.333333f)]
        [DataRow(-100, 150f)]
        [DataRow(-200, 166.666667f)]
        public void ResistanceFixturesApplyToPhysicalAndMagicalButNotTrue(int resistance, float expected)
        {
            var attacker = Unit<AttackableUnit>();
            foreach (var type in new[] { DamageType.DAMAGE_TYPE_PHYSICAL, DamageType.DAMAGE_TYPE_MAGICAL, DamageType.DAMAGE_TYPE_TRUE })
            {
                var target = Unit<AttackableUnit>();
                target.Stats.Armor.BaseValue = resistance;
                target.Stats.MagicResist.BaseValue = resistance;
                var damage = target.TakeDamage(attacker, 100, type, DamageSource.DAMAGE_SOURCE_ATTACK, false);
                var amount = type == DamageType.DAMAGE_TYPE_TRUE ? 100 : expected;
                Assert.AreEqual(amount, damage.PostMitigationDamage, 0.0001f);
                Assert.AreEqual(1000 - amount, target.Stats.CurrentHealth, 0.0001f);
            }
        }

        [TestMethod]
        public void ZeroAndNegativeDamageCannotHealEitherParticipant()
        {
            var attacker = Unit<AttackableUnit>();
            attacker.Stats.CurrentHealth = 500;
            attacker.Stats.LifeSteal.BaseValue = 0.5f;
            var target = Unit<AttackableUnit>();
            target.Stats.CurrentHealth = 700;
            foreach (var raw in new[] { 0f, -100f })
            {
                var data = target.TakeDamage(attacker, raw, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_ATTACK, false);
                Assert.AreEqual(0f, data.PostMitigationDamage);
                Assert.AreEqual(700f, target.Stats.CurrentHealth);
                Assert.AreEqual(500f, attacker.Stats.CurrentHealth);
            }
        }

        [TestMethod]
        public void PercentagePenetrationPrecedesFlatAndNeverCreatesNegativeResistance()
        {
            var attacker = Unit<AttackableUnit>();
            var target = Unit<AttackableUnit>();
            target.Stats.Armor.BaseValue = 200;
            target.Stats.MagicResist.BaseValue = 200;
            attacker.Stats.ArmorPenetration.PercentBonus = 0.4f;
            attacker.Stats.MagicPenetration.PercentBonus = 0.4f;
            attacker.Stats.ArmorPenetration.FlatBonus = 53;
            attacker.Stats.MagicPenetration.FlatBonus = 53;
            foreach (var type in new[] { DamageType.DAMAGE_TYPE_PHYSICAL, DamageType.DAMAGE_TYPE_MAGICAL })
                Assert.AreEqual(59.88024f, target.Stats.GetPostMitigationDamage(100, type, attacker), 0.0001f);
            attacker.Stats.ArmorPenetration.FlatBonus = 1000;
            Assert.AreEqual(100f, target.Stats.GetPostMitigationDamage(100, DamageType.DAMAGE_TYPE_PHYSICAL, attacker));
            target.Stats.Armor.BaseValue = -100;
            Assert.AreEqual(150f, target.Stats.GetPostMitigationDamage(100, DamageType.DAMAGE_TYPE_PHYSICAL, attacker));
            Assert.AreEqual(100f, target.Stats.GetPostMitigationDamage(100, DamageType.DAMAGE_TYPE_TRUE, attacker));
        }

        [TestMethod]
        public void DariusApprehendPercentageOnlyPenetrationDoesNotBenefitAnotherAttacker()
        {
            var darius = Unit<AttackableUnit>();
            var teammate = Unit<AttackableUnit>();
            var target = Unit<AttackableUnit>();
            target.Stats.Armor.BaseValue = 100;
            // Rank five Apprehend's 25% penetration, from Riot 4.20.1 data.
            darius.Stats.ArmorPenetration.PercentBonus = 0.25f;
            Assert.AreEqual(57.142857f, target.Stats.GetPostMitigationDamage(100, DamageType.DAMAGE_TYPE_PHYSICAL, darius), 0.0001f);
            Assert.AreEqual(50f, target.Stats.GetPostMitigationDamage(100, DamageType.DAMAGE_TYPE_PHYSICAL, teammate));
            Assert.AreEqual(100f, target.Stats.Armor.Total);
        }

        [TestMethod]
        public void DamageModifiersExecuteInOrderAndApplyToActualHealthAndLifesteal()
        {
            var attacker = Unit<AttackableUnit>();
            var target = Unit<AttackableUnit>();
            target.Stats.Armor.BaseValue = 100;
            attacker.Stats.CurrentHealth = 500;
            attacker.Stats.LifeSteal.BaseValue = 0.2f;
            var order = new List<string>();
            ApiEventManager.OnPreDealDamage.AddListener(this, attacker, d => { order.Add("deal"); d.Damage *= 2; });
            ApiEventManager.OnPreTakeDamage.AddListener(this, target, d => { order.Add("take"); d.PostMitigationDamage -= 20; });
            ApiEventManager.OnTakeDamage.AddListener(this, target, d =>
            {
                order.Add("applied");
                Assert.AreEqual(920f, target.Stats.CurrentHealth);
                Assert.AreEqual(80f, d.HealthDamage);
            });
            try
            {
                var data = target.TakeDamage(attacker, 100, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_ATTACK, false);
                CollectionAssert.AreEqual(new[] { "deal", "take", "applied" }, order);
                Assert.AreEqual(80f, data.PostMitigationDamage);
                Assert.AreEqual(516f, attacker.Stats.CurrentHealth);
            }
            finally { ApiEventManager.RemoveAllListenersForOwner(this); }
        }

        [TestMethod]
        public void NegativePostMitigationModifierCannotIncreaseTargetHealth()
        {
            var attacker = Unit<AttackableUnit>();
            var target = Unit<AttackableUnit>();
            target.Stats.CurrentHealth = 700;
            ApiEventManager.OnPreTakeDamage.AddListener(this, target, d => d.PostMitigationDamage = -50);
            try
            {
                var data = target.TakeDamage(attacker, 100, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
                Assert.AreEqual(0f, data.PostMitigationDamage);
                Assert.AreEqual(700f, target.Stats.CurrentHealth);
            }
            finally { ApiEventManager.RemoveAllListenersForOwner(this); }
        }

        [TestMethod]
        public void ShieldConsumesMitigatedDamageThenHealthAndStillAllowsLifesteal()
        {
            var attacker = Unit<AttackableUnit>();
            attacker.Stats.CurrentHealth = 500;
            attacker.Stats.LifeSteal.BaseValue = 0.2f;
            var target = Unit<AttackableUnit>();
            target.Stats.Armor.BaseValue = 100;
            var shield = target.AddShield(60, 5);
            var first = target.TakeDamage(attacker, 100, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_ATTACK, false);
            Assert.AreEqual(50f, first.PostMitigationDamage);
            Assert.AreEqual(50f, first.AbsorbedDamage);
            Assert.AreEqual(0f, first.HealthDamage);
            Assert.AreEqual(10f, shield.RemainingAmount);
            Assert.AreEqual(1000f, target.Stats.CurrentHealth);
            Assert.AreEqual(510f, attacker.Stats.CurrentHealth);
            var second = target.TakeDamage(attacker, 100, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_ATTACK, false);
            Assert.AreEqual(10f, second.AbsorbedDamage);
            Assert.AreEqual(40f, second.HealthDamage);
            Assert.AreEqual(960f, target.Stats.CurrentHealth);
            Assert.AreEqual(0, target.Shields.Count);
            Assert.AreEqual(520f, attacker.Stats.CurrentHealth);
        }

        [TestMethod]
        public void TypedShieldsIgnoreOtherDamageAndUniversalAbsorbsTrueDamage()
        {
            var target = Unit<AttackableUnit>();
            var attacker = Unit<AttackableUnit>();
            target.AddShield(60, 5, ShieldType.Physical);
            target.AddShield(60, 5, ShieldType.Magical);
            var universal = target.AddShield(20, 5);
            var trueDamage = target.TakeDamage(attacker, 30, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
            Assert.AreEqual(20f, trueDamage.AbsorbedDamage);
            Assert.AreEqual(10f, trueDamage.HealthDamage);
            Assert.AreEqual(60f, target.GetShieldAmount(ShieldType.Physical));
            Assert.AreEqual(60f, target.GetShieldAmount(ShieldType.Magical));
            Assert.IsFalse(target.RemoveShield(universal));
            target.TakeDamage(attacker, 30, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
            Assert.AreEqual(30f, target.GetShieldAmount(ShieldType.Magical));
            Assert.AreEqual(60f, target.GetShieldAmount(ShieldType.Physical));
        }

        [TestMethod]
        public void ShieldsExpireAtSimulatedDeadlineAndCanBeIndividuallyRemoved()
        {
            var target = Unit<AttackableUnit>();
            var first = target.AddShield(40, 1);
            var second = target.AddShield(70, 2);
            target.Update(500);
            Assert.AreEqual(110f, target.GetShieldAmount());
            target.Update(500);
            Assert.AreEqual(70f, target.GetShieldAmount());
            Assert.IsFalse(target.RemoveShield(first));
            Assert.IsTrue(target.RemoveShield(second));
            Assert.AreEqual(0, target.Shields.Count);
        }

        [TestMethod]
        public void InvulnerabilityProtectsHealthAndShieldsAndDoesNotGrantVamp()
        {
            var target = Unit<AttackableUnit>();
            var attacker = Unit<AttackableUnit>();
            attacker.Stats.CurrentHealth = 500;
            attacker.Stats.LifeSteal.BaseValue = 1;
            target.AddShield(50, 3);
            target.SetStatus(StatusFlags.Invulnerable, true);
            var damage = target.TakeDamage(attacker, 100, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_ATTACK, false);
            Assert.AreEqual(1000f, target.Stats.CurrentHealth);
            Assert.AreEqual(50f, target.GetShieldAmount());
            Assert.AreEqual(500f, attacker.Stats.CurrentHealth);
            Assert.AreEqual(0f, damage.PostMitigationDamage);
            target.SetStatus(StatusFlags.Invulnerable, false);
            target.SetStatus(StatusFlags.PhysicalImmune | StatusFlags.MagicImmune, true);
            Assert.IsFalse(target.CanTakeDamage(DamageType.DAMAGE_TYPE_PHYSICAL));
            Assert.IsFalse(target.CanTakeDamage(DamageType.DAMAGE_TYPE_MAGICAL));
            Assert.IsTrue(target.CanTakeDamage(DamageType.DAMAGE_TYPE_TRUE));
        }

        [TestMethod]
        public void HealingCapsAtMaximumAndCannotDamageOrReviveADeadUnit()
        {
            var unit = Unit<AttackableUnit>();
            unit.Stats.CurrentHealth = 950;
            unit.TakeHeal(unit, 100);
            Assert.AreEqual(1000f, unit.Stats.CurrentHealth);
            unit.TakeHeal(unit, -100);
            Assert.AreEqual(1000f, unit.Stats.CurrentHealth);
            unit.Stats.CurrentHealth = 0;
            Set(unit, "IsDead", true);
            unit.TakeHeal(unit, 100);
            Assert.AreEqual(0f, unit.Stats.CurrentHealth);
        }

        [TestMethod]
        public void HealingReductionAppliesToHealVampAndRegenerationWithoutStackingSources()
        {
            var unit = Unit<AttackableUnit>();
            unit.Stats.CurrentHealth = 500;
            unit.Stats.HealthRegeneration.BaseValue = 10;
            var first = new StatsModifier { HealingReductionPercent = 0.5f };
            var second = new StatsModifier { HealingReductionPercent = 0.5f };
            unit.AddStatModifier(first);
            unit.AddStatModifier(second);
            unit.TakeHeal(unit, 100);
            Assert.AreEqual(550f, unit.Stats.CurrentHealth);
            unit.Update(1000);
            Assert.AreEqual(555f, unit.Stats.CurrentHealth);
            unit.RemoveStatModifier(first);
            unit.TakeHeal(unit, 100);
            Assert.AreEqual(605f, unit.Stats.CurrentHealth);
            unit.Stats.LifeSteal.BaseValue = 0.2f;
            Unit<AttackableUnit>().TakeDamage(unit, 100, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_ATTACK, false);
            Assert.AreEqual(615f, unit.Stats.CurrentHealth);
            unit.RemoveStatModifier(second);
            unit.TakeHeal(unit, 100);
            Assert.AreEqual(715f, unit.Stats.CurrentHealth);
        }

        [TestMethod]
        public void LifestealImmunityAndSpellVampSourceRatiosAreRespected()
        {
            var attacker = Unit<AttackableUnit>();
            var target = Unit<AttackableUnit>();
            attacker.Stats.CurrentHealth = 500;
            attacker.Stats.LifeSteal.BaseValue = 0.5f;
            attacker.Stats.SpellVamp.BaseValue = 0.3f;
            target.Stats.IsLifestealImmune = true;
            target.TakeDamage(attacker, 100, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_ATTACK, false);
            Assert.AreEqual(500f, attacker.Stats.CurrentHealth);
            target.Stats.IsLifestealImmune = false;
            target.TakeDamage(attacker, 100, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
            Assert.AreEqual(530f, attacker.Stats.CurrentHealth);
            target.TakeDamage(attacker, 100, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
            Assert.AreEqual(540.02f, attacker.Stats.CurrentHealth, 0.0001f);
        }

        [TestMethod]
        public void LargeStatTickDoesNotRegenerateTheSameTimeTwice()
        {
            var large = Unit<AttackableUnit>();
            var small = Unit<AttackableUnit>();
            foreach (var unit in new[] { large, small })
            {
                unit.Stats.CurrentHealth = 500;
                unit.Stats.HealthRegeneration.BaseValue = 10;
            }
            large.Update(1000);
            small.Update(500);
            small.Update(500);
            Assert.AreEqual(510f, large.Stats.CurrentHealth);
            Assert.AreEqual(small.Stats.CurrentHealth, large.Stats.CurrentHealth);
        }

        [TestMethod]
        public void RemovingGrowthModifierDoesNotLeavePermanentAttackDamageGrowth()
        {
            var stats = new Stats();
            stats.AttackDamagePerLevel.BaseValue = 3;
            var modifier = new StatsModifier();
            modifier.AttackDamagePerLevel.FlatBonus = 2;
            stats.AddModifier(modifier);
            stats.RemoveModifier(modifier);
            Assert.AreEqual(3f, stats.AttackDamagePerLevel.Total);
            stats.LevelUp();
            Assert.AreEqual(2.16f, stats.AttackDamage.Total, 0.0001f);
        }

        [TestMethod]
        public void WeakerSlowCannotSpeedUpAUnitAlreadyAffectedByStrongerSlow()
        {
            var stats = new Stats();
            stats.MoveSpeed.BaseValue = 350;
            var strong = new StatsModifier();
            var weak = new StatsModifier();
            strong.MoveSpeed.PercentBonus = -0.5f;
            weak.MoveSpeed.PercentBonus = -0.2f;
            stats.AddModifier(strong);
            var strongSpeed = stats.GetTrueMoveSpeed();
            stats.AddModifier(weak);
            Assert.AreEqual(strongSpeed, stats.GetTrueMoveSpeed());
            stats.RemoveModifier(strong);
            Assert.IsTrue(stats.GetTrueMoveSpeed() > strongSpeed);
            stats.RemoveModifier(weak);
            Assert.AreEqual(350f, stats.GetTrueMoveSpeed());
        }

        [TestMethod]
        public void CriticalAttackUsesCapturedResultInsteadOfNextAttackState()
        {
            var attacker = Unit<ObjAIBase>();
            var target = Unit<AttackableUnit>();
            attacker.Stats.AttackDamage.BaseValue = 100;
            attacker.Stats.CriticalDamage.BaseValue = 2;
            Set(attacker, "IsNextAutoCrit", false);
            attacker.AutoAttackHit(target, true);
            Assert.AreEqual(800f, target.Stats.CurrentHealth);
            Set(attacker, "IsNextAutoCrit", true);
            attacker.AutoAttackHit(target, false);
            Assert.AreEqual(700f, target.Stats.CurrentHealth);
        }

        [TestMethod]
        public void MissileCapturesCriticalResultAndPublishesAttackMissileEventAfterOriginIsReused()
        {
            var attacker = Unit<ObjAIBase>();
            var target = Unit<AttackableUnit>();
            var spell = (Spell)FormatterServices.GetUninitializedObject(typeof(Spell));
            var cast = new CastInfo { Owner = attacker, IsAutoAttack = true, Targets = new List<CastTarget> { new CastTarget(target, HitResult.HIT_Critical) } };
            Set(spell, "SpellData", new SpellData());
            Set(spell, "CastInfo", cast);
            var missile = new SpellMissile(new Game(1), 1, spell, cast, 1000);
            cast.Targets[0] = new CastTarget(target, HitResult.HIT_Normal);
            cast.IsAutoAttack = false;
            Assert.IsTrue(missile.IsCriticalAttack);
            Assert.IsTrue(missile.IsAutoAttack);
            var missileHits = 0;
            var spellHits = 0;
            ApiEventManager.OnSpellMissileHit.AddListener(this, missile, (m, u) => missileHits++);
            ApiEventManager.OnSpellHit.AddListener(this, spell, (s, u, m, area) => spellHits++);
            try
            {
                spell.ApplyEffects(target, missile);
                Assert.AreEqual(1, missileHits);
                Assert.AreEqual(0, spellHits);
            }
            finally { ApiEventManager.RemoveAllListenersForOwner(this); }
        }

        [TestMethod]
        public void BooleanDamageOverloadPreservesSourceScriptForDerivedDamageHistory()
        {
            var target = (CapturingUnit)FormatterServices.GetUninitializedObject(typeof(CapturingUnit));
            var sourceUnit = Unit<AttackableUnit>();
            var source = BuffFor(sourceUnit, new ProbeBuffScript(), 1);
            target.TakeDamage(new DamageData(), true, source);
            Assert.AreSame(source, target.Source);
            Assert.AreEqual(DamageResultType.RESULT_CRITICAL, target.Result);
        }

        [TestMethod]
        public void MissileConstructorAcceptsLocationCastWithoutUnitTargets()
        {
            var attacker = Unit<ObjAIBase>();
            var spell = (Spell)FormatterServices.GetUninitializedObject(typeof(Spell));
            var cast = new CastInfo { Owner = attacker, Targets = new List<CastTarget>() };
            Set(spell, "SpellData", new SpellData());
            Set(spell, "CastInfo", cast);
            var missile = new SpellMissile(new Game(1), 1, spell, cast, 1000);
            Assert.IsNull(missile.TargetUnit);
            Assert.IsFalse(missile.IsCriticalAttack);
        }

        [TestMethod]
        public void HomingMissileWithLostTargetIsNotCreated()
        {
            var spell = (Spell)FormatterServices.GetUninitializedObject(typeof(Spell));
            Set(spell, "CastInfo", new CastInfo { MissileNetID = 17, Targets = new List<CastTarget>() });
            Assert.IsNull(spell.CreateSpellMissile(new MissileParameters { Type = MissileType.Target }));

            var dead = Unit<AttackableUnit>();
            Set(dead, "IsDead", true);
            spell.CastInfo.Targets.Add(new CastTarget(dead, HitResult.HIT_Normal));
            Assert.IsNull(spell.CreateSpellMissile(new MissileParameters { Type = MissileType.Target }));
        }

        [TestMethod]
        public void BlindAttackDoesNotFireOnHitOrDealDamage()
        {
            var attacker = Unit<ObjAIBase>();
            var target = Unit<AttackableUnit>();
            var blind = BuffFor(attacker, new ProbeBuffScript(), 1, BuffType.BLIND);
            attacker.AddBuff(blind);
            var hits = 0;
            ApiEventManager.OnHitUnit.AddListener(this, attacker, d => hits++);
            try
            {
                attacker.AutoAttackHit(target, false);
                Assert.AreEqual(0, hits);
                Assert.AreEqual(1000f, target.Stats.CurrentHealth);
            }
            finally { ApiEventManager.RemoveAllListenersForOwner(this); }
        }

        [TestMethod]
        public void RootAllowsAttacksWhileStunDisarmAndDeathPreventThem()
        {
            var unit = Unit<ObjAIBase>();
            unit.SetStatus(StatusFlags.Rooted, true);
            Assert.IsTrue(unit.CanAttack());
            Assert.IsFalse(unit.CanMove());
            foreach (var flag in new[] { StatusFlags.Stunned, StatusFlags.Suppressed, StatusFlags.Disarmed, StatusFlags.Feared })
            {
                unit.SetStatus(flag, true);
                Assert.IsFalse(unit.CanAttack(), flag.ToString());
                unit.SetStatus(flag, false);
            }
            Set(unit, "IsDead", true);
            Assert.IsFalse(unit.CanAttack());
        }

        [TestMethod]
        public void FiniteBuffRestoresStatsAndStatusOnExactExpirationTick()
        {
            var unit = Unit<AttackableUnit>();
            var script = new ProbeBuffScript();
            script.StatsModifier.Armor.FlatBonus = 30;
            var buff = BuffFor(unit, script, 1);
            buff.SetStatusEffect(StatusFlags.Stunned, true);
            unit.AddBuff(buff);
            unit.Update(500);
            Assert.IsTrue(unit.Status.HasFlag(StatusFlags.Stunned));
            Assert.AreEqual(30f, unit.Stats.Armor.Total);
            unit.Update(500);
            Assert.IsFalse(unit.Status.HasFlag(StatusFlags.Stunned));
            Assert.AreEqual(0f, unit.Stats.Armor.Total);
            Assert.IsFalse(unit.HasBuff(buff));
            Assert.AreEqual(1, script.Deactivations);
            unit.Update(500);
            Assert.AreEqual(1, script.Deactivations);
        }

        [TestMethod]
        public void InfiniteBuffStillTicksUntilExplicitRemovalAndRemovalIsIdempotent()
        {
            var unit = Unit<AttackableUnit>();
            var script = new ProbeBuffScript();
            var buff = BuffFor(unit, script, 1, infinite: true);
            unit.AddBuff(buff);
            unit.Update(2000);
            Assert.AreEqual(1, script.Updates);
            Assert.IsFalse(buff.Elapsed());
            buff.DeactivateBuff();
            buff.DeactivateBuff();
            unit.Update(100);
            Assert.AreEqual(1, script.Deactivations);
            Assert.AreEqual(1, script.Updates);
            Assert.IsFalse(unit.HasBuff(buff));
        }

        [TestMethod]
        public void ZeroDurationBuffDoesNotBecomePermanent()
        {
            var unit = Unit<AttackableUnit>();
            var script = new ProbeBuffScript();
            var buff = BuffFor(unit, script, 0);
            unit.AddBuff(buff);
            unit.Update(10);
            Assert.IsTrue(buff.Elapsed());
            Assert.IsFalse(unit.HasBuff(buff));
            Assert.AreEqual(1, script.Deactivations);
        }

        [TestMethod]
        public void RejectedBuffReleasesItsAllocatedSlot()
        {
            var unit = Unit<AttackableUnit>();
            ApiEventManager.OnAllowAddBuff.AddListener(this, unit, (target, source, buff) => false);
            try
            {
                var first = BuffFor(unit, new ProbeBuffScript(), 1);
                Assert.IsFalse(unit.AddBuff(first));
                var second = BuffFor(unit, new ProbeBuffScript(), 1);
                Assert.AreEqual(first.Slot, second.Slot);
                Assert.IsFalse(unit.AddBuff(second));
                Assert.AreEqual(0, unit.GetBuffsCount());
            }
            finally { ApiEventManager.RemoveAllListenersForOwner(this); }
        }

        [TestMethod]
        public void ExhaustedBuffSlotsFailInsteadOfWrappingTheByteIndex()
        {
            var unit = Unit<AttackableUnit>();
            Buff last = null;
            for (var i = 0; i < 255; i++) last = BuffFor(unit, new ProbeBuffScript(), 1);
            Assert.AreEqual((byte)255, last.Slot);
            Assert.ThrowsException<Exception>(() => BuffFor(unit, new ProbeBuffScript(), 1));
        }

        [TestMethod]
        public void RenewedBuffExpiresFromRefreshWithoutReapplyingStats()
        {
            var unit = Unit<AttackableUnit>();
            var script = new ProbeBuffScript();
            script.StatsModifier.Armor.FlatBonus = 30;
            var first = BuffFor(unit, script, 1);
            unit.AddBuff(first);
            unit.Update(500);
            var renewal = BuffFor(unit, new ProbeBuffScript(), 1);
            unit.AddBuff(renewal);
            unit.Update(500);
            Assert.IsTrue(unit.HasBuff(first));
            Assert.AreEqual(30f, unit.Stats.Armor.Total);
            unit.Update(500);
            Assert.IsFalse(unit.HasBuff(first));
            Assert.AreEqual(0f, unit.Stats.Armor.Total);
        }

        [DataTestMethod]
        [DataRow(BuffType.STUN, 1.4f)]
        [DataRow(BuffType.SLOW, 1.4f)]
        [DataRow(BuffType.SILENCE, 1.4f)]
        [DataRow(BuffType.SUPPRESSION, 2f)]
        [DataRow(BuffType.KNOCKUP, 2f)]
        [DataRow(BuffType.KNOCKBACK, 2f)]
        public void TenacityIsCapturedOnApplicationAndDoesNotShortenDisplacementsOrSuppression(BuffType type, float expected)
        {
            var unit = Unit<AttackableUnit>();
            unit.Stats.Tenacity.FlatBonus = 0.3f;
            var buff = BuffFor(unit, new ProbeBuffScript(), 2, type);
            unit.AddBuff(buff);
            Assert.AreEqual(expected, buff.Duration, 0.0001f);
            unit.Stats.Tenacity.FlatBonus = 0;
            Assert.AreEqual(expected, buff.Duration, 0.0001f);
        }

        [TestMethod]
        public void RefreshUsesNewDurationAndCurrentTenacity()
        {
            var unit = Unit<AttackableUnit>();
            var first = BuffFor(unit, new ProbeBuffScript(), 2, BuffType.STUN);
            unit.AddBuff(first);
            unit.Update(1000);
            unit.Stats.Tenacity.FlatBonus = 0.3f;
            unit.AddBuff(BuffFor(unit, new ProbeBuffScript(), 3, BuffType.STUN));
            Assert.AreEqual(2.1f, first.Duration, 0.0001f);
            Assert.AreEqual(0f, first.TimeElapsed);
        }

        [TestMethod]
        public void KnockupHasVerticalArcWithoutGroundMovementAndIgnoresTenacity()
        {
            var unit = Unit<AttackableUnit>();
            unit.Stats.Tenacity.FlatBonus = 0.9f;
            var position = unit.Position;
            Assert.IsTrue(unit.ApplyKnockup(1));
            Assert.IsTrue(unit.IsAirborne);
            Assert.IsFalse(unit.Status.HasFlag(StatusFlags.CanAttack));
            Assert.IsFalse(unit.Status.HasFlag(StatusFlags.CanCast));
            Assert.IsFalse(unit.Status.HasFlag(StatusFlags.CanMove));
            Assert.IsFalse(unit.Status.HasFlag(StatusFlags.Stunned));
            unit.Update(500);
            Assert.AreEqual(300f, unit.AirborneHeight);
            Assert.AreEqual(position, unit.Position);
            Assert.IsTrue(unit.IsAirborne);
            unit.Update(500);
            Assert.IsFalse(unit.IsAirborne);
            Assert.AreEqual(0f, unit.AirborneHeight);
            Assert.IsTrue(unit.Status.HasFlag(StatusFlags.CanAttack));
            Assert.IsTrue(unit.Status.HasFlag(StatusFlags.CanCast));
            Assert.IsTrue(unit.Status.HasFlag(StatusFlags.CanMove));
        }

        [TestMethod]
        public void OverlappingKnockupsKeepControlUntilTheLastExpires()
        {
            var unit = Unit<AttackableUnit>();
            unit.ApplyKnockup(1);
            unit.Update(500);
            unit.ApplyKnockup(1);
            unit.Update(500);
            Assert.IsTrue(unit.IsAirborne);
            Assert.IsFalse(unit.Status.HasFlag(StatusFlags.CanMove));
            unit.Update(500);
            Assert.IsFalse(unit.IsAirborne);
        }

        [TestMethod]
        public void DisplacementImmunityAndFullImmunityRemainIndependentAndScoped()
        {
            var unit = Unit<AttackableUnit>();
            var displacement = unit.BeginCrowdControlImmunity(CrowdControlImmunityType.Displacement);
            Assert.IsFalse(unit.ApplyKnockup(1));
            Assert.IsTrue(unit.AddBuff(BuffFor(unit, new ProbeBuffScript(), 2, BuffType.STUN)));
            var all = unit.BeginCrowdControlImmunity(CrowdControlImmunityType.All);
            Assert.IsFalse(unit.AddBuff(BuffFor(unit, new ProbeBuffScript(), 2, BuffType.SLOW)));
            all.Dispose();
            all.Dispose();
            Assert.IsFalse(unit.ApplyKnockup(1));
            Assert.IsFalse(unit.IsCrowdControlImmune(BuffType.STUN));
            displacement.Dispose();
            Assert.IsTrue(unit.ApplyKnockup(1));
        }

        // Fixture isolates content, networking and AI while exercising production
        // TakeDamage, Update, AddBuff, stat modifiers and attack-hit event routes.
        private static T Unit<T>() where T : AttackableUnit
        {
            var unit = (T)FormatterServices.GetUninitializedObject(typeof(T));
            Set(unit, "Stats", new Stats());
            Set(unit, "CharData", new CharData());
            Set(unit, "Team", TeamId.TEAM_BLUE);
            Set(unit, "BuffSlots", new Buff[256]);
            Set(unit, "ParentBuffs", new Dictionary<string, Buff>());
            Set(unit, "BuffList", new List<Buff>());
            foreach (var name in new[] { "_shields", "_crowdControlImmunities", "_airborneMovements" })
            {
                var field = typeof(AttackableUnit).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
                field.SetValue(unit, Activator.CreateInstance(field.FieldType));
            }
            unit.Stats.HealthPoints.BaseValue = 1000;
            unit.Stats.CurrentHealth = 1000;
            Set(unit, "Replication", new EmptyReplication(unit));
            unit.SetStatus(StatusFlags.CanAttack | StatusFlags.CanCast | StatusFlags.CanMove | StatusFlags.CanMoveEver, true);
            return unit;
        }

        private static Buff BuffFor(AttackableUnit unit, ProbeBuffScript script, float duration, BuffType type = BuffType.INTERNAL, bool infinite = false)
        {
            var buff = new Buff(null, "CombatFixture", duration, 1, null, unit, null, infinite);
            Set(buff, "BuffScript", script);
            Set(buff, "BuffAddType", script.BuffMetaData.BuffAddType);
            Set(buff, "BuffType", type);
            Set(buff, "IsHidden", true);
            return buff;
        }

        private static void Set(object target, string name, object value)
        {
            var type = target.GetType();
            while (type != null)
            {
                var property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (property != null)
                {
                    var setter = property.GetSetMethod(true);
                    if (setter != null) { setter.Invoke(target, new[] { value }); return; }
                    type.GetField("<" + name + ">k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
                    return;
                }
                type = type.BaseType;
            }
            throw new InvalidOperationException(name);
        }

        private sealed class EmptyReplication : Replication
        {
            public EmptyReplication(AttackableUnit owner) : base(owner) { }
            public override void Update() { }
        }

        private sealed class CapturingUnit : AttackableUnit
        {
            public IEventSource Source;
            public DamageResultType Result;
            public CapturingUnit() : base(null, "") { }
            public override void TakeDamage(DamageData data, DamageResultType result, IEventSource sourceScript = null)
            {
                Source = sourceScript;
                Result = result;
            }
        }

        private sealed class ProbeBuffScript : IBuffGameScript
        {
            public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { IsHidden = true };
            public StatsModifier StatsModifier { get; } = new StatsModifier();
            public int Updates { get; private set; }
            public int Deactivations { get; private set; }
            public void OnActivate(AttackableUnit unit, Buff buff, Spell spell) => unit.AddStatModifier(StatsModifier);
            public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell) => Deactivations++;
            public void OnUpdate(float diff) => Updates++;
        }
    }
}
