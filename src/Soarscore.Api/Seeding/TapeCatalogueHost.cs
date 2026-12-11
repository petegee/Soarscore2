// Loads the tape catalogue before the API takes requests, unless Soarscore:SeedTapes is off.
// A missing directory leaves it empty; a defective file stops the host.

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

    // Source-generated logging, so arguments are evaluated only when the level is enabled.
    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Tape catalogue loading disabled (Soarscore:SeedTapes) — the catalogue will stay empty.")]
    private static partial void LogLoadingDisabled(ILogger logger);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "Tape catalogue loading enabled but no tapes found at {Directory} — starting with an empty tape catalogue. Ship the tapes (the Docker image copies tools/Soarscore.SeedData/json/tapes to /app/seed/tapes) or set Soarscore:SeedTapesDirectory.")]
    private static partial void LogTapesMissing(ILogger logger, string directory);

    [LoggerMessage(EventId = 3, Level = LogLevel.Information, Message = "Tape catalogue loaded: {Count} tape(s) from {Directory}{Details}")]
    private static partial void LogLoaded(ILogger logger, int count, string directory, string details);
}
