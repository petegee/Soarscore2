// kanban/completed/gliderscore-replay-and-compare-harness.md WI-1 — step
// definitions for Features/ReplayingAGliderscoreFixture.feature. The When step
// replays the whole fixture through the public command surface (ReplayDriver)
// and immediately runs the three-grain exact comparison (Comparator); the Then
// steps each assert one grain's remainder is empty, so a failure names its
// grain — and every failure carries the story's ONE diff table
// (pilot × round × grain, ours / expected / delta).
//
// One instance per scenario (Reqnroll's default binding lifetime), so the
// fields below are scenario-scoped; AcceptanceFixture's HttpClient/IEventStore
// are shared run-wide exactly as in every sibling feature.

using System.Text.RegularExpressions;
using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Acceptance.Tests.Support.Gliderscore;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed partial class ReplaySteps
{
    [GeneratedRegex(@"\bD[1-6]\b|\btrap\s*3\b|\bR1\b|\bT1\b", RegexOptions.IgnoreCase)]
    private static partial Regex TriageCitationPattern();
    private GliderscoreFixture? fixture;
    private ComparisonReport report = null!;

    // ----------------------------------------------------------------- Given

    [Given("^the fixture corpus manifest$")]
    public static void GivenTheFixtureCorpusManifest()
    {
        // Proves the loader can find tests/GliderscoreFixtures and read the
        // index.md tokenisation contract (a slug whose line contains "skipped"
        // is skip-listed) before the replay depends on either.
        FixtureLoader.ActiveSlugs().Should().Contain("ales-sample-comp");
    }

    // ------------------------------------------------------------------ When

    [When(@"^the harness replays the GliderScore fixture ""(.+)""$")]
    public async Task WhenTheHarnessReplaysTheGliderScoreFixture(string slug)
    {
        this.fixture = FixtureLoader.Load(slug);

        var outcome = await new ReplayDriver(AcceptanceFixture.Client).ReplayAsync(this.fixture);

        this.report = await Comparator.CompareAsync(
            this.fixture, outcome, AcceptanceFixture.EventStore, AcceptanceFixture.Client);

        // gs-ledger-modes.md WI-3 — the ledger gate, at the When tail so a red
        // run has already run the FULL comparison (strict keeps reporting
        // whether everything else was exact). Strict (the default) fails any
        // PENDING ledgered divergence with its rendered explanation; every
        // mode fails a pending entry whose divergence no longer fires.
        if (GsLedgerModeReader.FromEnvironment() == GsLedgerMode.Strict)
        {
            var pending = this.fixture.Divergences.Where(d => !d.Permanent).ToList();

            pending.Should().BeEmpty(
                LedgerGate.FixtureDivergenceExplanation(this.fixture, pending, this.report));
        }

        this.report.UnwitnessedLedgerEntries.Should().BeEmpty(
            LedgerGate.UnwitnessedExplanation(this.fixture, this.report.UnwitnessedLedgerEntries));

        // gs_03 — documentary scope breaks fail in every mode, like
        // unwitnessed entries: a stale unsupported-comparison claim is a
        // discharged divergence, never a silent carry.
        this.report.LedgerScopeBreaks.Should().BeEmpty(
            LedgerGate.ScopeBreakExplanation(this.fixture, this.report.LedgerScopeBreaks));
    }

    // ------------------------------------------------------------------ Then

    [Then("^every raw flight score matches the fixture oracle exactly$")]
    public void ThenEveryRawFlightScoreMatchesExactly()
    {
        var replayReport = Report();

        replayReport.RawMismatches.Should().BeEmpty(
            $"grain 1 (raw, pre-normalisation vs GS RawScore) must match with no tolerance; "
            + $"compared {replayReport.RawCellsCompared} of {replayReport.OracleCells} oracle cells."
            + $"{Environment.NewLine}{replayReport.DiffTable()}");
    }

    [Then("^every normalised round score matches the fixture oracle exactly$")]
    public void ThenEveryNormalisedRoundScoreMatchesExactly()
    {
        var replayReport = Report();

        replayReport.NormalisedMismatches.Should().BeEmpty(
            $"grain 2 (normalised, /task-round-result vs GS NormalisedScore) must match with no tolerance; "
            + $"compared {replayReport.NormalisedCellsCompared} of {replayReport.OracleCells} oracle cells."
            + $"{Environment.NewLine}{replayReport.DiffTable()}");
    }

    [Then("^the final ranking matches the fixture oracle exactly$")]
    public void ThenTheFinalRankingMatchesExactly()
    {
        var replayReport = Report();

        replayReport.RankingMismatches.Should().BeEmpty(
            $"grain 3 (ranking, /competition-result placings vs the oracle rank strings) must match "
            + $"for all {replayReport.RankingPilotsCompared} pilots."
            + $"{Environment.NewLine}{replayReport.DiffTable()}");
    }

    [Then("^the final snapshot totals match the round-6 oracle exactly$")]
    public void ThenTheFinalSnapshotTotalsMatchExactly(Table expectedTotals)
    {
        ArgumentNullException.ThrowIfNull(expectedTotals);

        // gs_01_f5k-snapshot-result-parity.md — the real F5K snapshot pin: the
        // scenario names every round-6 total, so expected-result.json cannot
        // drift silently. A placeholder-zero discard publishes different
        // totals at an identical placing order, so this pin fails that shape
        // where the ranking step alone would pass it.
        var pinned = expectedTotals.Rows
            .Select(row => (
                Pilot: long.Parse(row["pilot"], System.Globalization.CultureInfo.InvariantCulture),
                Total: decimal.Parse(row["total"], System.Globalization.CultureInfo.InvariantCulture)))
            .ToList();

        var oracle = Fixture.ExpectedResult;

        oracle.Totals.Should().NotBeNull(
            $"{Fixture.Slug}'s scenario pins snapshot totals, so the fixture must declare them.");

        oracle.Totals!.Select(t => (t.PilotNo, t.Total)).Should().BeEquivalentTo(
            pinned.Select(p => (p.Pilot, p.Total)),
            $"{Fixture.Slug}'s declared totals must equal exactly the {pinned.Count} total(s) the scenario pins.");

        var replayReport = Report();

        replayReport.RankingMismatches
            .Where(m => m.Grain == "total")
            .Should().BeEmpty(
                $"the final snapshot totals must match the round-6 oracle exactly for {Fixture.Slug}."
                + $"{Environment.NewLine}{replayReport.DiffTable()}");
    }

    [Then("^the ranked population holds exactly those five pilots with pilot 88 recorded as zero-only unranked$")]
    public void ThenTheRankedPopulationHoldsExactlyThoseFivePilots()
    {
        // gs_01 — the population pin beside the totals pin: the ranked set is
        // exactly the five oracle pilots, and pilot 88's absence from it is
        // an explicit declared fact (registered, never flew, zero-only),
        // never a dropped registration or a silent extra. Any other extra or
        // missing ranked competitor fails in the ranking grain.
        var oracle = Fixture.ExpectedResult;

        oracle.Ranks.Should().HaveCount(5,
            $"{Fixture.Slug}'s snapshot ranks exactly five pilots (places 1–5).");

        oracle.UnrankedZeroOnly.Should().NotBeNull(
            $"{Fixture.Slug}'s snapshot must declare its zero-only unranked pilots explicitly.");

        oracle.UnrankedZeroOnly!.Should().ContainSingle(
            $"{Fixture.Slug}'s snapshot declares exactly one zero-only pilot.")
            .Which.Should().BeEquivalentTo(
                new { PilotNo = 88L, Total = 0.000m },
                "pilot 88 is registered but never flew — the evidence, not a fitted omission.");

        oracle.ScoredWindow.Should().NotBeNull(
            $"{Fixture.Slug}'s snapshot must declare its scored window.");
        oracle.ScoredWindow!.FirstRound.Should().Be(1);
        oracle.ScoredWindow!.LastRound.Should().Be(6);

        oracle.ExcludedRounds.Should().BeEquivalentTo(
            [7, 8, 9, 10],
            "rounds 7–10 are disclosed excluded — archived placeholder stubs with no comparison claimed.");

        var replayReport = Report();

        replayReport.RankingMismatches.Should().BeEmpty(
            $"the ranked population must hold exactly for {Fixture.Slug}."
            + $"{Environment.NewLine}{replayReport.DiffTable()}");
    }

    [Then("^only the six scored rounds are compared over the intact ten-round source$")]
    public void ThenOnlyTheSixScoredRoundsAreCompared()
    {
        // gs_01 — the window pin: the ten-round source record stays intact
        // (55 oracle cells) while exactly the six scored rounds compare (35
        // cells per grain: 30 flown plus pilot 88's five flight-less zeros).
        // Rounds 7–10 claim no comparison for any unrun cell.
        var replayReport = Report();

        replayReport.OracleCells.Should().Be(55,
            "the ten-round source record stays intact — no oracle cell is trimmed to fit.");

        replayReport.RawCellsCompared.Should().Be(35,
            "grain 1 compares exactly the six scored rounds' cells.");
        replayReport.NormalisedCellsCompared.Should().Be(35,
            "grain 2 compares exactly the six scored rounds' cells.");
    }

    [Then("^the complete result oracle matches exactly$")]
    public void ThenTheCompleteResultOracleMatchesExactly()
    {
        // gs_02_complete-result-oracles.md — the acceptance witness beside the
        // grain steps: every active fixture declares its snapshot scope and
        // every result field's availability, all available fields are
        // populated over the full ranked population, and the comparator's
        // complete-result grains (total, pre-drop, penalty, discards —
        // riding the ranking remainder under their own grain names) are
        // empty. Places/population ride the ranking step above; conservation
        // stays the independent internal check in the step below.
        var oracle = Fixture.ExpectedResult;

        oracle.ScoredWindow.Should().NotBeNull(
            $"{Fixture.Slug} must declare its included scoring window.");
        oracle.Lifecycle.Should().NotBeNullOrEmpty(
            $"{Fixture.Slug} must declare how the comparison reads the oracle.");
        oracle.ExcludedRounds.Should().NotBeNull(
            $"{Fixture.Slug} must disclose its excluded rounds (empty when none).");

        var availability = (oracle.FieldAvailability ?? [])
            .ToDictionary(e => e.Field, e => e.Status, StringComparer.OrdinalIgnoreCase);

        foreach (var field in new[] { "total", "preDropTotal", "penaltyDeduction", "discards", "places", "population" })
        {
            availability.TryGetValue(field, out var status).Should().BeTrue(
                $"{Fixture.Slug} must declare availability for result field '{field}'.");
            status.Should().Be("available",
                $"{Fixture.Slug} declares '{field}' as '{status}' — every corpus fixture evidences every field; "
                + "an unavailable field here means evidence was lost, not saved.");
        }

        var ranked = oracle.Ranks.Select(r => r.PilotNo).ToHashSet();
        var zeroOnly = (oracle.UnrankedZeroOnly ?? []).Select(u => u.PilotNo).ToHashSet();

        oracle.Totals.Should().NotBeNull();
        oracle.Totals!.Select(t => t.PilotNo).Should().BeEquivalentTo(ranked,
            "totals must cover exactly the ranked population (zero-only pilots assert via unrankedZeroOnly).");
        oracle.PreDropTotals.Should().NotBeNull();
        oracle.PreDropTotals!.Select(t => t.PilotNo).Should().BeEquivalentTo(ranked.Union(zeroOnly),
            "pre-drop totals must cover the ranked population plus any zero-only pilots.");
        oracle.Penalties.Should().NotBeNull();
        oracle.Penalties!.Select(t => t.PilotNo).Should().BeEquivalentTo(ranked.Union(zeroOnly),
            "penalty deductions must be explicit per pilot (zero where none) — omission never means zero.");
        oracle.Discards.Should().NotBeNull();
        oracle.Discards!.Select(d => d.PilotNo).Should().BeEquivalentTo(ranked,
            "discards must cover exactly the ranked population (zero-only pilots carry no discard assertion).");

        var replayReport = Report();

        replayReport.RankingMismatches
            .Where(m => m.Grain is "total" or "preDrop" or "penalty" or "discard")
            .Should().BeEmpty(
                $"the complete result oracle must match exactly for {Fixture.Slug}."
                + $"{Environment.NewLine}{replayReport.DiffTable()}");
    }

    [Then("^kept normalised cells minus dropped cells and aggregate penalties conserve into every final score$")]
    public void ThenKeptNormalisedCellsConserveIntoEveryFinalScore()
    {
        // WI-5 self-check 2 — per competitor: Σ our grain-2 normalised cells −
        // the engine's own dropped-cell contributions − aggregate penalties ==
        // the /competition-result Score, exactly (Comparator.CheckConservation
        // states it fully). Catches a silently dropped replay slot or a
        // pilot→competitor mapping slip masquerading as a scoring diff.
        var replayReport = Report();

        replayReport.ConservationBreaks.Should().BeEmpty(
            $"conservation must hold exactly for every competitor of {Fixture.Slug}; "
            + $"{replayReport.ConservationBreaks.Count} competitor(s) broke the identity."
            + $"{Environment.NewLine}{replayReport.ConservationTable()}");
    }

    [Then("^the derived team standings match the fixture's team semantics exactly$")]
    public void ThenTheDerivedTeamStandingsMatchExactly()
    {
        // teams-mvp.md WI-9 — the team grain: where the fixture declared team
        // scoring with the MVP's own method (NbrForTeamScore == 3), every
        // standing must match the classification contract applied to the
        // oracle-verified individual result (contributors, totals, tie-break
        // evidence, member states, order, shared places). No ledger entry ever
        // excuses this grain — where the fixture's method differs, the
        // comparison does not run (T1), so a mismatch is a defect.
        var replayReport = Report();

        replayReport.TeamGrainMismatches.Should().BeEmpty(
            $"the team grain must match exactly for all {replayReport.TeamsCompared} standing(s) of {Fixture.Slug}."
            + $"{Environment.NewLine}{replayReport.DiffTable()}");
    }

    [Then("^the GS team ladder is reproduced exactly$")]
    public void ThenTheGsTeamLadderIsReproducedExactly(Table expectedLadder)
    {
        ArgumentNullException.ThrowIfNull(expectedLadder);

        // grow-corpus-team-parity-fixtures.md WI-1E — the f3j-international
        // scenario pins the GS team-ladder oracle verbatim (GS team number,
        // rank string, exact-decimal teamScore, counted pilots) so
        // expected-teams.json cannot drift silently: the enumeration must
        // equal the committed oracle, the WI-1D ladder grain must have
        // compared exactly that many standings (count-pinned like the ledger
        // step), and its remainder must be empty. Counted pilots compare as a
        // set, never GS's trim order — the grain's own semantics.
        var replayReport = Report();

        var pinned = expectedLadder.Rows
            .Select(row => (
                Team: int.Parse(row["team"], System.Globalization.CultureInfo.InvariantCulture),
                Rank: row["rank"],
                TeamScore: decimal.Parse(row["teamScore"], System.Globalization.CultureInfo.InvariantCulture),
                CountedPilots: row["countedPilots"]
                    .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .Select(p => long.Parse(p, System.Globalization.CultureInfo.InvariantCulture))
                    .ToList()))
            .ToList();

        Fixture.ExpectedTeams.Should().NotBeNull(
            $"{Fixture.Slug}'s scenario pins the GS team ladder, so the fixture must carry expected-teams.json.");

        var oracle = Fixture.ExpectedTeams!;

        oracle.Standings.Should().HaveCount(pinned.Count,
            $"{Fixture.Slug}'s expected-teams.json must hold exactly the {pinned.Count} standing(s) the scenario pins.");

        oracle.Standings.Select(s => s.Team).Should().OnlyHaveUniqueItems(
            $"{Fixture.Slug}'s expected-teams.json keys standings by GS team number (keyFormat).");

        var oracleByTeam = oracle.Standings.ToDictionary(s => s.Team);

        foreach (var (team, rank, teamScore, countedPilots) in pinned)
        {
            oracleByTeam.TryGetValue(team, out var oracleStanding);

            oracleStanding.Should().NotBeNull(
                $"{Fixture.Slug}'s GS ladder names no standing for team {team}.");

            oracleStanding.Rank.Should().Be(rank,
                $"team {team}'s GS rank must match the scenario's pin exactly.");

            oracleStanding.TeamScore.Should().Be(teamScore,
                $"team {team}'s GS team score must match the scenario's pin exact-decimal.");

            oracleStanding.CountedPilots.Should().BeEquivalentTo(countedPilots,
                $"team {team}'s counted pilots must match the scenario's pin (a set, never GS's trim order).");
        }

        replayReport.LadderStandingsCompared.Should().Be(pinned.Count,
            $"the WI-1D GS team-ladder grain must compare exactly the {pinned.Count} standing(s) the scenario pins "
            + $"for {Fixture.Slug}." + $"{Environment.NewLine}{replayReport.DiffTable()}");

        replayReport.TeamGrainMismatches.Should().BeEmpty(
            $"the GS team ladder must be reproduced exactly for {Fixture.Slug}."
            + $"{Environment.NewLine}{replayReport.DiffTable()}");
    }

    [Then("^the fixture carries no ledgered divergences$")]
    public void ThenTheFixtureCarriesNoLedgeredDivergences()
    {
        // D6: the ledger starts EMPTY and an entry lands only after human
        // triage. For this steel thread nothing may be excused — if this fails,
        // someone ledgered a real mismatch to get green.
        Fixture.Divergences.Should().BeEmpty(
            $"{Fixture.Slug} is expected to match EXACTLY everywhere; "
            + "a populated ledger means a divergence was accepted without triage.");
    }

    [Then("^every ledgered divergence cites an arithmetic-story divergence ID$")]
    public void ThenEveryLedgeredDivergenceCitesAnArithmeticStoryId()
    {
        // D6's ledger schema: every reason cites resolve-gliderscore-scoring-
        // arithmetic.md's divergence IDs (D1/D3/D5/D6). A reason without one is
        // an untriaged excuse, not a documented divergence.
        //
        // WI-6 widening — `trap 3` is accepted beside D1–D6, and only trap 3:
        // the story's own planning answer pre-authorises exactly this ledgered
        // divergence when GS's Score DESC/RawScore DESC ladder secondary key
        // fires against our Score-only ranking (jerilderie-2010 pilots 4/21),
        // and WI-8 records it in deferred-decisions.md. It is not an
        // arithmetic-story divergence (GS complies with its own documented
        // ladder), so citing a D-number there would be dishonest. The pinning
        // "records exactly N" step keeps the widened acceptance from hiding
        // untriaged growth.
        //
        // `N1` is retired: normalisation-lower-clamp.md landed the engine's
        // lower clamp, emptying f5j-nz-south-island's ledger (its 4 entries
        // discharged), so the token licenses nothing and is dropped from the
        // regex below. Keeping it live would let an untriaged divergence pass.
        //
        // `R1` joins them per the WI-6 stop-and-triage ruling (2026-08-28,
        // orchestrator + story owner): GS computes and persists RawScore in
        // binary64, so comp 54's committed oracle carries three unrounded
        // double-sum artefacts verbatim (R4/G2 P85, R5/G1 P77, R5/G3 P128 —
        // named by the fixture's own valuesAsPersisted note); Soarscore's
        // FlightInterpreter computes exact decimal, so ours reprs clean at
        // 1dp and differs by ≤ 1e-13. Representation divergence only — the
        // normalised grain washes it out on the 1-dp HalfUp grid. The
        // planning sweep's "417/417 exact" was double-faithful; the harness
        // compares exact decimals, so the artefact cells are ledgered, not
        // tolerated. Same precedent: cite the token honestly, pin the count.
        //
        // `T1` joins them per teams-mvp.md WI-9 (owner decision 8, 2026-09-02):
        // GS's NbrForTeamScore names how many members score per team, and the
        // MVP's classification method is FIXED at three (bestThreeScoreSum) —
        // a fixture declaring NbrForTeamScore ≠ 3 (f3k-sample-comp = 2,
        // jerilderie-2010 = 4) declares a method the MVP does not have. The
        // adapter never emulates it: memberships map per decision 8, the
        // classification stays unconfigured, the team grain does not run, and
        // one documentary T1 entry per fixture pins why. Ledgered only where
        // team scoring is actually active (UseTeams=true) — an inert
        // NbrForTeamScore under UseTeams=false (f3j-international-flyoff) is
        // not a divergence. Individual grains are unaffected either way:
        // team membership is not an input to any individual score.
        var unattributed = Fixture.Divergences
            .Where(d => !TriageCitationPattern().IsMatch(d.Reason))
            .ToList();

        unattributed.Should().BeEmpty(
            $"every ledgered divergence must cite an arithmetic-story divergence ID; "
            + $"{Fixture.Slug} carries {unattributed.Count} without one.");
    }

    [Then("^the fixture's float32 persist-cast witness property holds over its scored normalised cells$")]
    public void ThenTheFixtureSFloat32PersistCastWitnessPropertyHoldsOverItsScoredNormalisedCells()
    {
        // nz-fixture-replay-scenarios.md D6 — the G4 comparator-property step,
        // over the fixture's oracle NormalisedScore values ALONE (no replay
        // data, no comparator changes). GS persists NormalisedScore through a
        // binary32 cast, so emulating `float f = (float)(double)ns` must
        // re-round (HalfUp 1dp) back to the stored value for EVERY scored
        // cell — otherwise the oracle's own storage would be lossy and the
        // harness's exact-decimal comparison unsound. Two pins from the
        // story's Verified ground truth ("G4 float32 persist-cast property —
        // pinned 99/162") keep the property from going silently vacuous: the
        // scored universe is exactly 162 cells, and exactly 99 of them carry
        // cast residue ((double)f != exact). Parent G4 discipline: assert the
        // cast BEHAVIOUR, never literal repr bits.
        //
        // Referenced only by comp 45's scenario (f5j-christchurch-2019) — its
        // stored values are clean exact-1dp values, which is exactly the store
        // this property guards.
        const int expectedScoredCells = 162;
        const int expectedCastResidue = 99;

        var scored = Fixture.ExpectedScores.Scores.Values
            .Where(cell => cell.NormalisedScore != 0m)
            .ToList();

        scored.Should().HaveCount(
            expectedScoredCells,
            $"the story's ground truth pins comp 45's scored normalised universe at {expectedScoredCells} cells "
            + "(324 total, NS ≠ 0); a different count means the fixture or the property's universe changed.");

        var residue = new List<decimal>();

        foreach (var cell in scored)
        {
            var exact = (double)cell.NormalisedScore;
            var f = (float)exact;

            if (!((double)f).Equals(exact))
            {
                residue.Add(cell.NormalisedScore);
            }

            Math.Round((decimal)(double)f, 1, MidpointRounding.AwayFromZero)
                .Should().Be(cell.NormalisedScore,
                    "GS's binary32 persist cast re-rounds to the stored 1-dp value for every scored cell "
                    + "(nz-fixture-replay-scenarios.md ground truth; parent G4 discipline: assert the cast "
                    + "behaviour, never repr bits).");
        }

        residue.Should().HaveCount(
            expectedCastResidue,
            $"the story's ground truth pins the cast-residue count at exactly {expectedCastResidue} of "
            + $"{expectedScoredCells} scored cells; a different count means the binary32 arithmetic shifted — "
            + "stop and re-derive by hand before touching anything.");
    }

    [Then(@"^the fixture ledger records exactly (\d+) accepted divergences$")]
    public void ThenTheFixtureLedgerRecordsExactlyAcceptedDivergences(int expected)
    {
        // WI-3: f3j-international's phantom R1 group 5 (D5) leaves five oracle
        // cells per grain that no replayed slot can produce — the ledger names
        // them so the exact-grain assertions above prove everything ELSE is
        // exact. This step pins the ledger to its reviewed size, so entries
        // cannot silently grow.
        Fixture.Divergences.Should().HaveCount(expected,
            $"{Fixture.Slug}'s committed ledger was triaged at {expected} entries; "
            + "a different count means the fixture data or the ledger changed without re-triage.");
    }

    private ComparisonReport Report() =>
        this.report ?? throw new InvalidOperationException(
            "No comparison has run yet — the replay When step must precede the comparison Then steps.");

    private GliderscoreFixture Fixture =>
        this.fixture ?? throw new InvalidOperationException(
            "No fixture loaded yet — the replay When step must precede the comparison Then steps.");
}
