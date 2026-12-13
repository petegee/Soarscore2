// Exact three-grain compare (raw, normalised, ranking), no tolerance, less the divergence
// ledger, plus a conservation self-check. ParallelRunComparator reuses two of its walks.

using System.Collections.Immutable;
using System.Globalization;
using Soarscore.Application;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;

// Both imported namespaces declare a TaskRoundState, so alias them apart.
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
/// One conservation violation: kept cells minus penalties did not give the published
/// final score, or the Disqualified flags disagreed.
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
/// A team standing differing from the classification contract or GliderScore's team ladder.
/// No ledger entry excuses it: other team methods are not compared at all (T1).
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
    // Pending entries that covered no pre-subtraction mismatch, i.e. discharged ones; permanent
    // entries are exempt. Defaulted so other callers compile.
    IReadOnlyList<DivergenceEntry>? UnwitnessedLedgerEntries = null,
    // Documentary scope breaks: an unsupported-comparison entry whose method now runs, or never
    // applied. Such entries witness no mismatch, so they fail here.
    IReadOnlyList<string>? LedgerScopeBreaks = null,
    // The fixture flies more than one GliderScore task: the failure table
    // then carries task and re-flight columns.
    bool IsMultiTask = false)
{
    private readonly IReadOnlyList<DivergenceEntry> unwitnessedLedgerEntries =
        UnwitnessedLedgerEntries ?? [];
    private readonly IReadOnlyList<string> ledgerScopeBreaks =
        LedgerScopeBreaks ?? [];

    /// <summary>Pending entries whose divergence no longer fires, never tolerated.
    /// Numeric, excluded-cell and synthetic-slot entries must each witness a live mismatch.
    /// </summary>
    public IReadOnlyList<DivergenceEntry> UnwitnessedLedgerEntries => this.unwitnessedLedgerEntries;

    /// <summary>Documentary scope breaks; fails in every mode, as a stale claim is a
    /// discharged divergence.</summary>
    public IReadOnlyList<string> LedgerScopeBreaks => this.ledgerScopeBreaks;
    public bool AllGrainsExact =>
        RawMismatches.Count == 0
        && NormalisedMismatches.Count == 0
        && RankingMismatches.Count == 0
        && TeamGrainMismatches.Count == 0;

    /// <summary>The conservation self-check held for every competitor.</summary>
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

        // Team deviations are prose (contributor set, tie-break value), so they sit under the
        // score table; the header names how many oracle standings were compared.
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

    /// <summary>The conservation verdict as a diff table.</summary>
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

        // Grain 2's cells are collected as compared, with its destination-collision guard,
        // for the conservation check.
        var cellsByCompetitor = new Dictionary<CompetitorId, List<TaskRoundScore>>();

        // Every fixture uses the one HTTP bridge, which adds the ScoreNormalised contribution.
        await CompareRawGrainViaHttpAsync(
            fixture, outcome, competition, entries, client, comparedRaw, rawMismatches);
        await CompareNormalisedGrainAsync(
            fixture, outcome, client, entries, competition.AdoptedRules.Definition, comparedNormalised,
            normalisedMismatches, cellsByCompetitor);

        // One fetch serves both the ranking grain and the conservation check.
        var finalScores = await GetAsync<CompetitionScoreView>(
            client, $"/competition-result?competitionRef={outcome.CompetitionId.Value}");
        CompareRankingGrain(fixture, outcome, finalScores, rankingMismatches);

        // Final totals (parity only): declared totals must equal our Score exactly, as placings
        // alone cannot catch a placeholder-zero discard.
        CompareFinalTotalsGrain(fixture, outcome, finalScores, rankingMismatches);

        // The team grain runs only where the fixture declared the MVP's own team method.
        var (teamMismatches, derivedStandings) =
            await CompareTeamGrainAsync(fixture, outcome, competition, finalScores, client);

        // GliderScore team-ladder grain: derived standings against expected-teams.json. The ledger
        // excuses neither team grain; a missing oracle on an overlap fixture throws.
        var (ladderMismatches, ladderStandingsCompared) =
            await CompareTeamLadderGrainAsync(fixture, outcome, competition, client);

        // Ledgered divergences are subtracted and the rest must be empty; coverage is symmetric.
        // A declared scored window limits the compared cells to that window.
        var oracleUniverse = (fixture.ExpectedResult.ScoredWindow is { } scoredWindow
            ? fixture.ExpectedScores.Scores.Keys.Where(key => OracleRoundNo(key) <= scoredWindow.LastRound
                && OracleRoundNo(key) >= scoredWindow.FirstRound)
            : fixture.ExpectedScores.Scores.Keys).ToList();
        EnsureOracleCoverage(oracleUniverse, comparedRaw, "raw", rawMismatches);
        EnsureOracleCoverage(oracleUniverse, comparedNormalised, "normalised", normalisedMismatches);
        EnsureNoCellsOutsideWindow(fixture, comparedRaw, "raw", rawMismatches);
        EnsureNoCellsOutsideWindow(fixture, comparedNormalised, "normalised", normalisedMismatches);

        // Conservation uses our cells and published finals, independent of grain matches; its rows
        // also feed the complete-result grains as the actual values.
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
    /// The shared compare tail: subtracts the divergence ledger per grain and builds the
    /// report. Public for the ledger-strictness self-test.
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

        // Eager ledger validation, even on a green run: a typo must not demote an entry
        // or widen a claim.
        foreach (var entry in fixture.Divergences)
        {
            _ = entry.Permanent;
            _ = entry.KindNormalized;
            entry.RequirePins();
            entry.RequireTask(fixture.Slug, fixture.IsMultiTask);
        }

        // Numeric, excluded-cell and synthetic-slot entries must each witness a live mismatch of
        // their own shape; unsupported-comparison entries are checked as scope breaks below.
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
    /// True when the entry witnesses the mismatch in its own shape (value-exact, coverage
    /// gap or orphan slot). Unsupported-comparison entries never do.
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

    /// <summary>Identity without a value claim: grain, round/group scope, pilot (null = any).</summary>
    internal static bool ScopeMatches(DivergenceEntry entry, GrainMismatch mismatch) =>
        entry.Grain.Equals(mismatch.Grain, StringComparison.OrdinalIgnoreCase)
        && (entry.Round is null || entry.Round == mismatch.RoundNo)
        && (entry.Group is null || entry.Group == mismatch.GroupNo)
        && entry.CoversTask(mismatch)
        && (entry.PilotNo is null || entry.Covers(mismatch.PilotNo));

    /// <summary>True for a coverage gap (no slot replayed for an oracle cell); window and
    /// duplicate-slot shapes are never documentary scope.</summary>
    internal static bool IsCoverageGap(GrainMismatch mismatch) =>
        mismatch.Ours is null && mismatch.Expected is null
        && mismatch.Detail.Contains("was never compared", StringComparison.Ordinal);

    /// <summary>gs_03 — true for the orphan-slot shape AddIfDifferent emits
    /// (a replayed slot with no oracle counterpart).</summary>
    internal static bool IsOrphanSlot(GrainMismatch mismatch) =>
        mismatch.Ours is not null && mismatch.Expected is null
        && mismatch.Detail.Contains("no oracle cell for this", StringComparison.Ordinal);

    /// <summary>
    /// Every unsupported-comparison entry must describe a team method the MVP does not run
    /// (UseTeams, NbrForTeamScore not 3), with no team standings compared.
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
    /// Raw grain over HTTP: preNormalisationScore plus the ScoreNormalised terms, against the
    /// oracle RawScore. All rows compare, make-ups at their hosting (round, group).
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

            // Round-scoped bindings win, flattened as ScoreTaskRoundHandler does.
            var bindings = ScoringService.FlattenParameterBindings(
                competition.ParameterBindings, outcome.PhaseOrdinal,
                taskRound.RoundOrdinal);

            var resolvedTask = ParameterResolver.ResolveTask(taskDef, bindings, classDef.Parameters);
            resolvedTaskByTaskRound[(taskRound.TaskNo, roundNo)] = resolvedTask;

            // Target-clamp guard: the engine scores clamped metrics, this bridge decodes unclamped
            // ones, so refuse rather than guess.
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

                    // Gated on row state only: NoResult contributes 0 even with flights on the entry.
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

                        // Flight-count guard: with one flight, or no ScoreNormalised, every selection is
                        // equivalent; AllFlights needs no guard.
                        if (!roundResolvedTask.ScoreNormalised.IsEmpty
                            && roundResolvedTask.Flights is not AllFlights && entry.Flights.Length > 1)
                        {
                            throw new NotSupportedException(
                                $"Fixture '{fixture.Slug}': slot (round {roundOfView}, group {groupNo}, pilot {pilotNo}) "
                                + $"holds {entry.Flights.Length} flights but task '{roundResolvedTask.Code}' selects "
                                + $"{roundResolvedTask.Flights.GetType().Name} — the all-flights bridge composition "
                                + "cannot be proven selection-equivalent.");
                        }

                        // Builds metrics as FlightInterpreter does, without calling it; no per-flight validity
                        // gating, as the row state is the only gate.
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
    /// True iff the selection clamps flights' metrics to targets (BestNFlights,
    /// ExactlyNInOrder).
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
    /// Mirrors the engine's internal ScoreNormalised evaluation for LookupTerm and
    /// ConstantTerm only, refusing anything else.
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
    /// First row whose UpTo bounds the value (null is unbounded); a missing metric throws
    /// and exhausted rows give 0, as the engine does.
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
    // Internal so ParallelRunComparator reuses this walk.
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

                // All rows compare: a make-up's oracle cell sits at its hosting (round, group), though
                // its score aggregates into the counts-for round.
                CompareDummyRows("normalised", fixture, outcome, entries, view, (taskNo, roundOfView, groupNo, reFlightNo), compared, mismatches);

                foreach (var result in view.Results.Where(r => !r.ReferenceOnly))
                {
                    var pilotNo = pilotByCompetitor[result.CompetitorRef];
                    RecordCell("normalised", pilotNo, roundOfView, groupNo, taskNo, reFlightNo, compared, mismatches);

                    AddIfDifferent(
                        mismatches, "normalised", pilotNo, roundOfView, groupNo, result.RawScore,
                        OracleCell(fixture, taskNo, roundOfView, groupNo, reFlightNo, pilotNo)?.NormalisedScore,
                        taskNo, reFlightNo);

                    // Keyed to CountsForRoundOrdinal ?? own round, with the hosting task-round's task code.
                    // An Original plus its re-flight collapses by class rule; other doubles fail here.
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
    /// Adds a normalised cell as ScoreCompetition collapses them: a second cell is legal only as
    /// an Original plus one reflight-role entry, else it is a destination collision.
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
    // Internal so ParallelRunComparator reuses it.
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

        // Every pilot we place must be in the oracle, except an unrankedZeroOnly pilot on zero
        // strictly behind every ranked place.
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

            // A pilot absent from /competition-result never reaches this loop, matching GliderScore's
            // omission of a never-flown pilot.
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
    /// Final totals (parity only): declared totals must equal our Score exactly, catching
    /// a discard that keeps placing order.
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

    // --------------------------------------------- complete-result grains
    /// <summary>
    /// One competitor's actual result from the public finals and conservation collapse;
    /// expected values always come from the fixture oracle.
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
    /// Asserts the complete-result oracle: available fields compare exactly, others never read
    /// as zero. Mismatches ride the ranking grain under their own names.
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

        // The fixture's drop dimension is the discard unit (ByRound or ByTask);
        // with no drop policy, "round" holds vacuously.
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
    /// Requires each fixture's snapshot scope and every result field's availability; pure,
    /// returning the field to availability map.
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
    /// Pre-drop totals must equal our summed cells, so a drop or penalty shift cannot
    /// mask a cell error.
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
    /// Declared aggregate-penalty deductions must equal ours; a missing declaration
    /// never reads as zero.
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
    /// Discards must agree in kind, identity and value (a wrong zero drop keeps the total).
    /// unrankedZeroOnly pilots carry no assertion.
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
    /// Pure verdict per competitor: kept cells minus aggregate penalties equals the
    /// published Score, with Disqualified flags agreeing.
    /// </summary>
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
    /// One competitor's conservation figures; dropped rounds and values catch a wrong-round
    /// zero drop that the sum cannot.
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
    /// Arranges the read results as ScoreCompetition does, folds them through
    /// ScoringService.Aggregate, mirrors penalties and reads the published final.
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

        // Walks rounds as ScoreCompetition does, omitting task-rounds with no Entry rather than
        // scoring zeros nobody flew, which a drop-worst policy would take.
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

            // Mirrors the engine: TaskRound and Competition penalties resolve once per attempt,
            // one record per occurrence.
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

            // The dropped set per fixture RoundNo with values, summed per round.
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
    /// The one overlap predicate, shared with the parallel-run comparator: UseTeams with
    /// NbrForTeamScore 3. Other methods are ledgered (T1), never emulated.
    /// </summary>
    internal static bool TeamGrainOverlap(GliderscoreFixture fixture) =>
        fixture.Competition.Triage?.UseTeams == true
        && fixture.Competition.Triage?.NbrForTeamScore == 3
        && fixture.Entries.CompPilots.Rows.Any(r => (r.Team ?? 0) > 0);

    /// <summary>
    /// Checks our standings against the classification contract, only on overlap.
    /// </summary>
    /// <returns>The mismatches, and the derived standings (null when skipped).</returns>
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

            // Exactly the aggregate's records for this team, ordered by .Value as CompetitorId
            // is not comparable.
            var expectedMemberRefs = memberships.Select(m => m.CompetitorRef).OrderBy(c => c.Value).ToList();
            var actualMemberRefs = standing.Members.Select(m => m.CompetitorRef).OrderBy(c => c.Value).ToList();

            if (!expectedMemberRefs.SequenceEqual(actualMemberRefs))
            {
                mismatches.Add(new TeamMismatch(team.Name,
                    $"members [{string.Join(", ", actualMemberRefs.Select(NameOf))}] but the aggregate holds "
                    + $"[{string.Join(", ", expectedMemberRefs.Select(NameOf))}]."));
            }

            // Contributors: the three highest placed, eligible scores, ties by placing then competitor id.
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

            // Each member's state: score survives withdrawal, disqualified holds no placing,
            // Contributes=false never counts.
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

        // Total desc, placing sum asc, best individual placing asc (nulls last), name; teams
        // equal on all three share a place.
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
    /// Compares standings with expected-teams.json: total, place group, counted pilots as a set.
    /// </summary>
    /// <returns>The mismatches, and the number of oracle standings compared.</returns>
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
            // The team grain already reported the null standings.
            return (mismatches, 0);
        }

        if (derived.Standings.Length != oracle.Standings.Count)
        {
            mismatches.Add(new TeamMismatch("(universe)",
                $"{derived.Standings.Length} derived standings but the GS ladder carries {oracle.Standings.Count}."));
        }

        // The oracle keys teams by number and the replay names them "Team {number}".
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

        // Every team at place n is in the oracle's n or =n group, and vice versa.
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
    // Internal so ParallelRunComparator shares it.
    /// <summary>
    /// Compares a group's dummy rows with the cell GliderScore stored for the flyer;
    /// the dummy joins no pilot's totals.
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

    /// <summary>Every oracle cell must be compared by every grain, else a mismatch. A declared
    /// scored window passes only its own keys.</summary>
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
    /// Under a declared scored window no compared cell may lie outside it; otherwise a no-op.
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
