using System.Globalization;
using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Acceptance.Tests.Support.Gliderscore;
using Xunit;

namespace Soarscore.Acceptance.Tests;

/// <summary>
/// The comparator fails a seeded mismatch unless a ledger entry covers exactly
/// that cell. Drives <see cref="Comparator.BuildReport"/> against an in-memory
/// mismatch, so no store or replay is involved.
/// </summary>
public sealed class ComparatorSeededMismatchTests
{
    private const long Pilot = 7;
    private const int Round = 2;
    private const int Group = 1;

    private static readonly GrainMismatch Seeded = new(
        "normalised", Pilot, Round, Group, 505.0m, 495.0m, "seeded self-test mismatch");

    [Fact]
    public void An_empty_ledger_leaves_the_seeded_mismatch_failing_with_a_diff_table_naming_it()
    {
        var report = BuildReport([]);

        AssertFailsNamingTheSeededMismatch(report, []);
    }

    [Fact]
    public void A_ledger_entry_covering_exactly_that_cell_makes_the_report_exact()
    {
        var report = BuildReport([ExactCoverEntry(Pilot)]);

        report.AllGrainsExact.Should().BeTrue(
            $"the entry covers exactly the seeded mismatch{Environment.NewLine}{report.DiffTable()}");
        report.UnwitnessedLedgerEntries.Should().BeEmpty("the exact-cover entry witnessed the seeded mismatch");
    }

    [Fact]
    public void A_ledger_entry_naming_a_different_pilot_leaves_the_seeded_mismatch_failing()
    {
        var ledger = new[] { ExactCoverEntry(Pilot + 1) };

        AssertFailsNamingTheSeededMismatch(BuildReport(ledger), ledger);
    }

    private static void AssertFailsNamingTheSeededMismatch(
        ComparisonReport report, IReadOnlyList<DivergenceEntry> ledger)
    {
        report.AllGrainsExact.Should().BeFalse("an unledgered or unabsorbed mismatch must fail the comparison");

        var table = report.DiffTable();
        table.Should().StartWith(
            "GliderScore replay comparison failed — 1 unledgered mismatch(es):",
            "exactly the seeded mismatch survives subtraction");
        table.Should().Contain("normalised")
            .And.Contain(Seeded.Ours!.Value.ToString(CultureInfo.InvariantCulture))
            .And.Contain(Seeded.Expected!.Value.ToString(CultureInfo.InvariantCulture))
            .And.Contain(Seeded.Delta);

        report.UnwitnessedLedgerEntries.Should().BeEquivalentTo(
            [.. ledger.Where(d => !Comparator.LedgerWitnesses(d, Seeded))],
            "unwitnessed means the ledger entry's divergence no longer fires");
    }

    private static ComparisonReport BuildReport(IReadOnlyList<DivergenceEntry> divergences) =>
        Comparator.BuildReport(
            SyntheticFixture(divergences),
            [],
            [Seeded],
            [],
            [],
            [],
            rawCellsCompared: 1,
            normalisedCellsCompared: 1,
            rankingPilotsCompared: 0,
            oracleCells: 1);

    // The divergences.json entry naming exactly the seeded cell with both
    // pinned values: only the declared difference set satisfies the contract.
    private static DivergenceEntry ExactCoverEntry(long pilot) => new(
        "normalised",
        Round,
        Group,
        JsonSerializer.SerializeToElement(pilot),
        "self-test: covers exactly the seeded synthetic mismatch",
        Disposition: "pending",
        Kind: "numeric",
        Ours: Seeded.Ours,
        Expected: Seeded.Expected);

    // Only the divergence ledger is read on the BuildReport path; every other
    // file stands in as an empty shell.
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
        Definition: null!);
}
