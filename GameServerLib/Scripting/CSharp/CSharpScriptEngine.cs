using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Numerics;
using LeagueSandbox.GameServer.Logging;
using log4net;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LeagueSandbox.GameServer.Scripting.CSharp
{
    public enum CompilationStatus { Default = 0, Compiled = 1, SomeCompiled = 2, NoneCompiled = 3, NoScripts = 4 }
    public enum ScriptTypePrecedence { FirstLoadedPackageWins }

    public class CSharpScriptEngine
    {
        private static readonly ILog _logger = LoggerProvider.GetLogger();
        private static volatile CSharpScriptEngine _activeEngine;
        private readonly object _loadGate = new object();
        private readonly List<ScriptBundle> _bundles = new List<ScriptBundle>();
        private readonly List<ScriptCompilationReport> _reports = new List<ScriptCompilationReport>();
        private List<ScriptCompilationReport> _pendingPublications;
        private volatile TypeRegistry _registry = new TypeRegistry();
        public ScriptTypePrecedence TypePrecedence => ScriptTypePrecedence.FirstLoadedPackageWins;
        public SpellScriptIntegrityReport SpellIntegrity { get; set; } = new SpellScriptIntegrityReport();
        public ScriptCompilationReport LastCompilationReport { get; private set; }
        public IReadOnlyList<ScriptCompilationReport> CompilationReports { get { lock (_loadGate) return _reports.ToArray(); } }

        // The scripting API supports one active Game per process. A new engine starts with an empty
        // registry, so assemblies from an earlier game can never satisfy a missing script.
        public CSharpScriptEngine() { _activeEngine = this; }

        private sealed class ScriptBundle
        {
            public string Source;
            public Assembly Assembly;
        }
        private sealed class TypeRegistry
        {
            public readonly Dictionary<string, Type> Types = new Dictionary<string, Type>(StringComparer.Ordinal);
            public readonly Dictionary<string, string> Sources = new Dictionary<string, string>(StringComparer.Ordinal);
        }

        public CompilationStatus LoadSubDirectoryScripts(string folder) => LoadSubDirectoryScripts(folder, true);
        public CompilationStatus LoadSubDirectoryScripts(string folder, bool allowPartial)
        {
            lock (_loadGate)
            {
                string source = folder;
                try
                {
                    source = Path.GetFullPath(folder);
                    var files = Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories)
                        .Where(path => !Path.GetRelativePath(source, path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                            .Any(part => part.Equals("bin", StringComparison.OrdinalIgnoreCase) || part.Equals("obj", StringComparison.OrdinalIgnoreCase)))
                        .Where(path => !Path.GetFileName(path).Equals("AssemblyInfo.cs", StringComparison.OrdinalIgnoreCase))
                        .OrderBy(path => path, StringComparer.Ordinal).ToList();
                    return LoadCore(files, allowPartial, source);
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
                {
                    return Finish(new ScriptCompilationReport(source, CompilationStatus.NoneCompiled, false,
                        Array.Empty<string>(), Array.Empty<string>(), new[] { IoDiagnostic(error, source) }));
                }
            }
        }

        // Diagnostic API: may compile/register a surviving subset. Package loading explicitly disables
        // that behavior; a report with errors must never be accepted as a valid startup.
        public CompilationStatus Load(List<string> scriptLocations) => Load(scriptLocations, true);
        public CompilationStatus Load(List<string> scriptLocations, bool allowPartial, string source = null)
        {
            if (scriptLocations == null) throw new ArgumentNullException(nameof(scriptLocations));
            lock (_loadGate)
                return LoadCore(scriptLocations, allowPartial, source ?? "diagnostic:" + Guid.NewGuid().ToString("N"));
        }

        private CompilationStatus LoadCore(List<string> files, bool allowPartial, string source)
        {
            var inputs = files.Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal).ToArray();
            var diagnostics = new List<ScriptCompilationDiagnostic>();
            var trees = new List<SyntaxTree>();
            foreach (var file in inputs)
            {
                try { trees.Add(CSharpSyntaxTree.ParseText(File.ReadAllText(file), path: file)); }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
                { diagnostics.Add(IoDiagnostic(error, file)); }
            }
            if (inputs.Length == 0)
            {
                Publish(source, null); // An empty successful reload also removes the old bundle.
                return Finish(new ScriptCompilationReport(source, CompilationStatus.NoScripts, true, inputs, inputs, diagnostics));
            }
            if (trees.Count == 0)
                return Finish(new ScriptCompilationReport(source, CompilationStatus.NoneCompiled, false, inputs, Array.Empty<string>(), diagnostics));

            var references = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location))
                .Select(a => a.Location).Concat(new[] { typeof(Vector2).Assembly.Location, typeof(Game).Assembly.Location,
                    typeof(GameMaths.MathExtension).Assembly.Location }).Distinct(StringComparer.Ordinal)
                .Select(path => MetadataReference.CreateFromFile(path)).ToArray();
            var assemblyName = "CSharpScriptEngine_Compiler_" + Guid.NewGuid().ToString("N");
            var compilation = CSharpCompilation.Create(assemblyName, trees, references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                    .WithOptimizationLevel(OptimizationLevel.Release).WithConcurrentBuild(true));

            while (true)
            {
                using (var bytes = new MemoryStream())
                {
                    var result = compilation.Emit(bytes);
                    if (result.Success)
                    {
                        var status = diagnostics.Any(d => d.Severity == "Error") ? CompilationStatus.SomeCompiled : CompilationStatus.Compiled;
                        bool publish = status == CompilationStatus.Compiled || allowPartial;
                        Assembly assembly = null;
                        if (publish)
                        {
                            assembly = Assembly.Load(bytes.ToArray());
                            Publish(source, assembly);
                        }
                        return Finish(new ScriptCompilationReport(source, status, publish, inputs,
                            compilation.SyntaxTrees.Select(t => t.FilePath), diagnostics,
                            assembly?.FullName ?? assemblyName, assembly?.ManifestModule.ModuleVersionId.ToString()));
                    }

                    var errors = result.Diagnostics.Where(d => d.IsWarningAsError || d.Severity == DiagnosticSeverity.Error).ToArray();
                    foreach (var diagnostic in errors)
                    {
                        var entry = ScriptCompilationDiagnostic.FromDiagnostic(diagnostic);
                        if (!diagnostics.Any(d => d.Id == entry.Id && d.FilePath == entry.FilePath
                            && d.Line == entry.Line && d.Column == entry.Column && d.Message == entry.Message))
                        {
                            diagnostics.Add(entry);
                            _logger.Error("Script compilation error: " + entry);
                        }
                    }
                    // Emit diagnostics can describe assembly-level/reference failures with Location.None.
                    // Keep them in the report, and stop safely if no source tree can be removed.
                    var invalidTrees = errors.Select(d => d.Location?.SourceTree).Where(t => t != null).Distinct().ToArray();
                    if (invalidTrees.Length == 0 || invalidTrees.Length == compilation.SyntaxTrees.Length)
                        return Finish(new ScriptCompilationReport(source, CompilationStatus.NoneCompiled, false,
                            inputs, Array.Empty<string>(), diagnostics, assemblyName));
                    compilation = compilation.RemoveSyntaxTrees(invalidTrees);
                }
            }
        }

        private static ScriptCompilationDiagnostic IoDiagnostic(Exception error, string file)
            => new ScriptCompilationDiagnostic("SCRIPT_IO", "Error", error.GetBaseException().Message, file);

        private CompilationStatus Finish(ScriptCompilationReport report)
        {
            if (_pendingPublications != null && report.Published)
            {
                report.Published = false;
                _pendingPublications.Add(report);
            }
            LastCompilationReport = report;
            _reports.Add(report);
            return report.Status;
        }

        private void Publish(string source, Assembly assembly)
        {
            var index = _bundles.FindIndex(b => b.Source == source);
            // Keep an empty placeholder so deleting and later restoring a package's last
            // script cannot silently demote that package below its dependencies.
            if (index >= 0) _bundles[index] = new ScriptBundle { Source = source, Assembly = assembly };
            else _bundles.Add(new ScriptBundle { Source = source, Assembly = assembly });
            if (_pendingPublications == null) RebuildRegistry();
        }
        private void RebuildRegistry()
        {
            var registry = new TypeRegistry();
            // Configured package order is also the order used by ContentManager data lookups.
            foreach (var bundle in _bundles)
            {
                if (bundle.Assembly == null) continue;
                foreach (var type in bundle.Assembly.GetTypes().OrderBy(t => t.FullName, StringComparer.Ordinal))
                    if (type.FullName != null && registry.Types.TryAdd(type.FullName, type))
                        registry.Sources[type.FullName] = bundle.Source;
            }
            _registry = registry; // Publish a complete immutable-by-convention index in one assignment.
        }

        internal bool ExecuteRegistryTransaction(Func<bool> load)
        {
            lock (_loadGate)
            {
                var previous = _bundles.ToArray();
                if (_pendingPublications != null) throw new InvalidOperationException("Nested script registry transactions are not supported.");
                _pendingPublications = new List<ScriptCompilationReport>();
                try
                {
                    if (!load())
                    {
                        _bundles.Clear();
                        _bundles.AddRange(previous);
                        return false;
                    }
                    RebuildRegistry();
                    foreach (var report in _pendingPublications) report.Published = true;
                    return true;
                }
                catch
                {
                    _bundles.Clear();
                    _bundles.AddRange(previous);
                    throw;
                }
                finally { _pendingPublications = null; }
            }
        }

        public Type FindScriptType(string scriptNamespace, string scriptClass)
        {
            _registry.Types.TryGetValue(Normalize(scriptNamespace, scriptClass), out var type);
            return type;
        }
        public string FindScriptSource(string scriptNamespace, string scriptClass)
        {
            _registry.Sources.TryGetValue(Normalize(scriptNamespace, scriptClass), out var source);
            return source;
        }
        private static string Normalize(string scriptNamespace, string scriptClass)
            => scriptNamespace.Replace(" ", "_") + "." + scriptClass.Replace(" ", "_");

        // Every static and instance caller uses the same explicit registry, never AppDomain assembly order.
        public static Type FindStaticScriptType(string scriptNamespace, string scriptClass)
            => _activeEngine?.FindScriptType(scriptNamespace, scriptClass);
        public static T CreateObjectStatic<T>(string scriptNamespace, string scriptClass, bool warnIfMissing = true)
        {
            var type = FindStaticScriptType(scriptNamespace, scriptClass);
            if (type != null) return (T)Activator.CreateInstance(type);
            if (warnIfMissing && _activeEngine != null && _activeEngine._registry.Types.Count > 0)
                _logger.Warn($"Could not find script: {scriptNamespace}.{scriptClass}");
            return default;
        }
        public T CreateObject<T>(string scriptNamespace, string scriptClass)
        {
            var type = FindScriptType(scriptNamespace, scriptClass);
            if (type != null) return (T)Activator.CreateInstance(type);
            if (_registry.Types.Count > 0) _logger.Warn($"Could not find script: {scriptNamespace}.{scriptClass}");
            return default;
        }
        public T GetStaticMethod<T>(string scriptNamespace, string scriptClass, string scriptFunction)
        {
            var method = FindScriptType(scriptNamespace, scriptClass)?.GetMethod(scriptFunction, BindingFlags.Public | BindingFlags.Static);
            return method == null ? default : (T)(object)Delegate.CreateDelegate(typeof(T), method, false);
        }
        public SpellScriptIntegrityReport AuditSpellScripts(SpellScriptIntegrityProfile profile, Func<string, bool> hasSpellData)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            if (hasSpellData == null) throw new ArgumentNullException(nameof(hasSpellData));
            var report = new SpellScriptIntegrityReport(profile);
            foreach (var requirement in profile.Requirements)
                report.Record(requirement.Namespace, requirement.SpellName,
                    FindScriptType(requirement.Namespace, requirement.SpellName), hasSpellData(requirement.SpellName));
            return report;
        }
        public static object RunFunctionOnObject(object obj, string method, params object[] args)
            => obj.GetType().InvokeMember(method, BindingFlags.Default | BindingFlags.InvokeMethod, null, obj, args);
        public static T GetObjectMethod<T>(object obj, string scriptFunction)
            => (T)(object)Delegate.CreateDelegate(typeof(T), obj, obj.GetType().GetMethod(scriptFunction, BindingFlags.Public | BindingFlags.Instance));
    }
}
