using System.Collections.Immutable;
using System.Globalization;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Queries.Competitions;

public sealed partial class GetDrawMatrixHandler
{
    // The one in-scope phase (or every phase), refusing an unknown phase ordinal.
    private static Result<ImmutableArray<Phase>> ScopePhases(Competition competition, int? phaseOrdinal)
    {
        if (phaseOrdinal.HasValue)
        {
            var phase = competition.Phases.FirstOrDefault(p => p.Ordinal == phaseOrdinal.Value);
            if (phase is null)
            {
                return Result<ImmutableArray<Phase>>.Failure(
                    "drawMatrix.phaseNotFound",
                    string.Create(CultureInfo.InvariantCulture, $"No phase with ordinal {phaseOrdinal.Value} in competition {competition.Id}."));
            }

            return Result<ImmutableArray<Phase>>.Success([phase]);
        }

        return Result<ImmutableArray<Phase>>.Success(competition.Phases);
    }

    // One DrawMatrixGroupView per drawn group in scope, in
    // phase/round/task-round/group ordinal order with drawn order preserved.
    private static ImmutableArray<DrawMatrixGroupView> BuildGroupViews(
        ImmutableArray<Phase> scopedPhases, int? fromRound, int? toRound) =>
        [.. scopedPhases
            .OrderBy(p => p.Ordinal)
            .SelectMany(phase => phase.Rounds
                .Where(round =>
                    (!fromRound.HasValue || round.Ordinal >= fromRound.Value)
                    && (!toRound.HasValue || round.Ordinal <= toRound.Value))
                .OrderBy(r => r.Ordinal)
                .SelectMany(round => round.TaskRounds
                    .OrderBy(tr => tr.Ordinal)
                    .SelectMany(taskRound => taskRound.Groups
                        .OrderBy(g => g.Ordinal)
                        .Select(group => new DrawMatrixGroupView(
                            phase.Ordinal,
                            round.Ordinal,
                            taskRound.Ordinal,
                            group.Ordinal,
                            group.Id,
                            group.CompetitorRefs))))) ];

    // The who-meets-whom matrix and its stats over ALL unordered pairs incl.
    // never-met. The pair universe is undirected (N choose 2); MAD is the GliderScore
    // CalcMeanAbsoluteDeviation port over the gap-filled 0..Max distribution.
    private static DrawMatrixStats ComputeMatrix(
        ImmutableDictionary<(CompetitorId, CompetitorId), int> counts,
        Dictionary<CompetitorId, Competitor> competitorsById,
        int n)
    {
        var totalPairs = n * (n - 1) / 2;

        // Canonical smaller-CompetitorNumber first — Guid order is meaningless to
        // the organiser; number order matches the Pilots axis.
        var entries = counts
            .Select(kvp =>
            {
                var numberA = competitorsById[kvp.Key.Item1].CompetitorNumber;
                var numberB = competitorsById[kvp.Key.Item2].CompetitorNumber;
                return numberA <= numberB
                    ? new DrawMatrixEntryView(kvp.Key.Item1, kvp.Key.Item2, kvp.Value)
                    : new DrawMatrixEntryView(kvp.Key.Item2, kvp.Key.Item1, kvp.Value);
            })
            .OrderBy(e => competitorsById[e.CompetitorA].CompetitorNumber)
            .ThenBy(e => competitorsById[e.CompetitorB].CompetitorNumber)
            .ToImmutableArray();

        var metPairs = counts.Count;
        var zeroPairs = totalPairs - metPairs;
        var max = counts.Values.DefaultIfEmpty(0).Max();
        var min = zeroPairs > 0 ? 0 : counts.Values.Min();

        // Gap-filled 0..Max histogram, zeros included.
        var buckets = new int[max + 1];
        buckets[0] = zeroPairs;
        foreach (var count in counts.Values)
        {
            buckets[count]++;
        }

        var distribution = Enumerable.Range(0, max + 1)
            .Select(meetings => new DrawMatrixDistributionEntry(meetings, buckets[meetings]))
            .ToImmutableArray();

        var sum = 0L;
        foreach (var count in counts.Values)
        {
            sum += count;
        }

        var mean = (double)sum / totalPairs;

        var deviation = 0.0;
        for (var meetings = 0; meetings <= max; meetings++)
        {
            deviation += Math.Abs(mean - meetings) * buckets[meetings];
        }

        var mad = deviation / totalPairs;

        return new DrawMatrixStats(entries, distribution, min, max, mean, mad);
    }
}
