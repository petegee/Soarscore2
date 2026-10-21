// Tape catalogue startup load, policy half — ss_tape-catalogue-on-the-wire.md
// WI-3. TapeCatalogueLoader (Application) is the mechanics; this hosted service
// is the deployment policy around it, mirroring ClassCorpusSeederHost:
//
//   - Gate: Soarscore:SeedTapes (default true) — a deployment that manages its
//     own instruments can turn loading off (the catalogue then stays empty).
//   - Directory: Soarscore:SeedTapesDirectory, default <SeedCorpusDirectory>/tapes
//     — what the Dockerfile copies tools/Soarscore.SeedData/json/tapes to
//     (/app/seed/tapes). A missing directory logs a warning and skips, rather
//     than failing: a bare `dotnet run` from the repo has no seed directory and
//     must still start, with an EMPTY catalogue.
//   - Scope: the catalogue is a Singleton (Composition.cs), resolved here from
//     a scope created for this pass like the class seeder's.
//   - Timing: registered hosted services start before GenericWebHostService
//     (Kestrel), so the catalogue is loaded before the API accepts a request.
//     A defective file throws naming the file (the loader's fail-fast) and the
//     host fails fast with it.
//
// Re-boot reloads from disk — a safe no-op: wholesale replacement, no store
// appends (there is no store to append to, unlike the class seeder's idempotent
// command).

using Soarscore.Application.Tapes;

namespace Soarscore.Api.Seeding;

internal sealed partial class TapeCatalogueHost(
    IConfiguration configuration,
    IServiceScopeFactory scopeFactory,
    ILogger<TapeCatalogueHost> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!configuration.GetValue("Soarscore:SeedTapes", true))
        {
            LogLoadingDisabled(logger);
            return;
        }

        var corpusDirectory = configuration["Soarscore:SeedCorpusDirectory"]
            ?? Path.Combine(AppContext.BaseDirectory, "seed");
        var directory = configuration["Soarscore:SeedTapesDirectory"]
            ?? Path.Combine(corpusDirectory, "tapes");

        if (!Directory.Exists(directory))
        {
            LogTapesMissing(logger, directory);
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var catalogue = scope.ServiceProvider.GetRequiredService<TapeCatalogue>();

        var tapes = await TapeCatalogueLoader.LoadAsync(directory, cancellationToken);
        catalogue.ReplaceAll(tapes);

        LogLoaded(
            logger,
            tapes.Count,
            directory,
            tapes.Count == 0
                ? "."
                : ": " + string.Join(", ", tapes.Select(t => t.Key)));
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    // CA1848/CA1873: source-generated logging — the templates and their
    // placeholders are byte-identical to the LoggerExtensions calls they
    // replace; the arguments (the details string above) now evaluate only
    // when the level is enabled.
    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Tape catalogue loading disabled (Soarscore:SeedTapes) — the catalogue will stay empty.")]
    private static partial void LogLoadingDisabled(ILogger logger);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "Tape catalogue loading enabled but no tapes found at {Directory} — starting with an empty tape catalogue. Ship the tapes (the Docker image copies tools/Soarscore.SeedData/json/tapes to /app/seed/tapes) or set Soarscore:SeedTapesDirectory.")]
    private static partial void LogTapesMissing(ILogger logger, string directory);

    [LoggerMessage(EventId = 3, Level = LogLevel.Information, Message = "Tape catalogue loaded: {Count} tape(s) from {Directory}{Details}")]
    private static partial void LogLoaded(ILogger logger, int count, string directory, string details);
}
