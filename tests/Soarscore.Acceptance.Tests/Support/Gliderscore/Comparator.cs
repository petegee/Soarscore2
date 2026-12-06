// kanban/completed/gliderscore-replay-and-compare-harness.md WI-1 — the
// compare half of the steel thread (decision D6): exact decimal comparison at
// three grains, NO tolerance anywhere, minus a committed per-fixture divergence
// ledger that starts EMPTY.
//
//   grain 1 (raw)     — GS's persisted Scores.RawScore vs our composed
//                       pre-normalisation value. ONE mechanism serves ALL
//                       fixtures (http-grain-one-metric-bridge.md D1–D5): per
//                       round, GET /task-round-result — the same plumbing as
//                       grain 2 — takes each row's preNormalisationScore (the
//                       engine's raw score after raw penalties, captured
//                       entering Normalise), and for Valid rows the resolved
//                       round task's ScoreNormalised terms are evaluated
//                       against each slot's DECODED flight metrics and added
//                       onto it. The metrics come from the replayed entry
//                       streams — every flight of the slot's entry, D2-guarded
//                       to be selection-equivalent, decoded exactly as
//                       FlightInterpreter.Interpret builds them (resolved
//                       metrics + the flight.sequence intrinsic) without
//                       calling Interpret. One semantic mapping is applied:
//                       under the arithmetic story's D1 arrangement the
//                       landing lookup lives in ScoreNormalised, while GS
//                       composes landing INTO its persisted RawScore BEFORE
//                       normalising
//                       (resolve-gliderscore-scoring-arithmetic.md D1 —
//                       NS = NormTime + landing). The comparator therefore
//                       adds the ScoreNormalised terms' contributions onto the
//                       fetched pre-normalisation raw so both sides speak GS's
//                       composition; the engine's own evaluation of those same
//                       terms is exercised end-to-end by grain 2. Raw-stage
//                       entry-penalty deductions remain parked
//                       (kanban/completed/entry-scoped-deduct-points-penalties-inert.md);
//                       if one ever lands, that is a new triage.
//   grain 2 (normalised) — GS NormalisedScore vs GET /task-round-result per
//                       round. CompetitorTaskResultView.RawScore carries the
//                       POST-normalisation value (NormalisationEngine.cs line 151
//                       overwrites TaskResult.RawScore), which is exactly what
//                       the oracle column holds.
//   grain 3 (ranking) — expected-result.json rank strings vs GET
//                       /competition-result placings. Our placing n matches
//                       oracle "n" AND "=n"; every "=n" group must contain
//                       exactly the set of pilots we place at n (RankingEngine
//                       shares the numeric place among ties, which is what "=n"
//                       records — story trap 3 notes GS's extra RawScore
//                       secondary key may fire elsewhere; triage then, not now).
//
// Oracle decimals are parsed as System.Decimal straight from the JSON literals
// and compared with == (D6: binary32-widened oracle values repr clean at their
// written decimal count; a tolerance big enough to absorb float32 noise would
// mask exactly the bugs this harness exists to catch).
//
// WI-5 adds three SELF-CHECKS around the same machinery (no production change):
//
//   • conservation — per competitor, exactly:
//         Σ our grain-2 normalised cells            (every /task-round-result row,
//                                                   destination-keyed: CountsFor ?? own round)
//       − Σ contributions of the engine's DROPPED cells
//       − aggregate-penalty deductions              (f3k-sample-comp's −100s)
//         == the competitor's /competition-result Score,
//     and the Disqualified flags agree. The dropped set is the ENGINE'S OWN
//     decision: these very cells are arranged into TaskRoundScores exactly as
//     ScoreCompetition arranges them and folded through ScoringService.Aggregate,
//     whose PhaseScores.DroppedScores carries what its policy removed — the
//     harness never re-implements a tie-break (story trap 2). The identity is
//     stated purely over OUR data, so f3j-international's ledgered phantom
//     cells (never replayed) stand on neither side and need no subtraction;
//     the D6 ledger remains the grain comparisons' business alone. What it
//     catches: a pilot→competitor mapping slip anywhere in the harness
//     (per-competitor sums go asymmetric), a future aggregation/drop/penalty
//     regression that keeps every cell value intact but corrupts totals, and
//     drift between the two read paths (/task-round-result vs
//     /competition-result).
//
//   • ledger strictness — the compare tail (ledger subtraction + report
//     assembly) is extracted into public Comparator.BuildReport so the
//     self-test can drive it against a synthetic mismatch: fails unledgered,
//     passes only under exactly its own ledger entry, still fails under an
//     entry naming someone else.
//
//   • ConservationBreak / ComparisonReport.ConservationTable surface the
//     conservation verdict in the same diff-table spirit as the grains.
//
// seed-definition-parallel-run.md WI-2 adds a COMPANION compare surface beside
// this one: ParallelRunComparator.cs (same folder) runs the seed-run's
// difference set through the SAME three-grain machinery — the normalised and
// ranking walks below are reused as-is (widened private → internal, behaviour
// untouched) — but NOT through this file's ledger subtraction: the parallel-run
// ledger is a different contract (distinct schema, never merged, story law),
// and its raw grain compares the seed-run's pre-normalisation score AS
// PRODUCED, where grain 1 here composes ScoreNormalised terms so both sides
// speak GS's composition (D1 — the parity engine-equivalence arrangement).
// The parity path itself is byte-identical in behaviour.

using System.Collections.Immutable;
using System.Globalization;
using Soarscore.Application;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;

// Both namespaces declare a TaskRoundState (the write-side aggregate's and the
// scoring pipeline's) and both are imported above; alias them apart for
// the conservation check's state collapse.
using CompetitionTaskRoundState = Soarscore.Domain.Competitions.TaskRoundState;
using ScoringTaskRoundState = Soarscore.Domain.Scoring.TaskRoundState;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

/// <summary>One unledgered difference. Delta is Ours − Expected where both exist.</summary>
public sealed record GrainMismatch(
    string Grain,
    long PilotNo,
    int RoundNo,
    int GroupNo,
    decimal? Ours,
    decimal? Expected,
    string Detail,
    int? TaskNo = null,
    int ReFlightNo = 0)
{
    public string Delta =>
        Ours is { } ours && Expected is { } expected ? (ours - expected).ToString(CultureInfo.InvariantCulture) : "n/a";
}

/// <summary>
/// One conservation violation (WI-5): the competitor's kept-cell sum minus
/// dropped contributions minus aggregate penalties did not reproduce the
/// published final score (or the Disqualified flags disagreed).
/// ExpectedFinal = AggregateAfterDrops − PenaltyDeduction; Actual is what
/// /competition-result published.
/// </summary>
public sealed record ConservationBreak(
    string CompetitorRef,
    decimal CellSum,
    decimal DroppedSum,
    decimal AggregateAfterDrops,
    decimal PenaltyDeduction,
    decimal ExpectedFinal,
    decimal ActualFinal,
    bool ExpectedDisqualified,
    bool ActualDisqualified)
{
    public string Detail =>
        $"expected {ExpectedFinal} (aggregate {AggregateAfterDrops} − penalties {PenaltyDeduction}) "
        + $"but /competition-result says {ActualFinal}"
        + ((ExpectedDisqualified, ActualDisqualified) switch
        {
            (true, false) => " and engine disqualification was not published",
            (false, true) => " but engine recorded no disqualification",
            _ => "",
        }) + $"; Σ cells {CellSum} − dropped {DroppedSum} = aggregate {AggregateAfterDrops}.";
}

/// <summary>
/// teams-mvp.md WI-9 — one team-grain deviation: a standing that does not
/// match the MVP classification contract applied to the oracle-verified
/// individual result (contributors, totals, tie-break evidence, member
/// states, order or shared places), or — grow-corpus-team-parity-fixtures.md
/// WI-1D — one that does not match the fixture's GS team-ladder oracle
/// (expected-teams.json; f3j-international now carries a reconstructed,
/// transcript-verified one, and the ladder grain compares our derived
/// standings against it). No ledger entry ever excuses this grain: where the
/// fixture's declared team method is not the MVP's, neither comparison runs
/// at all (T1), so a mismatch here is always a defect, never a triaged
/// divergence.
/// </summary>
public sealed record TeamMismatch(string Team, string Detail);

public sealed record ComparisonReport(
    IReadOnlyList<GrainMismatch> RawMismatches,
    IReadOnlyList<GrainMismatch> NormalisedMismatches,
    IReadOnlyList<GrainMismatch> RankingMismatches,
    IReadOnlyList<TeamMismatch> TeamGrainMismatches,
    IReadOnlyList<ConservationBreak> ConservationBreaks,
    int RawCellsCompared,
    int NormalisedCellsCompared,
    int RankingPilotsCompared,
    int OracleCells,
    int TeamsCompared = 0,
    int LadderStandingsCompared = 0,
    // gs-ledger-modes.md WI-2 — pending ledger entries that covered NO
    // pre-subtraction mismatch: a discharged divergence lingering in the
    // ledger. Permanent entries are exempt (T1 is documentary by design;
    // D5/R1 witness but are not required to). Defaulted so the self-check
    // and any earlier caller compile unchanged.
    IReadOnlyList<DivergenceEntry>? UnwitnessedLedgerEntries = null,
    // gs_03_exact-divergence-contracts.md — documentary scope breaks: an
    // unsupported-comparison entry whose declared method now runs (or never
    // applied). Unlike unwitnessed entries these never witness a computed
    // mismatch by design, so they fail here instead. Defaulted like above.
    IReadOnlyList<string>? LedgerScopeBreaks = null,
    // The fixture flies more than one GliderScore task: the failure table
    // then carries task and re-flight columns.
    bool IsMultiTask = false)
{
    private readonly IReadOnlyList<DivergenceEntry> unwitnessedLedgerEntries =
        UnwitnessedLedgerEntries ?? [];
    private readonly IReadOnlyList<string> ledgerScopeBreaks =
        LedgerScopeBreaks ?? [];

    /// <summary>gs-ledger-modes.md WI-2 — the pending entries whose divergence
    /// no longer fires. Never empty-tolerated: a discharged entry is removed
    /// from the ledger, not silently carried.
    /// <para>
    /// gs_03 — every numeric, excluded-cell and synthetic-slot entry must
    /// witness a live computed mismatch of its own shape, whatever its
    /// disposition (a resolved permanent numerical difference fails its stale
    /// expectation in every mode). Unsupported-comparison entries never
    /// witness: they are validated as <see cref="LedgerScopeBreaks"/> instead.
    /// </para>
    /// </summary>
    public IReadOnlyList<DivergenceEntry> UnwitnessedLedgerEntries => this.unwitnessedLedgerEntries;

    /// <summary>gs_03 — documentary scope breaks (see the record parameter).
    /// Fails in every mode: a stale documentary claim is a discharged
    /// divergence, never a silent carry.</summary>
    public IReadOnlyList<string> LedgerScopeBreaks => this.ledgerScopeBreaks;
    public bool AllGrainsExact =>
        RawMismatches.Count == 0
        && NormalisedMismatches.Count == 0
        && RankingMismatches.Count == 0
        && TeamGrainMismatches.Count == 0;

    /// <summary>WI-5 — the conservation self-check held for every competitor.</summary>
    public bool Conserves => ConservationBreaks.Count == 0;

    /// <summary>The ONE diff table (D6): pilot × round × grain, ours / expected / delta.</summary>
    public string DiffTable()
    {
        var all = RawMismatches.Concat(NormalisedMismatches).Concat(RankingMismatches).ToList();

        // A multi-task fixture names each cell's GliderScore task and re-flight
        // number, so two scores of one (round, group, pilot) stay apart.
        var named = IsMultiTask;

        var lines = new List<string>
        {
            $"GliderScore replay comparison failed — {all.Count} unledgered mismatch(es):",
            named
                ? "grain       | round | group | pilot | ours     | expected | delta    | task | refl"
                : "grain       | round | group | pilot | ours     | expected | delta",
            named
                ? "------------|-------|-------|-------|----------|----------|----------|------|-----"
                : "------------|-------|-------|-------|----------|----------|------",
        };

        lines.AddRange(all
            .OrderBy(m => m.Grain).ThenBy(m => m.TaskNo).ThenBy(m => m.RoundNo).ThenBy(m => m.GroupNo)
            .ThenBy(m => m.ReFlightNo).ThenBy(m => m.PilotNo)
            .Select(m => string.Format(
                CultureInfo.InvariantCulture,
                named ? "{0,-11} | {1,5} | {2,5} | {3,5} | {4,-8} | {5,-8} | {6,-8} | {7,4} | {8,4}"
                      : "{0,-11} | {1,5} | {2,5} | {3,5} | {4,-8} | {5,-8} | {6}",
                m.Grain, m.RoundNo, m.GroupNo, m.PilotNo,
                m.Ours?.ToString(CultureInfo.InvariantCulture) ?? "(none)",
                m.Expected?.ToString(CultureInfo.InvariantCulture) ?? "(none)",
                m.Delta,
                m.TaskNo?.ToString(CultureInfo.InvariantCulture) ?? "-",
                m.ReFlightNo)));

        // WI-9 — the team grain's deviations are prose-shaped (a contributor
        // set, a tie-break value), so they ride the same report under the
        // score-grain table rather than being forced into its numeric columns.
        // grow-corpus-team-parity-fixtures.md WI-1D — the GS team-ladder
        // grain's deviations ride the same list; when it ran, the header
        // names how many oracle standings it compared.
        if (TeamGrainMismatches.Count > 0)
        {
            lines.Add("");
            lines.Add(
                $"team grain — {TeamGrainMismatches.Count} unledgered mismatch(es) over {TeamsCompared} standing(s)"
                + (LadderStandingsCompared > 0
                    ? $" (GS team-ladder grain compared {LadderStandingsCompared} standing(s))"
                    : "") + ":");
            lines.AddRange(TeamGrainMismatches
                .OrderBy(m => m.Team, StringComparer.Ordinal)
                .ThenBy(m => m.Detail, StringComparer.Ordinal)
                .Select(m => $"  team {m.Team}: {m.Detail}"));
        }

        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>The WI-5 conservation verdict in the same diff-table spirit.</summary>
    public string ConservationTable()
    {
        var invariant = CultureInfo.InvariantCulture;

        var lines = new List<string>
        {
            $"GliderScore replay conservation broken for {ConservationBreaks.Count} competitor(s) — "
            + "Σ kept grain-2 cells − dropped cells − aggregate penalties ≠ final score:",
            "competitor                            | cells   | -dropped | =agg     | -pen     | expected | actual",
            "--------------------------------------|---------|----------|----------|----------|----------|-------",
        };

        lines.AddRange(ConservationBreaks
            .OrderBy(b => b.CompetitorRef, StringComparer.Ordinal)
            .Select(b => string.Format(
                invariant,
                "{0,-37} | {1,-7} | {2,-8} | {3,-8} | {4,-8} | {5,-8} | {6}",
                b.CompetitorRef,
                b.CellSum.ToString(invariant),
                b.DroppedSum.ToString(invariant),
                b.AggregateAfterDrops.ToString(invariant),
                b.PenaltyDeduction.ToString(invariant),
                b.ExpectedFinal.ToString(invariant),
                b.ActualFinal.ToString(invariant))));

        return string.Join(Environment.NewLine, lines);
    }
}

public static class Comparator
{
    public static async Task<ComparisonReport> CompareAsync(
        GliderscoreFixture fixture, ReplayOutcome outcome, IEventStore eventStore, HttpClient client)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(outcome);
        ArgumentNullException.ThrowIfNull(eventStore);
        ArgumentNullException.ThrowIfNull(client);

        var competition = await LoadCompetitionAsync(eventStore, outcome);
        var entries = await LoadEntriesAsync(eventStore, outcome);

        var rawMismatches = new List<GrainMismatch>();
        var normalisedMismatches = new List<GrainMismatch>();
        var rankingMismatches = new List<GrainMismatch>();
        var comparedRaw = new HashSet<string>();
        var comparedNormalised = new HashSet<string>();

        // WI-5 — grain 2's cells are collected as they are compared; the
        // collection carries grain 2's own destination-collision guard, and
        // the conservation self-check re-arranges the same read path through
        // ConservationByCompetitor (literal-record-f3k-sample-comp.md WI-4).
        var cellsByCompetitor = new Dictionary<CompetitorId, List<TaskRoundScore>>();

        // WI-2 (http-grain-one-metric-bridge.md D5): the classification split
        // is closed — EVERY fixture routes through the one HTTP bridge, which
        // composes the ScoreNormalised contribution onto the fetched
        // preNormalisationScore (D1).
        await CompareRawGrainViaHttpAsync(
            fixture, outcome, competition, entries, client, comparedRaw, rawMismatches);
        await CompareNormalisedGrainAsync(
            fixture, outcome, client, entries, competition.AdoptedRules.Definition, comparedNormalised,
            normalisedMismatches, cellsByCompetitor);

        // One fetch serves both the ranking grain and the conservation check.
        var finalScores = await GetAsync<CompetitionScoreView>(
            client, $"/competition-result?competitionRef={outcome.CompetitionId.Value}");
        CompareRankingGrain(fixture, outcome, finalScores, rankingMismatches);

        // gs_01 — the final/progressive totals grain (parity only): where the
        // oracle declares totals, every declared total must match our final
        // Score exactly. Placings alone cannot pass a placeholder-zero
        // discard — that shape publishes different totals at an identical
        // placing order, which this grain fails.
        CompareFinalTotalsGrain(fixture, outcome, finalScores, rankingMismatches);

        // teams-mvp.md WI-9 — the team grain, only where semantics overlap
        // (the fixture declared team scoring with the MVP's own method).
        var (teamMismatches, derivedStandings) =
            await CompareTeamGrainAsync(fixture, outcome, competition, finalScores, client);

        // grow-corpus-team-parity-fixtures.md WI-1D — the GS team-ladder
        // grain beside it: the same derived standings against the fixture's
        // expected-teams.json oracle. Its guard throws when an overlap
        // fixture lacks the oracle; its mismatches ride the same
        // TeamMismatch path (and the ledger never reaches either).
        var (ladderMismatches, ladderStandingsCompared) =
            await CompareTeamLadderGrainAsync(fixture, outcome, competition, client);

        // Ledgered divergences are SUBTRACTED (D6); the remainder must be empty.
        // Coverage is enforced symmetrically: an oracle cell we never compared,
        // or an our-cell with no oracle counterpart, is itself a mismatch.
        //
        // gs_01 — under an oracle-declared scored window the coverage universe
        // IS the window (the parallel-run window discipline, read from the
        // parity oracle contract): archived cells outside it are deliberately
        // uncompared — a declared scope, recorded in the oracle, never a
        // silent shrink. Source rows and persisted expected scores stay
        // intact; the window only scopes what this run claims to compare.
        var oracleUniverse = (fixture.ExpectedResult.ScoredWindow is { } scoredWindow
            ? fixture.ExpectedScores.Scores.Keys.Where(key => OracleRoundNo(key) <= scoredWindow.LastRound
                && OracleRoundNo(key) >= scoredWindow.FirstRound)
            : fixture.ExpectedScores.Scores.Keys).ToList();
        EnsureOracleCoverage(oracleUniverse, comparedRaw, "raw", rawMismatches);
        EnsureOracleCoverage(oracleUniverse, comparedNormalised, "normalised", normalisedMismatches);
        EnsureNoCellsOutsideWindow(fixture, comparedRaw, "raw", rawMismatches);
        EnsureNoCellsOutsideWindow(fixture, comparedNormalised, "normalised", normalisedMismatches);

        // WI-5 — conservation runs over OUR cells and the PUBLISHED finals,
        // independent of whether any grain matched: a break is evidence in its
        // own right, not a consequence of a grain mismatch.
        //
        // gs_02 — the rows are computed once and shared: the conservation
        // verdict below stays the internal consistency check, while the
        // complete-result grains read the same rows as the ACTUAL alongside
        // the /competition-result finals (the EXPECTED identities and values
        // always come from the fixture oracle, never from these rows).
        var conservationRows = await ConservationByCompetitor(outcome, eventStore, client);
        var conservationBreaks = BreaksOf(conservationRows);
        CompareCompleteResultGrains(fixture, outcome, finalScores, competition, conservationRows, rankingMismatches);

        var report = BuildReport(
            fixture,
            rawMismatches,
            normalisedMismatches,
            rankingMismatches,
            [.. teamMismatches.Concat(ladderMismatches)],
            conservationBreaks,
            comparedRaw.Count,
            comparedNormalised.Count,
            fixture.ExpectedResult.Ranks.Length,
            fixture.ExpectedScores.Scores.Count,
            teamMismatches.Count == 0 && derivedStandings is { } standings ? standings.Standings.Length : 0,
            ladderStandingsCompared);

        ComparedCellsRecorder.Record(fixture.Slug, "parity", new Dictionary<string, int>
        {
            ["raw"] = report.RawCellsCompared,
            ["normalised"] = report.NormalisedCellsCompared,
            ["ranking"] = report.RankingPilotsCompared,
            ["teams"] = report.TeamsCompared,
            ["teamLadder"] = report.LadderStandingsCompared,
        });

        return report;
    }

    /// <summary>
    /// The compare tail every caller shares: subtract the fixture's divergence
    /// ledger (D6) from each grain's mismatches and assemble the report. Public
    /// for the WI-5 ledger-strictness self-test, which drives it against a
    /// synthetic mismatch — fails unledgered, passes only under exactly its own
    /// ledger entry.
    /// </summary>
    public static ComparisonReport BuildReport(
        GliderscoreFixture fixture,
        IReadOnlyList<GrainMismatch> rawMismatches,
        IReadOnlyList<GrainMismatch> normalisedMismatches,
        IReadOnlyList<GrainMismatch> rankingMismatches,
        IReadOnlyList<TeamMismatch> teamMismatches,
        IReadOnlyList<ConservationBreak> conservationBreaks,
        int rawCellsCompared,
        int normalisedCellsCompared,
        int rankingPilotsCompared,
        int oracleCells,
        int teamsCompared = 0,
        int ladderStandingsCompared = 0)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        var rawRemainder = SubtractLedger(fixture, rawMismatches).ToList();
        var normalisedRemainder = SubtractLedger(fixture, normalisedMismatches).ToList();
        var rankingRemainder = SubtractLedger(fixture, rankingMismatches).ToList();

        // gs_03 — eager ledger validation: unknown disposition/kind tokens
        // and pin-less numeric entries fail loudly here, in every mode, even
        // on an otherwise green run. A typo must never silently demote an
        // entry or widen a claim.
        foreach (var entry in fixture.Divergences)
        {
            _ = entry.Permanent;
            _ = entry.KindNormalized;
            entry.RequirePins();
            entry.RequireTask(fixture.Slug, fixture.IsMultiTask);
        }

        // gs-ledger-modes.md WI-2 — the witnessing arm, widened by gs_03 to
        // every observed-difference entry whatever its disposition: numeric,
        // excluded-cell and synthetic-slot entries must each witness a live
        // computed mismatch OF THEIR OWN SHAPE (value pins for numeric, the
        // coverage-gap shape for excluded cells, the orphan-slot shape for
        // synthetic slots). A resolved permanent numerical difference fails
        // its stale expectation in every mode. Unsupported-comparison
        // entries never witness a computed mismatch by design — their
        // applicability is validated as scope breaks below.
        var preSubtraction = rawMismatches.Concat(normalisedMismatches).Concat(rankingMismatches).ToList();
        var unwitnessed = fixture.Divergences
            .Where(d => d.KindNormalized is not "unsupportedComparison"
                && !preSubtraction.Exists(m => LedgerWitnesses(d, m)))
            .ToList();

        var scopeBreaks = CheckLedgerScope(fixture, teamsCompared);

        return new ComparisonReport(
            RawMismatches: rawRemainder,
            NormalisedMismatches: normalisedRemainder,
            RankingMismatches: rankingRemainder,
            TeamGrainMismatches: teamMismatches,
            ConservationBreaks: conservationBreaks,
            RawCellsCompared: rawCellsCompared,
            NormalisedCellsCompared: normalisedCellsCompared,
            RankingPilotsCompared: rankingPilotsCompared,
            OracleCells: oracleCells,
            TeamsCompared: teamsCompared,
            LadderStandingsCompared: ladderStandingsCompared,
            UnwitnessedLedgerEntries: unwitnessed,
            LedgerScopeBreaks: scopeBreaks,
            IsMultiTask: fixture.IsMultiTask);
    }

    /// <summary>
    /// gs_03 — true when the ledger entry witnesses the computed mismatch:
    /// a numeric entry covers it value-exact (<see
    /// cref="DivergenceEntry.CoversMismatch"/>); an excluded-cell entry
    /// witnesses the coverage-gap shape at its identity (the oracle cell the
    /// replay deliberately never produces); a synthetic-slot entry witnesses
    /// the orphan-slot shape at its identity (the our-only slot with no
    /// oracle counterpart). An unsupported-comparison entry never witnesses —
    /// the team grain it describes does not run — and is validated by <see
    /// cref="CheckLedgerScope"/> instead. A value mismatch at an excluded
    /// identity, or any mismatch at an unsupported identity, is untriaged:
    /// documentary scope excuses nothing numeric.
    /// </summary>
    internal static bool LedgerWitnesses(DivergenceEntry entry, GrainMismatch mismatch) =>
        entry.KindNormalized switch
        {
            "numeric" => entry.CoversMismatch(mismatch),
            "excludedOracleCell" => IsCoverageGap(mismatch) && ScopeMatches(entry, mismatch),
            "syntheticSlot" => IsOrphanSlot(mismatch) && ScopeMatches(entry, mismatch),
            "unsupportedComparison" => false,
            _ => throw new InvalidOperationException(
                $"Ledger entry has unknown kind '{entry.Kind}' — a typo must not silently change the claim."),
        };

    /// <summary>gs_03 — the documentary identity (grain, round/group scope,
    /// pilot) without any value claim. A null pilotNo covers any pilot, as
    /// the subtraction rule always has.</summary>
    internal static bool ScopeMatches(DivergenceEntry entry, GrainMismatch mismatch) =>
        entry.Grain.Equals(mismatch.Grain, StringComparison.OrdinalIgnoreCase)
        && (entry.Round is null || entry.Round == mismatch.RoundNo)
        && (entry.Group is null || entry.Group == mismatch.GroupNo)
        && entry.CoversTask(mismatch)
        && (entry.PilotNo is null || entry.Covers(mismatch.PilotNo));

    /// <summary>gs_03 — true for the coverage-gap shape EnsureOracleCoverage
    /// emits (no slot replayed for an oracle cell). Window-violation and
    /// duplicate-slot shapes are null-valued too but carry different details
    /// and are never documentary scope.</summary>
    internal static bool IsCoverageGap(GrainMismatch mismatch) =>
        mismatch.Ours is null && mismatch.Expected is null
        && mismatch.Detail.Contains("was never compared", StringComparison.Ordinal);

    /// <summary>gs_03 — true for the orphan-slot shape AddIfDifferent emits
    /// (a replayed slot with no oracle counterpart).</summary>
    internal static bool IsOrphanSlot(GrainMismatch mismatch) =>
        mismatch.Ours is not null && mismatch.Expected is null
        && mismatch.Detail.Contains("no oracle cell for this", StringComparison.Ordinal);

    /// <summary>
    /// gs_03 — the documentary applicability check, run in every mode:
    /// every unsupported-comparison entry must describe a team method the
    /// MVP genuinely does not run — the fixture's triage block declares
    /// UseTeams with a non-3 NbrForTeamScore — and the team grain must not
    /// have run (teamsCompared == 0). A fixture whose method is now the
    /// MVP's own, or a run that compared team standings anyway, makes the
    /// documentary claim stale: it discloses an unrun comparison, so a run
    /// comparison — or no declared method to excuse — fails it. The entry
    /// never pretends to witness numeric equality or a computed mismatch.
    /// </summary>
    internal static IReadOnlyList<string> CheckLedgerScope(GliderscoreFixture fixture, int teamsCompared)
    {
        var breaks = new List<string>();
        var triage = fixture.Competition.Triage;

        foreach (var entry in fixture.Divergences.Where(d => d.KindNormalized is "unsupportedComparison"))
        {
            var excerpt = entry.Reason.Length <= 80 ? entry.Reason : entry.Reason[..80] + "…";

            if (triage?.UseTeams != true)
            {
                breaks.Add(
                    $"documentary unsupported-comparison entry (grain '{entry.Grain}': {excerpt}) applies to no "
                    + "declared team method — the fixture's triage block declares UseTeams "
                    + $"{(triage is null ? "(absent)" : triage.UseTeams?.ToString() ?? "null")}: remove the entry, "
                    + "never silently carry it.");
            }
            else if (triage.NbrForTeamScore is not { } declared)
            {
                breaks.Add(
                    $"documentary unsupported-comparison entry (grain '{entry.Grain}': {excerpt}) names no declared "
                    + "team method — the fixture's triage block declares no NbrForTeamScore: remove the entry, "
                    + "never silently carry it.");
            }
            else if (declared == 3)
            {
                breaks.Add(
                    $"documentary unsupported-comparison entry (grain '{entry.Grain}': {excerpt}) is stale — the "
                    + "fixture now declares NbrForTeamScore=3, the MVP's own method, so the team comparison it "
                    + "excuses now runs: remove the entry, never silently carry it.");
            }

            if (teamsCompared > 0)
            {
                breaks.Add(
                    $"documentary unsupported-comparison entry (grain '{entry.Grain}': {excerpt}) is stale — the "
                    + $"run compared {teamsCompared} team standing(s) the entry claims never run: remove the "
                    + "entry, never silently carry it.");
            }
        }

        return breaks;
    }

    // ------------------------------------------------------------- grain 1

    /// <summary>
    /// Grain 1 over HTTP — the ONE mechanism for ALL fixtures
    /// (http-grain-one-metric-bridge.md D1–D5): one GET /task-round-result per
    /// round — the same plumbing as grain 2 — reading each row's
    /// PreNormalisationScore, composing the ScoreNormalised terms'
    /// contributions over the slot entry's decoded flight metrics (D2-guarded
    /// to be selection-equivalent), and comparing exactly against the oracle
    /// RawScore. ALL rows compare, not just Original ones (trap 10): a make-up
    /// row's oracle cell sits at its HOSTING (round, group), exactly as grain
    /// 2 treats it, and the fetched row universe equals outcome.EntryIdBySlot
    /// by construction (D6.5 of the prior story) — so RecordCell bookkeeping
    /// and EnsureOracleCoverage remain honest.
    /// </summary>
    private static async Task CompareRawGrainViaHttpAsync(
        GliderscoreFixture fixture,
        ReplayOutcome outcome,
        Competition competition,
        IReadOnlyDictionary<EntryId, Entry> entries,
        HttpClient client,
        HashSet<string> compared,
        List<GrainMismatch> mismatches)
    {
        var classDef = competition.AdoptedRules.Definition;
        var groupByGroupId = outcome.GroupIdByGroup.ToDictionary(kv => kv.Value, kv => kv.Key);
        var pilotByCompetitor = outcome.CompetitorByPilotNo.ToDictionary(kv => kv.Value, kv => kv.Key);

        // The task resolves PER TASK-ROUND (f3k prescribes a different
        // task each round; F3B flies three a round); cache per (task, round).
        var resolvedTaskByTaskRound = new Dictionary<(int TaskNo, int RoundNo), ResolvedTask>();

        foreach (var taskRound in outcome.TaskRounds)
        {
            var roundNo = taskRound.RoundNo;
            var taskDef = classDef.Phases[outcome.PhaseOrdinal]
                .Tasks.Single(t => t.Code == taskRound.TaskCode);

            // Round-scoped bindings win per per-round-parameter-bindings-plan.md;
            // the same flattening ScoreTaskRoundHandler performs over HTTP.
            var bindings = ScoringService.FlattenParameterBindings(
                competition.ParameterBindings, outcome.PhaseOrdinal,
                taskRound.RoundOrdinal);

            var resolvedTask = ParameterResolver.ResolveTask(taskDef, bindings, classDef.Parameters);
            resolvedTaskByTaskRound[(taskRound.TaskNo, roundNo)] = resolvedTask;

            // D2.3 — target-clamp guard (http-grain-one-metric-bridge.md#WI-1):
            // the engine evaluates ScoreNormalised over metrics AFTER
            // ApplyTargets/ClampAndRecompute rewrote them, while this bridge
            // decodes unclamped metrics from the entry stream. Refuse rather
            // than guess; never reached by the corpus.
            if (!resolvedTask.ScoreNormalised.IsEmpty
                && TargetBearing(resolvedTask.Flights, out var selectionKind))
            {
                throw new NotSupportedException(
                    $"Fixture '{fixture.Slug}': task '{resolvedTask.Code}' (round {roundNo}) carries ScoreNormalised "
                    + $"terms over a target-bearing flight selection ({selectionKind}) — the bridge decodes UNCLAMPED "
                    + "metrics, so exact composition is impossible; widen the harness or expose the selection over HTTP.");
            }

            var views = await GetAsync<IReadOnlyList<GroupScoreView>>(
                client,
                $"/task-round-result?competitionRef={outcome.CompetitionId.Value}"
                + $"&phaseOrdinal={outcome.PhaseOrdinal}"
                + $"&roundOrdinal={taskRound.RoundOrdinal}"
                + $"&taskRoundOrdinal={taskRound.TaskRoundOrdinal}");

            foreach (var view in views)
            {
                var group = groupByGroupId[view.GroupRef];
                var (taskNo, roundOfView, groupNo, reFlightNo) = (group.TaskNo, group.RoundNo, group.GroupNo, group.ReFlightNo);

                CompareDummyRows("raw", fixture, outcome, entries, view, (taskNo, roundOfView, groupNo, reFlightNo), compared, mismatches);

                foreach (var result in view.Results.Where(r => !r.ReferenceOnly))
                {
                    var pilotNo = pilotByCompetitor[result.CompetitorRef];
                    RecordCell("raw", pilotNo, roundOfView, groupNo, taskNo, reFlightNo, compared, mismatches);

                    // The slot's entry, keyed by the hosting (task, round, group, re-flight, pilot).
                    var entry = entries[outcome.EntryIdBySlot[new ReplaySlotKey(taskNo, roundOfView, groupNo, reFlightNo, pilotNo)]];

                    // Composed = fetched preNormalisationScore + the
                    // ScoreNormalised contribution, gated on the row state ONLY
                    // (trap 1: the row state is the only gate; NoResult
                    // contributes 0 even with flights on the entry).
                    var contribution = 0m;

                    if (result.State == TaskResultState.Valid)
                    {
                        var roundResolvedTask = resolvedTaskByTaskRound[(taskNo, roundOfView)];

                        // D2.2 — contradiction guard: Valid with a flight-less
                        // entry is impossible under FlightSelector.
                        if (entry.Flights.IsEmpty)
                        {
                            throw new InvalidOperationException(
                                $"Fixture '{fixture.Slug}': slot (round {roundOfView}, group {groupNo}, pilot {pilotNo}) "
                                + "is Valid but its entry holds no flights — FlightSelector cannot produce that shape.");
                        }

                        // D2.1 — flight-count guard: with at most one flight
                        // every selection kind yields exactly that flight, so
                        // all-flights ≡ selected-flights; with an EMPTY
                        // ScoreNormalised the sum is empty and every selection
                        // is equivalent by construction (the F3K corpus's
                        // multi-flight tasks are all scoreNormalised-free).
                        // AllFlights carries no targets and needs no guard.
                        if (!roundResolvedTask.ScoreNormalised.IsEmpty
                            && roundResolvedTask.Flights is not AllFlights && entry.Flights.Length > 1)
                        {
                            throw new NotSupportedException(
                                $"Fixture '{fixture.Slug}': slot (round {roundOfView}, group {groupNo}, pilot {pilotNo}) "
                                + $"holds {entry.Flights.Length} flights but task '{roundResolvedTask.Code}' selects "
                                + $"{roundResolvedTask.Flights.GetType().Name} — the all-flights bridge composition "
                                + "cannot be proven selection-equivalent.");
                        }

                        // D4 — build each flight's metrics exactly as
                        // FlightInterpreter.Interpret does (resolved metrics +
                        // the flight.sequence intrinsic) WITHOUT calling
                        // Interpret: evaluating raw score terms is not the
                        // bridge's business, and the engine's step-7 metrics
                        // are these regardless of flightValidWhen (trap 2:
                        // no per-flight validity gating — the row state is the
                        // only gate).
                        foreach (var flight in entry.Flights)
                        {
                            var metrics = new Dictionary<string, MeasuredValue>(
                                MeasurementDigest.Resolve(flight).Metrics)
                            {
                                ["flight.sequence"] = MeasuredValue.Of(flight.Sequence),
                            };

                            foreach (var term in roundResolvedTask.ScoreNormalised)
                            {
                                contribution += EvaluatePostNormalisationTerm(term, metrics);
                            }
                        }
                    }

                    var composed = result.PreNormalisationScore + contribution;

                    AddIfDifferent(
                        mismatches, "raw", pilotNo, roundOfView, groupNo, composed,
                        OracleCell(fixture, taskNo, roundOfView, groupNo, reFlightNo, pilotNo)?.RawScore,
                        taskNo, reFlightNo);
                }
            }
        }
    }

    /// <summary>
    /// D2.3 — true iff the selection is target-bearing (the engine clamps
    /// selected flights' metrics to assigned targets before evaluating
    /// ScoreNormalised). Only BestNFlights and ExactlyNInOrder carry targets.
    /// </summary>
    private static bool TargetBearing(FlightSelection selection, out string kind)
    {
        kind = selection.GetType().Name;

        return selection switch
        {
            BestNFlights bn => bn.TargetValues.Length > 0,
            ExactlyNInOrder en => en.TargetValues.Length > 0,
            LadderFlights => true,
            _ => false,
        };
    }

    /// <summary>
    /// The harness-side mirror for the engine's ScoreNormalised stage
    /// (http-grain-one-metric-bridge.md D5): evaluates one term against a slot
    /// flight's DECODED metrics (resolved metrics + the flight.sequence
    /// intrinsic, D4) — the contribution added onto the fetched
    /// preNormalisationScore. FlightInterpreter.EvaluateTerm is internal to
    /// Soarscore.Domain, so the harness re-evaluates ONLY the term kinds the
    /// corpus uses there — LookupTerm and ConstantTerm — and refuses anything
    /// else loudly rather than guessing.
    /// </summary>
    private static decimal EvaluatePostNormalisationTerm(ScoreTerm term, IReadOnlyDictionary<string, MeasuredValue> metrics) =>
        term switch
        {
            ConstantTerm constant => constant.Value,
            LookupTerm lookup => EvaluateLookup(lookup, metrics),
            _ => throw new NotSupportedException(
                $"ScoreNormalised term kind {term.GetType().Name} is not supported by the comparator yet "
                + "(the bridge composes ScoreNormalised onto the fetched preNormalisationScore; "
                + "widen this mirror with the fixture that needs it)."),
        };

    /// <summary>
    /// LookupTerm against the decoded slot metrics (http-grain-one-metric-bridge.md
    /// D5): the first row whose UpTo bounds the value; a null UpTo row is
    /// unbounded. The missing-metric throw is the widening gate, not dead code
    /// (trap 4); the all-rows-exhausted ⇒ 0 fallback mirrors the engine's shape
    /// and stays verbatim (trap 5) — the two sides agree by construction, not
    /// by data luck.
    /// </summary>
    private static decimal EvaluateLookup(LookupTerm term, IReadOnlyDictionary<string, MeasuredValue> metrics)
    {
        if (!metrics.TryGetValue(term.MetricRef, out var value) || value.Number is null)
        {
            throw new InvalidOperationException(
                $"Metric '{term.MetricRef}' was never captured but the class's ScoreNormalised terms read it.");
        }

        foreach (var row in term.Rows)
        {
            if (row.UpTo is null || value.Number.Value <= row.UpTo.Value)
            {
                return row.Points;
            }
        }

        return 0m;
    }

    // ------------------------------------------------------------- grain 2

    // internal (not private) — seed-definition-parallel-run.md WI-2's
    // ParallelRunComparator reuses this walk verbatim for the seed-run's
    // normalised grain (the parity behaviour is unchanged).
    internal static async Task CompareNormalisedGrainAsync(
        GliderscoreFixture fixture,
        ReplayOutcome outcome,
        HttpClient client,
        IReadOnlyDictionary<EntryId, Entry> entries,
        ClassDefinition classDef,
        HashSet<string> compared,
        List<GrainMismatch> mismatches,
        Dictionary<CompetitorId, List<TaskRoundScore>> cellsByCompetitor)
    {
        var groupByGroupId = outcome.GroupIdByGroup.ToDictionary(kv => kv.Value, kv => kv.Key);
        var pilotByCompetitor = outcome.CompetitorByPilotNo.ToDictionary(kv => kv.Value, kv => kv.Key);
        var roleByCell = new Dictionary<(CompetitorId, int, int), ReflightRole>();
        var collapsedCells = new HashSet<(CompetitorId, int, int)>();

        foreach (var taskRound in outcome.TaskRounds)
        {
            var views = await GetAsync<IReadOnlyList<GroupScoreView>>(
                client,
                $"/task-round-result?competitionRef={outcome.CompetitionId.Value}"
                + $"&phaseOrdinal={outcome.PhaseOrdinal}"
                + $"&roundOrdinal={taskRound.RoundOrdinal}"
                + $"&taskRoundOrdinal={taskRound.TaskRoundOrdinal}");

            foreach (var view in views)
            {
                var group = groupByGroupId[view.GroupRef];
                var (taskNo, roundOfView, groupNo, reFlightNo) = (group.TaskNo, group.RoundNo, group.GroupNo, group.ReFlightNo);

                // reflight-aggregate-destination.md WI-4 (trap 10): ALL rows
                // compare, not just Original ones — a make-up row's oracle
                // cell sits at its HOSTING (round, group) (keyFormat is
                // RoundNo-keyed), where GS scored it, even though its score
                // aggregates into the counts-for round's slot.
                CompareDummyRows("normalised", fixture, outcome, entries, view, (taskNo, roundOfView, groupNo, reFlightNo), compared, mismatches);

                foreach (var result in view.Results.Where(r => !r.ReferenceOnly))
                {
                    var pilotNo = pilotByCompetitor[result.CompetitorRef];
                    RecordCell("normalised", pilotNo, roundOfView, groupNo, taskNo, reFlightNo, compared, mismatches);

                    AddIfDifferent(
                        mismatches, "normalised", pilotNo, roundOfView, groupNo, result.RawScore,
                        OracleCell(fixture, taskNo, roundOfView, groupNo, reFlightNo, pilotNo)?.NormalisedScore,
                        taskNo, reFlightNo);

                    // WI-5 — the cell as ScoreCompetition would arrange it,
                    // destination-aware per reflight-aggregate-destination.md
                    // WI-4: the TaskRoundScore keys to the entry's
                    // CountsForRoundOrdinal ?? its own round (D6 — the make-up
                    // normalises in the hosting group but aggregates into the
                    // destination round's slot; PhaseAggregator matches it
                    // against the destination round's walk). Destinations are
                    // read from the already-loaded entry streams — the task-
                    // round view carries none (trap 9: EntrySummary stays
                    // coordinate-only). The task code/task-round ordinal come
                    // from the HOSTING task-round; a second cell for one
                    // DESTINATION would mean two live entries collapsed into
                    // one slot — fail loudly here rather than let Aggregate's
                    // FirstOrDefault pick one silently. An Original and its
                    // same-round re-flight are the legal pair: they collapse
                    // per the class's re-flight rule, as the engine does.
                    var entry = entries[outcome.EntryIdBySlot[new ReplaySlotKey(taskNo, roundOfView, groupNo, reFlightNo, pilotNo)]];
                    var cell = new TaskRoundScore(
                        taskRound.TaskCode,
                        entry.CountsForRoundOrdinal ?? taskRound.RoundOrdinal,
                        TaskOrdinal: taskRound.TaskRoundOrdinal,
                        result.RawScore,
                        Undroppable: ScoringService.IsUndroppable(entry, classDef.Phases[outcome.PhaseOrdinal]));

                    AddArrangedCell(
                        cellsByCompetitor, roleByCell, collapsedCells, result.CompetitorRef, cell, entry.Role, classDef,
                        $"Fixture '{fixture.Slug}': pilot {pilotNo} has two normalised cells for destination "
                        + $"round {cell.RoundOrdinal} (hosting round {roundOfView}) — the destination-aware law "
                        + "(D6) should have refused or collapsed that shape.");
                }
            }
        }
    }

    /// <summary>
    /// Adds one normalised cell to a competitor's arrangement the way
    /// ScoreCompetition collapses them: a second cell for one (destination
    /// round, task-round) is legal only as an Original plus one reflight-role
    /// entry, and then the class's re-flight rule picks the official score
    /// (Replacement takes the re-flight, BetterOf the better). Any other pair is
    /// the destination collision the callers refuse.
    /// </summary>
    internal static void AddArrangedCell(
        Dictionary<CompetitorId, List<TaskRoundScore>> cellsByCompetitor,
        Dictionary<(CompetitorId, int, int), ReflightRole> roleByCell,
        HashSet<(CompetitorId, int, int)> collapsedCells,
        CompetitorId competitor,
        TaskRoundScore cell,
        ReflightRole role,
        ClassDefinition classDef,
        string collisionMessage)
    {
        if (!cellsByCompetitor.TryGetValue(competitor, out var cells))
        {
            cellsByCompetitor[competitor] = cells = [];
        }

        var index = cells.FindIndex(c => c.RoundOrdinal == cell.RoundOrdinal && c.TaskOrdinal == cell.TaskOrdinal);
        var key = (competitor, cell.RoundOrdinal, cell.TaskOrdinal);

        if (index < 0)
        {
            cells.Add(cell);
            roleByCell[key] = role;

            return;
        }

        var existingRole = roleByCell[key];

        if (collapsedCells.Contains(key))
        {
            throw new InvalidOperationException(
                $"{collisionMessage} The slot already holds an Original and a re-flight collapsed into one score; "
                + "a further cell for it cannot be arranged.");
        }

        if (!ReflightSelector.ShapePermits([existingRole, role]))
        {
            throw new InvalidOperationException(collisionMessage);
        }

        var rule = classDef.Phases.SelectMany(p => p.Tasks).First(t => t.Code == cell.TaskCode).Reflight ?? classDef.Reflight;
        var (original, reflight) = existingRole == ReflightRole.Original
            ? (cells[index].Score, cell.Score)
            : (cell.Score, cells[index].Score);
        var reflightRole = existingRole == ReflightRole.Original ? role : existingRole;
        var selected = ReflightSelector.Select(
            [(ReflightRole.Original, original), (reflightRole, reflight)], rule);

        if (selected.IsFailure)
        {
            throw new InvalidOperationException(
                $"{collisionMessage} The class's re-flight rule refused the pair: {selected.Code} {selected.Message}");
        }

        var (originalCell, reflightCell) = existingRole == ReflightRole.Original
            ? (cells[index], cell)
            : (cell, cells[index]);
        var selectedCell = reflightCell.Score == selected.Value ? reflightCell : originalCell;
        cells[index] = cells[index] with { Score = selected.Value, Undroppable = selectedCell.Undroppable };
        collapsedCells.Add(key);
    }

    // ------------------------------------------------------------- grain 3

    // internal — reused verbatim by ParallelRunComparator (WI-2, see header).
    internal static void CompareRankingGrain(
        GliderscoreFixture fixture,
        ReplayOutcome outcome,
        CompetitionScoreView finalScores,
        List<GrainMismatch> mismatches)
    {
        var pilotByCompetitor = outcome.CompetitorByPilotNo.ToDictionary(kv => kv.Value, kv => kv.Key);

        var placingByPilot = finalScores.Scores
            .Where(s => s.Placing.HasValue)
            .ToDictionary(s => pilotByCompetitor[s.CompetitorRef], s => s.Placing!.Value);

        // Our placing n must match oracle rank "n"/"=n"; and every rank-n tie
        // group must contain EXACTLY the set of pilots we place at n.
        var oraclePilotsAtPlace = new Dictionary<int, List<long>>();

        foreach (var rank in fixture.ExpectedResult.Ranks)
        {
            var place = int.Parse(rank.Rank.TrimStart('='), CultureInfo.InvariantCulture);

            if (!oraclePilotsAtPlace.TryGetValue(place, out var pilots))
            {
                pilots = [];
                oraclePilotsAtPlace[place] = pilots;
            }

            pilots.Add(rank.PilotNo);

            if (!placingByPilot.TryGetValue(rank.PilotNo, out var placing))
            {
                mismatches.Add(new GrainMismatch("ranking", rank.PilotNo, 0, 0, null, place,
                    $"oracle rank '{rank.Rank}' but we recorded no placing (disqualified or absent)."));
            }
            else if (placing != place)
            {
                mismatches.Add(new GrainMismatch("ranking", rank.PilotNo, 0, 0, placing, place,
                    $"oracle rank '{rank.Rank}' but we placed {placing}."));
            }
        }

        var ourPilotsAtPlace = placingByPilot
            .GroupBy(kv => kv.Value)
            .ToDictionary(g => g.Key, g => g.Select(kv => kv.Key).ToHashSet());

        foreach (var (place, oraclePilots) in oraclePilotsAtPlace)
        {
            var ours = ourPilotsAtPlace.GetValueOrDefault(place, []);

            if (!ours.SetEquals(oraclePilots))
            {
                foreach (var pilotNo in oraclePilots.Union(ours).Order())
                {
                    var inOracle = oraclePilots.Contains(pilotNo);
                    var inOurs = ours.Contains(pilotNo);

                    if (inOracle != inOurs)
                    {
                        mismatches.Add(new GrainMismatch(
                            "ranking", pilotNo, 0, 0, inOurs ? place : null, inOracle ? place : null,
                            $"'={place}' tie-group membership differs: oracle {(inOracle ? "includes" : "excludes")} "
                            + $"pilot {pilotNo}, ours {(inOurs ? "includes" : "excludes")} them."));
                    }
                }
            }
        }

        // gs_01 — bidirectional population equality: every pilot WE place must
        // be named by the oracle. The walk above only visits oracle places, so
        // an extra competitor at a place the oracle never names (or beside an
        // oracle group without disturbing its membership shape) passed
        // silently until now. The one explicit exception is a declared
        // unrankedZeroOnly pilot holding a zero total strictly behind every
        // ranked place — the witnessed never-flew absence, never a silent
        // extra. A missing oracle pilot is already mismatched above.
        var oraclePilotNos = new HashSet<long>(fixture.ExpectedResult.Ranks.Select(r => r.PilotNo));
        var zeroOnlyByPilot = (fixture.ExpectedResult.UnrankedZeroOnly ?? [])
            .ToDictionary(u => u.PilotNo);
        var maxOraclePlace = oraclePilotsAtPlace.Keys.DefaultIfEmpty(0).Max();
        var scoreByPilot = finalScores.Scores
            .ToDictionary(s => pilotByCompetitor[s.CompetitorRef], s => s.Score);

        foreach (var (pilotNo, placing) in placingByPilot.OrderBy(kv => kv.Key))
        {
            if (oraclePilotNos.Contains(pilotNo))
            {
                continue;
            }

            // Absent from /competition-result entirely (no cells anywhere) is
            // absent, not zero — NFR-4. Such a pilot never reaches this loop
            // (it walks our placed pilots), which is the oracle's own shape
            // for a never-flew pilot GS omits; nothing to assert.
            var ours = scoreByPilot[pilotNo];

            if (zeroOnlyByPilot.TryGetValue(pilotNo, out var declared))
            {
                if (ours == declared.Total)
                {
                    if (placing <= maxOraclePlace)
                    {
                        mismatches.Add(new GrainMismatch(
                            "ranking", pilotNo, 0, 0, placing, null,
                            $"pilot {pilotNo} is declared unrankedZeroOnly but holds oracle-ranked place {placing}."));
                    }
                }
                else
                {
                    mismatches.Add(new GrainMismatch(
                        "total", pilotNo, 0, 0, ours, declared.Total,
                        $"pilot {pilotNo} is declared unrankedZeroOnly with total {declared.Total} but scored {ours}."));
                }
            }
            else
            {
                mismatches.Add(new GrainMismatch(
                    "ranking", pilotNo, 0, 0, placing, null,
                    $"we placed pilot {pilotNo} at {placing} but the oracle names no such pilot — "
                    + "an extra ranked competitor (declare them unrankedZeroOnly or triage the divergence)."));
            }
        }
    }

    /// <summary>
    /// gs_01 — the final/progressive totals grain (parity only; the
    /// parallel-run comparator never calls it — a seed run differs from GS by
    /// design). Where the oracle declares totals, every declared total must
    /// equal our final Score exactly (decimal ==, no tolerance). A
    /// placeholder-zero discard publishes different totals at an identical
    /// placing order, so placings alone pass that shape and this grain fails
    /// it. Fixtures declaring no totals compare exactly as before.
    /// </summary>
    internal static void CompareFinalTotalsGrain(
        GliderscoreFixture fixture,
        ReplayOutcome outcome,
        CompetitionScoreView finalScores,
        List<GrainMismatch> mismatches)
    {
        if (fixture.ExpectedResult.Totals is not { Count: > 0 } totals)
        {
            return;
        }

        var pilotByCompetitor = outcome.CompetitorByPilotNo.ToDictionary(kv => kv.Value, kv => kv.Key);
        var scoreByPilot = finalScores.Scores
            .ToDictionary(s => pilotByCompetitor[s.CompetitorRef], s => s.Score);

        foreach (var expected in totals.OrderBy(t => t.PilotNo))
        {
            if (!scoreByPilot.TryGetValue(expected.PilotNo, out var ours))
            {
                mismatches.Add(new GrainMismatch(
                    "total", expected.PilotNo, 0, 0, null, expected.Total,
                    $"oracle declares total {expected.Total} for pilot {expected.PilotNo} but we recorded no final score."));
            }
            else if (ours != expected.Total)
            {
                mismatches.Add(new GrainMismatch(
                    "total", expected.PilotNo, 0, 0, ours, expected.Total,
                    "exact-decimal mismatch."));
            }
        }
    }

    // --------------------------------------------- gs_02 complete-result grains

    /// <summary>
    /// gs_02 — one competitor's actual complete result, read from the public
    /// result paths (the /competition-result finals) and the conservation
    /// collapse (the engine's own cells, drops and aggregate penalties — the
    /// same state <see cref="BreaksOf"/> referees). The EXPECTED
    /// side of every comparison below always comes from the fixture oracle,
    /// never from here.
    /// </summary>
    internal sealed record ActualResult(
        decimal Total,
        decimal PreDropTotal,
        decimal PenaltyDeduction,
        string DiscardUnit,
        IReadOnlyList<int> DiscardedRounds,
        IReadOnlyList<decimal> DiscardedValues,
        int? Placing);

    /// <summary>
    /// gs_02 — the complete-result oracle contract, asserted automatically
    /// for every available field. Every active fixture must declare its
    /// snapshot scope (ScoredWindow, Lifecycle, ExcludedRounds) and every
    /// result field's availability (FieldAvailability naming total,
    /// preDropTotal, penaltyDeduction, discards, places and population as
    /// available, unavailable or inapplicable with a reason). Available
    /// fields compare exactly (decimal ==, no tolerance); unavailable and
    /// inapplicable fields are never asserted and never treated as zero — an
    /// available field with no populated expectations fails loudly rather
    /// than passing silently. Mismatches ride the ranking-grain remainder
    /// (the gs_01 totals precedent) under their own grain names, so the
    /// ledger tail and every downstream step behave exactly as before.
    /// </summary>
    internal static void CompareCompleteResultGrains(
        GliderscoreFixture fixture,
        ReplayOutcome outcome,
        CompetitionScoreView finalScores,
        Competition competition,
        IReadOnlyList<ConservationRow> conservationRows,
        List<GrainMismatch> mismatches)
    {
        var availability = RequireCompleteOracleContract(fixture);

        var pilotByCompetitor = outcome.CompetitorByPilotNo.ToDictionary(kv => kv.Value, kv => kv.Key);
        var placingByPilot = finalScores.Scores
            .ToDictionary(s => pilotByCompetitor[s.CompetitorRef], s => s.Placing);
        var scoreByPilot = finalScores.Scores
            .ToDictionary(s => pilotByCompetitor[s.CompetitorRef], s => s.Score);
        var conservationByPilot = conservationRows
            .ToDictionary(r => pilotByCompetitor[r.Competitor], r => r);

        // The fixture's own drop dimension is the discard unit (ByRound drops
        // round cells, ByTask drops task cells — the source distinction is
        // preserved, never normalised away). A fixture with no drop policy
        // cannot drop, so its proven-empty discard sets read "round" — the
        // ladder's cell granularity — vacuously.
        var phaseDefinition = competition.AdoptedRules.Definition.Phases[outcome.PhaseOrdinal];
        var discardUnit = phaseDefinition.Drops is { IsDefaultOrEmpty: false } drops
            && drops[0].Dimension == DropDimension.ByTask ? "task" : "round";

        var actuals = new Dictionary<long, ActualResult>();
        foreach (var (pilotNo, total) in scoreByPilot)
        {
            conservationByPilot.TryGetValue(pilotNo, out var row);
            actuals[pilotNo] = new ActualResult(
                total,
                row?.CellSum ?? total,
                row?.PenaltyDeduction ?? 0m,
                discardUnit,
                row?.DroppedCells.Select(c => c.RoundNo).ToList() ?? [],
                row?.DroppedCells.Select(c => c.Value).ToList() ?? [],
                placingByPilot.GetValueOrDefault(pilotNo));
        }

        if (availability["preDropTotal"] == "available")
        {
            ComparePreDropTotalsGrain(fixture, actuals, mismatches);
        }

        if (availability["penaltyDeduction"] == "available")
        {
            ComparePenaltyDeductionGrain(fixture, actuals, mismatches);
        }

        if (availability["discards"] == "available")
        {
            CompareDiscardsGrain(fixture, actuals, mismatches);
        }
    }

    /// <summary>
    /// gs_02 — the contract gate: every active fixture declares its snapshot
    /// scope and every result field's availability. Pure (no I/O), so the
    /// negative harness checks drive it directly. Returns the availability
    /// map (field → available/unavailable/inapplicable, case-insensitive).
    /// </summary>
    internal static IReadOnlyDictionary<string, string> RequireCompleteOracleContract(GliderscoreFixture fixture)
    {
        var oracle = fixture.ExpectedResult;

        if (oracle.ScoredWindow is null || oracle.Lifecycle is null || oracle.ExcludedRounds is null)
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': the gs_02 contract requires every active fixture to declare its "
                + "snapshot scope (scoredWindow, lifecycle, excludedRounds) — declare the included scoring window "
                + "and row population, never leave them implicit.");
        }

        if (oracle.FieldAvailability is not { Count: > 0 })
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': the gs_02 contract requires an explicit availability declaration for "
                + "every result field (total, preDropTotal, penaltyDeduction, discards, places, population) — "
                + "omission must not mean zero.");
        }

        var availability = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in oracle.FieldAvailability)
        {
            var status = entry.Status.ToLowerInvariant();
            if (status is not ("available" or "unavailable" or "inapplicable"))
            {
                throw new InvalidOperationException(
                    $"Fixture '{fixture.Slug}': field '{entry.Field}' declares unknown status '{entry.Status}' "
                    + "(valid: available, unavailable, inapplicable) — a typo must not silently narrow the oracle.");
            }

            availability[entry.Field] = status;
        }

        foreach (var field in new[] { "total", "preDropTotal", "penaltyDeduction", "discards", "places", "population" })
        {
            if (!availability.ContainsKey(field))
            {
                throw new InvalidOperationException(
                    $"Fixture '{fixture.Slug}': result field '{field}' has no availability declaration — "
                    + "every field must be declared available, unavailable or inapplicable with a reason.");
            }
        }

        return availability;
    }

    /// <summary>
    /// gs_02 — the pre-drop totals grain: where the oracle declares them,
    /// every pre-drop (pre-penalty) aggregate must equal our summed grain-2
    /// cells exactly. A wrong pre-drop with an unchanged final total fails
    /// (a drop/penalty shift masking a cell error cannot hide here).
    /// </summary>
    internal static void ComparePreDropTotalsGrain(
        GliderscoreFixture fixture,
        IReadOnlyDictionary<long, ActualResult> actuals,
        List<GrainMismatch> mismatches)
    {
        if (fixture.ExpectedResult.PreDropTotals is not { Count: > 0 })
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': preDropTotal is declared available but carries no expectations — "
                + "populate them or declare the field unavailable with a reason.");
        }

        foreach (var expected in fixture.ExpectedResult.PreDropTotals.OrderBy(t => t.PilotNo))
        {
            if (!actuals.TryGetValue(expected.PilotNo, out var ours))
            {
                mismatches.Add(new GrainMismatch(
                    "preDrop", expected.PilotNo, 0, 0, null, expected.Total,
                    $"oracle declares pre-drop total {expected.Total} for pilot {expected.PilotNo} but we recorded no result."));
            }
            else if (ours.PreDropTotal != expected.Total)
            {
                mismatches.Add(new GrainMismatch(
                    "preDrop", expected.PilotNo, 0, 0, ours.PreDropTotal, expected.Total,
                    "exact-decimal mismatch."));
            }
        }
    }

    /// <summary>
    /// gs_02 — the aggregate-penalty grain: where the oracle declares them,
    /// every per-pilot deduction must equal our aggregate-penalty deduction
    /// exactly. Explicit zeros are asserted — a missing declaration never
    /// reads as zero (the guard above throws instead).
    /// </summary>
    internal static void ComparePenaltyDeductionGrain(
        GliderscoreFixture fixture,
        IReadOnlyDictionary<long, ActualResult> actuals,
        List<GrainMismatch> mismatches)
    {
        if (fixture.ExpectedResult.Penalties is not { Count: > 0 })
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': penaltyDeduction is declared available but carries no expectations — "
                + "populate them (explicit zeros where none) or declare the field unavailable with a reason.");
        }

        foreach (var expected in fixture.ExpectedResult.Penalties.OrderBy(t => t.PilotNo))
        {
            if (!actuals.TryGetValue(expected.PilotNo, out var ours))
            {
                mismatches.Add(new GrainMismatch(
                    "penalty", expected.PilotNo, 0, 0, null, expected.Deduction,
                    $"oracle declares penalty deduction {expected.Deduction} for pilot {expected.PilotNo} but we recorded no result."));
            }
            else if (ours.PenaltyDeduction != expected.Deduction)
            {
                mismatches.Add(new GrainMismatch(
                    "penalty", expected.PilotNo, 0, 0, ours.PenaltyDeduction, expected.Deduction,
                    "exact-decimal mismatch."));
            }
        }
    }

    /// <summary>
    /// gs_02 — the discards grain: where the oracle declares them, every
    /// pilot's discarded units must agree in kind (round vs task), identity
    /// (which rounds/tasks) and value, exactly. A wrong discarded identity
    /// preserving the total fails — every dropped candidate in some fixtures
    /// is a zero cell, so the sum identity cannot catch a wrong-round drop
    /// (the f3k-sample-comp literal-record precedent). Pilots the oracle
    /// declares unrankedZeroOnly carry no discard assertion: their tied-zero
    /// cells evidence no external identity (the f5k pilot-88 shape), and an
    /// unknown discard identity is never presented as a proven empty set.
    /// An engine drop for a pilot with no oracle entry is itself a mismatch.
    /// </summary>
    internal static void CompareDiscardsGrain(
        GliderscoreFixture fixture,
        IReadOnlyDictionary<long, ActualResult> actuals,
        List<GrainMismatch> mismatches)
    {
        if (fixture.ExpectedResult.Discards is not { Count: > 0 })
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': discards is declared available but carries no expectations — "
                + "populate them (explicit empty sets where proven) or declare the field unavailable with a reason.");
        }

        var oracle = fixture.ExpectedResult;

        // The oracle names dropped round numbers only: with several tasks a
        // round number cannot say which task's cell was dropped.
        if (fixture.IsMultiTask && (oracle.Discards ?? []).FirstOrDefault(d => d.DroppedRounds.Count > 0) is { } nonEmpty)
        {
            throw new NotSupportedException(
                $"Fixture '{fixture.Slug}' flies several tasks per round, but its oracle declares discarded rounds "
                + $"[{string.Join(", ", nonEmpty.DroppedRounds)}] for pilot {nonEmpty.PilotNo} — a discard needs the task "
                + "named, which the oracle cannot express yet.");
        }

        var zeroOnly = new HashSet<long>((oracle.UnrankedZeroOnly ?? []).Select(u => u.PilotNo));
        var expectedByPilot = (oracle.Discards ?? []).ToDictionary(d => d.PilotNo);

        foreach (var expected in (oracle.Discards ?? []).OrderBy(d => d.PilotNo))
        {
            if (!actuals.TryGetValue(expected.PilotNo, out var ours))
            {
                mismatches.Add(new GrainMismatch(
                    "discard", expected.PilotNo, 0, 0, null, null,
                    $"oracle declares discards for pilot {expected.PilotNo} but we recorded no result."));
                continue;
            }

            if (!ours.DiscardUnit.Equals(expected.Unit, StringComparison.OrdinalIgnoreCase)
                && (ours.DiscardedRounds.Count > 0 || expected.DroppedRounds.Count > 0))
            {
                mismatches.Add(new GrainMismatch(
                    "discard", expected.PilotNo, 0, 0, null, null,
                    $"discard unit differs: ours '{ours.DiscardUnit}' vs oracle '{expected.Unit}' — "
                    + "a round discard is not a task discard."));
            }

            var oursRounds = ours.DiscardedRounds.Order().ToList();
            var expectedRounds = expected.DroppedRounds.Order().ToList();

            if (!oursRounds.SequenceEqual(expectedRounds))
            {
                mismatches.Add(new GrainMismatch(
                    "discard", expected.PilotNo, 0, 0, null, null,
                    $"discarded identity differs: ours [{string.Join(", ", oursRounds)}] vs oracle "
                    + $"[{string.Join(", ", expectedRounds)}] — a wrong discarded identity preserving the total still fails."));
                continue;
            }

            var oursValues = ours.DiscardedValues
                .Zip(ours.DiscardedRounds, (value, round) => (round, value))
                .OrderBy(x => x.round)
                .Select(x => x.value)
                .ToList();
            var expectedValues = expected.DroppedValues
                .Zip(expected.DroppedRounds, (value, round) => (round, value))
                .OrderBy(x => x.round)
                .Select(x => x.value)
                .ToList();

            if (expected.DroppedRounds.Count != expected.DroppedValues.Count)
            {
                throw new InvalidOperationException(
                    $"Fixture '{fixture.Slug}': pilot {expected.PilotNo} declares {expected.DroppedRounds.Count} "
                    + $"dropped rounds but {expected.DroppedValues.Count} dropped values — the parallel arrays must align.");
            }

            if (!oursValues.SequenceEqual(expectedValues))
            {
                mismatches.Add(new GrainMismatch(
                    "discard", expected.PilotNo, 0, 0, null, null,
                    $"discarded values differ: ours [{string.Join(", ", oursValues)}] vs oracle "
                    + $"[{string.Join(", ", expectedValues)}] — exact-decimal mismatch."));
            }
        }

        foreach (var (pilotNo, ours) in actuals.OrderBy(kv => kv.Key))
        {
            if (expectedByPilot.ContainsKey(pilotNo) || zeroOnly.Contains(pilotNo))
            {
                continue;
            }

            if (ours.DiscardedRounds.Count > 0)
            {
                mismatches.Add(new GrainMismatch(
                    "discard", pilotNo, 0, 0, null, null,
                    $"we dropped [{string.Join(", ", ours.DiscardedRounds.Order())}] for pilot {pilotNo} "
                    + "but the oracle declares no discards for them — an undeclared drop is a defect, never a pass."));
            }
        }
    }

    // ------------------------------------------------------------ conservation

    /// <summary>
    /// <para>WI-5 self-check 2 — conservation, per competitor, EXACTLY:</para>
    /// <para>
    ///   Σ our grain-2 normalised cells        (every /task-round-result row,
    ///                                         destination-keyed per the entry's
    ///                                         CountsFor ?? own round)
    /// − Σ contributions of the engine's dropped cells
    /// − aggregate-penalty deductions         (PenaltyEngine over the subject-filtered
    ///                                         competition penalties — f3k's −100s)
    /// == the competitor's /competition-result Score,
    /// </para>
    /// <para>
    /// with the Disqualified flags agreeing. See this file's header for why it
    /// is stated purely over our data (ledgered phantom cells stand on neither
    /// side) and what it catches.
    /// </para>
    /// <para>
    /// literal-record-f3k-sample-comp.md WI-4 — the literal-record placings
    /// step derives the same identity per competitor from
    /// <see cref="ConservationByCompetitor"/>; this referee asserts it
    /// independently.
    /// </para>
    /// </summary>
    /// <remarks>
    /// gs_02 — the pure conservation verdict over precomputed rows, shared by
    /// the self-check and the compare tail (which reuses the same rows as the
    /// complete-result grains' actual side).
    /// </remarks>
    internal static IReadOnlyList<ConservationBreak> BreaksOf(IReadOnlyList<ConservationRow> rows) =>
        [.. rows
            .Where(row => row.ExpectedFinal != row.FinalScore
                || row.ExpectedDisqualified != row.ActualDisqualified)
            .Select(row => new ConservationBreak(
                row.CompetitorRef,
                row.CellSum,
                row.DroppedSum,
                row.AggregateAfterDrops,
                row.PenaltyDeduction,
                row.ExpectedFinal,
                row.FinalScore,
                row.ExpectedDisqualified,
                row.ActualDisqualified))];

    /// <summary>
    /// <para>
    /// One competitor's conservation figures — the same state collapse
    /// <see cref="BreaksOf"/> referees (competition loaded from the
    /// event store, the /task-round-result rows arranged destination-aware
    /// into <see cref="TaskRoundScore"/>s exactly as ScoreCompetition
    /// arranges them, folded through ScoringService.Aggregate's PhaseScores),
    /// exposed per competitor for the literal-record placings step's
    /// Dropped/Penalty/witness arms
    /// (kanban/completed/literal-record-f3k-sample-comp.md WI-4).
    /// </para>
    /// <para>
    /// DroppedRoundOrdinals are the engine's dropped cells' round ordinals
    /// mapped to fixture RoundNos through the outcome's RoundOrdinalByRoundNo
    /// inverse — ascending, distinct. They are the wrong-round-drop witness
    /// the sum identity cannot give: every dropped candidate in
    /// f3k-sample-comp is a zero cell, so a wrong-round zero drop still
    /// conserves.
    /// </para>
    /// <para>
    /// gs_02 — DroppedCells carries the same dropped set per fixture RoundNo
    /// with each round's dropped VALUE (rounds ascending; rounds with no
    /// dropped cell contribute nothing). The complete-result discards grain
    /// reads it as the ACTUAL alongside the placing/total read paths; the
    /// EXPECTED identities and values always come from the fixture oracle,
    /// never from here.
    /// </para>
    /// </summary>
    internal sealed record ConservationRow(
        CompetitorId Competitor,
        string CompetitorRef,
        decimal CellSum,
        decimal DroppedSum,
        IReadOnlyList<int> DroppedRoundOrdinals,
        IReadOnlyList<DroppedCell> DroppedCells,
        decimal AggregateAfterDrops,
        decimal PenaltyDeduction,
        decimal ExpectedFinal,
        decimal FinalScore,
        bool ExpectedDisqualified,
        bool ActualDisqualified);

    /// <summary>gs_02 — one fixture round's dropped contribution (actual).</summary>
    internal sealed record DroppedCell(int RoundNo, decimal Value);

    /// <summary>
    /// kanban/completed/literal-record-f3k-sample-comp.md WI-4 — the
    /// per-competitor state collapse behind <see cref="BreaksOf"/>
    /// and the literal-record placings step: load the competition from the
    /// event store, arrange the /task-round-result rows into
    /// destination-keyed TaskRoundScores (the entry's CountsFor ?? own round,
    /// the same arrangement and destination-collision guard as
    /// <see cref="CompareNormalisedGrainAsync"/>), fold
    /// ScoringService.Aggregate per competitor, mirror
    /// the aggregate penalty stage, and read the /competition-result final.
    /// </summary>
    internal static async Task<IReadOnlyList<ConservationRow>> ConservationByCompetitor(
        ReplayOutcome outcome,
        IEventStore eventStore,
        HttpClient client)
    {
        var competition = await LoadCompetitionAsync(eventStore, outcome);
        var entries = await LoadEntriesAsync(eventStore, outcome);

        var finalScores = await GetAsync<CompetitionScoreView>(
            client, $"/competition-result?competitionRef={outcome.CompetitionId.Value}");

        var cellsByCompetitor = new Dictionary<CompetitorId, List<TaskRoundScore>>();
        var groupByGroupId = outcome.GroupIdByGroup.ToDictionary(kv => kv.Value, kv => kv.Key);
        var pilotByCompetitor = outcome.CompetitorByPilotNo.ToDictionary(kv => kv.Value, kv => kv.Key);
        var roleByCell = new Dictionary<(CompetitorId, int, int), ReflightRole>();
        var collapsedCells = new HashSet<(CompetitorId, int, int)>();

        foreach (var taskRound in outcome.TaskRounds)
        {
            var views = await GetAsync<IReadOnlyList<GroupScoreView>>(
                client,
                $"/task-round-result?competitionRef={outcome.CompetitionId.Value}"
                + $"&phaseOrdinal={outcome.PhaseOrdinal}"
                + $"&roundOrdinal={taskRound.RoundOrdinal}"
                + $"&taskRoundOrdinal={taskRound.TaskRoundOrdinal}");

            foreach (var view in views)
            {
                var group = groupByGroupId[view.GroupRef];

                foreach (var result in view.Results.Where(r => !r.ReferenceOnly))
                {
                    var pilotNo = pilotByCompetitor[result.CompetitorRef];
                    var entry = entries[outcome.EntryIdBySlot[new ReplaySlotKey(
                        group.TaskNo, group.RoundNo, group.GroupNo, group.ReFlightNo, pilotNo)]];

                    var cell = new TaskRoundScore(
                        taskRound.TaskCode,
                        entry.CountsForRoundOrdinal ?? taskRound.RoundOrdinal,
                        TaskOrdinal: taskRound.TaskRoundOrdinal,
                        result.RawScore,
                        Undroppable: ScoringService.IsUndroppable(entry, competition.AdoptedRules.Definition.Phases[outcome.PhaseOrdinal]));

                    AddArrangedCell(
                        cellsByCompetitor, roleByCell, collapsedCells, result.CompetitorRef, cell, entry.Role, competition.AdoptedRules.Definition,
                        $"Competition {outcome.CompetitionId.Value}: pilot {pilotNo} has two normalised cells for "
                        + $"destination round {cell.RoundOrdinal} (hosting round {group.RoundNo}) — the "
                        + "destination-aware law (D6) should have refused or collapsed that shape.");
                }
            }
        }

        if (cellsByCompetitor.Count == 0)
        {
            return [];
        }

        var classDef = competition.AdoptedRules.Definition;
        var phaseDefinition = classDef.Phases[outcome.PhaseOrdinal];

        // The round structure exactly as ScoreCompetition walks it — including
        // its write-side state collapse (Drawn/InProgress score as Complete)
        // AND its finding-5 filter (a task-round with no Entry anywhere is
        // omitted entirely rather than scored as Complete-with-zeros, which
        // would hand a drop-worst policy a zero nobody flew).
        //
        // gs_01 — the filter is what keeps this conservation honest for the
        // snapshot window: rounds 7–10 are prescribed-but-unentered, so the
        // engine omits them and the drop lands on the worst real score. The
        // pre-gs_01 shape (every prescribed task-round walked) would invent a
        // zero per unflown round and break the identity exactly as the failing
        // run proved. For every fixture without unentered task-rounds the
        // filter changes nothing.
        var phase = competition.Phases.Single(p => p.Ordinal == outcome.PhaseOrdinal);
        var rounds = phase.Rounds.OrderBy(r => r.Ordinal)
            .Select(round => new RoundData(
                round.Ordinal,
                [.. round.TaskRounds
                    .Where(tr => entries.Values.Any(e =>
                        e.PhaseOrdinal == phase.Ordinal
                        && e.RoundOrdinal == round.Ordinal
                        && e.TaskRoundOrdinal == tr.Ordinal))
                    .OrderBy(tr => tr.Ordinal)
                    .Select(tr => new TaskRoundData(
                        tr.Ordinal,
                        tr.TaskRef,
                        tr.State switch
                        {
                            // The write-side state collapse ScoreCompetition performs.
                            CompetitionTaskRoundState.Annulled => ScoringTaskRoundState.Annulled,
                            CompetitionTaskRoundState.Complete => ScoringTaskRoundState.Complete,
                            CompetitionTaskRoundState.Drawn or CompetitionTaskRoundState.InProgress =>
                                ScoringTaskRoundState.Complete,
                            _ => throw new ArgumentOutOfRangeException(
                                nameof(tr), tr.State, "Unknown TaskRoundState."),
                        }))]))
            .Where(round => round.TaskRounds.Length > 0)
            .ToImmutableArray();

        var roundNoByOrdinal = outcome.RoundOrdinalByRoundNo.ToDictionary(kv => kv.Value, kv => kv.Key);
        var finalByCompetitor = finalScores.Scores.ToDictionary(s => s.CompetitorRef, s => s);

        var rows = new List<ConservationRow>();

        foreach (var (competitorId, cells) in cellsByCompetitor)
        {
            // Same ref-string convention as ScoreCompetition: Entry.CompetitorRef /
            // view CompetitorRef .ToString() on both sides of every comparison.
            var competitorRef = competitorId.ToString();

            var allScores = cells
                .Select((cell, index) => (cell, index))
                .ToDictionary(x => $"{x.cell.RoundOrdinal}|{x.cell.TaskOrdinal}|{x.index}", x => x.cell);

            // The engine's own aggregation AND its own drop decision — no
            // harness re-implementation of tie-breaks (story trap 2).
            var phaseScores = ScoringService.Aggregate(competitorRef, phaseDefinition, rounds, allScores);

            // The engine's aggregate-penalty rule, mirrored: this competitor's
            // TaskRound/Competition-scoped penalties resolve once per attempt
            // (task-round plus flight number), one recorded Penalty being one
            // occurrence. PenaltyEngine does the arithmetic.
            var applied = competition.Penalties
                .Where(p => p.Scope is PenaltyScope.TaskRound or PenaltyScope.Competition)
                .Where(p => p.CompetitorRef is { } subject && subject.ToString() == competitorRef)
                .GroupBy(p => (p.TaskRound, p.FlightSequence))
                .Select(attempt => PenaltyEngine.ApplyAggregatePenalties(
                    phaseScores.Aggregate,
                    [.. attempt.GroupBy(p => p.InfractionType!).Select(g => new RecordedPenalty(g.Key, attempt.Key.FlightSequence, g.Count()))],
                    classDef.Penalties))
                .ToImmutableArray();
            var deduction = applied.Sum(a => a.Deduction);

            var droppedSum = phaseScores.DroppedScores.Sum(s => s.Score);
            var expectedFinal = phaseScores.Aggregate - deduction;

            var droppedRoundNos = new List<int>();

            foreach (var dropped in phaseScores.DroppedScores)
            {
                if (!roundNoByOrdinal.TryGetValue(dropped.RoundOrdinal, out var droppedRoundNo))
                {
                    throw new InvalidOperationException(
                        $"Competition {outcome.CompetitionId.Value}: the engine dropped a cell of round ordinal "
                        + $"{dropped.RoundOrdinal}, which maps to no fixture round — the outcome's round ordinals "
                        + "and the engine's dropped cells disagree.");
                }

                droppedRoundNos.Add(droppedRoundNo);
            }

            // gs_02 — the same dropped set per fixture RoundNo with values
            // (one entry per dropped round; a ByTask policy never drops two
            // cells of one round in this corpus — one task per round — so a
            // per-round sum is exact and stays exact if that ever changes).
            var droppedCells = phaseScores.DroppedScores
                .GroupBy(s => s.RoundOrdinal)
                .Select(g => new DroppedCell(
                    roundNoByOrdinal.TryGetValue(g.Key, out var roundNo)
                        ? roundNo
                        : throw new InvalidOperationException(
                            $"Competition {outcome.CompetitionId.Value}: the engine dropped a cell of round ordinal "
                            + $"{g.Key}, which maps to no fixture round."),
                    g.Sum(s => s.Score)))
                .OrderBy(c => c.RoundNo)
                .ToList();

            var final = finalByCompetitor.GetValueOrDefault(competitorId);

            rows.Add(new ConservationRow(
                competitorId,
                competitorRef,
                cells.Sum(c => c.Score),
                droppedSum,
                [.. droppedRoundNos.Distinct().Order()],
                droppedCells,
                phaseScores.Aggregate,
                deduction,
                expectedFinal,
                final?.Score ?? 0m,
                applied.Any(a => a.Disqualified),
                final?.Disqualified ?? false));
        }

        return rows;
    }

    // ------------------------------------------------------------- team grain

    /// <summary>
    /// <para>
    /// The ONE overlap predicate both team stages share (teams-mvp.md WI-9,
    /// grow-corpus-team-parity-fixtures.md WI-1D): the fixture declared team
    /// scoring active (UseTeams=true, populated team numbers) with the MVP's
    /// own method (NbrForTeamScore == 3). A different NbrForTeamScore is a
    /// different method — T1-ledgered, never emulated — and for those
    /// fixtures neither team stage runs at all.
    /// </para>
    /// <para>
    /// Internal (not private): the parallel-run comparator reuses this ONE
    /// predicate verbatim for its gated teams grain
    /// (gs_10_teams-grain-parallel-comparison.md) — one overlap definition
    /// across both harnesses, never two.
    /// </para>
    /// </summary>
    internal static bool TeamGrainOverlap(GliderscoreFixture fixture) =>
        fixture.Competition.Triage?.UseTeams == true
        && fixture.Competition.Triage?.NbrForTeamScore == 3
        && fixture.Entries.CompPilots.Rows.Any(r => (r.Team ?? 0) > 0);

    /// <summary>
    /// <para>
    /// teams-mvp.md WI-9 — the team grain. Runs ONLY where
    /// <see cref="TeamGrainOverlap"/> holds, which IS the MVP's fixed
    /// three-contributor method (decision 8); a UseTeams=false fixture
    /// computes no team scores in GS either, so nothing overlaps there.
    /// </para>
    /// <para>
    /// When this grain was written the corpus carried no GliderScore
    /// team-standings output (the transcripts' Team column is display-only),
    /// so the oracle here is the MVP classification contract itself
    /// (teams-mvp.md WI-5) applied to the individual result the three score
    /// grains already proved against GS: contributor selection (score DESC →
    /// placing ASC → competitor id), the totals and tie-break evidence
    /// derived from those contributors, every member's contribution state,
    /// and the declared order with shared places.
    /// grow-corpus-team-parity-fixtures.md WI-1D supplies the missing
    /// oracle — f3j-international now carries expected-teams.json (the
    /// reconstructed GS team ladder, transcript-verified) and
    /// <see cref="CompareTeamLadderGrainAsync"/> compares OUR derived
    /// standings against it. The two are complementary: this grain proves
    /// the standings derive from the individual result by the declared
    /// contract, the ladder grain proves that result agrees with GS's own
    /// team classification. Team membership is not an input to any
    /// individual score (WI-9 property 1), so neither grain can disturb the
    /// three above.
    /// </para>
    /// </summary>
    /// <returns>The mismatches, plus the derived standings when a comparison
    /// ran (null when the grain was skipped) — the report's TeamsCompared.</returns>
    private static async Task<(IReadOnlyList<TeamMismatch> Mismatches, TeamClassificationResult? Standings)>
        CompareTeamGrainAsync(
            GliderscoreFixture fixture,
            ReplayOutcome outcome,
            Competition competition,
            CompetitionScoreView finalScores,
            HttpClient client)
    {
        if (!TeamGrainOverlap(fixture))
        {
            return ([], null);
        }

        var mismatches = new List<TeamMismatch>();
        var pilotByCompetitor = outcome.CompetitorByPilotNo.ToDictionary(kv => kv.Value, kv => kv.Key);

        string NameOf(CompetitorId competitor) =>
            pilotByCompetitor.TryGetValue(competitor, out var pilotNo)
                ? $"pilot {pilotNo}"
                : competitor.ToString();

        var derived = (await GetAsync<TeamStandingsView>(
                client, $"/competition-team-result?competitionRef={outcome.CompetitionId.Value}"))
            .Derived;

        if (derived is null)
        {
            mismatches.Add(new TeamMismatch("(none)",
                "the derived team standings are null although the fixture declared team scoring with the MVP's own "
                + "method (NbrForTeamScore == 3) and the replay mapped its teams."));
            return (mismatches, null);
        }

        if (derived.Method != TeamClassificationEngine.MethodBestThreeScoreSum)
        {
            mismatches.Add(new TeamMismatch("(metadata)",
                $"method '{derived.Method}' is not the MVP's '{TeamClassificationEngine.MethodBestThreeScoreSum}'."));
        }

        if (derived.SourceClassification != TeamClassificationEngine.SourceCompetitionFinalAggregate)
        {
            mismatches.Add(new TeamMismatch("(metadata)",
                $"source classification '{derived.SourceClassification}' is not "
                + $"'{TeamClassificationEngine.SourceCompetitionFinalAggregate}'."));
        }

        if (derived.Standings.Length != competition.ScoringTeams.Length)
        {
            mismatches.Add(new TeamMismatch("(universe)",
                $"{derived.Standings.Length} standings for {competition.ScoringTeams.Length} defined teams."));
        }

        var finalByCompetitor = finalScores.Scores.ToDictionary(s => s.CompetitorRef);
        var membershipsByTeam = competition.ScoringTeamMemberships
            .GroupBy(m => m.TeamRef)
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var team in competition.ScoringTeams)
        {
            var standing = derived.Standings.FirstOrDefault(s => s.TeamRef == team.Id);
            if (standing is null)
            {
                mismatches.Add(new TeamMismatch(team.Name, "no standing for a defined team."));
                continue;
            }

            if (standing.Name != team.Name)
            {
                mismatches.Add(new TeamMismatch(team.Name, $"standing carries name '{standing.Name}'."));
            }

            var memberships = membershipsByTeam.GetValueOrDefault(team.Id, []);

            // Membership set — exactly the aggregate's records for this team.
            // CompetitorId carries no IComparable, so ordering goes by .Value
            // (the same key GetTeamRosters uses for its deterministic order).
            var expectedMemberRefs = memberships.Select(m => m.CompetitorRef).OrderBy(c => c.Value).ToList();
            var actualMemberRefs = standing.Members.Select(m => m.CompetitorRef).OrderBy(c => c.Value).ToList();

            if (!expectedMemberRefs.SequenceEqual(actualMemberRefs))
            {
                mismatches.Add(new TeamMismatch(team.Name,
                    $"members [{string.Join(", ", actualMemberRefs.Select(NameOf))}] but the aggregate holds "
                    + $"[{string.Join(", ", expectedMemberRefs.Select(NameOf))}]."));
            }

            // The MVP contributor contract (WI-5): the three highest individual
            // aggregate scores among eligible members holding a competition
            // placing, score DESC → placing ASC → competitor id ASC.
            var expectedContributors = memberships
                .Where(m => m.Contributes)
                .Select(m => (Ref: m.CompetitorRef, Final: finalByCompetitor.GetValueOrDefault(m.CompetitorRef)))
                .Where(x => x.Final is { } final && !final.Disqualified && final.Placing.HasValue)
                .OrderByDescending(x => x.Final!.Score)
                .ThenBy(x => x.Final!.Placing!.Value)
                .ThenBy(x => x.Ref.Value)
                .Take(3)
                .Select(x => (x.Ref, x.Final!.Score, Placing: x.Final!.Placing!.Value))
                .ToList();

            var actualContributors = standing.Contributors
                .Select(c => (Ref: c.CompetitorRef, c.Score, c.Placing))
                .ToList();

            if (!actualContributors.SequenceEqual(expectedContributors))
            {
                mismatches.Add(new TeamMismatch(team.Name,
                    $"contributors [{DescribeContributors(actualContributors, NameOf)}] but the contract selects "
                    + $"[{DescribeContributors(expectedContributors, NameOf)}]."));
            }

            var chosenRefs = expectedContributors.Select(c => c.Ref).ToHashSet();

            // Totals and tie-break evidence are functions of the contributors.
            if (standing.Total != expectedContributors.Sum(c => c.Score))
            {
                mismatches.Add(new TeamMismatch(team.Name,
                    $"total {standing.Total} but the contributors sum to {expectedContributors.Sum(c => c.Score)}."));
            }

            if (standing.PlacingSum != expectedContributors.Sum(c => c.Placing))
            {
                mismatches.Add(new TeamMismatch(team.Name,
                    $"placing sum {standing.PlacingSum} but the contributors' placings sum to "
                    + $"{expectedContributors.Sum(c => c.Placing)}."));
            }

            var expectedBest = expectedContributors.Count == 0
                ? (int?)null
                : expectedContributors.Min(c => c.Placing);

            if (standing.BestIndividualPlacing != expectedBest)
            {
                mismatches.Add(new TeamMismatch(team.Name,
                    $"best individual placing {standing.BestIndividualPlacing?.ToString(CultureInfo.InvariantCulture) ?? "(none)"} but the "
                    + $"contributors' best is {expectedBest?.ToString(CultureInfo.InvariantCulture) ?? "(none)"}."));
            }

            // Every member's contribution state, mirrored from the contract's
            // own rules (score survives withdrawal; disqualified holds no
            // placing; Contributes=false is the defending-champion case).
            foreach (var member in memberships)
            {
                var actual = standing.Members.FirstOrDefault(m => m.CompetitorRef == member.CompetitorRef);
                if (actual is null)
                {
                    continue; // already mismatched as a membership-set difference
                }

                var expectedState = ExpectedMemberState(
                    finalByCompetitor.GetValueOrDefault(member.CompetitorRef), member.Contributes, chosenRefs);

                if (actual.State != expectedState)
                {
                    mismatches.Add(new TeamMismatch(team.Name,
                        $"{NameOf(member.CompetitorRef)} holds state {actual.State} but the contract says {expectedState}."));
                }
            }
        }

        // Declared order: Total DESC → placing sum ASC → best individual
        // placing ASC (nulls last) → team name, and places follow the
        // shared-place convention over teams equal on the three rungs.
        foreach (var i in Enumerable.Range(1, derived.Standings.Length - 1))
        {
            if (CompareRungs(derived.Standings[i - 1], derived.Standings[i]) > 0)
            {
                mismatches.Add(new TeamMismatch(derived.Standings[i].Name,
                    $"stands after '{derived.Standings[i - 1].Name}' but sorts before it on the declared rungs."));
            }
        }

        var place = 1;
        var index = 0;

        while (index < derived.Standings.Length)
        {
            var end = index + 1;

            while (end < derived.Standings.Length && SameRungs(derived.Standings[index], derived.Standings[end]))
            {
                end++;
            }

            foreach (var k in Enumerable.Range(index, end - index))
            {
                if (derived.Standings[k].Placing != place)
                {
                    mismatches.Add(new TeamMismatch(derived.Standings[k].Name,
                        $"holds place {derived.Standings[k].Placing} but the shared-place convention gives {place}."));
                }
            }

            place += end - index;
            index = end;
        }

        return (mismatches, derived);
    }

    /// <summary>
    /// <para>
    /// grow-corpus-team-parity-fixtures.md WI-1D — the GS team-ladder grain,
    /// beside the team grain above: our derived standings against the
    /// fixture's expected-teams.json (the reconstructed GliderScore team
    /// ladder, transcript-verified on f3j-international). Runs on the SAME
    /// overlap predicate as the team grain, so an overlap fixture compares
    /// against BOTH oracles — see that grain's doc comment for the split.
    /// </para>
    /// <para>
    /// GUARD: where the overlap holds, the oracle is REQUIRED — a
    /// team-bearing overlap fixture without one is a curation bug, not a
    /// skip, so the guard throws before anything is compared.
    /// </para>
    /// <para>
    /// Per oracle standing (keyed by team number): the standing universes
    /// agree; the total compares exact-decimal; the place compares against
    /// the rank string's numeric part with "=n" place-GROUP membership
    /// matched exactly on both sides; the counted pilots compare as a SET —
    /// GS's trim order is an artefact of its Team, Score DESC view, and the
    /// display order inside a shared place is a designed method difference
    /// (story checkpoint 4), never compared. A genuine tie that fires here
    /// surfaces as a plain mismatch: verify the transcription, then escalate
    /// — no ledger entry can reach this grain (T1 means NbrForTeamScore ≠ 3,
    /// and the grain does not run then).
    /// </para>
    /// </summary>
    /// <returns>The mismatches, plus how many oracle standings were actually
    /// compared — the report's LadderStandingsCompared.</returns>
    private static async Task<(IReadOnlyList<TeamMismatch> Mismatches, int StandingsCompared)>
        CompareTeamLadderGrainAsync(
            GliderscoreFixture fixture,
            ReplayOutcome outcome,
            Competition competition,
            HttpClient client)
    {
        if (!TeamGrainOverlap(fixture))
        {
            return ([], 0);
        }

        if (fixture.ExpectedTeams is not { } oracle)
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': expected-teams.json is missing although the fixture is a team-bearing "
                + "overlap fixture (UseTeams=true, NbrForTeamScore == 3) — the GS team-ladder oracle was never "
                + "authored. A team-bearing overlap fixture without one is a curation bug; author the ladder "
                + "(grow-corpus-team-parity-fixtures.md WI-1C) rather than skip the comparison.");
        }

        var mismatches = new List<TeamMismatch>();
        var pilotByCompetitor = outcome.CompetitorByPilotNo.ToDictionary(kv => kv.Value, kv => kv.Key);

        // A pure read-model over the same store state the team grain just
        // read — nothing mutates between the two GETs within one comparison.
        var derived = (await GetAsync<TeamStandingsView>(
                client, $"/competition-team-result?competitionRef={outcome.CompetitionId.Value}"))
            .Derived;

        if (derived is null)
        {
            // The team grain already mismatched the null derived standings;
            // the ladder has nothing to compare against and would only
            // double-report the same defect.
            return (mismatches, 0);
        }

        if (derived.Standings.Length != oracle.Standings.Count)
        {
            mismatches.Add(new TeamMismatch("(universe)",
                $"{derived.Standings.Length} derived standings but the GS ladder carries {oracle.Standings.Count}."));
        }

        // The oracle keys teams by GS team number; the replay defined each
        // team as "Team {number}" (ReplayDriver's mapping), which is the
        // bridge back to our team refs.
        var teamRefByNumber = new Dictionary<int, ScoringTeamId>();
        var numberByTeamRef = new Dictionary<ScoringTeamId, int>();

        foreach (var team in competition.ScoringTeams)
        {
            if (team.Name.StartsWith("Team ", StringComparison.Ordinal) && int.TryParse(team.Name["Team ".Length..], CultureInfo.InvariantCulture, out var number))
            {
                teamRefByNumber[number] = team.Id;
                numberByTeamRef[team.Id] = number;
            }
        }

        var compared = 0;

        foreach (var oracleStanding in oracle.Standings)
        {
            var teamName = $"Team {oracleStanding.Team}";

            if (!teamRefByNumber.TryGetValue(oracleStanding.Team, out var teamRef))
            {
                mismatches.Add(new TeamMismatch(teamName,
                    $"the GS ladder names team {oracleStanding.Team} but the replay defined no such team."));
                continue;
            }

            var standing = derived.Standings.FirstOrDefault(s => s.TeamRef == teamRef);
            if (standing is null)
            {
                mismatches.Add(new TeamMismatch(teamName, "no derived standing for the GS ladder's team."));
                continue;
            }

            compared++;

            if (standing.Total != oracleStanding.TeamScore)
            {
                mismatches.Add(new TeamMismatch(teamName,
                    $"total {standing.Total} but the GS ladder says {oracleStanding.TeamScore}."));
            }

            var place = int.Parse(oracleStanding.Rank.TrimStart('='), CultureInfo.InvariantCulture);

            if (standing.Placing != place)
            {
                mismatches.Add(new TeamMismatch(teamName,
                    $"holds place {standing.Placing} but the GS ladder ranks '{oracleStanding.Rank}'."));
            }

            // The counted pilots as a SET, in our contributor order versus
            // GS's trim order — order is never compared (see the doc comment).
            var ourCountedPilots = new List<long>();
            var unmapped = new List<string>();

            foreach (var contributor in standing.Contributors)
            {
                if (pilotByCompetitor.TryGetValue(contributor.CompetitorRef, out var pilotNo))
                {
                    ourCountedPilots.Add(pilotNo);
                }
                else
                {
                    unmapped.Add(contributor.CompetitorRef.ToString());
                }
            }

            if (unmapped.Count > 0)
            {
                mismatches.Add(new TeamMismatch(teamName,
                    $"contributor(s) [{string.Join(", ", unmapped)}] map to no replayed pilot — the GS ladder's "
                    + "counted pilots cannot be compared."));
                continue;
            }

            if (!ourCountedPilots.ToHashSet().SetEquals(oracleStanding.CountedPilots))
            {
                mismatches.Add(new TeamMismatch(teamName,
                    $"counts pilots [{string.Join(", ", ourCountedPilots)}] but the GS ladder counts "
                    + $"[{string.Join(", ", oracleStanding.CountedPilots)}] (trim order; sets compare)."));
            }
        }

        // Place-GROUP membership — every team at place n on our side is in
        // the oracle's n/'=n' group and vice versa, the team mirror of the
        // ranking grain's tie-group check (story checkpoint 3: the two
        // shared-place conventions agree, so places compare directly).
        var oracleTeamsAtPlace = oracle.Standings
            .GroupBy(s => int.Parse(s.Rank.TrimStart('='), CultureInfo.InvariantCulture))
            .ToDictionary(g => g.Key, g => g.Select(s => s.Team).ToHashSet());

        var ourTeamsAtPlace = new Dictionary<int, HashSet<int>>();

        foreach (var standing in derived.Standings)
        {
            if (numberByTeamRef.TryGetValue(standing.TeamRef, out var number))
            {
                if (!ourTeamsAtPlace.TryGetValue(standing.Placing, out var teams))
                {
                    ourTeamsAtPlace[standing.Placing] = teams = [];
                }

                teams.Add(number);
            }
        }

        foreach (var (place, oracleTeams) in oracleTeamsAtPlace)
        {
            var ours = ourTeamsAtPlace.GetValueOrDefault(place, []);

            if (ours.SetEquals(oracleTeams))
            {
                continue;
            }

            foreach (var number in oracleTeams.Union(ours).Order())
            {
                var inOracle = oracleTeams.Contains(number);
                var inOurs = ours.Contains(number);

                if (inOracle != inOurs)
                {
                    mismatches.Add(new TeamMismatch($"Team {number}",
                        $"place {place} group membership differs: the GS ladder {(inOracle ? "includes" : "excludes")} "
                        + $"team {number}, ours {(inOurs ? "includes" : "excludes")} them."));
                }
            }
        }

        return (mismatches, compared);
    }

    private static string DescribeContributors(
        IReadOnlyList<(CompetitorId Ref, decimal Score, int Placing)> contributors,
        Func<CompetitorId, string> nameOf) =>
        string.Join(", ", contributors.Select(c => $"{nameOf(c.Ref)}={c.Score}@{c.Placing}"));

    /// <summary>The harness-side mirror of the engine's member-state rules.</summary>
    private static TeamContributionState ExpectedMemberState(
        CompetitorFinalScoreView? final, bool eligible, HashSet<CompetitorId> chosen)
    {
        if (final is null)
        {
            return TeamContributionState.NoScoreYet;
        }

        if (final.Disqualified)
        {
            return TeamContributionState.Disqualified;
        }

        if (!eligible)
        {
            return TeamContributionState.Ineligible;
        }

        return chosen.Contains(final.CompetitorRef)
            ? TeamContributionState.Contributor
            : TeamContributionState.EligibleNotCounting;
    }

    private static int CompareRungs(TeamStanding a, TeamStanding b)
    {
        var c = b.Total.CompareTo(a.Total);
        if (c != 0)
        {
            return c;
        }

        c = a.PlacingSum.CompareTo(b.PlacingSum);
        if (c != 0)
        {
            return c;
        }

        c = (a.BestIndividualPlacing.HasValue, b.BestIndividualPlacing.HasValue) switch
        {
            (true, true) => a.BestIndividualPlacing!.Value.CompareTo(b.BestIndividualPlacing!.Value),
            (true, false) => -1,
            (false, true) => 1,
            _ => 0,
        };
        if (c != 0)
        {
            return c;
        }

        return string.CompareOrdinal(a.Name, b.Name);
    }

    private static bool SameRungs(TeamStanding a, TeamStanding b) =>
        a.Total == b.Total
        && a.PlacingSum == b.PlacingSum
        && a.BestIndividualPlacing.Equals(b.BestIndividualPlacing);

    // -------------------------------------------------------------- ledger

    private static IEnumerable<GrainMismatch> SubtractLedger(GliderscoreFixture fixture, IEnumerable<GrainMismatch> mismatches) =>
        mismatches.Where(m => !fixture.Divergences.Any(d => LedgerWitnesses(d, m)));

    // ------------------------------------------------------------ plumbing
    // The plumbing helpers are internal (not private): ParallelRunComparator
    // (seed-definition-parallel-run.md WI-2) shares the cell bookkeeping, the
    // oracle lookup, the coverage discipline and the aggregate loaders — one
    // comparison vocabulary across both harness modes.

    /// <summary>
    /// A group's dummy rows against the oracle cell GliderScore stored for the pilot who flew
    /// the dummy (GliderScore has no dummy concept, so it holds that flight as a row against
    /// the flyer). The dummy joins no pilot's cells or totals.
    /// </summary>
    internal static void CompareDummyRows(
        string grain,
        GliderscoreFixture fixture,
        ReplayOutcome outcome,
        IReadOnlyDictionary<EntryId, Entry> entries,
        GroupScoreView view,
        (int TaskNo, int RoundNo, int GroupNo, int ReFlightNo) slot,
        HashSet<string> compared,
        List<GrainMismatch> mismatches)
    {
        foreach (var dummy in view.Results.Where(r => r.ReferenceOnly))
        {
            var flyer = entries.Values.Single(e => e.GroupRef == view.GroupRef && e.DummyLabel == dummy.Label && e.Annulment is null).CompetitorRef;
            var pilotNo = outcome.CompetitorByPilotNo.Single(kv => kv.Value == flyer).Key;
            RecordCell(grain, pilotNo, slot.RoundNo, slot.GroupNo, slot.TaskNo, slot.ReFlightNo, compared, mismatches);
            var oracle = OracleCell(fixture, slot.TaskNo, slot.RoundNo, slot.GroupNo, slot.ReFlightNo, pilotNo);
            AddIfDifferent(
                mismatches, grain, pilotNo, slot.RoundNo, slot.GroupNo,
                grain == "raw" ? dummy.PreNormalisationScore : dummy.RawScore,
                grain == "raw" ? oracle?.RawScore : oracle?.NormalisedScore,
                slot.TaskNo, slot.ReFlightNo);
        }
    }

    internal static void RecordCell(
        string grain, long pilotNo, int roundNo, int groupNo, int taskNo, int reFlightNo,
        HashSet<string> compared, List<GrainMismatch> mismatches)
    {
        if (!compared.Add($"{taskNo}/{roundNo}/{groupNo}/{reFlightNo}/{pilotNo}"))
        {
            mismatches.Add(new GrainMismatch(grain, pilotNo, roundNo, groupNo, null, null,
                "cell compared twice — duplicate replay slots for one (round, group, pilot).",
                taskNo, reFlightNo));
        }
    }

    internal static void AddIfDifferent(
        List<GrainMismatch> mismatches,
        string grain, long pilotNo, int roundNo, int groupNo, decimal ours, decimal? expected,
        int? taskNo = null, int reFlightNo = 0)
    {
        if (expected is null)
        {
            mismatches.Add(new GrainMismatch(grain, pilotNo, roundNo, groupNo, ours, null,
                "no oracle cell for this (round, group, pilot).", taskNo, reFlightNo));
        }
        else if (ours != expected.Value)
        {
            mismatches.Add(new GrainMismatch(
                grain, pilotNo, roundNo, groupNo, ours, expected, "exact-decimal mismatch.", taskNo, reFlightNo));
        }
    }

    /// <summary>Every oracle cell must have been compared by EVERY grain — absence is a harness bug, surfaced as a mismatch.
    /// f5j-christchurch-parallel-run-witness.md WI-2 item 2 widens the universe
    /// to IEnumerable: under a declared scored window the parallel-run
    /// comparator passes only the window's keys (cells outside the window are
    /// deliberately uncompared — a declared scope, never a silent shrink).
    /// Every existing caller passes the full key set, exactly as before.</summary>
    internal static void EnsureOracleCoverage(
        IEnumerable<string> oracleKeys, HashSet<string> compared, string grain, List<GrainMismatch> mismatches)
    {
        foreach (var key in oracleKeys)
        {
            if (!compared.Contains(key))
            {
                var parts = key.Split('/');
                mismatches.Add(new GrainMismatch(
                    grain, long.Parse(parts[4], CultureInfo.InvariantCulture),
                    int.Parse(parts[1], CultureInfo.InvariantCulture),
                    int.Parse(parts[2], CultureInfo.InvariantCulture), null, null,
                    $"oracle cell {key} was never compared — replay produced no slot for it.",
                    int.Parse(parts[0], CultureInfo.InvariantCulture),
                    int.Parse(parts[3], CultureInfo.InvariantCulture)));
            }
        }
    }

    internal static ExpectedCell? OracleCell(
        GliderscoreFixture fixture, int taskNo, int roundNo, int groupNo, int reFlightNo, long pilotNo) =>
        fixture.ExpectedScores.Scores.GetValueOrDefault($"{taskNo}/{roundNo}/{groupNo}/{reFlightNo}/{pilotNo}");

    /// <summary>gs_01 — one oracle key's RoundNo. The keyFormat is
    /// {"TaskNo"}/{"RoundNo"}/{"GroupNo"}/{"ReFlightNo"}/{"PilotNo"}.</summary>
    internal static int OracleRoundNo(string oracleKey) =>
        int.Parse(oracleKey.Split('/')[1], CultureInfo.InvariantCulture);

    /// <summary>
    /// gs_01 — under an oracle-declared scored window, no compared cell may
    /// lie outside it: the run claims no comparison for any unrun cell, and
    /// the replay must honour the window. Without a declared window this is a
    /// no-op and every existing caller behaves exactly as before.
    /// </summary>
    internal static void EnsureNoCellsOutsideWindow(
        GliderscoreFixture fixture, HashSet<string> compared, string grain, List<GrainMismatch> mismatches)
    {
        if (fixture.ExpectedResult.ScoredWindow is not { } window)
        {
            return;
        }

        foreach (var key in compared)
        {
            var parts = key.Split('/');
            var roundNo = int.Parse(parts[1], CultureInfo.InvariantCulture);

            if (roundNo < window.FirstRound || roundNo > window.LastRound)
            {
                mismatches.Add(new GrainMismatch(
                    grain, long.Parse(parts[4], CultureInfo.InvariantCulture),
                    roundNo, int.Parse(parts[2], CultureInfo.InvariantCulture),
                    null, null,
                    $"cell {key} lies outside the declared scored window R{window.FirstRound}–R{window.LastRound} — "
                    + "no comparison is claimed for any unrun cell.",
                    int.Parse(parts[0], CultureInfo.InvariantCulture),
                    int.Parse(parts[3], CultureInfo.InvariantCulture)));
            }
        }
    }

    internal static async Task<Competition> LoadCompetitionAsync(IEventStore eventStore, ReplayOutcome outcome)
    {
        var read = await eventStore.ReadStreamAsync(outcome.CompetitionId.Value, 0, Xunit.TestContext.Current.CancellationToken);

        if (read.IsFailure)
        {
            throw new InvalidOperationException($"Could not read competition stream: {read.Code} {read.Message}");
        }

        return read.Value.Select(r => r.Event).Aggregate(
            (Competition?)null, (current, e) => Competition.Apply(current, (CompetitionEvent)e))!;
    }

    internal static async Task<IReadOnlyDictionary<EntryId, Entry>> LoadEntriesAsync(IEventStore eventStore, ReplayOutcome outcome)
    {
        var entries = new Dictionary<EntryId, Entry>();

        foreach (var entryId in outcome.EntryIdBySlot.Values.Distinct())
        {
            var read = await eventStore.ReadStreamAsync(entryId.Value, 0, Xunit.TestContext.Current.CancellationToken);

            if (read.IsFailure)
            {
                throw new InvalidOperationException($"Could not read entry stream {entryId.Value}: {read.Code} {read.Message}");
            }

            entries[entryId] = read.Value.Select(r => r.Event).Aggregate(
                (Entry?)null, (current, e) => Entry.Apply(current, (EntryEvent)e))!;
        }

        return entries;
    }

    internal static async Task<T> GetAsync<T>(HttpClient client, string url)
    {
        using var response = await client.GetAsync(new Uri(url, UriKind.RelativeOrAbsolute), Xunit.TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Comparator GET {url} returned {(int)response.StatusCode}: {body}");
        }

        return System.Text.Json.JsonSerializer.Deserialize<T>(body, ApiClient.Options)!;
    }
}
