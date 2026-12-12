// Seed-run versus GliderScore: raw scores as produced, no GliderScore composition, and no
// ledger subtracted. The difference set must equal the triaged set, under verified provenance.

using System.Globalization;
using Soarscore.Application;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

/// <summary>The set-equality verdict, exactness first.</summary>
public enum ParallelRunVerdict
{
    /// <summary>Empty computed set against an empty triaged set — the pair is exact, loudly.</summary>
    Exact,

    /// <summary>The computed difference set is exactly the triaged set.</summary>
    MatchesTriagedSet,

    /// <summary>An untriaged computed difference, a triaged difference that failed to
    /// appear, or a provenance break. Escalates for human triage — never a ledger edit.</summary>
    Mismatch,
}

/// <summary>
/// The parallel-run result: computed differences, both set-equality failures, the
/// provenance verdict and a render.
/// </summary>
public sealed record ParallelRunReport(
    string FixtureSlug,
    string SeedSlug,
    ParallelRunVerdict Verdict,
    IReadOnlyList<GrainMismatch> ComputedDifferences,
    IReadOnlyList<GrainMismatch> UntriagedDifferences,
    IReadOnlyList<ParallelRunMissingCell> MissingDifferences,
    IReadOnlyList<string> ProvenanceBreaks,
    int RawCellsCompared,
    int NormalisedCellsCompared,
    int RankingPilotsCompared,
    int OracleCells,
    int TriagedEntries,
    int TeamStandingsCompared = 0,
    int OracleTeamStandings = 0,
    bool IsMultiTask = false)
{
    public bool Exact => Verdict == ParallelRunVerdict.Exact;

    /// <summary>True for Exact and MatchesTriagedSet — the scenario's "the parallel-run
    /// ledger is exactly the triaged set" assertion (Exact is its empty case).</summary>
    public bool TriagedSetMatches => Verdict != ParallelRunVerdict.Mismatch;

    public string Render()
    {
        var invariant = CultureInfo.InvariantCulture;
        var lines = new List<string>
        {
            Verdict switch
            {
                ParallelRunVerdict.Exact =>
                    $"PARALLEL RUN EXACT — fixture '{FixtureSlug}' under seed '{SeedSlug}': the seed-run and the "
                    + "GS oracle agree at every grain (no computed differences, no triaged differences). "
                    + "Exactness is a reported outcome, not a tuned expectation: the club could have run the "
                    + "seed class in parallel and recorded identical score papers and placings.",
                ParallelRunVerdict.MatchesTriagedSet =>
                    $"PARALLEL RUN VERDICT — fixture '{FixtureSlug}' under seed '{SeedSlug}': the computed "
                    + $"difference set is EXACTLY the triaged set ({TriagedEntries} triaged, "
                    + $"{ComputedDifferences.Count} computed, every entry witnessed). The parallel run reports "
                    + "exactly the triaged differences and nothing else.",
                _ =>
                    $"PARALLEL RUN VERDICT — fixture '{FixtureSlug}' under seed '{SeedSlug}': FAIL — the computed "
                    + "difference set is NOT exactly the triaged set (seed-definition-parallel-run.md WI-2.3: "
                    + "never reclassify by editing the ledger to fit; escalate for human triage).",
            },
            IsMultiTask
                ? "grain       | round | group | pilot | seed-run  | GS oracle | delta    | task | refl"
                : "grain       | round | group | pilot | seed-run  | GS oracle | delta",
            IsMultiTask
                ? "------------|-------|-------|-------|-----------|-----------|----------|------|-----"
                : "------------|-------|-------|-------|-----------|-----------|------",
        };

        lines.AddRange(ComputedDifferences
            .OrderBy(m => m.Grain, StringComparer.Ordinal)
            .ThenBy(m => m.TaskNo).ThenBy(m => m.RoundNo).ThenBy(m => m.GroupNo)
            .ThenBy(m => m.ReFlightNo).ThenBy(m => m.PilotNo)
            .Select(m => string.Format(
                invariant,
                IsMultiTask
                    ? "{0,-11} | {1,5} | {2,5} | {3,5} | {4,-9} | {5,-9} | {6,-8} | {7,4} | {8,4}"
                    : "{0,-11} | {1,5} | {2,5} | {3,5} | {4,-9} | {5,-9} | {6}",
                m.Grain, m.RoundNo, m.GroupNo, m.PilotNo,
                m.Ours?.ToString(invariant) ?? "(none)",
                m.Expected?.ToString(invariant) ?? "(none)",
                m.Delta,
                m.TaskNo?.ToString(invariant) ?? "-",
                m.ReFlightNo)));

        if (ComputedDifferences.Count == 0)
        {
            lines.Add("(no computed differences)");
        }

        if (UntriagedDifferences.Count > 0)
        {
            lines.Add("");
            lines.Add(
                $"UNTRIAGED computed differences ({UntriagedDifferences.Count}) — outside the triaged set; a "
                + "genuine engine divergence (triage kind 3) escalates to a defect, never a ledger edit:");
            lines.AddRange(UntriagedDifferences.Select(m =>
                $"  {m.Grain} {TaskLabel(m.TaskNo, m.ReFlightNo)}r{m.RoundNo}/g{m.GroupNo} p{m.PilotNo}: seed-run {m.Ours?.ToString(invariant) ?? "(none)"} "
                + $"vs GS oracle {m.Expected?.ToString(invariant) ?? "(none)"} — {m.Detail}"));
        }

        if (MissingDifferences.Count > 0)
        {
            lines.Add("");
            lines.Add(
                $"TRIAGED differences that failed to appear ({MissingDifferences.Count}) — a triaged difference "
                + "that fails to appear FAILS the scenario (WI-2.3): a resolved difference fails its stale "
                + "expectation in every mode, never by editing the ledger to fit:");
            lines.AddRange(MissingDifferences
                .OrderBy(m => m.Grain, StringComparer.Ordinal)
                .ThenBy(m => m.Cell.Round).ThenBy(m => m.Cell.Group).ThenBy(m => m.Cell.PilotNo)
                .Select(m =>
                    $"  {m.Grain} {TaskLabel(m.Cell.Task, m.Cell.ReFlight)}r{m.Cell.Round}/g{m.Cell.Group} p{m.Cell.PilotNo}: the ledger declares seed-run "
                    + $"{m.Cell.Seed?.ToString(invariant) ?? "(none)"} vs GS oracle "
                    + $"{m.Cell.Gs?.ToString(invariant) ?? "(none)"} but the run produced no such difference "
                    + $"— {FirstSentence(m.EntryDifference)}"));
        }

        if (ProvenanceBreaks.Count > 0)
        {
            lines.Add("");
            lines.Add(
                $"PROVENANCE breaks ({ProvenanceBreaks.Count}) — the run did not run under the ledger's "
                + "disclosed provenance (P4):");
            lines.AddRange(ProvenanceBreaks.Select(b => $"  {b}"));
        }

        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>"t2 " or "t2.1 " (task, then re-flight number above 0) naming a cell's task; empty for a single-task cell.</summary>
    internal static string TaskLabel(int? taskNo, int reFlightNo)
    {
        if (taskNo is null)
        {
            return string.Empty;
        }

        var reFlight = reFlightNo > 0 ? $".{reFlightNo}" : string.Empty;

        return string.Create(CultureInfo.InvariantCulture, $"t{taskNo}{reFlight} ");
    }

    /// <summary>The one-glance form of a long difference — the first
    /// sentence, capped; the ledger JSON carries the full text.</summary>
    private static string FirstSentence(string text)
    {
        var cut = text.IndexOf(". ", StringComparison.Ordinal);
        var sentence = cut < 0 ? text : text[..(cut + 1)];

        return sentence.Length <= 200 ? sentence : sentence[..197] + "...";
    }
}

public static class ParallelRunComparator
{
    public static async Task<ParallelRunReport> CompareAsync(
        GliderscoreFixture fixture,
        ParallelRunLedger ledger,
        ReplayOutcome outcome,
        IEventStore eventStore,
        HttpClient client)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(outcome);
        ArgumentNullException.ThrowIfNull(eventStore);
        ArgumentNullException.ThrowIfNull(client);

        // The adopted seed definition backs the provenance check; the entry streams back the
        // normalised walk's destination-collision guard.
        var competition = await Comparator.LoadCompetitionAsync(eventStore, outcome);
        var entries = await Comparator.LoadEntriesAsync(eventStore, outcome);

        var rawMismatches = new List<GrainMismatch>();
        var normalisedMismatches = new List<GrainMismatch>();
        var rankingMismatches = new List<GrainMismatch>();
        var comparedRaw = new HashSet<string>();
        var comparedNormalised = new HashSet<string>();

        // The three grains over the seed-run, with no ledger subtraction.
        await CompareRawGrainAsProducedAsync(
            fixture, outcome, client, entries, comparedRaw, rawMismatches);

        // The normalised walk runs for its grain and collision guard; the collected cells are
        // discarded.
        var discardedCells = new Dictionary<CompetitorId, List<TaskRoundScore>>();
        await Comparator.CompareNormalisedGrainAsync(
            fixture, outcome, client, entries, competition.AdoptedRules.Definition, comparedNormalised,
            normalisedMismatches, discardedCells);

        var finalScores = await Comparator.GetAsync<CompetitionScoreView>(
            client, $"/competition-result?competitionRef={outcome.CompetitionId.Value}");
        Comparator.CompareRankingGrain(fixture, outcome, finalScores, rankingMismatches);

        // The teams grain is gated and oracle-guarded; a skipped pair shows zero counts, never
        // parity.
        var (teamsMismatches, teamStandingsCompared, oracleTeamStandings) =
            await CompareTeamsGrainAsync(fixture, outcome, competition, client);

        // An oracle cell never compared is itself a difference. Under a declared scored window the
        // coverage universe is the window.
        var oracleUniverse = ledger.Provenance.ScoredWindowRounds is { } scoredWindow
            ? fixture.ExpectedScores.Scores.Keys.Where(key => OracleRoundNo(key) <= scoredWindow)
            : fixture.ExpectedScores.Scores.Keys;

        // Declared excluded cells shrink the universe too: GliderScore phantom rows the seed-run
        // can never produce.
        var excludedCells = ledger.Provenance.ExcludedOracleCells;

        foreach (var excluded in excludedCells ?? [])
        {
            excluded.RequireTask(fixture.Slug, fixture.IsMultiTask);
        }

        var comparableUniverse = (excludedCells is not { Count: > 0 }
            ? oracleUniverse
            : oracleUniverse.Where(key => !IsDeclaredExcluded(key, excludedCells))).ToList();

        Comparator.EnsureOracleCoverage(
            comparableUniverse, comparedRaw, "raw", rawMismatches);
        Comparator.EnsureOracleCoverage(
            comparableUniverse, comparedNormalised, "normalised", normalisedMismatches);

        // The computed set, ledger-shaped and minus nothing.
        var computed = rawMismatches.Concat(normalisedMismatches).Concat(rankingMismatches).Concat(teamsMismatches).ToList();

        // Structural validation first: bad dispositions or cells fail loudly in every mode.
        foreach (var entry in ledger.TriagedDifferences)
        {
            entry.ValidateCells(fixture.Slug, fixture.IsMultiTask);
        }

        // Set equality both ways: every mismatch equals a declared cell, every declared cell fires.
        var (untriaged, missing) = MatchDifferenceSets(computed, ledger);

        var provenanceBreaks = CheckProvenance(fixture, ledger, outcome, competition);

        var hasMismatch = provenanceBreaks.Count > 0 || untriaged.Count > 0 || missing.Count > 0;
        var isExact = computed.Count == 0 && ledger.TriagedDifferences.Count == 0;
        var verdict = ParallelRunVerdict.MatchesTriagedSet;
        if (hasMismatch)
        {
            verdict = ParallelRunVerdict.Mismatch;
        }
        else if (isExact)
        {
            verdict = ParallelRunVerdict.Exact;
        }

        var report = new ParallelRunReport(
            FixtureSlug: fixture.Slug,
            SeedSlug: ledger.Pair.Seed,
            Verdict: verdict,
            ComputedDifferences: computed,
            UntriagedDifferences: untriaged,
            MissingDifferences: missing,
            ProvenanceBreaks: provenanceBreaks,
            RawCellsCompared: comparedRaw.Count,
            NormalisedCellsCompared: comparedNormalised.Count,
            RankingPilotsCompared: fixture.ExpectedResult.Ranks.Length,
            OracleCells: fixture.ExpectedScores.Scores.Count,
            TriagedEntries: ledger.TriagedDifferences.Count,
            TeamStandingsCompared: teamStandingsCompared,
            OracleTeamStandings: oracleTeamStandings,
            IsMultiTask: fixture.IsMultiTask);

        ComparedCellsRecorder.Record(fixture.Slug, $"parallel-run / {ledger.Pair.Seed}", new Dictionary<string, int>
        {
            ["raw"] = report.RawCellsCompared,
            ["normalised"] = report.NormalisedCellsCompared,
            ["ranking"] = report.RankingPilotsCompared,
            ["teams"] = report.TeamStandingsCompared,
        });

        return report;
    }

    /// <summary>
    /// Pure set-equality core: every mismatch equals a declared cell (grain, identity, both
    /// values) and every declared cell is witnessed.
    /// </summary>
    internal static (
        IReadOnlyList<GrainMismatch> Untriaged,
        IReadOnlyList<ParallelRunMissingCell> Missing) MatchDifferenceSets(
            IReadOnlyList<GrainMismatch> computed, ParallelRunLedger ledger)
    {
        var untriaged = computed
            .Where(mismatch => !ledger.TriagedDifferences.Any(entry => entry.Covers(mismatch)))
            .ToList();

        var missing = ledger.TriagedDifferences
            .SelectMany(entry => (entry.Cells ?? []).Select(cell => (entry, cell)))
            .Where(x => !computed.Any(mismatch => CellWitnesses(x.entry, x.cell, mismatch)))
            .Select(x => new ParallelRunMissingCell(
                x.entry.Grain, x.cell, x.entry.Difference))
            .ToList();

        return (untriaged, missing);
    }

    /// <summary>True when the mismatch equals the declared cell: grain, identity and both
    /// pinned values.</summary>
    internal static bool CellWitnesses(
        ParallelRunDifferenceEntry entry, ParallelRunExpectedCell cell, GrainMismatch mismatch) =>
        entry.Grain.Equals(mismatch.Grain, StringComparison.OrdinalIgnoreCase)
        && cell.CoversTask(mismatch)
        && cell.Round == mismatch.RoundNo
        && cell.Group == mismatch.GroupNo
        && cell.PilotNo == mismatch.PilotNo
        && cell.Gs == mismatch.Expected
        && cell.Seed == mismatch.Ours;

    // ------------------------------------------------------- grain 1 (raw)
    /// <summary>
    /// The seed-run's pre-normalisation score as produced against GliderScore's RawScore,
    /// with no term evaluation; entries only resolve dummy flyers.
    /// </summary>
    private static async Task CompareRawGrainAsProducedAsync(
        GliderscoreFixture fixture,
        ReplayOutcome outcome,
        HttpClient client,
        IReadOnlyDictionary<EntryId, Entry> entries,
        HashSet<string> compared,
        List<GrainMismatch> mismatches)
    {
        var groupByGroupId = outcome.GroupIdByGroup.ToDictionary(kv => kv.Value, kv => kv.Key);
        var pilotByCompetitor = outcome.CompetitorByPilotNo.ToDictionary(kv => kv.Value, kv => kv.Key);

        foreach (var taskRound in outcome.TaskRounds)
        {
            var views = await Comparator.GetAsync<IReadOnlyList<GroupScoreView>>(
                client,
                $"/task-round-result?competitionRef={outcome.CompetitionId.Value}"
                + $"&phaseOrdinal={outcome.PhaseOrdinal}"
                + $"&roundOrdinal={taskRound.RoundOrdinal}"
                + $"&taskRoundOrdinal={taskRound.TaskRoundOrdinal}");

            foreach (var view in views)
            {
                var group = groupByGroupId[view.GroupRef];
                var (taskNo, roundOfView, groupNo, reFlightNo) = (group.TaskNo, group.RoundNo, group.GroupNo, group.ReFlightNo);

                Comparator.CompareDummyRows("raw", fixture, outcome, entries, view, (taskNo, roundOfView, groupNo, reFlightNo), compared, mismatches);

                foreach (var result in view.Results.Where(r => !r.ReferenceOnly))
                {
                    var pilotNo = pilotByCompetitor[result.CompetitorRef];
                    Comparator.RecordCell("raw", pilotNo, roundOfView, groupNo, taskNo, reFlightNo, compared, mismatches);

                    Comparator.AddIfDifferent(
                        mismatches, "raw", pilotNo, roundOfView, groupNo,
                        result.PreNormalisationScore,
                        Comparator.OracleCell(fixture, taskNo, roundOfView, groupNo, reFlightNo, pilotNo)?.RawScore,
                        taskNo, reFlightNo);
                }
            }
        }
    }

    // -------------------------------------------------------- teams grain
    /// <summary>
    /// Seed-run standings against GliderScore's ladder, only on overlap (oracle required).
    /// </summary>
    /// <returns>The ledger-shaped rows, standings compared and oracle standing count.</returns>
    private static async Task<(IReadOnlyList<GrainMismatch> Mismatches, int Compared, int OracleCount)>
        CompareTeamsGrainAsync(
            GliderscoreFixture fixture,
            ReplayOutcome outcome,
            Competition competition,
            HttpClient client)
    {
        if (!Comparator.TeamGrainOverlap(fixture))
        {
            return ([], 0, fixture.ExpectedTeams?.Standings.Count ?? 0);
        }

        if (fixture.ExpectedTeams is not { } oracle)
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': expected-teams.json is missing although the fixture opens the teams-grain gate "
                + "(UseTeams=true, NbrForTeamScore == 3, populated teams) — the GS team-ladder oracle was never "
                + "authored. A team-bearing overlap pair without one is a curation bug; author the ladder "
                + "(grow-corpus-team-parity-fixtures.md WI-1C) rather than skip the comparison.");
        }

        var mismatches = new List<GrainMismatch>();
        var pilotByCompetitor = outcome.CompetitorByPilotNo.ToDictionary(kv => kv.Value, kv => kv.Key);

        var derived = (await Comparator.GetAsync<TeamStandingsView>(
                client, $"/competition-team-result?competitionRef={outcome.CompetitionId.Value}"))
            .Derived;

        if (derived is null
            || derived.Method != TeamClassificationEngine.MethodBestThreeScoreSum
            || derived.SourceClassification != TeamClassificationEngine.SourceCompetitionFinalAggregate)
        {
            mismatches.Add(new GrainMismatch(
                "teams", 0, 0, 0, null, null,
                derived is null
                    ? "the derived team standings are null although the fixture opens the teams-grain gate "
                        + "(UseTeams=true, NbrForTeamScore == 3, populated teams) and the replay mapped its teams."
                    : $"the derived team classification is '{derived.Method}' over '{derived.SourceClassification}' "
                        + $"but the gate overlaps only the MVP's '{TeamClassificationEngine.MethodBestThreeScoreSum}' over "
                        + $"'{TeamClassificationEngine.SourceCompetitionFinalAggregate}' — the two sides' methods "
                        + "do not overlap."));
            return (mismatches, 0, oracle.Standings.Count);
        }

        var teamRefByNumber = new Dictionary<int, ScoringTeamId>();
        var numberByTeamRef = new Dictionary<ScoringTeamId, int>();

        foreach (var team in competition.ScoringTeams)
        {
            if (team.Name.StartsWith("Team ", StringComparison.Ordinal)
                && int.TryParse(team.Name["Team ".Length..], CultureInfo.InvariantCulture, out var number))
            {
                teamRefByNumber[number] = team.Id;
                numberByTeamRef[team.Id] = number;
            }
        }

        // Team population: the count row pins team 0 (GliderScore numbers start at 1);
        // extras or missing pin the existing side.
        if (derived.Standings.Length != oracle.Standings.Count)
        {
            mismatches.Add(new GrainMismatch(
                "teams", 0, 0, 0, derived.Standings.Length, oracle.Standings.Count,
                $"team universe: the seed-run derived {derived.Standings.Length} standings but the GS ladder "
                + $"carries {oracle.Standings.Count}."));
        }

        var oracleNumbers = oracle.Standings.Select(s => s.Team).ToHashSet();

        foreach (var (teamRef, number) in numberByTeamRef)
        {
            if (!oracleNumbers.Contains(number))
            {
                var extra = derived.Standings.First(s => s.TeamRef == teamRef);
                mismatches.Add(new GrainMismatch(
                    "teams", number, 0, 0, extra.Total, null,
                    $"team {number}: the seed-run derives a standing totalling {extra.Total} but the GS ladder "
                    + "names no such team."));
            }
        }

        var compared = 0;

        foreach (var oracleStanding in oracle.Standings)
        {
            if (!teamRefByNumber.TryGetValue(oracleStanding.Team, out var teamRef))
            {
                mismatches.Add(new GrainMismatch(
                    "teams", oracleStanding.Team, 0, 0, null, oracleStanding.TeamScore,
                    $"team {oracleStanding.Team}: the GS ladder totals {oracleStanding.TeamScore} but the replay "
                    + "defined no such team."));
                continue;
            }

            var standing = derived.Standings.FirstOrDefault(s => s.TeamRef == teamRef);

            if (standing is null)
            {
                mismatches.Add(new GrainMismatch(
                    "teams", oracleStanding.Team, 0, 0, null, oracleStanding.TeamScore,
                    $"team {oracleStanding.Team}: the GS ladder totals {oracleStanding.TeamScore} but the seed-run "
                    + "derived no standing."));
                continue;
            }

            compared++;

            if (standing.Total != oracleStanding.TeamScore)
            {
                mismatches.Add(new GrainMismatch(
                    "teams", oracleStanding.Team, 0, 0, standing.Total, oracleStanding.TeamScore,
                    $"team {oracleStanding.Team} total: seed-run {standing.Total} vs GS ladder "
                    + $"{oracleStanding.TeamScore}."));
            }

            var place = int.Parse(
                oracleStanding.Rank.TrimStart('='),
                CultureInfo.InvariantCulture);

            if (standing.Placing != place)
            {
                mismatches.Add(new GrainMismatch(
                    "teams", oracleStanding.Team, 0, 0, standing.Placing, place,
                    $"team {oracleStanding.Team} place: seed-run {standing.Placing} vs GS ladder "
                    + $"'{oracleStanding.Rank}'."));
            }

            // Counted pilots compare as a set: one row per pilot in the symmetric difference,
            // 1 or null, with the team number as group.
            var ourCounted = new List<long>();
            var unmapped = new List<string>();

            foreach (var contributor in standing.Contributors)
            {
                if (pilotByCompetitor.TryGetValue(contributor.CompetitorRef, out var pilotNo))
                {
                    ourCounted.Add(pilotNo);
                }
                else
                {
                    unmapped.Add(contributor.CompetitorRef.ToString());
                }
            }

            if (unmapped.Count > 0)
            {
                mismatches.Add(new GrainMismatch(
                    "teams", oracleStanding.Team, 0, 0, null, null,
                    $"team {oracleStanding.Team} contributors: seed-run contributor(s) "
                    + $"[{string.Join(", ", unmapped)}] map to no replayed pilot — the GS ladder's counted pilots "
                    + "cannot be compared."));
                continue;
            }

            foreach (var pilot in ourCounted.Where(p => !oracleStanding.CountedPilots.Contains(p)).Order())
            {
                mismatches.Add(new GrainMismatch(
                    "teams", pilot, 0, oracleStanding.Team, 1, null,
                    $"team {oracleStanding.Team} contributors: seed-run counts pilot {pilot} but the GS ladder "
                    + "does not."));
            }

            foreach (var pilot in oracleStanding.CountedPilots.Where(p => !ourCounted.Contains(p)).Order())
            {
                mismatches.Add(new GrainMismatch(
                    "teams", pilot, 0, oracleStanding.Team, null, 1,
                    $"team {oracleStanding.Team} contributors: the GS ladder counts pilot {pilot} but the seed-run "
                    + "does not."));
            }
        }

        // Place-group membership follows from the per-team place rows, so there are no separate rows.
        return (mismatches, compared, oracle.Standings.Count);
    }

    // ---------------------------------------------------------- provenance

    /// <summary>One oracle key's RoundNo — the keyFormat is
    /// {"TaskNo"}/{"RoundNo"}/{"GroupNo"}/{"ReFlightNo"}/{"PilotNo"}.</summary>
    private static int OracleRoundNo(string oracleKey) =>
        int.Parse(oracleKey.Split('/')[1], CultureInfo.InvariantCulture);

    /// <summary>True when a declared excluded cell covers the oracle key
    /// (TaskNo/RoundNo/GroupNo/ReFlightNo/PilotNo): round, group, and pilot or "*".</summary>
    private static bool IsDeclaredExcluded(
        string oracleKey, IReadOnlyList<ParallelRunExcludedCell> excludedCells)
    {
        var parts = oracleKey.Split('/');
        var taskNo = int.Parse(parts[0], CultureInfo.InvariantCulture);
        var roundNo = int.Parse(parts[1], CultureInfo.InvariantCulture);
        var groupNo = int.Parse(parts[2], CultureInfo.InvariantCulture);
        var pilotNo = long.Parse(parts[4], CultureInfo.InvariantCulture);

        return excludedCells.Any(cell => cell.Covers(taskNo, roundNo, groupNo, pilotNo));
    }

    /// <summary>
    /// The run must have run under the ledger's provenance: content hash, bindings, seed
    /// identity and metric mappings against the adopted class.
    /// </summary>
    private static List<string> CheckProvenance(
        GliderscoreFixture fixture,
        ParallelRunLedger ledger,
        ReplayOutcome outcome,
        Competition competition)
    {
        var breaks = new List<string>();

        if (string.IsNullOrEmpty(outcome.DefinitionContentHash))
        {
            breaks.Add(
                "the replay outcome carries no definition content hash — the seed class was not published "
                + "through /publish-class-definition (WI-1's publication proof).");
        }

        var adopted = competition.AdoptedRules.Definition;

        if (adopted.Name != ledger.SeedClass.Name || adopted.Version != ledger.SeedClass.Version)
        {
            breaks.Add(
                $"the adopted class is '{adopted.Name} — {adopted.Version}' but the ledger discloses "
                + $"'{ledger.SeedClass.Name} — {ledger.SeedClass.Version}'.");
        }

        if (outcome.ParallelRunBindings is null)
        {
            breaks.Add(
                "the replay outcome carries no parallel-run bindings — the run was not a parallel-run "
                + "replay, so the ledger's binding provenance cannot be verified.");
        }
        else
        {
            var actual = outcome.ParallelRunBindings;

            foreach (var declared in ledger.Provenance.ParameterBindings)
            {
                if (!actual.TryGetValue(declared.Parameter, out var value))
                {
                    breaks.Add(
                        $"the ledger binds '{declared.Parameter}' = {declared.Value} but the run bound no "
                        + "such parameter.");
                }
                else if (value != declared.Value)
                {
                    breaks.Add(
                        $"the ledger binds '{declared.Parameter}' = {declared.Value} but the run bound "
                        + $"{value}.");
                }
            }

            foreach (var (parameter, value) in actual)
            {
                if (ledger.Provenance.ParameterBindings.All(b => b.Parameter != parameter))
                {
                    breaks.Add(
                        $"the run bound '{parameter}' = {value} but the ledger's provenance block names no "
                        + "such binding.");
                }
            }
        }

        var declaredMetrics = adopted.Phases
            .SelectMany(p => p.Tasks)
            .SelectMany(t => t.Metrics)
            .ToList();

        foreach (var mapping in ledger.Provenance.MetricMappings)
        {
            var matches = declaredMetrics.Where(m => m.Name == mapping.Metric).ToList();

            if (matches.Count == 0)
            {
                breaks.Add(
                    $"the ledger discloses metric '{mapping.Metric}' but the adopted seed class declares no "
                    + "such metric.");
                continue;
            }

            // A multi-phase seed declares a shared metric once per phase; identical duplicates are
            // fine, differing ones break.
            if (matches.Select(m => $"{m.Kind}/{Describe(m.WhenNotRecorded)}").Distinct().Count() > 1)
            {
                breaks.Add(
                    $"the ledger discloses metric '{mapping.Metric}' but the adopted seed class declares it "
                    + "differently across phases — the disclosure cannot name which declaration it means.");
                continue;
            }

            var whenNotRecorded = matches[0].WhenNotRecorded;

            // Only Flag and Number values can be seed-declared; anything else breaks.
            var resolves = mapping.Resolved.ValueKind switch
            {
                System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False =>
                    whenNotRecorded is { Kind: MeasuredKind.Flag, Flag: { } flag }
                    && flag == mapping.Resolved.GetBoolean(),
                System.Text.Json.JsonValueKind.Number =>
                    whenNotRecorded is { Kind: MeasuredKind.Number, Number: { } number }
                    && number == mapping.Resolved.GetDecimal(),
                _ => false,
            };

            if (!resolves)
            {
                breaks.Add(
                    $"the ledger discloses '{mapping.Metric}' resolving to {mapping.Resolved.GetRawText()} when unrecorded, "
                    + $"but the adopted seed class declares whenNotRecorded = {Describe(whenNotRecorded)} — "
                    + "the disclosure and the seed have drifted; re-author the ledger beside a re-triage, "
                    + "never the seed to fit.");
            }
        }

        // Every derived metric must be declared by the adopted seed, matched across phases;
        // a name the seed lacks is a disclosure bug.
        foreach (var derived in ledger.Provenance.DerivedMetrics ?? [])
        {
            var matches = declaredMetrics.Where(m => m.Name == derived.Metric).ToList();

            if (matches.Count == 0)
            {
                breaks.Add(
                    $"the ledger derives metric '{derived.Metric}' from '{derived.Source}' but the adopted seed class "
                    + "declares no such metric — the derivation names nothing the run could capture under.");
            }
            else if (matches.Select(m => $"{m.Kind}/{Describe(m.WhenNotRecorded)}").Distinct().Count() > 1)
            {
                breaks.Add(
                    $"the ledger derives metric '{derived.Metric}' but the adopted seed class declares it "
                    + "differently across phases — the disclosure cannot name which declaration it means.");
            }
        }

        // The declared scored window equals the run's prescribed round count.
        if (ledger.Provenance.ScoredWindowRounds is { } scoredWindow)
        {
            var prescribed = outcome.RoundOrdinalByRoundNo.Count;

            if (prescribed != scoredWindow)
            {
                breaks.Add(
                    $"the ledger declares scoredWindowRounds {scoredWindow} but the run prescribed {prescribed} "
                    + "rounds — the run did not run under the disclosed window; re-triage, never silently shrink.");
            }
        }

        // Every declared reading instrument matches the competition's: name, metric and tape scale.
        foreach (var declared in ledger.Provenance.DeclaredInstruments ?? [])
        {
            var tape = TapeCorpus.All.FirstOrDefault(t => t.FileName == declared.TapeSlug);

            if (tape is null)
            {
                breaks.Add(
                    $"the ledger declares instrument '{declared.Instrument}' on tape slug '{declared.TapeSlug}', "
                    + "which TapeCorpus names no tape for — the declared scale cannot be verified.");
                continue;
            }

            var actual = competition.DeclaredInstruments?.Instruments
                .FirstOrDefault(i => i.Instrument == declared.Instrument);

            if (actual is null)
            {
                breaks.Add(
                    $"the ledger declares instrument '{declared.Instrument}' for metric '{declared.Metric}' but the "
                    + "competition declared no such instrument — the run did not run under the disclosed scale.");
                continue;
            }

            if (!string.Equals(actual.Metric, declared.Metric, StringComparison.Ordinal))
            {
                breaks.Add(
                    $"the ledger declares instrument '{declared.Instrument}' for metric '{declared.Metric}' but the "
                    + $"competition declared it for metric '{actual.Metric}'.");
            }

            if (!ReadingScalesEqual(tape.Tape.ToReadingScale(), actual.Scale))
            {
                breaks.Add(
                    $"the ledger declares instrument '{declared.Instrument}' on tape '{declared.TapeSlug}' but the "
                    + "competition's declared scale differs from that tape's corpus scale — the run did not run "
                    + "under the disclosed scale.");
            }
        }

        // Every declared excluded cell must match an oracle key; a typo would silently shrink
        // the universe.
        if (ledger.Provenance.ExcludedOracleCells is { Count: > 0 } excludedCells)
        {
            foreach (var cell in excludedCells)
            {
                if (!fixture.ExpectedScores.Scores.Keys.Any(key => IsDeclaredExcluded(key, [cell])))
                {
                    breaks.Add(
                        $"the ledger excludes oracle cell r{cell.Round}/g{cell.Group} p{cell.PilotToken()} but the "
                        + "oracle carries no key matching it — a declared cell that matches nothing is a typo; "
                        + "fix the ledger, never silently shrink.");
                }
            }
        }

        return breaks;
    }

    private static bool ReadingScalesEqual(ReadingScale expected, ReadingScale actual) =>
        string.Equals(expected.Unit, actual.Unit, StringComparison.Ordinal)
        && expected.OffScaleReading == actual.OffScaleReading
        && expected.Marks.SequenceEqual(actual.Marks);

    private static string Describe(MeasuredValue? value) => value switch
    {
        null => "(no declared assumption)",
        { Kind: MeasuredKind.Flag, Flag: { } flag } => $"flag {flag}",
        { Kind: MeasuredKind.Number, Number: { } number } => $"number {number}",
        _ => value.Kind.ToString(),
    };
}
