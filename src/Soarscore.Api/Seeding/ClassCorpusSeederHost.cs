// Seeds the class corpus before the API takes requests, unless Soarscore:SeedCorpus is off or
// the directory is absent. Safe every boot: publish is idempotent by content hash.

using Soarscore.Api.Auth;
using Soarscore.Application;
using Soarscore.Application.Auth;
using Soarscore.Application.Seeding;

namespace Soarscore.Api.Seeding;

internal sealed partial class ClassCorpusSeederHost(
    IConfiguration configuration,
    IServiceScopeFactory scopeFactory,
    ILogger<ClassCorpusSeederHost> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!configuration.GetValue("Soarscore:SeedCorpus", true))
        {
            LogSeedingDisabled(logger);
            return;
        }

        var directory = configuration["Soarscore:SeedCorpusDirectory"]
                        ?? Path.Combine(AppContext.BaseDirectory, "seed");

        if (!Directory.Exists(directory))
        {
            LogCorpusMissing(logger, directory);
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        // Seeding is not a user request: the carrier fails closed to anonymous and no middleware runs
        // in this scope, so bind the system actor explicitly.
        if (scope.ServiceProvider.GetService<RequestCaller>() is { } caller)
        {
            caller.User = new SystemCurrentUser();
        }
        var dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();

        var report = await ClassCorpusSeeder.SeedAsync(dispatcher, directory, cancellationToken);

        LogSeeded(
            logger,
            report.Count,
            directory,
            report.Count == 0
                ? "."
                : ": " + string.Join(", ", report.Published.Select(p => $"{p.FileName} {p.ContentHash[..8]}")));
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    // Source-generated logging, so arguments are evaluated only when the level is enabled.
    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Class corpus seeding disabled (Soarscore:SeedCorpus) — the catalogue will only contain what is published through the API.")]
    private static partial void LogSeedingDisabled(ILogger logger);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "Class corpus seeding enabled but no corpus found at {Directory} — starting with an empty class catalogue. Ship the corpus (the Docker image copies tools/Soarscore.SeedData/json to /app/seed) or set Soarscore:SeedCorpusDirectory.")]
    private static partial void LogCorpusMissing(ILogger logger, string directory);

    [LoggerMessage(EventId = 3, Level = LogLevel.Information, Message = "Class corpus seeded: {Count} definition(s) from {Directory}{Details}")]
    private static partial void LogSeeded(ILogger logger, int count, string directory, string details);
}
