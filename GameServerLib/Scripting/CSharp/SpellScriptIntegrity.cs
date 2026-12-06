using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GameServerCore.Scripting.CSharp;

namespace LeagueSandbox.GameServer.Scripting.CSharp
{
    public enum SpellScriptExpectation
    {
        Unspecified,
        Required,
        DataDriven,
        KnownIncomplete
    }

    public enum SpellScriptResolution
    {
        Available,
        Missing,
        InvalidContract
    }

    public enum SpellScriptExecutionStage
    {
        Construction,
        Activation
    }

    /// <summary>
    /// An explicit capability declaration, not a claim inferred from spell particles or damage coefficients.
    /// DataDriven and KnownIncomplete declarations require a reason so exceptions remain reviewable.
    /// </summary>
    public sealed class SpellScriptRequirement
    {
        public string Namespace { get; }
        public string SpellName { get; }
        public SpellScriptExpectation Expectation { get; }
        public string Reason { get; }

        public SpellScriptRequirement(string scriptNamespace, string spellName,
            SpellScriptExpectation expectation, string reason = "")
        {
            if (string.IsNullOrWhiteSpace(scriptNamespace)) throw new ArgumentException("A namespace is required.", nameof(scriptNamespace));
            if (string.IsNullOrWhiteSpace(spellName)) throw new ArgumentException("A spell name is required.", nameof(spellName));
            if ((expectation == SpellScriptExpectation.DataDriven || expectation == SpellScriptExpectation.KnownIncomplete)
                && string.IsNullOrWhiteSpace(reason))
                throw new ArgumentException("A data-driven or incomplete spell needs an explicit reason.", nameof(reason));
            Namespace = scriptNamespace.Replace(" ", "_");
            SpellName = spellName.Replace(" ", "_");
            Expectation = expectation;
            Reason = reason;
        }
    }

    public sealed class SpellScriptIntegrityProfile
    {
        public string Name { get; }
        public IReadOnlyList<SpellScriptRequirement> Requirements { get; }

        public SpellScriptIntegrityProfile(string name, params SpellScriptRequirement[] requirements)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Requirements = Array.AsReadOnly((requirements ?? throw new ArgumentNullException(nameof(requirements))).ToArray());
            if (Requirements.Any(r => r == null)) throw new ArgumentException("Requirements cannot contain null.", nameof(requirements));
            if (Requirements.GroupBy(r => r.Namespace + "." + r.SpellName, StringComparer.Ordinal).Any(g => g.Count() > 1))
                throw new ArgumentException("A profile cannot declare the same spell twice.", nameof(requirements));
        }
    }

    public sealed class SpellScriptIntegrityEntry
    {
        public string Namespace { get; internal set; }
        public string SpellName { get; internal set; }
        public SpellScriptExpectation Expectation { get; internal set; }
        public string Reason { get; internal set; }
        public SpellScriptResolution Resolution { get; internal set; }
        public string ResolvedType { get; internal set; }
        public string ResolvedAssembly { get; internal set; }
        public string ResolvedModuleVersionId { get; internal set; }
        public bool HasSpellData { get; internal set; }
        public string ConstructionError { get; private set; }
        public string ActivationError { get; private set; }
        public bool HasExecutionFailure => ConstructionError != null || ActivationError != null;
        // ApplyEffects is not an ISpellScript callback. Its presence needs review; it may be called manually.
        public bool HasLegacyApplyEffects { get; internal set; }
        public bool IsStrictFailure => (Expectation == SpellScriptExpectation.Required
            && (Resolution != SpellScriptResolution.Available || !HasSpellData || HasLegacyApplyEffects || HasExecutionFailure))
            || (Expectation == SpellScriptExpectation.DataDriven
                && (!HasSpellData || Resolution == SpellScriptResolution.InvalidContract || HasExecutionFailure));
        public bool RequiresReview => !HasSpellData || HasLegacyApplyEffects || HasExecutionFailure
            || Resolution == SpellScriptResolution.InvalidContract
            || Expectation == SpellScriptExpectation.KnownIncomplete
            || (Resolution == SpellScriptResolution.Missing && Expectation != SpellScriptExpectation.DataDriven);

        public void RecordFailure(SpellScriptExecutionStage stage, Exception exception)
        {
            if (exception == null) throw new ArgumentNullException(nameof(exception));
            var cause = exception.GetBaseException();
            var error = cause.GetType().FullName + ": " + cause.Message;
            if (stage == SpellScriptExecutionStage.Construction) ConstructionError = error;
            else if (stage == SpellScriptExecutionStage.Activation) ActivationError = error;
            else throw new ArgumentOutOfRangeException(nameof(stage));
        }

        internal void PreserveFailures(SpellScriptIntegrityEntry previous)
        {
            ConstructionError = previous.ConstructionError;
            ActivationError = previous.ActivationError;
        }
    }

    /// <summary>
    /// One entry per namespace/name per game, without per-cast log messages. Observational by default.
    /// Strict validation is opt-in and checks Required entries and data availability for DataDriven entries. A loaded script is
    /// evidence of resolution, not proof that its damage, buffs, missiles, or complete kit work.
    /// </summary>
    public sealed class SpellScriptIntegrityReport
    {
        private readonly Dictionary<string, SpellScriptIntegrityEntry> _entries = new Dictionary<string, SpellScriptIntegrityEntry>(StringComparer.Ordinal);
        public SpellScriptIntegrityProfile Profile { get; }
        public IReadOnlyList<SpellScriptIntegrityEntry> Entries => _entries.Values.OrderBy(e => e.Namespace, StringComparer.Ordinal)
            .ThenBy(e => e.SpellName, StringComparer.Ordinal).ToArray();

        public SpellScriptIntegrityReport(SpellScriptIntegrityProfile profile = null)
        {
            Profile = profile ?? new SpellScriptIntegrityProfile("observational");
        }

        public SpellScriptIntegrityEntry Record(string scriptNamespace, string spellName, Type resolvedType,
            bool hasSpellData, bool isAutoAttack = false)
        {
            scriptNamespace = scriptNamespace.Replace(" ", "_");
            spellName = spellName.Replace(" ", "_");
            var requirement = Profile.Requirements.FirstOrDefault(r => r.Namespace == scriptNamespace && r.SpellName == spellName);
            var expectation = requirement?.Expectation ?? (isAutoAttack ? SpellScriptExpectation.DataDriven : SpellScriptExpectation.Unspecified);
            var missing = resolvedType == null || resolvedType == typeof(SpellScriptEmpty);
            var valid = !missing && typeof(ISpellScript).IsAssignableFrom(resolvedType)
                && !resolvedType.IsAbstract && resolvedType.GetConstructor(Type.EmptyTypes) != null;
            var entry = new SpellScriptIntegrityEntry
            {
                Namespace = scriptNamespace,
                SpellName = spellName,
                Expectation = expectation,
                Reason = requirement?.Reason ?? (isAutoAttack ? "Basic attack damage is implemented by ObjAIBase.AutoAttackHit." : "No explicit capability declaration."),
                Resolution = missing ? SpellScriptResolution.Missing : valid ? SpellScriptResolution.Available : SpellScriptResolution.InvalidContract,
                ResolvedType = resolvedType?.FullName,
                ResolvedAssembly = resolvedType?.Assembly.FullName,
                ResolvedModuleVersionId = resolvedType?.Module.ModuleVersionId.ToString(),
                HasSpellData = hasSpellData,
                HasLegacyApplyEffects = !missing && resolvedType.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .Any(m => m.Name == "ApplyEffects")
            };
            var key = scriptNamespace + "." + spellName;
            // A later instance must not hide an earlier constructor/activation failure in the same game.
            if (_entries.TryGetValue(key, out var previous)) entry.PreserveFailures(previous);
            _entries[key] = entry;
            return entry;
        }

        public void ValidateStrict()
        {
            var failures = Entries.Where(e => e.IsStrictFailure).Select(e => e.Namespace + "." + e.SpellName).ToList();
            // A profile must not pass simply because a declared required spell was never instantiated.
            failures.AddRange(Profile.Requirements.Where(r => (r.Expectation == SpellScriptExpectation.Required || r.Expectation == SpellScriptExpectation.DataDriven)
                && !_entries.ContainsKey(r.Namespace + "." + r.SpellName)).Select(r => r.Namespace + "." + r.SpellName + " (not inspected)"));
            if (failures.Count > 0)
                throw new InvalidOperationException($"Spell script integrity failed for profile '{Profile.Name}': {string.Join(", ", failures)}");
        }
    }
}
