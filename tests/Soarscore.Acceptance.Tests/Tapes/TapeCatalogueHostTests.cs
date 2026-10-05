// ss_tape-catalogue-on-the-wire.md WI-3/WI-5 — the host policy's own tests.
// TapeCatalogueHost is deployment policy around TapeCatalogueLoader's
// mechanics; these Facts drive the host directly (in-memory configuration, a
// bare ServiceCollection — no WebApplicationFactory, no store, no fixture),
// pinning the gate scheme: disabled stays empty, a missing directory warns
// and skips with an EMPTY catalogue, a defective file fails fast naming it,
// and re-boot reloads from disk as a safe no-op.

using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Soarscore.Api.Seeding;
using Soarscore.Application.Tapes;
using Xunit;

namespace Soarscore.Acceptance.Tests.Tapes;

public sealed class TapeCatalogueHostTests
{
    [Fact]
    public async Task A_disabled_gate_leaves_the_catalogue_empty()
    {
        var (host, catalogue) = BuildHost(new Dictionary<string, string?>
        {
            ["Soarscore:SeedTapes"] = "false",
            ["Soarscore:SeedTapesDirectory"] = FindTapesDirectory(),
        });

        await host.StartAsync(TestContext.Current.CancellationToken);

        catalogue.All.Should().BeEmpty(
            "Soarscore:SeedTapes=false means a deployment managing its own instruments — nothing loads");
    }

    [Fact]
    public async Task A_missing_directory_warns_and_skips_with_an_empty_catalogue()
    {
        var missing = Path.Combine(Path.GetTempPath(), "soarscore-no-such-tapes-" + Guid.NewGuid().ToString("N"));
        var (host, catalogue) = BuildHost(new Dictionary<string, string?>
        {
            ["Soarscore:SeedTapesDirectory"] = missing,
        });

        await host.StartAsync(TestContext.Current.CancellationToken);

        catalogue.All.Should().BeEmpty(
            "a bare dotnet-run has no seed directory and must still start — empty catalogue, not a crash");
    }

    [Fact]
    public async Task The_directory_defaults_under_the_corpus_directory()
    {
        // No SeedTapesDirectory set and no SeedCorpusDirectory pointing at the
        // repo (a bare base directory): the host looks under <base>/seed/tapes,
        // finds nothing, and starts empty rather than failing.
        var (host, catalogue) = BuildHost(new Dictionary<string, string?>());

        await host.StartAsync(TestContext.Current.CancellationToken);

        catalogue.All.Should().BeEmpty(
            "the default is <SeedCorpusDirectory>/tapes — missing in a bare run, so warn-and-skip");
    }

    [Fact]
    public async Task A_defective_file_fails_fast_naming_the_file()
    {
        var directory = Path.Combine(Path.GetTempPath(), "soarscore-tapes-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(
            Path.Combine(directory, "broken-tape.json"),
            """{"name":"Broken","unit":"m","marks":[{"upTo":2,"reading":10},{"upTo":1,"reading":9}],"offTapeReading":0}""",
            TestContext.Current.CancellationToken);
        var (host, _) = BuildHost(new Dictionary<string, string?>
        {
            ["Soarscore:SeedTapesDirectory"] = directory,
        });

        var start = () => host.StartAsync(TestContext.Current.CancellationToken);

        (await start.Should().ThrowAsync<InvalidOperationException>())
            .WithMessage("*broken-tape.json*");
    }

    [Fact]
    public async Task Startup_loads_the_four_shipped_tapes_and_reboot_reloads_without_append()
    {
        var (host, catalogue) = BuildHost(new Dictionary<string, string?>
        {
            ["Soarscore:SeedTapesDirectory"] = FindTapesDirectory(),
        });

        await host.StartAsync(TestContext.Current.CancellationToken);
        catalogue.All.Should().HaveCount(TapeView.ExpectedTapeCount,
            "startup loads the frozen catalogue before Kestrel accepts requests");

        await host.StartAsync(TestContext.Current.CancellationToken);
        catalogue.All.Select(t => t.Key).Should().BeEquivalentTo(
            "tape-nz-f3j-side", "tape-nz-f3b-side", "tape-nz-ales-m-10m", "tape-measure");
        catalogue.All.Should().HaveCount(TapeView.ExpectedTapeCount,
            "re-boot is wholesale replacement from disk — there is no store to append to");
    }

    // -------------------------------------------------------------- plumbing

    private static (TapeCatalogueHost Host, TapeCatalogue Catalogue) BuildHost(
        Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<TapeCatalogue>();
        var provider = services.BuildServiceProvider();
        var host = new TapeCatalogueHost(
            configuration,
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<TapeCatalogueHost>.Instance);
        return (host, provider.GetRequiredService<TapeCatalogue>());
    }

    private static string FindTapesDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !(Directory.Exists(Path.Combine(directory.FullName, ".git")) || File.Exists(Path.Combine(directory.FullName, ".git"))))
        {
            directory = directory.Parent;
        }

        return directory is null
            ? throw new InvalidOperationException("Could not find the repository root from the test's base directory.")
            : Path.Combine(directory.FullName, "tools", "Soarscore.SeedData", "json", "tapes");
    }
}
