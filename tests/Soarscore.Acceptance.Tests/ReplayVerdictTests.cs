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
