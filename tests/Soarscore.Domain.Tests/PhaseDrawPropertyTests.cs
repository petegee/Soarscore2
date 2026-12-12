using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Model-based properties of <see cref="PhaseDraw.BuildGroups(ImmutableArray{CompetitorId}, int, int, bool)"/>:
/// the group shape and pairing fairness.</summary>
public class PhaseDrawPropertyTests
{
    private static ImmutableArray<CompetitorId> Field(int size) =>
        [.. Enumerable.Range(0, size).Select(_ => CompetitorId.New())];

    // ------------------------------------------------------- structural

    private static readonly Gen<(int Field, int MinPerGroup, int Rounds)> StructuralInput =
        from field in Gen.Int[4, 16]
        from minPerGroup in Gen.Int[2, Math.Max(2, field / 2)]
        from rounds in Gen.Int[1, 5]
        select (field, minPerGroup, rounds);

    [Fact]
    public void BuildGroups_places_every_competitor_exactly_once_per_round_with_the_expected_group_sizes()
    {
        StructuralInput.Sample(t =>
        {
            var field = Field(t.Field);

            var rounds = PhaseDraw.BuildGroups(field, t.MinPerGroup, t.Rounds);

            rounds.Length.Should().Be(t.Rounds);

            // groupCount is the most groups with none below minPerGroup, split evenly: sizes are not
            // always minPerGroup or one more (field 11, min 4 gives 6 and 5).
            var groupCount = Math.Max(1, t.Field / t.MinPerGroup);
            var baseSize = t.Field / groupCount;

            foreach (var groups in rounds)
            {
                // Every competitor appears in exactly one group this round.
                var placed = groups.SelectMany(g => g).ToArray();
                placed.Length.Should().Be(t.Field);
                placed.Distinct().Count().Should().Be(t.Field);
                placed.Should().BeEquivalentTo(field);

                groups.Length.Should().Be(groupCount);
                groups.Should().OnlyContain(g => g.Length == baseSize || g.Length == baseSize + 1);
                groups.Should().OnlyContain(g => g.Length >= t.MinPerGroup);
            }
        });
    }

    // Fairness: a brute-force oracle over small inputs only (fields 4-8, rounds 1-3), as the search
    // is combinatorial. The greedy is checked here, not claimed optimal at contest scale.
    private static readonly Gen<(int Field, int MinPerGroup, int Rounds)> FairnessInput =
        from field in Gen.Int[4, 8]
        from minPerGroup in Gen.Int[2, Math.Max(2, field / 2)]
        from rounds in Gen.Int[1, 3]
        select (field, minPerGroup, rounds);

    [Fact]
    public void BuildGroups_maximum_pairwise_co_occurrence_matches_the_brute_force_minimum()
    {
        FairnessInput.Sample(t =>
        {
            var field = Field(t.Field);

            var actualRounds = PhaseDraw.BuildGroups(field, t.MinPerGroup, t.Rounds);
            var actualMax = MaxPairwise(actualRounds);

            var trueMinimum = TrueMinimumMaxPairwise(field, t.MinPerGroup, t.Rounds, actualMax);

            actualMax.Should().Be(trueMinimum);
        },
        iter: 50);
    }

    // ---------------------------------------------------- oracle helpers

    private static int MaxPairwise(ImmutableArray<ImmutableArray<ImmutableArray<CompetitorId>>> rounds)
    {
        var pairCount = new Dictionary<(CompetitorId, CompetitorId), int>();
        var max = 0;
        foreach (var groups in rounds)
        {
            foreach (var group in groups)
            {
                foreach (var (first, second) in group.PairsOf())
                {
                    var key = PairKey(first, second);
                    var count = pairCount.GetValueOrDefault(key) + 1;
                    pairCount[key] = count;
                    if (count > max)
                    {
                        max = count;
                    }
                }
            }
        }

        return max;
    }

    /// <summary>Exhaustive branch-and-bound over every partition per round, using PhaseDraw's group sizes;
    /// <paramref name="incumbent"/> seeds the bound. Returns the minimum achievable maximum pairwise count.</summary>
    private static int TrueMinimumMaxPairwise(
        ImmutableArray<CompetitorId> field, int minPerGroup, int roundCount, int incumbent)
    {
        var groupCount = Math.Max(1, field.Length / minPerGroup);
        var sizes = GroupSizes(field.Length, groupCount);
        var fieldIndex = field
            .Select((c, i) => (c, i))
            .ToDictionary(x => x.c, x => x.i);

        var partitions = AllPartitions(field, sizes, fieldIndex, -1).ToImmutableArray();
        var pairCount = new Dictionary<(CompetitorId, CompetitorId), int>();

        return Search(partitions, roundCount, pairCount, 0, incumbent);
    }

    private static int Search(
        ImmutableArray<ImmutableArray<ImmutableArray<CompetitorId>>> partitions,
        int roundsRemaining,
        Dictionary<(CompetitorId, CompetitorId), int> pairCount,
        int currentMax,
        int best)
    {
        if (roundsRemaining == 0)
        {
            return Math.Min(best, currentMax);
        }

        foreach (var partition in partitions)
        {
            var roundMax = currentMax;
            var deltas = new List<((CompetitorId, CompetitorId) Key, int OldValue)>();

            foreach (var group in partition)
            {
                foreach (var (first, second) in group.PairsOf())
                {
                    var key = PairKey(first, second);
                    var oldValue = pairCount.GetValueOrDefault(key);
                    deltas.Add((key, oldValue));
                    pairCount[key] = oldValue + 1;
                    if (oldValue + 1 > roundMax)
                    {
                        roundMax = oldValue + 1;
                    }
                }
            }

            // Pairwise counts only grow, so a partial max at the incumbent can be pruned.
            if (roundMax < best)
            {
                best = Search(partitions, roundsRemaining - 1, pairCount, roundMax, best);
            }

            foreach (var (key, oldValue) in deltas)
            {
                if (oldValue == 0)
                {
                    pairCount.Remove(key);
                }
                else
                {
                    pairCount[key] = oldValue;
                }
            }
        }

        return best;
    }

    /// <summary>Mirrors PhaseDraw's own private group-sizing formula, so the oracle's partitions have the same shape BuildGroups produces.</summary>
    private static ImmutableArray<int> GroupSizes(int fieldSize, int groupCount)
    {
        var baseSize = fieldSize / groupCount;
        var remainder = fieldSize % groupCount;

        var builder = ImmutableArray.CreateBuilder<int>(groupCount);
        foreach (var g in Enumerable.Range(0, groupCount))
        {
            builder.Add(g < remainder ? baseSize + 1 : baseSize);
        }

        return builder.MoveToImmutable();
    }

    /// <summary>Every partition of <paramref name="remaining"/> into slots of <paramref name="sizes"/> (non-increasing);
    /// <paramref name="minIndexFloor"/> keeps equal-size slots from repeating a partition in another order.</summary>
    private static IEnumerable<ImmutableArray<ImmutableArray<CompetitorId>>> AllPartitions(
        ImmutableArray<CompetitorId> remaining,
        ImmutableArray<int> sizes,
        Dictionary<CompetitorId, int> fieldIndex,
        int minIndexFloor)
    {
        if (sizes.IsEmpty)
        {
            yield return ImmutableArray<ImmutableArray<CompetitorId>>.Empty;
            yield break;
        }

        var size = sizes[0];
        var nextIsSameSize = sizes.Length > 1 && sizes[1] == size;

        foreach (var combo in Combinations(remaining, size))
        {
            var minIndex = combo.Min(c => fieldIndex[c]);
            if (minIndex <= minIndexFloor)
            {
                continue;
            }

            var rest = remaining.Where(c => !combo.Contains(c)).ToImmutableArray();
            var childFloor = nextIsSameSize ? minIndex : -1;

            foreach (var tail in AllPartitions(rest, sizes.RemoveAt(0), fieldIndex, childFloor))
            {
                yield return tail.Insert(0, combo);
            }
        }
    }

    private static IEnumerable<ImmutableArray<CompetitorId>> Combinations(ImmutableArray<CompetitorId> items, int k)
    {
        if (k == 0)
        {
            yield return ImmutableArray<CompetitorId>.Empty;
            yield break;
        }

        if (items.Length < k)
        {
            yield break;
        }

        var first = items[0];
        var rest = items.RemoveAt(0);

        foreach (var combo in Combinations(rest, k - 1))
        {
            yield return combo.Insert(0, first);
        }

        foreach (var combo in Combinations(rest, k))
        {
            yield return combo;
        }
    }

    private static (CompetitorId, CompetitorId) PairKey(CompetitorId a, CompetitorId b) =>
        a.Value.CompareTo(b.Value) <= 0 ? (a, b) : (b, a);

    // ------------------------------------------------- multi-task-round shape

    private static readonly Gen<(int Field, int[] MinPerTaskRound)> TaskRoundInput =
        from field in Gen.Int[6, 16]
        from taskRounds in Gen.Int[2, 6]
        from minima in Gen.Int[2, 6].Array[taskRounds]
        select (field, minima);

    [Fact]
    public void BuildGroups_flattened_task_rounds_each_get_their_own_partition_sized_by_their_own_minimum()
    {
        TaskRoundInput.Sample(t =>
        {
            var field = Field(t.Field);

            var taskRounds = PhaseDraw.BuildGroups(field, [.. t.MinPerTaskRound], []);

            taskRounds.Length.Should().Be(t.MinPerTaskRound.Length);
            foreach (var k in Enumerable.Range(0, taskRounds.Length))
            {
                var groupCount = Math.Max(1, t.Field / t.MinPerTaskRound[k]);
                taskRounds[k].Length.Should().Be(groupCount);

                var placed = taskRounds[k].SelectMany(g => g).ToArray();
                placed.Length.Should().Be(t.Field);
                placed.Distinct().Count().Should().Be(t.Field);
                placed.Should().BeEquivalentTo(field);
                var minPerGroup = t.MinPerTaskRound[k];
                taskRounds[k].Should().OnlyContain(g => g.Length >= minPerGroup);
            }
        });
    }
}
