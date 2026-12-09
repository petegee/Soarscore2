using System.Text.RegularExpressions;
using AwesomeAssertions;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

/// <summary>
/// The assertions every registry-driven replay makes, one set per mode. Each
/// failure message leads with <c>&lt;slug&gt; / &lt;mode&gt;[ / &lt;seed&gt;]</c>
/// so a red run names its fixture; the comparator's diff table names grain and
/// cell. What a mode asserts is read from its registry entry, never from the
/// fixture's identity.
/// </summary>
public static partial class ReplayVerdict
{
    // The ledger citation tokens: D1-D6 (arithmetic divergences), trap 3
    // (GS's secondary ladder key), R1 (binary64 double-sum artefacts in GS's
    // persisted raw), T1 (a team method the MVP does not have) and A1 (a
    // persisted GS cell that GS's own arithmetic over the same inputs does not
    // reproduce: a stale rounding grid, an un-normalised cell). A ledgered
    // reason must cite one.
    [GeneratedRegex(@"\bD[1-6]\b|\btrap\s*3\b|\bR1\b|\bT1\b|\bA1\b", RegexOptions.IgnoreCase)]
    private static partial Regex TriageCitationPattern { get; }

    internal static bool IsCitation(string reason) => TriageCitationPattern.IsMatch(reason);

    private static readonly string[] CompleteResultFields =
        ["total", "preDropTotal", "penaltyDeduction", "discards", "places", "population"];

    // ---------------------------------------------------------------- parity

    public static void AssertParity(
        GliderscoreFixture fixture,
        ComparisonReport report,
        CorpusManifestEntry entry,
        CorpusManifestMode mode,
        int phaseDrawnWarnings)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(mode);

        var who = mode.DisplayName(fixture.Slug);

        AssertLedgerGate(fixture, report, who);
        AssertLedgerSize(who, fixture.Divergences.Count, mode);
        AssertWarningCount(who, phaseDrawnWarnings, mode);

        var unattributed = fixture.Divergences.Where(d => !IsCitation(d.Reason)).ToList();
        unattributed.Should().BeEmpty(
            $"{who}: every ledgered divergence must cite a divergence ID, trap 3, R1, T1 or A1; "
            + $"{unattributed.Count} cite none.");

        if (entry.Grains.Contains("raw"))
        {
            report.RawMismatches.Should().BeEmpty(
                $"{who}: grain raw (pre-normalisation vs GS RawScore) must match exactly; "
                + $"compared {report.RawCellsCompared} of {report.OracleCells} oracle cells."
                + $"{Environment.NewLine}{report.DiffTable()}");
        }

        if (entry.Grains.Contains("normalised"))
        {
            report.NormalisedMismatches.Should().BeEmpty(
                $"{who}: grain normalised (/task-round-result vs GS NormalisedScore) must match exactly; "
                + $"compared {report.NormalisedCellsCompared} of {report.OracleCells} oracle cells."
                + $"{Environment.NewLine}{report.DiffTable()}");
        }

        if (entry.Grains.Contains("ranking"))
        {
            report.RankingMismatches.Should().BeEmpty(
                $"{who}: grain ranking (/competition-result vs the oracle) must match for all "
                + $"{report.RankingPilotsCompared} pilots.{Environment.NewLine}{report.DiffTable()}");
        }

        if (entry.Grains.Contains("teams"))
        {
            report.TeamsCompared.Should().BePositive($"{who}: the derived team standings must have been compared.");
        }

        if (entry.Grains.Contains("teamLadder"))
        {
            fixture.ExpectedTeams.Should().NotBeNull($"{who}: the teamLadder grain needs expected-teams.json.");
            report.LadderStandingsCompared.Should().Be(
                fixture.ExpectedTeams!.Standings.Count,
                $"{who}: the GS team-ladder grain must compare every oracle standing."
                + $"{Environment.NewLine}{report.DiffTable()}");
        }

        if (entry.Grains.Contains("teams") || entry.Grains.Contains("teamLadder"))
        {
            report.TeamGrainMismatches.Should().BeEmpty(
                $"{who}: the team grains must match exactly.{Environment.NewLine}{report.DiffTable()}");
        }

        AssertCompleteResultOracle(fixture, report, who);

        report.ConservationBreaks.Should().BeEmpty(
            $"{who}: kept normalised cells minus dropped cells and aggregate penalties must conserve into "
            + $"every final score; {report.ConservationBreaks.Count} competitor(s) broke the identity."
            + $"{Environment.NewLine}{report.ConservationTable()}");
    }

    public static void AssertLedgerSize(string who, int actual, CorpusManifestMode mode)
    {
        ArgumentNullException.ThrowIfNull(mode);

        mode.LedgerSize.Should().NotBeNull($"{who}: the registry must pin the mode's ledgerSize.");
        actual.Should().Be(
            mode.LedgerSize!.Value,
            $"{who}: the ledger holds {actual} entries but the registry pins {mode.LedgerSize}; "
            + "a changed ledger needs re-triage and a matching ledgerSize.");
    }

    public static void AssertWarningCount(string who, int actual, CorpusManifestMode mode)
    {
        ArgumentNullException.ThrowIfNull(mode);

        if (mode.WarningCount is not { } pinned)
        {
            return;
        }

        actual.Should().Be(
            pinned,
            $"{who}: the event log holds {actual} PhaseDrawn warnings but the registry pins {pinned} "
            + "(warningCount); a changed count needs re-measuring and a matching pin.");
    }

    private static void AssertLedgerGate(GliderscoreFixture fixture, ComparisonReport report, string who)
    {
        if (GsLedgerModeReader.FromEnvironment() == GsLedgerMode.Strict)
        {
            var pending = fixture.Divergences.Where(d => !d.Permanent).ToList();

            pending.Should().BeEmpty($"{who}: {LedgerGate.FixtureDivergenceExplanation(fixture, pending, report)}");
        }

        report.UnwitnessedLedgerEntries.Should().BeEmpty(
            $"{who}: {LedgerGate.UnwitnessedExplanation(fixture, report.UnwitnessedLedgerEntries)}");

        report.LedgerScopeBreaks.Should().BeEmpty(
            $"{who}: {LedgerGate.ScopeBreakExplanation(fixture, report.LedgerScopeBreaks)}");
    }

    // Every fixture declares its snapshot scope and every result field's
    // availability, populates every available field over the full ranked
    // population, and the complete-result grains (total, pre-drop, penalty,
    // discards — riding the ranking remainder) are empty.
    private static void AssertCompleteResultOracle(GliderscoreFixture fixture, ComparisonReport report, string who)
    {
        var oracle = fixture.ExpectedResult;

        oracle.ScoredWindow.Should().NotBeNull($"{who}: the oracle must declare its scoring window.");
        oracle.Lifecycle.Should().NotBeNullOrEmpty($"{who}: the oracle must declare how the comparison reads it.");
        oracle.ExcludedRounds.Should().NotBeNull($"{who}: the oracle must disclose its excluded rounds.");

        var availability = (oracle.FieldAvailability ?? [])
            .ToDictionary(e => e.Field, e => e.Status, StringComparer.OrdinalIgnoreCase);

        foreach (var field in CompleteResultFields)
        {
            availability.TryGetValue(field, out var status).Should().BeTrue(
                $"{who}: the oracle must declare availability for result field '{field}'.");
            status.Should().Be("available", $"{who}: result field '{field}' is '{status}'; evidence was lost.");
        }

        var ranked = oracle.Ranks.Select(r => r.PilotNo).ToHashSet();
        var zeroOnly = (oracle.UnrankedZeroOnly ?? []).Select(u => u.PilotNo).ToHashSet();

        oracle.Totals.Should().NotBeNull();
        oracle.Totals!.Select(t => t.PilotNo).Should().BeEquivalentTo(
            ranked, $"{who}: totals must cover exactly the ranked population.");
        oracle.PreDropTotals.Should().NotBeNull();
        oracle.PreDropTotals!.Select(t => t.PilotNo).Should().BeEquivalentTo(
            ranked.Union(zeroOnly), $"{who}: pre-drop totals must cover the ranked population plus zero-only pilots.");
        oracle.Penalties.Should().NotBeNull();
        oracle.Penalties!.Select(t => t.PilotNo).Should().BeEquivalentTo(
            ranked.Union(zeroOnly), $"{who}: penalty deductions must be explicit per pilot, zero where none.");
        oracle.Discards.Should().NotBeNull();
        oracle.Discards!.Select(d => d.PilotNo).Should().BeEquivalentTo(
            ranked, $"{who}: discards must cover exactly the ranked population.");

        report.RankingMismatches
            .Where(m => m.Grain is "total" or "preDrop" or "penalty" or "discard")
            .Should().BeEmpty(
                $"{who}: the complete result oracle must match exactly.{Environment.NewLine}{report.DiffTable()}");
    }

    // ----------------------------------------------------------- parallel-run

    public static void AssertParallelRun(
        GliderscoreFixture fixture,
        ParallelRunLedger ledger,
        ParallelRunReport report,
        CorpusManifestMode mode,
        int phaseDrawnWarnings)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(mode);

        var who = mode.DisplayName(fixture.Slug);
        var rendered = $"{Environment.NewLine}{report.Render()}";

        ledger.Pair.Fixture.Should().Be(fixture.Slug, $"{who}: the pair's ledger must describe the fixture run.");
        ledger.Pair.Seed.Should().Be(mode.Seed, $"{who}: the pair's ledger must describe the seed class run.");

        if (GsLedgerModeReader.FromEnvironment() == GsLedgerMode.Strict)
        {
            var pending = ledger.TriagedDifferences.Where(e => !e.Permanent).ToList();

            pending.Should().BeEmpty($"{who}: {LedgerGate.PairDivergenceExplanation(pending)}{rendered}");
        }

        AssertLedgerSize(who, ledger.TriagedDifferences.Count, mode);
        AssertWarningCount(who, phaseDrawnWarnings, mode);

        // A pair that declares every grain exact and carries no ledger must run exact; on any other
        // pair an exact run contradicts the ledger: re-triage, never an emptied ledger.
        var exactPair = ledger.TriagedDifferences.Count == 0
            && mode.Expect.Count > 0
            && mode.Expect.Values.All(expectation => expectation == "exact");

        report.Exact.Should().Be(
            exactPair,
            exactPair
                ? $"{who}: the pair declares every grain exact and holds no ledger, so the run must be exact.{rendered}"
                : $"{who}: the run is exact but the ledger carries {report.TriagedEntries} triaged entries — "
                    + $"the ledger no longer describes the pair; re-triage.{rendered}");
        report.TriagedSetMatches.Should().BeTrue(
            $"{who}: the differences must be exactly the triaged set; compared raw {report.RawCellsCompared}/"
            + $"{report.OracleCells} oracle cells, normalised {report.NormalisedCellsCompared}/{report.OracleCells}, "
            + $"ranking {report.RankingPilotsCompared} pilots, teams "
            + $"{report.TeamStandingsCompared}/{report.OracleTeamStandings} standings.{rendered}");
        report.UntriagedDifferences.Should().BeEmpty(
            $"{who}: an untriaged difference escalates for triage, never a ledger edit.{rendered}");
        report.MissingDifferences.Should().BeEmpty(
            $"{who}: a triaged difference that no longer appears fails; the ledger is stale.{rendered}");
        report.ProvenanceBreaks.Should().BeEmpty(
            $"{who}: the run must have run under the ledger's disclosed provenance.{rendered}");

        if (!exactPair)
        {
            ledger.TriagedDifferences.Should().NotBeEmpty($"{who}: a pair's ledger carries its triaged set.");
        }

        // Triage kinds 1 (local variation) and 2 (seed-class authoring gap)
        // are the differences a ledger may hold; kind 3 (engine divergence)
        // is a defect that escalates.
        var uncited = ledger.TriagedDifferences
            .Where(e => e.TriageKind is not (1 or 2) || string.IsNullOrWhiteSpace(e.Citation))
            .ToList();
        uncited.Should().BeEmpty(
            $"{who}: every ledgered difference must be kind 1 or 2 with a citation; {uncited.Count} are not.");

        AssertParallelExpectations(who, report, ledger, mode);
    }

    /// <summary>The per-grain expectations the registry declares for a pair.</summary>
    public static void AssertParallelExpectations(
        string who, ParallelRunReport report, ParallelRunLedger ledger, CorpusManifestMode mode)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(mode);

        var rendered = $"{Environment.NewLine}{report.Render()}";

        foreach (var (grain, expectation) in mode.Expect)
        {
            if (grain == "teams")
            {
                AssertTeamsTriaged(who, report, ledger, rendered);
                continue;
            }

            var computed = report.ComputedDifferences.Where(m => m.Grain == grain).ToList();

            if (expectation == "exact")
            {
                computed.Should().BeEmpty($"{who}: grain {grain} must match the GS oracle exactly.{rendered}");

                if (grain == "ranking")
                {
                    report.RankingPilotsCompared.Should().BePositive(
                        $"{who}: the ranking grain must compare the oracle's placings.");
                }

                continue;
            }

            computed.Should().NotBeEmpty(
                $"{who}: grain {grain} is expected to split from GS and the run did not witness the split.{rendered}");

            if (grain == "ranking")
            {
                AssertRankingSplitTriaged(who, computed, ledger, rendered);
            }
            else
            {
                var declared = DeclaredCellCount(ledger, grain);

                computed.Count.Should().Be(
                    declared,
                    $"{who}: grain {grain} computed {computed.Count} differences but the ledger declares {declared} "
                    + $"cells.{rendered}");
            }
        }
    }

    private static void AssertRankingSplitTriaged(
        string who, List<GrainMismatch> computed, ParallelRunLedger ledger, string rendered)
    {
        var entries = ledger.TriagedDifferences.Where(e => e.Grain == "ranking").ToList();

        entries.Should().NotBeEmpty($"{who}: a placings split with no per-pilot ledger entries is uncurated.");

        computed.Where(m => !entries.Exists(e => e.Covers(m))).Should().BeEmpty(
            $"{who}: every computed ranking difference must be covered by a triaged entry.{rendered}");
        entries.Where(e => !computed.Exists(m => e.Covers(m))).Should().BeEmpty(
            $"{who}: every triaged ranking entry must be witnessed.{rendered}");
    }

    private static void AssertTeamsTriaged(string who, ParallelRunReport report, ParallelRunLedger ledger, string rendered)
    {
        var computed = report.ComputedDifferences.Where(m => m.Grain == "teams").ToList();
        var entries = ledger.TriagedDifferences.Where(e => e.Grain == "teams").ToList();

        computed.Where(m => !entries.Exists(e => e.Covers(m))).Should().BeEmpty(
            $"{who}: every computed teams difference must be covered by a triaged entry.{rendered}");
        entries.Where(e => !computed.Exists(m => e.Covers(m))).Should().BeEmpty(
            $"{who}: every triaged teams entry must be witnessed.{rendered}");
        report.TeamStandingsCompared.Should().Be(
            report.OracleTeamStandings,
            $"{who}: the teams grain must compare every GS team standing.{rendered}");
    }

    // The distinct structured cells declared across a grain's entries; no
    // count is parsed from prose.
    internal static int DeclaredCellCount(ParallelRunLedger ledger, string grain) =>
        ledger.TriagedDifferences
            .Where(e => e.Grain.Equals(grain, StringComparison.OrdinalIgnoreCase))
            .SelectMany(e => e.Cells ?? [])
            .Select(c => (c.Task, c.ReFlight, c.Round, c.Group, c.PilotNo, c.Gs, c.Seed))
            .Distinct()
            .Count();
}
