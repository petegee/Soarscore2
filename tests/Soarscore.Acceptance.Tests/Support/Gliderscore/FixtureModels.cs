// Deserialised shapes of GliderScore fixture JSON: only the columns read, with their own
// options. The class definition alone uses the ingestion options.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

// The schedule tables and F3K family row are nullable: duration fixtures carry neither.

public sealed record CompetitionFile(
    CompetitionIdentity Identity,
    CompetitionScoring Scoring,
    FamilyRowsTable FamilyRows,
    ScheduleTablesTable? ScheduleTables = null,
    TriageTable? Triage = null);

/// <summary>
/// The GliderScore Comps row's team switches; nullable, as an absent switch never fired.
/// </summary>
public sealed record TriageTable(bool? UseTeams, bool? UseTeamProtection, int? NbrForTeamScore);

public sealed record FamilyRowsTable(DurFamilyRow? Dur = null, F3KFamilyRow? F3K = null, SpdFamilyRow? Spd = null);

/// <summary>
/// F3B Speed's family row: timekeepers per run and decimals; unmodelled counts are refused.
/// </summary>
public sealed record SpdFamilyRow(int SpdNumberOfTimekeepers, int SpdDecimalsForTiming);

/// <summary>
/// F3K family row, unread: its presence marks an F3K fixture.
/// </summary>
public sealed record F3KFamilyRow(int CompNo);

/// <summary>
/// Per-round task schedules: F3K by task, F5K by task and nominal launch height.
/// </summary>
public sealed record ScheduleTablesTable(
    F3KTaskByRoundTable? F3KTaskByRound = null,
    F5KTaskAndRefHeightByRoundTable? F5KTaskAndRefHeightByRound = null);

public sealed record F3KTaskByRoundTable(IReadOnlyList<F3KTaskRow> Rows);

/// <summary>One F3KTaskByRound row: round → GS task code ("G", "A(1)", …).</summary>
public sealed record F3KTaskRow(int RoundNo, string Task);

public sealed record F5KTaskAndRefHeightByRoundTable(IReadOnlyList<F5KTaskAndRefHeightRow> Rows);

/// <summary>
/// Round to GliderScore task code ("A"-"E") and nominal launch height in metres,
/// the origin of that round's launch bands.
/// </summary>
public sealed record F5KTaskAndRefHeightRow(int RoundNo, string Task, int RefHeight);

public sealed record CompetitionIdentity(
    int CompNo,
    string CompName,
    string GsCompClass,
    string CompDate);

// Recorded scoring knobs the harness never reads; nullable so none is invented.
public sealed record CompetitionScoring(
    int? GroupScoreOption,
    int? GroupScoreDecimals,
    int? RoundOrTruncate);

/// <summary>The Dur family row — the duration-curve parameters grain 1 needs.</summary>
public sealed record DurFamilyRow(
    decimal DurTargetTime,
    decimal DurPointsPerSecond,
    int DurNumberOfTimekeepers,
    int DurLndg,
    int DurFlightPenalty,
    int? F5JMotorRestartOption = null)
{
    /// <summary>Convenience accessor — competition.json nests family rows under "familyRows". Null when absent (F3K fixtures carry no Dur row).</summary>
    public static DurFamilyRow? Of(CompetitionFile competition)
    {
        ArgumentNullException.ThrowIfNull(competition);

        return competition.FamilyRows.Dur;
    }
}

public sealed record EntriesFile(CompPilotsTable CompPilots, PilotsTable Pilots);

[SuppressMessage("Performance", "CA1819:Properties should not return arrays",
    Justification = "Test-support data carrier: the deserialised CompPilots rows array is consumed with array syntax (.Rows.Length) by RecordingAGliderscoreFixtureSteps — a file outside this change's scope — so widening the property to IReadOnlyList<CompPilotRow> would break that caller; the array is deserialised once by System.Text.Json and never mutated or reassigned.")]
public sealed record CompPilotsTable(CompPilotRow[] Rows);

/// <summary>
/// Pilot number, GliderScore team number (0 is unassigned) and OmitFromTeamScore;
/// nullable so nothing is invented.
/// </summary>
public sealed record CompPilotRow(int PilotNo, int? Team, bool? OmitFromTeamScore);

public sealed record PilotsTable(IReadOnlyList<PilotRow> Rows);

public sealed record PilotRow(int PilotNo, string FirstName, string LastName);

[SuppressMessage("Performance", "CA1819:Properties should not return arrays",
    Justification = "Test-support data carrier: the deserialised Scores rows array flows into an array-typed helper outside this change's scope (SlotArmSelfCheck(ScoresRow[]) in RecordingAGliderscoreFixtureSteps) as well as sequence consumers, so widening the property to IReadOnlyList<ScoresRow> would break that caller; the array is deserialised once by System.Text.Json and never mutated or reassigned.")]
public sealed record ScoresRawFile(ScoresRow[] Rows);

/// <summary>
/// One persisted Scores row in exact decimals. Flight1..4 are optional detail strings; the
/// Updated flag is read only by the scored-window check.
/// </summary>
public sealed record ScoresRow(
    int TaskNo,
    int RoundNo,
    int GroupNo,
    int ReFlightNo,
    long PilotNo,
    int SeqNo,
    decimal Laps,
    decimal Time1Mins,
    decimal Time1Secs,
    decimal Time2Mins,
    decimal Time2Secs,
    decimal FlightScoreDeduction,
    decimal Landing,
    int Penalty,
    long OriginalRoundNo,
    string? Flight1 = null,
    string? Flight2 = null,
    string? Flight3 = null,
    string? Flight4 = null,
    string? Updated = null,
    bool F5JMotorReStarted = false);

public sealed record ExpectedScoresFile(IReadOnlyDictionary<string, ExpectedCell> Scores);

/// <summary>Keyed "{TaskNo}/{RoundNo}/{GroupNo}/{ReFlightNo}/{PilotNo}" per keyFormat.</summary>
public sealed record ExpectedCell(decimal RawScore, decimal NormalisedScore);

[SuppressMessage("Performance", "CA1819:Properties should not return arrays",
    Justification = "Test-support data carrier: the deserialised Ranks array is read with array syntax (.Ranks.Length) by Comparator and ParallelRunComparator — files outside this change's scope — so widening the property to IReadOnlyList<ExpectedRank> would break those callers; the array is deserialised once by System.Text.Json and never mutated or reassigned.")]
public sealed record ExpectedResultFile(
    ExpectedRank[] Ranks,
    // Optional snapshot oracle: totals, pre-drop totals, penalties, discards, window, lifecycle
    // and per-field availability. The comparator asserts exactly the available fields.
    IReadOnlyList<ExpectedPilotTotal>? Totals = null,
    IReadOnlyList<ExpectedUnrankedPilot>? UnrankedZeroOnly = null,
    ExpectedScoredWindow? ScoredWindow = null,
    string? Lifecycle = null,
    IReadOnlyList<int>? ExcludedRounds = null,
    IReadOnlyList<ExpectedPreDropTotal>? PreDropTotals = null,
    IReadOnlyList<ExpectedPilotPenalty>? Penalties = null,
    IReadOnlyList<ExpectedPilotDiscards>? Discards = null,
    IReadOnlyList<ResultFieldAvailability>? FieldAvailability = null);

/// <summary>gs_01 — one pilot's declared final/progressive total, exact-decimal.</summary>
public sealed record ExpectedPilotTotal(long PilotNo, decimal Total);

/// <summary>A registered pilot who never flew, left unranked with total zero; explicit so
/// an extra ranked competitor still fails.</summary>
public sealed record ExpectedUnrankedPilot(long PilotNo, decimal Total);

/// <summary>gs_01 — the source window, inclusive fixture RoundNos.</summary>
public sealed record ExpectedScoredWindow(int FirstRound, int LastRound);

/// <summary>
/// A pilot's aggregate before drops and aggregate penalties, exact decimal.
/// </summary>
public sealed record ExpectedPreDropTotal(long PilotNo, decimal Total);

/// <summary>
/// A pilot's aggregate penalty deduction, non-negative and explicit even when zero.
/// </summary>
public sealed record ExpectedPilotPenalty(long PilotNo, decimal Deduction);

/// <summary>
/// A pilot's discards: unit ("round" or "task"), RoundNos and values (ascending, empty if
/// none). Unevidenced sets are declared unavailable.
/// </summary>
public sealed record ExpectedPilotDiscards(
    long PilotNo,
    string Unit,
    IReadOnlyList<int> DroppedRounds,
    IReadOnlyList<decimal> DroppedValues);

/// <summary>
/// A result field's availability: "available" is asserted, "unavailable" and
/// "inapplicable" never read as zero.
/// </summary>
public sealed record ResultFieldAvailability(string Field, string Status, string Reason);

/// <summary>Rank strings are "n" or "=n" (GS displayed rank, HiddenRanking aside).</summary>
public sealed record ExpectedRank(long PilotNo, string Rank);

/// <summary>
/// Optional GliderScore team standings (expected-teams.json). Ranks are "n" or "=n";
/// CountedPilots compare as a set.
/// </summary>
public sealed record ExpectedTeamsFile(
    string Source,
    string? VerifiedAgainst,
    string KeyFormat,
    IReadOnlyList<string> Notes,
    IReadOnlyList<TeamStandingOracle> Standings);

/// <summary>One GS team-ladder standing, keyed by GS team number (keyFormat).</summary>
public sealed record TeamStandingOracle(
    int Team,
    string Rank,
    decimal TeamScore,
    IReadOnlyList<long> CountedPilots);

/// <summary>
/// One accepted divergence. "permanent" never fails strict mode, "pending" does; matched on
/// typed fields (numeric, documentary scope, unsupported comparison), never prose.
/// </summary>
public sealed record DivergenceEntry(
    string Grain,
    int? Round,
    int? Group,
    JsonElement? PilotNo,
    string Reason,
    string? Disposition = null,
    string? Kind = null,
    decimal? Ours = null,
    decimal? Expected = null,
    string? Evidence = null,
    int? Task = null,
    int? ReFlight = null)
{
    /// <summary>
    /// True when the entry's task and re-flight scope contains the mismatch's; a task-less
    /// entry covers any task, a named task its original cells.
    /// </summary>
    public bool CoversTask(GrainMismatch mismatch)
    {
        ArgumentNullException.ThrowIfNull(mismatch);

        return Task is null || Task == mismatch.TaskNo && (ReFlight ?? 0) == mismatch.ReFlightNo;
    }

    /// <summary>
    /// Throws when a multi-task fixture's cell entry names no task, since two tasks can share
    /// a (round, group, pilot).
    /// </summary>
    public void RequireTask(string slug, bool multiTask)
    {
        if (multiTask && Task is null && IsCellGrain(Grain))
        {
            throw new InvalidOperationException(
                $"Fixture '{slug}' flies several tasks per round, but its ledger entry ({Grain} "
                + $"r{Round?.ToString(CultureInfo.InvariantCulture) ?? "*"}/g{Group?.ToString(CultureInfo.InvariantCulture) ?? "*"} "
                + $"p{PilotToken()}) names no task — name it (field task).");
        }
    }

    internal static bool IsCellGrain(string grain) =>
        grain.Equals("raw", StringComparison.OrdinalIgnoreCase)
        || grain.Equals("normalised", StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the entry names this pilot, or "*" for all pilots.</summary>
    public bool Covers(long pilotNo) => PilotNo is { } p && (
        p.ValueKind == JsonValueKind.Number && p.TryGetInt64(out var n) && n == pilotNo
        || p.ValueKind == JsonValueKind.String && p.GetString() == "*");

    /// <summary>
    /// The entry's expectation kind; absent reads as numeric, and any unknown token throws so a
    /// typo cannot change the claim.
    /// </summary>
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "Ledger-token parsing: lowercases the divergences.json-authored 'kind' token so the exhaustive switch matches the four legal spellings (numeric, excludedOracleCell, syntheticSlot, unsupportedComparison) regardless of the fixture author's casing; the invariant-cased form is compared only against those literals in this accessor, an unknown token throws naming the entry, and nothing case-sensitive or security-relevant consumes it.")]
    public string KindNormalized => (Kind ?? "numeric").ToLowerInvariant() switch
    {
        "numeric" => "numeric",
        "excludedoraclecell" => "excludedOracleCell",
        "syntheticslot" => "syntheticSlot",
        "unsupportedcomparison" => "unsupportedComparison",
        _ => throw new InvalidOperationException(
            $"Ledger entry has unknown kind '{Kind}' (valid: numeric, excludedOracleCell, syntheticSlot, "
            + $"unsupportedComparison): {Reason[..Math.Min(80, Reason.Length)]}"),
    };

    /// <summary>True for a documentary entry (every kind except numeric).</summary>
    public bool IsDocumentary => KindNormalized is not "numeric";

    /// <summary>
    /// Throws unless a numeric entry pins both exact-decimal sides; a claim without values is
    /// an authoring bug.
    /// </summary>
    public void RequirePins()
    {
        if (KindNormalized is not "numeric")
        {
            return;
        }

        if (Grain.Equals("discard", StringComparison.OrdinalIgnoreCase))
        {
            // A discard mismatch compares identities, not values, so it pins no values; it
            // must name one pilot, since a wildcard would excuse any pilot's drops.
            if (PilotNo is not { ValueKind: JsonValueKind.Number })
            {
                throw new InvalidOperationException(
                    $"Ledger entry (discard r{Round?.ToString(CultureInfo.InvariantCulture) ?? "*"}) "
                    + $"names pilot {PilotToken()}: a discard entry needs a concrete pilot number.");
            }

            return;
        }

        // The ranking grain's tie-group lines carry null on the side that
        // excludes the pilot, so a ranking entry may pin one null side but not both.
        var isRanking = Grain.Equals("ranking", StringComparison.OrdinalIgnoreCase);
        if (isRanking ? Ours is null && Expected is null : Ours is null || Expected is null)
        {
            throw new InvalidOperationException(
                $"Ledger entry ({Grain} r{Round?.ToString(CultureInfo.InvariantCulture) ?? "*"}/g{Group?.ToString(CultureInfo.InvariantCulture) ?? "*"} "
                + $"p{PilotToken()}) claims kind 'numeric' but pins no values — a numeric difference "
                + "must pin both SoarScore (ours) and GliderScore (expected) exact-decimal values.");
        }
    }

    /// <summary>
    /// True when the entry names the mismatch's cell with equal pinned values;
    /// documentary entries never cover a computed mismatch.
    /// </summary>
    public bool CoversGrainRoundGroupPilot(GrainMismatch mismatch) =>
        CoversMismatch(mismatch);

    /// <summary>
    /// Numeric entries match grain, scope, pilot and both values; documentary ones never.
    /// </summary>
    public bool CoversMismatch(GrainMismatch mismatch)
    {
        ArgumentNullException.ThrowIfNull(mismatch);

        if (KindNormalized is not "numeric")
        {
            return false;
        }

        return Grain.Equals(mismatch.Grain, StringComparison.OrdinalIgnoreCase)
            && (Round is null || Round == mismatch.RoundNo)
            && (Group is null || Group == mismatch.GroupNo)
            && CoversTask(mismatch)
            && (PilotNo is null || Covers(mismatch.PilotNo))
            && Ours == mismatch.Ours
            && Expected == mismatch.Expected;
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

    /// <summary>True for a permanent entry; any token but pending/permanent throws, so a typo
    /// cannot demote it.</summary>
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "Ledger-token parsing: lowercases the divergences.json-authored 'disposition' token so the exhaustive switch matches the two legal spellings (\"pending\"/\"permanent\") regardless of the fixture author's casing; the invariant-cased form is compared only against those literals in this accessor, an unknown token throws naming the entry, and the disposition is a triage label, never a security decision.")]
    public bool Permanent => (Disposition ?? "pending").ToLowerInvariant() switch
    {
        "pending" => false,
        "permanent" => true,
        var d => throw new InvalidOperationException(
            $"Ledger entry has unknown disposition '{d}' (valid: pending, permanent): {Reason[..Math.Min(80, Reason.Length)]}"),
    };
}

/// <summary>One loaded fixture — everything the replay and comparison need.</summary>
public sealed record GliderscoreFixture(
    string Slug,
    string Directory,
    CompetitionFile Competition,
    EntriesFile Entries,
    ScoresRawFile ScoresRaw,
    ExpectedScoresFile ExpectedScores,
    ExpectedResultFile ExpectedResult,
    IReadOnlyList<DivergenceEntry> Divergences,
    ClassDefinition Definition,
    // Null when the fixture carries no expected-teams.json.
    ExpectedTeamsFile? ExpectedTeams = null)
{
    /// <summary>True when a round flies more than one task (F3B), read from the distinct GliderScore TaskNo values.</summary>
    public bool IsMultiTask => ScoresRaw.Rows.Select(r => r.TaskNo).Distinct().Skip(1).Any();
}
