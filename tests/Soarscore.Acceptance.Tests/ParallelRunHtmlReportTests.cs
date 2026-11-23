using AwesomeAssertions;
using Soarscore.Acceptance.Tests.Support.Gliderscore;
using Xunit;

namespace Soarscore.Acceptance.Tests;

[Trait("Category", "gliderscore")]
public sealed class ParallelRunHtmlReportTests
{
    [Fact]
    public void Every_registered_parallel_run_pair_appears_in_the_report_even_when_it_was_not_run()
    {
        var html = ParallelRunHtmlReport.Render([]);

        var pairs = CorpusReplayRegistry.ManifestEntries()
            .Where(e => e.Status == "active")
            .SelectMany(e => e.Modes
                .Where(m => m.Mode == "parallel-run")
                .Select(m => (e.Slug, m.Seed)))
            .ToList();

        pairs.Should().NotBeEmpty();

        foreach (var (slug, seed) in pairs)
        {
            html.Should().Contain($"{slug} under {seed}");
        }
    }

    [Fact]
    public void Every_ledger_on_disk_is_declared_by_the_registry_so_it_is_replayed()
    {
        ParallelRunHtmlReport.UnregisteredLedgers().Should().BeEmpty(
            "a parallel-run ledger the registry does not declare is never replayed or reported");
    }
}
