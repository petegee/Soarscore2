// kanban/completed/gliderscore-replay-and-compare-harness.md WI-5 — step
// definitions for the two self-check scenarios that do not extend the four
// fixture scenarios: replay determinism (check 1) and ledger strictness
// (check 3). Conservation (check 2) rides every replay through ReplaySteps'
// conservation Then step, because the comparator computes it during the same
// pass it already makes.
//
// Determinism replays one fixture TWICE within a single scenario against the
// shared run store and asserts both replays issued identical command counts —
// a pure function of the fixture data, so any difference means state bled
// across replays. Ledger strictness needs no store at all: it drives
// Comparator.BuildReport directly against a synthetic in-memory mismatch.

using System.Text.Json;
using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Acceptance.Tests.Support.Gliderscore;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class HarnessSelfCheckSteps
{
    // ------------------------------------------------------------ check 1

    private GliderscoreFixture? fixture;
    private ReplayOutcome firstOutcome = null!;
    private ReplayOutcome secondOutcome = null!;
    private ComparisonReport firstReport = null!;
    private ComparisonReport secondReport = null!;

    [When(@"^the harness replays the GliderScore fixture ""(.+)"" twice within this scenario$")]
    public async Task WhenTheHarnessReplaysTheFixtureTwiceWithinThisScenario(string slug)
    {
        this.fixture = FixtureLoader.Load(slug);

        var firstDriver = new ReplayDriver(AcceptanceFixture.Client);
        this.firstOutcome = await firstDriver.ReplayAsync(this.fixture);
        this.firstReport = await Comparator.CompareAsync(
            this.fixture, this.firstOutcome, AcceptanceFixture.EventStore, AcceptanceFixture.Client);

        var secondDriver = new ReplayDriver(AcceptanceFixture.Client);
        this.secondOutcome = await secondDriver.ReplayAsync(this.fixture);
        this.secondReport = await Comparator.CompareAsync(
            this.fixture, this.secondOutcome, AcceptanceFixture.EventStore, AcceptanceFixture.Client);
    }

    [Then(@"^both replays ran against fresh competitions in the shared store$")]
    public void ThenBothReplaysRanAgainstFreshCompetitions() =>
        this.firstOutcome.CompetitionId.Should().NotBe(this.secondOutcome.CompetitionId,
            "the second replay must be a fresh competition in the same shared store, not a re-run of the first");

    [Then(@"^both replays issued identical command counts$")]
    public void ThenBothReplaysIssuedIdenticalCommandCounts()
    {
        this.firstOutcome.CommandsIssued.Should().BePositive(
            "a replay that issues no commands has not replayed anything");

        this.firstOutcome.CommandsIssued.Should().Be(
            this.secondOutcome.CommandsIssued,
            $"two replays of {this.fixture!.Slug} in one run must issue identical command sequences; "
            + "a difference means state bled across replays through the shared store");
    }

    [Then(@"^both replays compare exact at all three grains modulo the fixture ledger$")]
    public void ThenBothReplaysCompareExactAtAllThreeGrains()
    {
        this.firstReport.AllGrainsExact.Should().BeTrue(
            $"the FIRST replay must compare exact at all three grains modulo the ledger."
            + $"{Environment.NewLine}{this.firstReport.DiffTable()}");

        this.secondReport.AllGrainsExact.Should().BeTrue(
            $"the SECOND replay must compare exact at all three grains modulo the ledger."
            + $"{Environment.NewLine}{this.secondReport.DiffTable()}");
    }

    // ------------------------------------------------------------ check 3

    private long pilotNo;
    private int roundNo;
    private int groupNo;
    private GrainMismatch seededMismatch = null!;
    private IReadOnlyList<DivergenceEntry> subtractedLedger = [];
    private ComparisonReport ledgerReport = null!;

    [Given(@"^a synthetic comparison carrying one normalised-grain mismatch for pilot (\d+) in round (\d+) group (\d+), ours (.+) versus oracle (.+)$")]
    public void GivenASyntheticComparisonCarryingOneNormalisedGrainMismatch(
        long pilotNo, int roundNo, int groupNo, string ours, string expected)
    {
        this.pilotNo = pilotNo;
        this.roundNo = roundNo;
        this.groupNo = groupNo;
        this.seededMismatch = new GrainMismatch(
            "normalised", pilotNo, roundNo, groupNo,
            decimal.Parse(ours, System.Globalization.CultureInfo.InvariantCulture),
            decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
            "seeded self-test mismatch");
    }

    [When(@"^the comparator subtracts an empty ledger$")]
    public void WhenTheComparatorSubtractsAnEmptyLedger() =>
        BuildSyntheticReport([]);

    [When(@"^the comparator subtracts a ledger entry covering exactly that cell$")]
    public void WhenTheComparatorSubtractsALedgerEntryCoveringExactlyThatCell() =>
        BuildSyntheticReport([ExactCoverEntry(this.pilotNo)]);

    [When(@"^the comparator subtracts a ledger entry naming a different pilot instead$")]
    public void WhenTheComparatorSubtractsALedgerEntryNamingADifferentPilotInstead() =>
        BuildSyntheticReport([ExactCoverEntry(this.pilotNo + 1)]);

    [Then(@"^the report fails with a diff table naming the seeded mismatch$")]
    public void ThenTheReportFailsWithADiffTableNamingTheSeededMismatch()
    {
        var report = SyntheticReport();

        report.AllGrainsExact.Should().BeFalse("an unledgered or unabsorbed mismatch must fail the comparison");

        var table = report.DiffTable();
        table.Should().StartWith("GliderScore replay comparison failed — 1 unledgered mismatch(es):",
            "exactly the seeded mismatch survives subtraction");
        table.Should().Contain("normalised").And.Contain(
            this.seededMismatch.Ours!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .And.Contain(this.seededMismatch.Expected!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .And.Contain(this.seededMismatch.Delta);

        // gs-ledger-modes.md WI-6 — the witnessing arm's shadow: whatever the
        // ledger carried, the entries that witness nothing of the seeded
        // mismatch are exactly the ones reported unwitnessed.
        report.UnwitnessedLedgerEntries.Should().BeEquivalentTo(
            this.subtractedLedger.Where(d => !Comparator.LedgerWitnesses(d, this.seededMismatch)).ToList(),
            "unwitnessed = ledger entries whose divergence no longer fires");
    }

    [Then(@"^the report compares exact$")]
    public void ThenTheReportComparesExact()
    {
        SyntheticReport().AllGrainsExact.Should().BeTrue(
            "the ledger entry covers exactly the seeded mismatch, so nothing may remain"
            + $"{Environment.NewLine}{SyntheticReport().DiffTable()}");

        // gs-ledger-modes.md WI-6 — under the exact-cover entry the ledger is
        // fully witnessed; the arm must not fire on a passing report.
        SyntheticReport().UnwitnessedLedgerEntries.Should().BeEmpty(
            "the exact-cover entry witnessed the seeded mismatch, so nothing is unwitnessed");
    }

    // -------------------------------------------------------------- plumbing

    private void BuildSyntheticReport(IReadOnlyList<DivergenceEntry> divergences)
    {
        this.subtractedLedger = divergences;
        this.ledgerReport = Comparator.BuildReport(
            SyntheticFixture(divergences),
            [],
            [this.seededMismatch],
            [],
            [],
            [],
            rawCellsCompared: 1,
            normalisedCellsCompared: 1,
            rankingPilotsCompared: 0,
            oracleCells: 1);
    }

    private ComparisonReport SyntheticReport() =>
        this.ledgerReport ?? throw new InvalidOperationException(
            "No synthetic report built yet — a When step must precede this Then step.");

    /// <summary>
    /// The ledger-entry shape of divergences.json naming exactly the seeded
    /// cell (grain normalised, its round/group, its pilot) with both pinned
    /// values — gs_03 exact: only the declared difference set satisfies the
    /// contract, so the self-test entry pins what it excuses.
    /// </summary>
    private DivergenceEntry ExactCoverEntry(long pilotNo) => new(
        "normalised",
        this.roundNo,
        this.groupNo,
        JsonSerializer.SerializeToElement(pilotNo),
        "self-test: covers exactly the seeded synthetic mismatch",
        Disposition: "pending",
        Kind: "numeric",
        Ours: this.seededMismatch.Ours,
        Expected: this.seededMismatch.Expected);

    /// <summary>
    /// A minimal in-memory fixture — only its divergence ledger is read on the
    /// BuildReport path, so every other file stands in as an empty shell.
    /// </summary>
    private static GliderscoreFixture SyntheticFixture(IReadOnlyList<DivergenceEntry> divergences) => new(
        Slug: "synthetic-ledger-self-test",
        Directory: "",
        Competition: new CompetitionFile(
            new CompetitionIdentity(0, "synthetic", "F3J", "2026-01-01"),
            new CompetitionScoring(1, 0, 0),
            new FamilyRowsTable()),
        Entries: new EntriesFile(new CompPilotsTable([]), new PilotsTable([])),
        ScoresRaw: new ScoresRawFile([]),
        ExpectedScores: new ExpectedScoresFile(new Dictionary<string, ExpectedCell>()),
        ExpectedResult: new ExpectedResultFile([]),
        Divergences: divergences,
        Definition: null!); // never read by the BuildReport path
}
