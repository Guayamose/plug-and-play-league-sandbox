using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace LeagueSandbox.GameServer.Scripting.CSharp
{
    public sealed class ScriptCompilationDiagnostic
    {
        public string Id { get; }
        public string Severity { get; }
        public string Message { get; }
        public string FilePath { get; }
        public int? Line { get; }
        public int? Column { get; }

        public ScriptCompilationDiagnostic(string id, string severity, string message,
            string filePath = null, int? line = null, int? column = null)
        {
            Id = id; Severity = severity; Message = message;
            FilePath = filePath; Line = line; Column = column;
        }

        public static ScriptCompilationDiagnostic FromDiagnostic(Diagnostic diagnostic)
        {
            if (diagnostic == null) throw new ArgumentNullException(nameof(diagnostic));
            var location = diagnostic.Location;
            // External-file locations can have a path/line even when SourceTree is null.
            var span = location != null ? location.GetLineSpan() : default;
            return new ScriptCompilationDiagnostic(diagnostic.Id, diagnostic.IsWarningAsError ? "Error" : diagnostic.Severity.ToString(), diagnostic.GetMessage(),
                span.IsValid ? span.Path : null,
                span.IsValid ? span.StartLinePosition.Line + 1 : (int?)null,
                span.IsValid ? span.StartLinePosition.Character + 1 : (int?)null);
        }

        public override string ToString() => $"{Id}: {Message}" + (FilePath == null ? "" : $" ({FilePath}:{Line}:{Column})");
    }

    public sealed class ScriptCompilationReport
    {
        public string Source { get; }
        public CompilationStatus Status { get; }
        public bool Published { get; internal set; }
        public string AssemblyName { get; }
        public string ModuleVersionId { get; }
        public IReadOnlyList<string> InputFiles { get; }
        public IReadOnlyList<string> CompiledFiles { get; }
        public IReadOnlyList<string> ExcludedFiles { get; }
        public IReadOnlyList<ScriptCompilationDiagnostic> Diagnostics { get; }
        public int ErrorCount => Diagnostics.Count(d => d.Severity == "Error");
        public bool IsComplete => ErrorCount == 0 && (Status == CompilationStatus.Compiled || Status == CompilationStatus.NoScripts);

        internal ScriptCompilationReport(string source, CompilationStatus status, bool published,
            IEnumerable<string> inputs, IEnumerable<string> compiled, IEnumerable<ScriptCompilationDiagnostic> diagnostics,
            string assemblyName = null, string moduleVersionId = null)
        {
            Source = source; Status = status; Published = published;
            AssemblyName = assemblyName; ModuleVersionId = moduleVersionId;
            InputFiles = Array.AsReadOnly(inputs.ToArray());
            CompiledFiles = Array.AsReadOnly(compiled.ToArray());
            ExcludedFiles = Array.AsReadOnly(InputFiles.Except(CompiledFiles, StringComparer.Ordinal).ToArray());
            Diagnostics = Array.AsReadOnly(diagnostics.ToArray());
        }
    }

    public sealed class ScriptCompilationException : InvalidOperationException
    {
        public ScriptCompilationReport Report { get; }
        public ScriptCompilationException(ScriptCompilationReport report)
            : base($"Script package '{report.Source}' did not compile completely ({report.Status}, {report.ErrorCount} errors). "
                + string.Join("; ", report.Diagnostics.Take(3).Select(d => d.ToString())))
        {
            Report = report;
        }
    }
}
