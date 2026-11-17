// The corpus registry reader. corpus-registry.json (schema v3) is the one
// fixture list: identity, status, modes with their pinned ledger sizes and
// parallel-run expectations, comparison grains, and the fixture-specific
// replay declarations (round parameter binds, synthetic slots, parallel-run
// scored-window/tape/skip flags). Generic mechanisms (DeriveParallelRunBindings,
// F3KSlotMap, capture maps, TaskByRound, team decision-8 mapping) stay in
// ReplayDriver; entries are data keyed by slug and unknown slugs read as empty.
// A missing or malformed registry throws.
//
// Class arithmetic stays in class-definition.json; expected values stay in
// expected-*.json — the registry holds references and replay scope only.

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

/// <summary>
/// One registry manifest row: fixture identity, lifecycle status, the
/// comparison grains it claims and the executable modes. Data only; never
/// branched on by class.
/// </summary>
public sealed record CorpusManifestEntry(
    string Slug,
    string Status,
    IReadOnlyList<string> Grains,
    IReadOnlyList<CorpusManifestMode> Modes);

/// <summary>
/// One executable mode: "parity", or "parallel-run" with its seed-class slug.
/// LedgerSize pins the mode's ledger; Expect holds a parallel-run's per-grain
/// expectations (grain to "exact" | "split" | "triaged"). WarningCount, when
/// set, pins the number of PhaseDrawn warnings the run's event log holds.
/// </summary>
public sealed record CorpusManifestMode(
    string Mode,
    string? Seed,
    int? LedgerSize,
    IReadOnlyDictionary<string, string> Expect,
    int? WarningCount = null)
{
    public string DisplayName(string slug) =>
        Seed is null ? $"{slug} / {Mode}" : $"{slug} / {Mode} / {Seed}";
}

public static class CorpusReplayRegistry
{
    private static readonly JsonSerializerOptions RegistryJson = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    // ---------------------------------------------------------------- shapes
    // CA1812 (each shape below): these records are constructed only by
    // System.Text.Json's reflection-based deserialisation of
    // corpus-registry.json, a path the never-instantiated check cannot see.

    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
        Justification = "Deserialisation target: System.Text.Json constructs this record via reflection when this class deserialises corpus-registry.json, a construction path the never-instantiated check cannot see; the record is pure deserialised data, so making it static or removing it is not an option.")]
    private sealed record RegistryDocument(int SchemaVersion, List<RegistryEntry> Entries);

    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
        Justification = "Deserialisation target: System.Text.Json constructs this record via reflection when this class deserialises corpus-registry.json, a construction path the never-instantiated check cannot see; the record is pure deserialised data, so making it static or removing it is not an option.")]
    private sealed record RegistryEntry(
        string Slug,
        string Status,
        List<RegistryMode>? Modes,
        RegistryComparison? Comparison,
        RegistryReplay? Replay);

    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
        Justification = "Deserialisation target: System.Text.Json constructs this record via reflection when this class deserialises corpus-registry.json, a construction path the never-instantiated check cannot see; the record is pure deserialised data, so making it static or removing it is not an option.")]
    private sealed record RegistryComparison(List<string>? Grains);

    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
        Justification = "Deserialisation target: System.Text.Json constructs this record via reflection when this class deserialises corpus-registry.json, a construction path the never-instantiated check cannot see; the record is pure deserialised data, so making it static or removing it is not an option.")]
    private sealed record RegistryMode(
        string Mode, string? Seed, int? LedgerSize, Dictionary<string, string>? Expect, int? WarningCount = null);

    [SuppressMessage("Major Bug", "S3218:Inner class members should not shadow outer class \"static\" or type members",
        Justification = "JSON property names of corpus-registry.json; they intentionally mirror the public accessors they feed")]
    private sealed record RegistryReplay(
        List<RegistryRoundBind>? RoundParameterBinds = null,
        RegistrySyntheticSlots? SyntheticSlots = null,
        RegistryParallelRun? ParallelRun = null,
        List<RegistrySameRoundReflight>? SameRoundReflights = null);

    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
        Justification = "Deserialisation target: System.Text.Json constructs this record via reflection when this class deserialises corpus-registry.json, a construction path the never-instantiated check cannot see; the record is pure deserialised data, so making it static or removing it is not an option.")]
    private sealed record RegistryRoundBind(string Parameter, int RoundNo, decimal Value);

    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
        Justification = "Deserialisation target: System.Text.Json constructs this record via reflection when this class deserialises corpus-registry.json, a construction path the never-instantiated check cannot see; the record is pure deserialised data, so making it static or removing it is not an option.")]
    private sealed record RegistrySyntheticSlots(
        List<RegistrySlot>? PrescriptionOnly = null,
        List<RegistrySlot>? FlightLess = null);

    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
        Justification = "Deserialisation target: System.Text.Json constructs this record via reflection when this class deserialises corpus-registry.json, a construction path the never-instantiated check cannot see; the record is pure deserialised data, so making it static or removing it is not an option.")]
    private sealed record RegistrySlot(int RoundNo, int GroupNo, long PilotNo, int? TaskNo = null);

    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
        Justification = "Deserialisation target: System.Text.Json constructs this record via reflection when this class deserialises corpus-registry.json, a construction path the never-instantiated check cannot see; the record is pure deserialised data, so making it static or removing it is not an option.")]
    private sealed record RegistrySameRoundReflight(int TaskNo, int RoundNo, int GroupNo, List<long> EntitledPilotNos);

    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
        Justification = "Deserialisation target: System.Text.Json constructs this record via reflection when this class deserialises corpus-registry.json, a construction path the never-instantiated check cannot see; the record is pure deserialised data, so making it static or removing it is not an option.")]
    [SuppressMessage("Major Bug", "S3218:Inner class members should not shadow outer class \"static\" or type members",
        Justification = "JSON property names of corpus-registry.json; they intentionally mirror the public accessors they feed")]
    private sealed record RegistryParallelRun(
        RegistryScoredWindow? ScoredWindowAssertion = null,
        RegistryLandingInstrument? LandingInstrument = null,
        RegistrySkipBinds? SkipParityRoundBinds = null,
        List<RegistryPenaltyInfraction>? PenaltyInfractions = null);

    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
        Justification = "Deserialisation target: System.Text.Json constructs this record via reflection when this class deserialises corpus-registry.json, a construction path the never-instantiated check cannot see; the record is pure deserialised data, so making it static or removing it is not an option.")]
    private sealed record RegistryPenaltyInfraction(int TaskNo, string InfractionType);

    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
        Justification = "Deserialisation target: System.Text.Json constructs this record via reflection when this class deserialises corpus-registry.json, a construction path the never-instantiated check cannot see; the record is pure deserialised data, so making it static or removing it is not an option.")]
    private sealed record RegistryScoredWindow(int Rounds);

    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
        Justification = "Deserialisation target: System.Text.Json constructs this record via reflection when this class deserialises corpus-registry.json, a construction path the never-instantiated check cannot see; the record is pure deserialised data, so making it static or removing it is not an option.")]
    private sealed record RegistryLandingInstrument(string Instrument, string TapeFile);

    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
        Justification = "Deserialisation target: System.Text.Json constructs this record via reflection when this class deserialises corpus-registry.json, a construction path the never-instantiated check cannot see; the record is pure deserialised data, so making it static or removing it is not an option.")]
    private sealed record RegistrySkipBinds(bool Value);

    [SuppressMessage("Major Bug", "S3218:Inner class members should not shadow outer class \"static\" or type members",
        Justification = "The resolved tables intentionally mirror the public accessors that expose them")]
    private sealed record ResolvedTables(
        IReadOnlyDictionary<string, IReadOnlyList<(string Parameter, int RoundNo, decimal Value)>> RoundBinds,
        IReadOnlyDictionary<string, IReadOnlyList<(int? TaskNo, int RoundNo, int GroupNo, long PilotNo)>> PrescriptionOnly,
        IReadOnlyDictionary<string, IReadOnlyList<(int? TaskNo, int RoundNo, int GroupNo, long PilotNo)>> FlightLess,
        IReadOnlyDictionary<string, IReadOnlyList<(int TaskNo, int RoundNo, int GroupNo, IReadOnlyList<long> EntitledPilotNos)>> SameRoundReflights,
        IReadOnlyDictionary<string, int> ScoredWindows,
        IReadOnlyDictionary<string, (string Instrument, string TapeFileName)> LandingTapes,
        IReadOnlySet<string> SkipParityBinds,
        IReadOnlyDictionary<string, IReadOnlyDictionary<int, string>> PenaltyInfractions);

    private static readonly Lazy<RegistryDocument> Document = new(
        ReadDocument, LazyThreadSafetyMode.ExecutionAndPublication);

    private static readonly Lazy<ResolvedTables> Tables = new(
        () => Resolve(Document.Value), LazyThreadSafetyMode.ExecutionAndPublication);

    private static readonly Lazy<IReadOnlyList<CorpusManifestEntry>> Manifest = new(
        () => BuildManifest(Document.Value), LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>
    /// The registry's fixture manifest: one entry per slug, in registry order.
    /// Throws naming the slug and field when the registry is malformed.
    /// </summary>
    public static IReadOnlyList<CorpusManifestEntry> ManifestEntries() => Manifest.Value;

    public static IReadOnlyDictionary<string, IReadOnlyList<(string Parameter, int RoundNo, decimal Value)>>
        RoundParameterBinds() => Tables.Value.RoundBinds;

    public static IReadOnlyDictionary<string, IReadOnlyList<(int? TaskNo, int RoundNo, int GroupNo, long PilotNo)>>
        PrescriptionOnlySlots() => Tables.Value.PrescriptionOnly;

    public static IReadOnlyDictionary<string, IReadOnlyList<(int? TaskNo, int RoundNo, int GroupNo, long PilotNo)>>
        FlightLessSlots() => Tables.Value.FlightLess;

    public static IReadOnlyDictionary<string, IReadOnlyList<(int TaskNo, int RoundNo, int GroupNo, IReadOnlyList<long> EntitledPilotNos)>>
        SameRoundReflights() => Tables.Value.SameRoundReflights;

    public static IReadOnlyDictionary<string, int> ScoredWindowRounds() => Tables.Value.ScoredWindows;

    public static IReadOnlyDictionary<string, (string Instrument, string TapeFileName)>
        LandingTapes() => Tables.Value.LandingTapes;

    public static IReadOnlySet<string> SkipParityRoundBinds() => Tables.Value.SkipParityBinds;

    public static IReadOnlyDictionary<string, IReadOnlyDictionary<int, string>>
        PenaltyInfractions() => Tables.Value.PenaltyInfractions;

    private static RegistryDocument ReadDocument()
    {
        var path = FixtureLoader.CorpusRegistryPath();

        if (!File.Exists(path))
        {
            throw new InvalidOperationException($"Corpus registry '{path}' is missing.");
        }

        var document = JsonSerializer.Deserialize<RegistryDocument>(File.ReadAllText(path), RegistryJson)
            ?? throw new InvalidOperationException($"Corpus registry '{path}' deserialised to null.");

        if (document.SchemaVersion != 3)
        {
            throw new InvalidOperationException(
                $"Corpus registry '{path}' declares schemaVersion {document.SchemaVersion}; this harness reads 3.");
        }

        return document;
    }

    private static readonly string[] KnownGrains = ["raw", "normalised", "ranking", "teams", "teamLadder"];

    private static List<CorpusManifestEntry> BuildManifest(RegistryDocument document)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var entries = new List<CorpusManifestEntry>();

        // A registry that omits "entries" deserialises null into the
        // non-nullable property, so the guard is real.
        // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
        foreach (var entry in document.Entries ?? [])
        {
            if (string.IsNullOrWhiteSpace(entry.Slug))
            {
                throw new InvalidOperationException("Corpus registry holds an entry with no slug.");
            }

            if (!seen.Add(entry.Slug))
            {
                throw new InvalidOperationException(
                    $"Corpus registry declares slug '{entry.Slug}' twice (field entries.slug).");
            }

            if (entry.Status is not ("active" or "skipped"))
            {
                throw new InvalidOperationException(
                    $"Corpus registry entry '{entry.Slug}' declares status '{entry.Status}' "
                    + "(field status; expected 'active' or 'skipped').");
            }

            var unknownGrains = (entry.Comparison?.Grains ?? []).Except(KnownGrains).ToList();
            if (unknownGrains.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Corpus registry entry '{entry.Slug}' declares unknown comparison grain(s) "
                    + $"{string.Join(", ", unknownGrains)} (field comparison.grains; "
                    + $"allowed {string.Join(", ", KnownGrains)}).");
            }

            var modes = (entry.Modes ?? [])
                .Select(m => new CorpusManifestMode(
                    m.Mode ?? throw new InvalidOperationException(
                        $"Corpus registry entry '{entry.Slug}' declares a mode with no name (field modes.mode)."),
                    m.Seed,
                    m.LedgerSize,
                    m.Expect ?? [],
                    m.WarningCount))
                .ToList();

            if (modes.Count == 0)
            {
                throw new InvalidOperationException(
                    $"Corpus registry entry '{entry.Slug}' declares no modes (field modes).");
            }

            entries.Add(new CorpusManifestEntry(entry.Slug, entry.Status, entry.Comparison?.Grains ?? [], modes));
        }

        return entries;
    }

    private static ResolvedTables Resolve(RegistryDocument document)
    {
        var roundBinds = new Dictionary<string, IReadOnlyList<(string, int, decimal)>>();
        var prescriptionOnly = new Dictionary<string, IReadOnlyList<(int?, int, int, long)>>();
        var flightLess = new Dictionary<string, IReadOnlyList<(int?, int, int, long)>>();
        var sameRoundReflights = new Dictionary<string, IReadOnlyList<(int, int, int, IReadOnlyList<long>)>>();
        var scoredWindows = new Dictionary<string, int>();
        var landingTapes = new Dictionary<string, (string, string)>();
        var skipBinds = new HashSet<string>();
        var penaltyInfractions = new Dictionary<string, IReadOnlyDictionary<int, string>>();

        foreach (var entry in document.Entries)
        {
            var replay = entry.Replay ?? new RegistryReplay();

            if (replay.RoundParameterBinds is { Count: > 0 })
            {
                roundBinds[entry.Slug] = [.. replay.RoundParameterBinds
                    .Select(b => (b.Parameter, b.RoundNo, b.Value))];
            }

            if (replay.SyntheticSlots?.PrescriptionOnly is { Count: > 0 })
            {
                prescriptionOnly[entry.Slug] = [.. replay.SyntheticSlots.PrescriptionOnly
                    .Select(s => (s.TaskNo, s.RoundNo, s.GroupNo, s.PilotNo))];
            }

            if (replay.SyntheticSlots?.FlightLess is { Count: > 0 })
            {
                flightLess[entry.Slug] = [.. replay.SyntheticSlots.FlightLess
                    .Select(s => (s.TaskNo, s.RoundNo, s.GroupNo, s.PilotNo))];
            }

            if (replay.SameRoundReflights is { Count: > 0 })
            {
                sameRoundReflights[entry.Slug] = [.. replay.SameRoundReflights
                    .Select(r => (r.TaskNo, r.RoundNo, r.GroupNo, (IReadOnlyList<long>)r.EntitledPilotNos))];
            }

            if (replay.ParallelRun?.ScoredWindowAssertion is { } window)
            {
                scoredWindows[entry.Slug] = window.Rounds;
            }

            if (replay.ParallelRun?.LandingInstrument is { } tape)
            {
                landingTapes[entry.Slug] = (tape.Instrument, tape.TapeFile);
            }

            if (replay.ParallelRun?.PenaltyInfractions is { Count: > 0 } mapped)
            {
                penaltyInfractions[entry.Slug] = mapped.ToDictionary(m => m.TaskNo, m => m.InfractionType);
            }

            if (replay.ParallelRun?.SkipParityRoundBinds is { Value: true })
            {
                skipBinds.Add(entry.Slug);
            }
        }

        return new ResolvedTables(
            roundBinds, prescriptionOnly, flightLess, sameRoundReflights, scoredWindows, landingTapes, skipBinds, penaltyInfractions);
    }
}
