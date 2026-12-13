// Pure derivation over the fold, nothing stored, so the organiser can see why a draw pairs
// as it does.

using System.Collections.Immutable;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Queries.Competitions;

/// <summary>One unordered competitor pair's meeting count across every group in every round of a phase's draw.</summary>
public sealed record PairwiseCoOccurrenceEntry(CompetitorId CompetitorA, CompetitorId CompetitorB, int Count);

public static class PairwiseCoOccurrence
{
    /// <summary>
    /// Counts, per unordered competitor pair, the groups they share across all rounds.
    /// </summary>
    public static ImmutableDictionary<(CompetitorId, CompetitorId), int> Compute(ImmutableArray<Round> rounds)
    {
        var builder = ImmutableDictionary.CreateBuilder<(CompetitorId, CompetitorId), int>();

        foreach (var round in rounds)
        {
            foreach (var taskRound in round.TaskRounds)
            {
                foreach (var (first, second) in taskRound.Groups.SelectMany(group => group.CompetitorRefs.PairsOf()))
                {
                    var key = PairKey(first, second);
                    builder[key] = builder.TryGetValue(key, out var count) ? count + 1 : 1;
                }
            }
        }

        return builder.ToImmutable();
    }

    /// <summary>
    /// <see cref="Compute"/> as a list ordered by pair ids, since a tuple-keyed dictionary has no
    /// faithful JSON form.
    /// </summary>
    public static ImmutableArray<PairwiseCoOccurrenceEntry> ComputeEntries(ImmutableArray<Round> rounds) =>
        [.. Compute(rounds)
            .Select(kvp => new PairwiseCoOccurrenceEntry(kvp.Key.Item1, kvp.Key.Item2, kvp.Value))
            .OrderBy(e => e.CompetitorA.Value)
            .ThenBy(e => e.CompetitorB.Value)];

    /// <summary>Unordered pair key — canonicalised by Guid comparison, mirroring PhaseDraw's own PairKey.</summary>
    private static (CompetitorId, CompetitorId) PairKey(CompetitorId a, CompetitorId b) =>
        a.Value.CompareTo(b.Value) <= 0 ? (a, b) : (b, a);
}
