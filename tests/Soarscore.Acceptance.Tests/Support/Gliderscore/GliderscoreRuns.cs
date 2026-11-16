using System.Collections.Concurrent;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

public sealed record ParityRun(GliderscoreFixture Fixture, ComparisonReport Report);

public sealed record ParallelRun(GliderscoreFixture Fixture, ParallelRunLedger Ledger, ParallelRunReport Report);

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

    private static async Task<ParityRun> ReplayParityAsync(GliderscoreFixture fixture)
    {
        var (_, report) = await ReplayAndCompareAsync(fixture);

        return new ParityRun(fixture, report);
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

        return new ParallelRun(fixture, ledger, report);
    }
}
