using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.Content;
using LeagueSandbox.GameServer.Scripting.CSharp;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;

namespace LeagueSandbox.GameServerTests.Tests
{
    [TestClass]
    [DoNotParallelize]
    public class ScriptLoadingSafetyTests
    {
        private string _parent;
        private string _directory;

        [TestInitialize]
        public void CreateFiles()
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root != null && !Directory.Exists(Path.Combine(root.FullName, "Content", "LeagueSandbox-Scripts"))) root = root.Parent;
            Assert.IsNotNull(root);
            _parent = Path.GetFullPath(Path.Combine(root.FullName, "work", "script-loading-tests"));
            _directory = Path.Combine(_parent, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
        }

        [TestCleanup]
        public void RemoveFiles()
        {
            if (_directory == null || !Directory.Exists(_directory)) return;
            var resolved = Path.GetFullPath(_directory);
            Assert.IsTrue(resolved.StartsWith(_parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
            Directory.Delete(resolved, true);
        }

        private string Write(string relative, string code)
        {
            var path = Path.Combine(_directory, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, code);
            return path;
        }

        private static string Script(string name, int value)
            => "namespace Fixture { public class " + name + " { public static int Read() => " + value + "; } }";

        private static string Spell(string name)
            => "using GameServerCore.Scripting.CSharp; using LeagueSandbox.GameServer.Scripting.CSharp; "
                + "namespace Spells { public class " + name + " : ISpellScript { "
                + "public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata(); } }";

        [TestMethod]
        public void TwoAssembliesShareOneResolverWithExplicitPackagePrecedenceAndReloadRemoval()
        {
            var first = Write("first.cs", Script("Shared", 1) + Script("FirstOnly", 10));
            var second = Write("second.cs", Script("Shared", 2) + Script("SecondOnly", 20));
            var engine = new CSharpScriptEngine();
            Assert.AreEqual(CompilationStatus.Compiled, engine.Load(new List<string> { first }, false, "root"));
            var firstAssembly = engine.FindScriptType("Fixture", "Shared").Assembly;
            Assert.AreEqual(CompilationStatus.Compiled, engine.Load(new List<string> { second }, false, "dependency"));
            Assert.AreEqual(ScriptTypePrecedence.FirstLoadedPackageWins, engine.TypePrecedence);
            Assert.AreEqual(1, engine.GetStaticMethod<Func<int>>("Fixture", "Shared", "Read")());
            Assert.AreEqual("root", engine.FindScriptSource("Fixture", "Shared"));
            Assert.AreNotEqual(firstAssembly.FullName, engine.FindScriptType("Fixture", "SecondOnly").Assembly.FullName);
            Assert.AreEqual(engine.FindScriptType("Fixture", "Shared"), CSharpScriptEngine.FindStaticScriptType("Fixture", "Shared"));
            Assert.AreEqual(engine.FindScriptType("Fixture", "SecondOnly"), CSharpScriptEngine.CreateObjectStatic<object>("Fixture", "SecondOnly").GetType());
            Assert.AreEqual(engine.CreateObject<object>("Fixture", "SecondOnly").GetType(), CSharpScriptEngine.FindStaticScriptType("Fixture", "SecondOnly"));

            File.WriteAllText(first, Script("FirstOnly", 30));
            Assert.AreEqual(CompilationStatus.Compiled, engine.Load(new List<string> { first }, false, "root"));
            Assert.AreEqual(2, engine.GetStaticMethod<Func<int>>("Fixture", "Shared", "Read")());
            Assert.AreEqual(30, engine.GetStaticMethod<Func<int>>("Fixture", "FirstOnly", "Read")());
            Assert.AreEqual("dependency", engine.FindScriptSource("Fixture", "Shared"));
            Assert.AreEqual(CompilationStatus.NoScripts, engine.Load(new List<string>(), false, "root"));
            File.WriteAllText(first, Script("Shared", 3));
            Assert.AreEqual(CompilationStatus.Compiled, engine.Load(new List<string> { first }, false, "root"));
            Assert.AreEqual(3, engine.GetStaticMethod<Func<int>>("Fixture", "Shared", "Read")());
        }

        [TestMethod]
        public void ANewEngineCannotResolveStaleAssembliesFromEarlierGames()
        {
            var path = Write("old.cs", Spell("OldSpell"));
            var old = new CSharpScriptEngine();
            Assert.AreEqual(CompilationStatus.Compiled, old.Load(new List<string> { path }));
            Assert.IsNotNull(CSharpScriptEngine.FindStaticScriptType("Spells", "OldSpell"));
            var current = new CSharpScriptEngine();
            Assert.IsNull(CSharpScriptEngine.FindStaticScriptType("Spells", "OldSpell"));
            Assert.IsNull(current.FindScriptType("Spells", "OldSpell"));
            Assert.IsNotNull(old.FindScriptType("Spells", "OldSpell"));
        }

        [TestMethod]
        public void DiagnosticPartialLoadReportsEveryErrorButStrictLoadPublishesNoSubset()
        {
            var good = Write("good.cs", Spell("GoodSpell"));
            var bad = Write("broken.cs", "namespace Broken { public class MissingBody");
            var diagnostic = new CSharpScriptEngine();
            Assert.AreEqual(CompilationStatus.SomeCompiled, diagnostic.Load(new List<string> { good, bad }));
            var report = diagnostic.LastCompilationReport;
            Assert.IsTrue(report.Published);
            Assert.IsFalse(report.IsComplete);
            Assert.IsTrue(report.ErrorCount > 0);
            CollectionAssert.Contains(report.CompiledFiles.ToArray(), good);
            CollectionAssert.Contains(report.ExcludedFiles.ToArray(), bad);
            Assert.IsTrue(report.Diagnostics.Any(d => d.FilePath == bad && d.Line >= 1));
            Assert.IsNotNull(CSharpScriptEngine.CreateObjectStatic<ISpellScript>("Spells", "GoodSpell"));

            var strict = new CSharpScriptEngine();
            Assert.AreEqual(CompilationStatus.SomeCompiled, strict.Load(new List<string> { good, bad }, false, "strict"));
            Assert.IsFalse(strict.LastCompilationReport.Published);
            Assert.IsNull(strict.FindScriptType("Spells", "GoodSpell"));
            Assert.IsNull(CSharpScriptEngine.FindStaticScriptType("Spells", "GoodSpell"));
        }

        [TestMethod]
        public void FailedStrictReloadRetainsTheLastCompleteBundleAndEmptyReloadRemovesIt()
        {
            var good = Write("version.cs", Script("Version", 1));
            var engine = new CSharpScriptEngine();
            Assert.AreEqual(CompilationStatus.Compiled, engine.Load(new List<string> { good }, false, "package"));
            var original = engine.FindScriptType("Fixture", "Version");
            File.WriteAllText(good, "this is not C#");
            Assert.AreEqual(CompilationStatus.NoneCompiled, engine.Load(new List<string> { good }, false, "package"));
            Assert.AreSame(original, CSharpScriptEngine.FindStaticScriptType("Fixture", "Version"));
            Assert.AreEqual(CompilationStatus.NoScripts, engine.Load(new List<string>(), false, "package"));
            Assert.IsTrue(engine.LastCompilationReport.IsComplete);
            Assert.IsNull(CSharpScriptEngine.FindStaticScriptType("Fixture", "Version"));
        }

        [TestMethod]
        public void AssemblyLevelDiagnosticsWithoutSourceLocationsAreRepresentable()
        {
            var descriptor = new DiagnosticDescriptor("FIXTURE001", "Assembly failure", "Assembly-level error", "Compilation", DiagnosticSeverity.Error, true);
            var entry = ScriptCompilationDiagnostic.FromDiagnostic(Diagnostic.Create(descriptor, Location.None));
            Assert.AreEqual("FIXTURE001", entry.Id);
            Assert.AreEqual("Error", entry.Severity);
            Assert.IsNull(entry.FilePath);
            Assert.IsNull(entry.Line);
            Assert.IsNull(entry.Column);
            StringAssert.Contains(entry.ToString(), "Assembly-level error");
            var external = Location.Create("imported.cs", new TextSpan(0, 1),
                new LinePositionSpan(new LinePosition(4, 2), new LinePosition(4, 3)));
            Assert.IsNull(external.SourceTree);
            var imported = ScriptCompilationDiagnostic.FromDiagnostic(Diagnostic.Create(descriptor, external));
            Assert.AreEqual("imported.cs", imported.FilePath);
            Assert.AreEqual(5, imported.Line);
            Assert.AreEqual(3, imported.Column);
        }

        [TestMethod]
        public void MissingSourceFilesFailStrictPublicationWithStructuredIoDiagnostics()
        {
            var good = Write("good.cs", Spell("GoodSpell"));
            var missing = Path.Combine(_directory, "missing.cs");
            var engine = new CSharpScriptEngine();
            Assert.AreEqual(CompilationStatus.SomeCompiled, engine.Load(new List<string> { good, missing }, false));
            Assert.IsFalse(engine.LastCompilationReport.Published);
            Assert.IsTrue(engine.LastCompilationReport.Diagnostics.Any(d => d.Id == "SCRIPT_IO" && d.FilePath == missing));
        }

        [TestMethod]
        public void AssemblySigningFailureWithoutSourceTreeDoesNotCrashCompilation()
        {
            var file = Write("signing.cs", "[assembly: System.Reflection.AssemblyKeyFile(\"missing-signing-key.snk\")] public class SignedFixture { }");
            var engine = new CSharpScriptEngine();
            Assert.AreEqual(CompilationStatus.NoneCompiled, engine.Load(new List<string> { file }, false));
            Assert.IsTrue(engine.LastCompilationReport.Diagnostics.Any(d => d.Severity == "Error" && d.FilePath == null));
            Assert.IsFalse(engine.LastCompilationReport.Published);
        }

        private Config ConfigFor(Game game, string package)
        {
            return Config.LoadFromJson(game, JsonConvert.SerializeObject(new
            {
                players = new object[0],
                game = new { map = 11, gameMode = "CLASSIC", dataPackage = package },
                gameInfo = new { CONTENT_PATH = _directory, MANACOSTS_ENABLED = true, COOLDOWNS_ENABLED = true,
                    MINION_SPAWNS_ENABLED = false, CHEATS_ENABLED = false, IS_DAMAGE_TEXT_GLOBAL = false }
            }));
        }

        [TestMethod]
        public void IncompletePackagePreventsMapPlayersAndValidGameStart()
        {
            Write("Unit-Broken/packageInfo.json", "{\"dependencies\":[]}");
            Write("Unit-Broken/good.cs", Spell("GoodSpell"));
            Write("Unit-Broken/bad.cs", "invalid c# source");
            var game = new Game();
            var config = ConfigFor(game, "Unit-Broken");
            var failure = Assert.ThrowsException<ScriptCompilationException>(() => game.Initialize(config, null));
            Assert.AreEqual(CompilationStatus.SomeCompiled, failure.Report.Status);
            Assert.IsFalse(failure.Report.Published);
            Assert.IsFalse(game.IsInitialized);
            Assert.IsFalse(game.IsRunning);
            Assert.IsNull(game.Map);
            Assert.AreEqual(0, game.PlayerManager.GetPlayers().Count);
            Assert.IsFalse(string.IsNullOrEmpty(game.InitializationFailure));
            Assert.IsTrue(game.ScriptCompilationReports.Any(r => r.ErrorCount > 0));
            Assert.ThrowsException<InvalidOperationException>(() => game.Start());
            Assert.IsFalse(game.IsRunning);
        }

        [TestMethod]
        public void MissingRequiredSpellIsRejectedBeforeMapConstructionEvenWhenCompilationSucceeded()
        {
            Write("Unit-Valid/packageInfo.json", "{\"dependencies\":[]}");
            Write("Unit-Valid/good.cs", Spell("GoodSpell"));
            var game = new Game();
            game.ConfigureSpellIntegrity(new SpellScriptIntegrityProfile("required",
                new SpellScriptRequirement("Spells", "MissingMainAbility", SpellScriptExpectation.Required)));
            var failure = Assert.ThrowsException<InvalidOperationException>(() => game.Initialize(ConfigFor(game, "Unit-Valid"), null));
            StringAssert.Contains(failure.Message, "MissingMainAbility");
            Assert.IsTrue(game.ScriptCompilationReports.All(r => r.IsComplete));
            Assert.IsNull(game.Map);
            Assert.IsFalse(game.IsInitialized);
            Assert.IsTrue(game.SpellIntegrity.Entries.Single().IsStrictFailure);
        }

        [TestMethod]
        public void StartRechecksRequiredCapabilitiesAndInvalidatesARejectedWorld()
        {
            var game = new Game();
            game.ConfigureSpellIntegrity(new SpellScriptIntegrityProfile("start",
                new SpellScriptRequirement("Spells", "RequiredAtStart", SpellScriptExpectation.Required)));
            typeof(Game).GetProperty("IsInitialized").SetValue(game, true);
            var failure = Assert.ThrowsException<InvalidOperationException>(() => game.Start());
            StringAssert.Contains(failure.Message, "RequiredAtStart");
            Assert.IsFalse(game.IsRunning);
            Assert.IsFalse(game.IsInitialized);
            StringAssert.Contains(game.InitializationFailure, "RequiredAtStart");
        }

        [TestMethod]
        public void FailedDependencyNeverPublishesAnEarlierSuccessfullyCompiledStartupPackage()
        {
            Write("Unit-Root/packageInfo.json", "{\"dependencies\":[\"Unit-Broken\"]}");
            Write("Unit-Broken/packageInfo.json", "{\"dependencies\":[]}");
            Write("Unit-Root/root.cs", Script("StartupRoot", 1));
            Write("Unit-Broken/bad.cs", "invalid C# source");
            var game = new Game();
            Assert.ThrowsException<ScriptCompilationException>(() => game.Initialize(ConfigFor(game, "Unit-Root"), null));
            Assert.AreEqual(2, game.ScriptCompilationReports.Count);
            Assert.AreEqual(CompilationStatus.Compiled, game.ScriptCompilationReports.First().Status);
            Assert.IsTrue(game.ScriptCompilationReports.All(r => !r.Published));
            Assert.IsNull(CSharpScriptEngine.FindStaticScriptType("Fixture", "StartupRoot"));
            Assert.IsFalse(game.IsInitialized);
        }

        [TestMethod]
        public void PackageReloadInspectsAllDependenciesAndRollsBackTheWholeRegistryOnFailure()
        {
            Write("Unit-Root/packageInfo.json", "{\"dependencies\":[\"Unit-Dependency\"]}");
            Write("Unit-Dependency/packageInfo.json", "{\"dependencies\":[]}");
            var root = Write("Unit-Root/root.cs", Script("Root", 1));
            var dependency = Write("Unit-Dependency/dependency.cs", Script("Dependency", 1));
            var game = new Game();
            typeof(Game).GetProperty("Config").SetValue(game, ConfigFor(game, "Unit-Root"));
            var content = ContentManager.LoadDataPackage(game, "Unit-Root", _directory);
            var original = CSharpScriptEngine.FindStaticScriptType("Fixture", "Dependency");
            var reports = game.ScriptCompilationReports.Count;
            File.WriteAllText(root, "invalid C# source");
            File.WriteAllText(dependency, Script("Dependency", 2));
            Assert.IsFalse(content.LoadScripts());
            Assert.AreEqual(reports + 2, game.ScriptCompilationReports.Count);
            Assert.IsTrue(game.ScriptCompilationReports.Last().IsComplete);
            Assert.IsFalse(game.ScriptCompilationReports.Last().Published);
            Assert.AreSame(original, CSharpScriptEngine.FindStaticScriptType("Fixture", "Dependency"));
            Assert.AreEqual(1, (int)original.GetMethod("Read").Invoke(null, null));
        }
    }
}
