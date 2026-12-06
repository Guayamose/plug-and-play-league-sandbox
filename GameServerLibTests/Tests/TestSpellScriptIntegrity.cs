using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LeagueSandbox.GameServerTests.Tests
{
    [TestClass]
    [DoNotParallelize]
    public class TestSpellScriptIntegrity
    {
        [TestMethod]
        public void MissingScriptsAreNotAllDataDrivenOrFatal()
        {
            var profile = new SpellScriptIntegrityProfile("reference",
                new SpellScriptRequirement("Spells", "Ability", SpellScriptExpectation.Required),
                new SpellScriptRequirement("Spells", "VisualOnly", SpellScriptExpectation.DataDriven, "Core handles this visual-only spell."),
                new SpellScriptRequirement("Spells", "Unfinished", SpellScriptExpectation.KnownIncomplete, "Reference kit pending implementation."));
            var report = new SpellScriptIntegrityReport(profile);
            Assert.IsTrue(report.Record("Spells", "Ability", null, true).IsStrictFailure);
            Assert.IsFalse(report.Record("Spells", "VisualOnly", null, true).RequiresReview);
            var incomplete = report.Record("Spells", "Unfinished", null, true);
            Assert.IsTrue(incomplete.RequiresReview);
            Assert.IsFalse(incomplete.IsStrictFailure);
            var unknown = report.Record("Spells", "UnknownAbility", null, true);
            Assert.AreEqual(SpellScriptExpectation.Unspecified, unknown.Expectation);
            Assert.IsTrue(unknown.RequiresReview);
            Assert.IsFalse(unknown.IsStrictFailure);
            var attack = report.Record("Spells", "Attack", null, true, isAutoAttack: true);
            Assert.AreEqual(SpellScriptExpectation.DataDriven, attack.Expectation);
            Assert.IsFalse(attack.RequiresReview);
            Assert.ThrowsException<InvalidOperationException>(() => report.ValidateStrict());
        }

        [TestMethod]
        public void RequiredNamesOverrideAutoAttackInferenceAndDeduplicateInstances()
        {
            var report = new SpellScriptIntegrityReport(new SpellScriptIntegrityProfile("strict",
                new SpellScriptRequirement("Spells", "SpecialAttack", SpellScriptExpectation.Required)));
            report.Record("Spells", "SpecialAttack", null, true, isAutoAttack: true);
            report.Record("Spells", "SpecialAttack", null, true, isAutoAttack: true);
            Assert.AreEqual(1, report.Entries.Count);
            Assert.IsTrue(report.Entries[0].IsStrictFailure);
        }

        [TestMethod]
        public void WrongContractEmptyFallbackAndLegacyCallbackAreReported()
        {
            var report = new SpellScriptIntegrityReport(new SpellScriptIntegrityProfile("strict",
                new SpellScriptRequirement("Spells", "Legacy", SpellScriptExpectation.Required)));
            Assert.AreEqual(SpellScriptResolution.InvalidContract, report.Record("Spells", "WrongContract", typeof(string), true).Resolution);
            Assert.AreEqual(SpellScriptResolution.Missing, report.Record("Spells", "Empty", typeof(SpellScriptEmpty), true).Resolution);
            var legacy = report.Record("Spells", "Legacy", typeof(LegacySpell), true);
            Assert.AreEqual(SpellScriptResolution.Available, legacy.Resolution);
            Assert.IsTrue(legacy.HasLegacyApplyEffects);
            Assert.IsTrue(legacy.IsStrictFailure);
        }

        [TestMethod]
        public void RequiredContentCannotPassOnDefaultDataOrWithoutInspection()
        {
            var profile = new SpellScriptIntegrityProfile("strict",
                new SpellScriptRequirement("Spells", "Ability", SpellScriptExpectation.Required));
            var report = new SpellScriptIntegrityReport(profile);
            Assert.ThrowsException<InvalidOperationException>(() => report.ValidateStrict());
            Assert.IsTrue(report.Record("Spells", "Ability", typeof(ValidSpell), false).IsStrictFailure);
            Assert.ThrowsException<InvalidOperationException>(() => report.ValidateStrict());
            report.Record("Spells", "Ability", typeof(ValidSpell), true);
            report.ValidateStrict();
        }

        [TestMethod]
        public void DataDrivenExceptionsNeedContentAndReviewableReasons()
        {
            Assert.ThrowsException<ArgumentException>(() => new SpellScriptRequirement("Spells", "Ability", SpellScriptExpectation.DataDriven));
            var profile = new SpellScriptIntegrityProfile("data",
                new SpellScriptRequirement("Spells", "Visual", SpellScriptExpectation.DataDriven, "Core visual behavior."));
            var report = new SpellScriptIntegrityReport(profile);
            Assert.ThrowsException<InvalidOperationException>(() => report.ValidateStrict());
            Assert.IsTrue(report.Record("Spells", "Visual", null, false).IsStrictFailure);
        }

        [TestMethod]
        public void ResolvedScriptsRetainTheirAssemblyAndExecutionFailures()
        {
            var report = new SpellScriptIntegrityReport(new SpellScriptIntegrityProfile("strict",
                new SpellScriptRequirement("Spells", "Ability", SpellScriptExpectation.Required)));
            var entry = report.Record("Spells", "Ability", typeof(ValidSpell), true);
            Assert.AreEqual(typeof(ValidSpell).Assembly.FullName, entry.ResolvedAssembly);
            Assert.AreEqual(typeof(ValidSpell).Module.ModuleVersionId.ToString(), entry.ResolvedModuleVersionId);
            Assert.IsFalse(entry.IsStrictFailure);
            entry.RecordFailure(SpellScriptExecutionStage.Construction,
                new System.Reflection.TargetInvocationException(new InvalidOperationException("constructor failed")));
            entry.RecordFailure(SpellScriptExecutionStage.Activation, new ArgumentException("activation failed"));
            Assert.AreEqual("System.InvalidOperationException: constructor failed", entry.ConstructionError);
            Assert.AreEqual("System.ArgumentException: activation failed", entry.ActivationError);
            Assert.IsTrue(entry.HasExecutionFailure);
            Assert.IsTrue(entry.RequiresReview);
            Assert.IsTrue(entry.IsStrictFailure);
            Assert.IsTrue(report.Record("Spells", "Ability", typeof(ValidSpell), true).HasExecutionFailure);
            Assert.ThrowsException<InvalidOperationException>(() => report.ValidateStrict());
        }

        [TestMethod]
        public void ExistingContentAndMisspelledNamesUseTheCombatResolver()
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root != null && !Directory.Exists(Path.Combine(root.FullName, "Content", "LeagueSandbox-Scripts"))) root = root.Parent;
            Assert.IsNotNull(root, "The repository content directory must be available for this integration check.");
            var scripts = Path.Combine(root.FullName, "Content", "LeagueSandbox-Scripts", "Characters");
            var engine = new CSharpScriptEngine();
            Assert.AreEqual(CompilationStatus.Compiled, engine.Load(new List<string>
            {
                // A real, stable script fixture; champion kits are authored independently.
                Path.Combine(scripts, "Global", "BaseSpell.cs")
            }));
            var profile = new SpellScriptIntegrityProfile("content",
                new SpellScriptRequirement("Spells", "BaseSpell", SpellScriptExpectation.Required),
                new SpellScriptRequirement("MissingNamespace", "BaseSpell", SpellScriptExpectation.Required),
                new SpellScriptRequirement("Spells", "BaseSpel", SpellScriptExpectation.Required));
            var report = engine.AuditSpellScripts(profile, _ => true);
            Assert.AreEqual(SpellScriptResolution.Available, report.Entries.Single(e => e.Namespace == "Spells" && e.SpellName == "BaseSpell").Resolution);
            Assert.AreEqual(SpellScriptResolution.Missing, report.Entries.Single(e => e.Namespace == "MissingNamespace").Resolution);
            Assert.AreEqual(SpellScriptResolution.Missing, report.Entries.Single(e => e.SpellName == "BaseSpel").Resolution);
            Assert.ThrowsException<InvalidOperationException>(() => report.ValidateStrict());
        }

        public class ValidSpell : ISpellScript
        {
            public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata();
        }

        public class LegacySpell : ValidSpell
        {
            public void ApplyEffects() { }
        }
    }
}
