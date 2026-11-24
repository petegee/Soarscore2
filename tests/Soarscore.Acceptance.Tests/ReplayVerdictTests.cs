using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Acceptance.Tests.Support.Gliderscore;
using Xunit;

namespace Soarscore.Acceptance.Tests;

/// <summary>
/// The harness's own guards, driven without a store: a ledger that grew
/// without its pin, a parallel-run pair whose expected split the run did not
/// witness, and a registry that disagrees with the fixture folders each fail
/// naming the slug.
/// </summary>
public sealed class ReplayVerdictTests
{
    private const string Slug = "synthetic-fixture";

    [Fact]
    public void A_ledger_larger_than_its_pinned_size_fails_naming_the_slug()
    {
        var mode = new CorpusManifestMode("parity", null, 2, new Dictionary<string, string>());

        var assertion = () => ReplayVerdict.AssertLedgerSize(mode.DisplayName(Slug), 3, mode);

        assertion.Should().Throw<Exception>().Which.Message.Should()
            .Contain("synthetic-fixture / parity").And.Contain("holds 3").And.Contain("pins 2");
    }

    [Fact]
    public void A_mode_with_no_pinned_ledger_size_fails_naming_the_slug()
    {
        var mode = new CorpusManifestMode("parity", null, null, new Dictionary<string, string>());

        var assertion = () => ReplayVerdict.AssertLedgerSize(mode.DisplayName(Slug), 0, mode);

        assertion.Should().Throw<Exception>().Which.Message.Should()
            .Contain("synthetic-fixture / parity").And.Contain("ledgerSize");
    }

    [Fact]
    public void A_warning_count_that_differs_from_its_pin_fails_naming_the_slug_and_mode()
    {
        var mode = new CorpusManifestMode(
            "parallel-run", "seed", 1, new Dictionary<string, string>(), WarningCount: 32);

        var assertion = () => ReplayVerdict.AssertWarningCount(mode.DisplayName(Slug), 33, mode);

        assertion.Should().Throw<Exception>().Which.Message.Should()
            .Contain("synthetic-fixture / parallel-run / seed").And.Contain("holds 33").And.Contain("pins 32");
    }

    [Fact]
    public void A_warning_count_equal_to_its_pin_passes()
    {
        var mode = new CorpusManifestMode(
            "parallel-run", "seed", 1, new Dictionary<string, string>(), WarningCount: 32);

        ReplayVerdict.AssertWarningCount(mode.DisplayName(Slug), 32, mode);
    }

    [Fact]
    public void A_mode_with_no_warning_pin_asserts_nothing_about_warnings()
    {
        var mode = new CorpusManifestMode("parity", null, 0, new Dictionary<string, string>());

        ReplayVerdict.AssertWarningCount(mode.DisplayName(Slug), 5, mode);
    }

    [Fact]
    public void A_penalty_row_on_a_mapped_task_records_the_mapped_infraction_else_the_harness_default()
    {
        var map = new Dictionary<int, string> { [1] = "safetyAreaObjectContact", [3] = "safetyPlaneCrossing" };

        ReplayDriver.PenaltyInfractionFor(map, 1).Should().Be("safetyAreaObjectContact");
        ReplayDriver.PenaltyInfractionFor(map, 3).Should().Be("safetyPlaneCrossing");
        ReplayDriver.PenaltyInfractionFor(map, 2).Should().Be(ReplayDriver.CompetitionPenaltyInfractionType);
    }

    [Fact]
    public void A_penalty_row_whose_mapped_infraction_the_seed_declares_takes_the_infraction_route()
    {
        var map = new Dictionary<int, string> { [1] = "safetyAreaObjectContact" };
        var declared = new HashSet<string>(["safetyAreaObjectContact", "competitionPenalty"], StringComparer.Ordinal);

        ReplayDriver.IsDeclaredPenalty(PenaltyRow(1), map, declared).Should().BeTrue();
        ReplayDriver.IsDeclaredPenalty(PenaltyRow(2), map, declared).Should().BeTrue();
    }

    [Fact]
    public void A_penalty_row_whose_infraction_the_seed_does_not_declare_takes_the_discretionary_route()
    {
        var map = new Dictionary<int, string> { [3] = "ghostInfraction" };
        var declared = new HashSet<string>(["safetyAreaObjectContact"], StringComparer.Ordinal);

        ReplayDriver.IsDeclaredPenalty(PenaltyRow(3), map, declared).Should().BeFalse();
        ReplayDriver.IsDeclaredPenalty(PenaltyRow(2), map, declared).Should().BeFalse();
        ReplayDriver.IsDeclaredPenalty(PenaltyRow(2), map, new HashSet<string>(StringComparer.Ordinal)).Should().BeFalse();
    }

    [Fact]
    public void A_ranking_ledger_entry_may_pin_a_null_side_but_a_cell_entry_may_not()
    {
        var tieLine = new DivergenceEntry("ranking", null, null, JsonSerializer.SerializeToElement(68), "A1: reason", Ours: null, Expected: 12m);
        var cell = new DivergenceEntry("normalised", 1, 1, JsonSerializer.SerializeToElement(68), "A1: reason", Ours: null, Expected: 12m, Task: 1);

        tieLine.RequirePins();
        var assertion = () => cell.RequirePins();

        assertion.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("pins no values");
    }

    [Fact]
    public void A_ranking_ledger_entry_pinning_null_on_both_sides_is_rejected()
    {
        var bothNull = new DivergenceEntry("ranking", null, null, JsonSerializer.SerializeToElement(68), "A1: reason", Ours: null, Expected: null);

        var assertion = () => bothNull.RequirePins();

        assertion.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("pins no values");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("*")]
    public void A_discard_ledger_entry_must_name_a_concrete_pilot(string? pilot)
    {
        var pilotNo = pilot is null ? (JsonElement?)null : JsonSerializer.SerializeToElement(pilot);
        var entry = new DivergenceEntry("discard", null, null, pilotNo, "D6: reason");

        var assertion = () => entry.RequirePins();

        assertion.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("concrete pilot number");
    }

    [Fact]
    public void A_discard_ledger_entry_naming_a_pilot_needs_no_pinned_values()
    {
        var entry = new DivergenceEntry("discard", null, null, JsonSerializer.SerializeToElement(131), "D6: reason");

        var assertion = () => entry.RequirePins();

        assertion.Should().NotThrow();
    }

    [Fact]
    public void An_A1_reason_is_a_valid_ledger_citation()
    {
        var corpus = ReplayVerdict.IsCitation("A1: GS persisted a stale cell");

        corpus.Should().BeTrue();
        ReplayVerdict.IsCitation("a reason that cites nothing").Should().BeFalse();
    }

    [Fact]
    public void An_expected_placings_split_the_run_did_not_witness_fails_naming_the_slug_and_grain()
    {
        var mode = PairMode(new Dictionary<string, string> { ["ranking"] = "split" });
        var ledger = Ledger(RankingEntry());
        var witnessedNothing = Report([]);

        var assertion = () => ReplayVerdict.AssertParallelExpectations(
            mode.DisplayName(Slug), witnessedNothing, ledger, mode);

        assertion.Should().Throw<Exception>().Which.Message.Should()
            .Contain("synthetic-fixture / parallel-run / seed").And.Contain("ranking")
            .And.Contain("did not witness the split");
    }

    [Fact]
    public void An_expected_placings_split_the_run_witnessed_passes()
    {
        var mode = PairMode(new Dictionary<string, string> { ["ranking"] = "split" });
        var ledger = Ledger(RankingEntry());
        var witnessed = Report([new GrainMismatch("ranking", 7, 0, 0, 3m, 2m, "place")]);

        ReplayVerdict.AssertParallelExpectations(mode.DisplayName(Slug), witnessed, ledger, mode);
    }

    [Fact]
    public void Every_active_registry_entry_has_its_folder_and_every_fixture_folder_has_its_entry()
    {
        FixtureLoader.CompletenessViolations(
            FixtureLoader.ResolveCorpusDirectory(), CorpusReplayRegistry.ManifestEntries())
            .Should().BeEmpty();
    }

    [Fact]
    public void A_registry_entry_without_its_folder_or_a_folder_without_its_entry_fails_naming_the_slug()
    {
        var corpus = Directory.CreateTempSubdirectory("corpus-completeness-").FullName;

        try
        {
            Directory.CreateDirectory(Path.Combine(corpus, "unregistered"));
            File.WriteAllText(Path.Combine(corpus, "unregistered", "scores-raw.json"), "{}");
            Directory.CreateDirectory(Path.Combine(corpus, "sources"));
            Directory.CreateDirectory(Path.Combine(corpus, "present"));
            File.WriteAllText(Path.Combine(corpus, "present", "scores-raw.json"), "{}");

            static CorpusManifestEntry Entry(string slug, string status) => new(
                slug, status, [], [new CorpusManifestMode("parity", null, 0, new Dictionary<string, string>())]);

            var violations = FixtureLoader.CompletenessViolations(
                corpus,
                [Entry("present", "active"), Entry("missing", "active"), Entry("skipped-no-folder", "skipped")]);

            violations.Should().HaveCount(2);
            violations.Should().ContainSingle(v => v.Contains("'missing'", StringComparison.Ordinal));
            violations.Should().ContainSingle(v => v.Contains("'unregistered'", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(corpus, recursive: true);
        }
    }

    private static ScoresRow PenaltyRow(int taskNo) => new(
        taskNo, 1, 1, 0, 7, 1, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 300, 1);

    private static CorpusManifestMode PairMode(IReadOnlyDictionary<string, string> expect) =>
        new("parallel-run", "seed", 1, expect);

    private static ParallelRunDifferenceEntry RankingEntry() => new(
        1,
        "ranking",
        null,
        null,
        JsonSerializer.SerializeToElement(7),
        "pilot 7 moves from 2 to 3",
        "rule",
        Cells: [new ParallelRunExpectedCell(0, 0, 7, 2m, 3m)]);

    private static ParallelRunLedger Ledger(ParallelRunDifferenceEntry entry) => new(
        new ParallelRunPair(Slug, "seed"),
        new ParallelRunSeedClass("seed", "1"),
        new ParallelRunProvenance([], [], []),
        [entry]);

    private static ParallelRunReport Report(IReadOnlyList<GrainMismatch> computed) => new(
        Slug, "seed", ParallelRunVerdict.MatchesTriagedSet, computed, [], [], [], 0, 0, 5, 0, 1);
}
