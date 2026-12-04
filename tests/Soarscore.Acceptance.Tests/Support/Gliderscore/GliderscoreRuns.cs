using System.Collections.Concurrent;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

public sealed record ParityRun(GliderscoreFixture Fixture, ComparisonReport Report, int PhaseDrawnWarnings);

public sealed record ParallelRun(
    GliderscoreFixture Fixture, ReplayOutcome Outcome, ParallelRunLedger Ledger, ParallelRunReport Report,
    int PhaseDrawnWarnings);

/// <summary>
/// Replays a fixture once per run and mode and hands the same comparison to
/// every test that asks, so the registry-driven test and the named
/// fixture-specific tests share one replay.
/// </summary>
public static class GliderscoreRuns
{
    private static readonly ConcurrentDictionary<string, Lazy<Task<ParityRun>>> Parity = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, Lazy<Task<ParallelRun>>> Parallel = new(StringComparer.Ordinal);

    public static Task<ParityRun> ParityAsync(string slug) =>
        Parity.GetOrAdd(slug, key => new Lazy<Task<ParityRun>>(() => ReplayParityAsync(FixtureLoader.Load(key)))).Value;

    public static Task<ParallelRun> ParallelRunAsync(string slug, string seed) =>
        Parallel.GetOrAdd(
            $"{slug}/{seed}",
            static (_, args) => new Lazy<Task<ParallelRun>>(() => ReplayParallelAsync(args.slug, args.seed)),
            (slug, seed)).Value;

    /// <summary>Every parallel-run pair replayed so far in this process, whether it finished, failed or is
    /// still running, so a run-level report can show them all.</summary>
    public static IReadOnlyList<(string Slug, string Seed, Task<ParallelRun> Run)> ParallelRunsStarted() =>
        [
            .. Parallel
            .Where(pair => pair.Value.IsValueCreated)
            .Select(pair =>
            {
                var split = pair.Key.IndexOf('/', StringComparison.Ordinal);

                return (pair.Key[..split], pair.Key[(split + 1)..], pair.Value.Value);
            })
            .OrderBy(run => run.Item1, StringComparer.Ordinal)
            .ThenBy(run => run.Item2, StringComparer.Ordinal),
        ];

    /// <summary>Replays and compares a fixture as given, without caching (for perturbed or repeated runs).</summary>
    public static async Task<(ReplayOutcome Outcome, ComparisonReport Report)> ReplayAndCompareAsync(
        GliderscoreFixture fixture)
    {
        await AcceptanceFixture.EnsureInitializedAsync();

        var outcome = await new ReplayDriver(AcceptanceFixture.Client).ReplayAsync(fixture);
        var report = await Comparator.CompareAsync(
            fixture, outcome, AcceptanceFixture.EventStore, AcceptanceFixture.Client);

        return (outcome, report);
    }

    /// <summary>
    /// The number of warnings the competition's PhaseDrawn events carry, read
    /// through the event-log query (the audit view the organiser sees).
    /// </summary>
    public static async Task<int> PhaseDrawnWarningCountAsync(CompetitionId competitionId)
    {
        var log = await ApiClient.GetAsync<CompetitionEventLogView>(
            AcceptanceFixture.Client,
            new Uri($"/competition-event-log?id={competitionId.Value}&includePayload=true", UriKind.Relative));

        return log.Streams
            .Where(s => s.Kind == "competition")
            .SelectMany(s => s.Events)
            .Where(e => string.Equals(e.Name, nameof(PhaseDrawn), StringComparison.OrdinalIgnoreCase))
            .Sum(e => e.Payload is { ValueKind: System.Text.Json.JsonValueKind.Object } payload
                && payload.TryGetProperty("warnings", out var warnings)
                && warnings.ValueKind == System.Text.Json.JsonValueKind.Array
                    ? warnings.GetArrayLength()
                    : 0);
    }

    private static async Task<ParityRun> ReplayParityAsync(GliderscoreFixture fixture)
    {
        var (outcome, report) = await ReplayAndCompareAsync(fixture);

        return new ParityRun(fixture, report, await PhaseDrawnWarningCountAsync(outcome.CompetitionId));
    }

    private static async Task<ParallelRun> ReplayParallelAsync(string slug, string seedSlug)
    {
        await AcceptanceFixture.EnsureInitializedAsync();

        var ledger = ParallelRunLedgerLoader.Load(slug, seedSlug);
        var seed = SeedDefinitionLoader.Load($"{seedSlug}.json");
        var fixture = FixtureLoader.Load(slug);

        var outcome = await new ReplayDriver(AcceptanceFixture.Client)
            .ReplayAsync(fixture, new ParallelRunMode(seed));
        var report = await ParallelRunComparator.CompareAsync(
            fixture, ledger, outcome, AcceptanceFixture.EventStore, AcceptanceFixture.Client);

        return new ParallelRun(
            fixture, outcome, ledger, report, await PhaseDrawnWarningCountAsync(outcome.CompetitionId));
    }
}
