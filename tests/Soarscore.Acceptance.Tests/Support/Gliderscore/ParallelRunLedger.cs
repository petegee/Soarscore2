// A parallel-run ledger states that one (fixture, seed class) pair differs from GliderScore by exactly
// the triaged set. It has its own schema and comparator and is never merged with divergences.json.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

/// <summary>One (fixture, seed class) pair's parallel-run ledger.</summary>
public sealed record ParallelRunLedger(
    ParallelRunPair Pair,
    ParallelRunSeedClass SeedClass,
    ParallelRunProvenance Provenance,
    IReadOnlyList<ParallelRunDifferenceEntry> TriagedDifferences);

/// <summary>Pair identity: fixture slug + seed slug (the seed JSON file name without extension).</summary>
public sealed record ParallelRunPair(string Fixture, string Seed);

/// <summary>The seed class's own name and version, so parallel-run artifacts are self-describing.</summary>
public sealed record ParallelRunSeedClass(string Name, string Version);

/// <summary>The P4 disclosure block (decision 1).</summary>
public sealed record ParallelRunProvenance(
    IReadOnlyList<ParallelRunParameterBinding> ParameterBindings,
    IReadOnlyList<ParallelRunMetricMapping> MetricMappings,
    IReadOnlyList<string> Notes,
    // The optional trailing members are null-tolerant: a ledger that omits one still deserialises.
    // The comparator checks scored window, instruments and derived metrics against the actual run.
    int? ScoredWindowRounds = null,
    IReadOnlyList<ParallelRunDerivedMetric>? DerivedMetrics = null,
    IReadOnlyList<ParallelRunDeclaredInstrument>? DeclaredInstruments = null,
    // ExcludedOracleCells declares the oracle cells the run deliberately never compares.
    IReadOnlyList<ParallelRunExcludedCell>? ExcludedOracleCells = null);

/// <summary>One seed parameter bound from the comp's actual config, with its derivation.</summary>
public sealed record ParallelRunParameterBinding(string Parameter, decimal Value, string Derivation);

/// <summary>A seed-declared metric the foil never recorded, with its seed-declared
/// whenNotRecorded value (<paramref name="Resolved"/>), checked against the adopted definition.</summary>
public sealed record ParallelRunMetricMapping(
    string Metric,
    JsonElement Resolved,
    string Mechanism,
    string Justification);

/// <summary>A seed metric captured from a foil column under the seed's own name, with the
/// derivation rule and its rulebook justification. Landing readings are declared instruments.</summary>
public sealed record ParallelRunDerivedMetric(
    string Metric,
    string Source,
    string Derivation,
    string Justification);

/// <summary>A declared reading instrument: <paramref name="Instrument"/> reads <paramref name="Metric"/>
/// on <paramref name="TapeSlug"/>'s scale, under rule <paramref name="Clause"/> (e.g. NZ.2.4.4).</summary>
public sealed record ParallelRunDeclaredInstrument(
    string Instrument,
    string Metric,
    string TapeSlug,
    string Clause);

/// <summary>An oracle cell the run never compares, such as a GS phantom row the seed run cannot
/// produce. <paramref name="PilotNo"/> is a number or "*"; <paramref name="Reason"/> is unverified.</summary>
public sealed record ParallelRunExcludedCell(
    int Round,
    int Group,
    JsonElement? PilotNo,
    string Reason,
    int? Task = null)
{
    /// <summary>True when this cell declares the given oracle cell. A null task covers every task;
    /// a cell with no pilot covers nothing, so a typo fails loudly instead of shrinking scope.</summary>
    public bool Covers(int taskNo, int roundNo, int groupNo, long pilotNo) =>
        (Task is null || Task == taskNo)
        && Round == roundNo && Group == groupNo
        && PilotNo is { } pilot && (
            pilot.ValueKind == JsonValueKind.Number && pilot.TryGetInt64(out var n) && n == pilotNo
            || pilot.ValueKind == JsonValueKind.String && pilot.GetString() == "*");

    /// <summary>Refuses a task-less excluded cell in a multi-task fixture: it
    /// would silently exclude the same cell of every task.</summary>
    public void RequireTask(string slug, bool multiTask)
    {
        if (multiTask && Task is null)
        {
            throw new InvalidOperationException(
                $"Fixture '{slug}' flies several tasks per round, but the excluded oracle cell "
                + $"r{Round}/g{Group} p{PilotToken()} names no task — name it (field task).");
        }
    }

    /// <summary>The pilot token as written ("13" or "*"), for provenance break lines.</summary>
    public string PilotToken()
    {
        if (PilotNo is not { } pilot || pilot.ValueKind != JsonValueKind.Number)
        {
            return PilotNo?.GetString() ?? "(none)";
        }

        return pilot.TryGetInt64(out var n) ? n.ToString(CultureInfo.InvariantCulture) : pilot.GetRawText();
    }
}

/// <summary>One declared score cell or ranking line the two sides differ on, pinned exact-decimal.
/// Either side may be null where the comparator emits null; ranking lines use round and group 0.</summary>
public sealed record ParallelRunExpectedCell(
    int Round,
    int Group,
    long PilotNo,
    decimal? Gs,
    decimal? Seed,
    int? Task = null,
    int ReFlight = 0)
{
    /// <summary>True when task and re-flight number match; a task-less cell covers any task.</summary>
    public bool CoversTask(GrainMismatch mismatch)
    {
        ArgumentNullException.ThrowIfNull(mismatch);

        return Task is null || Task == mismatch.TaskNo && ReFlight == mismatch.ReFlightNo;
    }
}

/// <summary>A declared difference the run does not produce: a stale expectation, which fails
/// in every mode.</summary>
public sealed record ParallelRunMissingCell(
    string Grain,
    ParallelRunExpectedCell Cell,
    string EntryDifference);

/// <summary>One triaged difference with its exact cell set, matched in both directions. Disposition
/// "permanent" is reported but never fails strict mode; "pending" (or none) does.</summary>
public sealed record ParallelRunDifferenceEntry(
    int TriageKind,
    string Grain,
    int? Round,
    int? Group,
    JsonElement? PilotNo,
    string Difference,
    string Citation,
    string? Disposition = null,
    IReadOnlyList<ParallelRunExpectedCell>? Cells = null,
    int? Task = null)
{
    /// <summary>True for a permanent entry; any token but pending/permanent throws, so a typo cannot
    /// silently demote an entry.</summary>
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "Ledger parsing: lowercases the ledger JSON's authored 'disposition' token so the exhaustive switch matches the two legal spellings (\"pending\"/\"permanent\") regardless of the author's casing; the lowercase form is compared only against those two literals inside this accessor and is never displayed, persisted or matched case-sensitively elsewhere, and the disposition is a triage label read from this repo's own ledger file, not a security decision.")]
    public bool Permanent => (Disposition ?? "pending").ToLowerInvariant() switch
    {
        "pending" => false,
        "permanent" => true,
        var d => throw new InvalidOperationException(
            $"Parallel-run ledger entry has unknown disposition '{d}' (valid: pending, permanent): {Difference[..Math.Min(80, Difference.Length)]}"),
    };
    /// <summary>True when one of the declared <see cref="Cells"/> matches the mismatch's grain,
    /// identity and both pinned values. An entry with no cells covers nothing.</summary>
    public bool Covers(GrainMismatch mismatch)
    {
        ArgumentNullException.ThrowIfNull(mismatch);

        return Grain.Equals(mismatch.Grain, StringComparison.OrdinalIgnoreCase)
            && (Cells ?? []).Any(cell =>
                (Round is null || Round == cell.Round)
                && (Group is null || Group == cell.Group)
                && (Task is null || Task == cell.Task)
                && PilotCovers(cell.PilotNo)
                && cell.CoversTask(mismatch)
                && cell.Round == mismatch.RoundNo
                && cell.Group == mismatch.GroupNo
                && cell.PilotNo == mismatch.PilotNo
                && cell.Gs == mismatch.Expected
                && cell.Seed == mismatch.Ours);
    }

    /// <summary>True when the entry's scalar pilot scope contains the given pilot.</summary>
    private bool PilotCovers(long pilotNo) => PilotNo is not { } pilot
        || (pilot.ValueKind == JsonValueKind.Number && pilot.TryGetInt64(out var n) && n == pilotNo)
        || (pilot.ValueKind == JsonValueKind.String && pilot.GetString() == "*");

    /// <summary>Structural check run before matching: a bad disposition, an empty cell set or a cell
    /// outside the entry's scope throws, never passing as a quiet mismatch.</summary>
    public void ValidateCells(string slug = "", bool multiTask = false)
    {
        // Touch the disposition first: an unknown token must fail even on an
        // otherwise well-formed entry.
        _ = Permanent;

        if (Cells is not { Count: > 0 })
        {
            throw new InvalidOperationException(
                $"Parallel-run ledger entry ({Grain} r{Round?.ToString(CultureInfo.InvariantCulture) ?? "*"}/g{Group?.ToString(CultureInfo.InvariantCulture) ?? "*"}) "
                + "declares no expected cells — every triaged difference must declare its exact witnessed "
                + "difference set (cell identities with pinned GS and seed-run values).");
        }

        foreach (var cell in Cells)
        {
            if (multiTask && cell.Task is null && DivergenceEntry.IsCellGrain(Grain))
            {
                throw new InvalidOperationException(
                    $"Fixture '{slug}' flies several tasks per round, but a parallel-run ledger cell "
                    + $"({Grain} r{cell.Round}/g{cell.Group} p{cell.PilotNo}) names no task — name it (field task).");
            }

            if (Round is not null && Round != cell.Round
                || Group is not null && Group != cell.Group
                || Task is not null && Task != cell.Task
                || !PilotCovers(cell.PilotNo))
            {
                throw new InvalidOperationException(
                    $"Parallel-run ledger entry ({Grain} r{Round?.ToString(CultureInfo.InvariantCulture) ?? "*"}/g{Group?.ToString(CultureInfo.InvariantCulture) ?? "*"} "
                    + $"p{PilotToken()}) declares cell r{cell.Round}/g{cell.Group} p{cell.PilotNo} outside its own "
                    + "scope — a declared cell outside its entry's scope is a typo; widen the entry's scope "
                    + "or move the cell.");
            }
        }
    }

    /// <summary>The pilot token as written ("13" or "*"), for report lines.</summary>
    public string PilotToken()
    {
        if (PilotNo is not { } pilot || pilot.ValueKind != JsonValueKind.Number)
        {
            return PilotNo?.GetString() ?? "(none)";
        }

        return pilot.TryGetInt64(out var n) ? n.ToString(CultureInfo.InvariantCulture) : pilot.GetRawText();
    }
}

/// <summary>Loads one (fixture, seed class) pair's ledger from the fixture's parallel-run folder,
/// case-insensitively like the fixture JSON.</summary>
public static class ParallelRunLedgerLoader
{
    private static readonly JsonSerializerOptions LedgerJson = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public static ParallelRunLedger Load(string fixtureSlug, string seedSlug)
    {
        var path = PathFor(fixtureSlug, seedSlug);

        if (!File.Exists(path))
        {
            throw new InvalidOperationException(
                $"Parallel-run ledger for pair ({fixtureSlug}, {seedSlug}) has no file at {path}.");
        }

        return JsonSerializer.Deserialize<ParallelRunLedger>(File.ReadAllText(path), LedgerJson)
            ?? throw new InvalidOperationException($"Parallel-run ledger '{path}' deserialised to null.");
    }

    public static string PathFor(string fixtureSlug, string seedSlug) =>
        Path.Combine(FixtureLoader.ResolveCorpusDirectory(), fixtureSlug, "parallel-run", $"{seedSlug}.json");
}
