using System.Collections.Immutable;
using System.Diagnostics;
using Soarscore.Domain.Competitions;

namespace Soarscore.Domain.Tests;

/// <summary>
/// The exhaustive reference draw search: every k-subset
/// of the unplaced pilots is built, ranked and tried. It is the oracle the identical-draw
/// property compares the production draw with, and it stops with
/// <see cref="TimeoutException"/> once <c>limit</c> has passed.
/// </summary>
internal static class ReferencePhaseDraw
{
    public static ImmutableArray<ImmutableArray<ImmutableArray<CompetitorId>>> Partitions(
        ImmutableArray<CompetitorId> field,
        ImmutableArray<int> minPerGroupByRound,
        ImmutableArray<ProtectedPair> protectedPairs,
        bool allowBackToBack,
        TimeSpan limit) =>
        BuildPartitions(
            field, minPerGroupByRound, protectedPairs, allowBackToBack, new Stopwatch(), limit,
            minPerGroup => GroupSizes(field.Length, Math.Max(1, field.Length / minPerGroup)));

    public static ImmutableArray<ImmutableArray<Group>> Groups(
        ImmutableArray<CompetitorId> field,
        ImmutableArray<int> minPerGroupByRound,
        ImmutableArray<ProtectedPair> protectedPairs,
        DummySetting setting,
        bool allowBackToBack,
        TimeSpan limit)
    {
        var partitions = setting == DummySetting.Off
            ? Partitions(field, minPerGroupByRound, protectedPairs, allowBackToBack, limit)
            : BuildPartitions(
                field, minPerGroupByRound, protectedPairs, allowBackToBack, new Stopwatch(), limit,
                size => FullGroupsThenShort(field.Length, size));

        var dummyCounts = field.ToDictionary(pilot => pilot, _ => 0);
        return [.. partitions.Select((taskRound, index) => taskRound
            .Select((members, groupIndex) => new Group
            {
                Id = GroupId.New(),
                Ordinal = groupIndex + 1,
                CompetitorRefs = members,
                Dummies = setting != DummySetting.Off && groupIndex == taskRound.Length - 1
                    ? DummiesFor(members, minPerGroupByRound[index], setting, field, dummyCounts)
                    : [],
            })
            .ToImmutableArray())];
    }

    private static ImmutableArray<ImmutableArray<ImmutableArray<CompetitorId>>> BuildPartitions(
        ImmutableArray<CompetitorId> field,
        ImmutableArray<int> minPerGroupByRound,
        ImmutableArray<ProtectedPair> protectedPairs,
        bool allowBackToBack,
        Stopwatch clock,
        TimeSpan limit,
        Func<int, ImmutableArray<int>> sizesFor)
    {
        clock.Start();
        var protectedSet = protectedPairs.Select(pair => PairKey(pair.A, pair.B)).ToHashSet();

        var violationBudget = 0;
        while (true)
        {
            var pairCount = new Dictionary<(CompetitorId, CompetitorId), int>();
            var rounds = ImmutableArray.CreateBuilder<ImmutableArray<ImmutableArray<CompetitorId>>>(minPerGroupByRound.Length);
            var feasible = true;
            ImmutableArray<CompetitorId>? previousLastGroup = null;

            foreach (var minPerGroup in minPerGroupByRound)
            {
                var sizes = sizesFor(minPerGroup);

                ImmutableArray<ImmutableArray<CompetitorId>>? groups = null;
                if (!allowBackToBack && previousLastGroup is { Length: > 0 })
                {
                    var avoid = previousLastGroup.Value.ToImmutableHashSet();
                    groups = BuildOneRound(field, sizes, pairCount, protectedSet, violationBudget, clock, limit, avoid);
                }

                groups ??= BuildOneRound(field, sizes, pairCount, protectedSet, violationBudget, clock, limit);

                if (groups is null)
                {
                    feasible = false;
                    break;
                }

                rounds.Add(groups.Value);
                RecordPairings(groups.Value, pairCount);
                previousLastGroup = groups.Value[^1];
            }

            if (feasible)
            {
                return rounds.MoveToImmutable();
            }

            violationBudget++;
        }
    }

    private static ImmutableArray<int> FullGroupsThenShort(int fieldSize, int size) =>
        [.. Enumerable.Repeat(size, fieldSize / size), .. fieldSize % size == 0 ? [] : new[] { fieldSize % size }];

    private static ImmutableArray<DummySlot> DummiesFor(
        ImmutableArray<CompetitorId> members,
        int size,
        DummySetting setting,
        ImmutableArray<CompetitorId> field,
        Dictionary<CompetitorId, int> dummyCounts)
    {
        var slots = ImmutableArray.CreateBuilder<DummySlot>();
        var flyers = setting == DummySetting.Drawn
            ? field.Where(pilot => !members.Contains(pilot)).OrderBy(pilot => dummyCounts[pilot]).ToList()
            : [];
        foreach (var i in Enumerable.Range(0, Math.Max(0, size - members.Length)))
        {
            CompetitorId? flyer = i < flyers.Count ? flyers[i] : null;
            if (flyer is { } picked)
            {
                dummyCounts[picked]++;
            }

            slots.Add(new DummySlot($"Dummy {(char)('A' + i)}", flyer));
        }

        return slots.ToImmutable();
    }

    private static ImmutableArray<int> GroupSizes(int fieldSize, int groupCount)
    {
        var baseSize = fieldSize / groupCount;
        var remainder = fieldSize % groupCount;

        return [.. Enumerable.Range(0, groupCount).Select(g => g < remainder ? baseSize + 1 : baseSize)];
    }

    private static ImmutableArray<ImmutableArray<CompetitorId>>? BuildOneRound(
        ImmutableArray<CompetitorId> field,
        ImmutableArray<int> sizes,
        Dictionary<(CompetitorId, CompetitorId), int> pairCount,
        HashSet<(CompetitorId, CompetitorId)> protectedPairs,
        int violationBudget,
        Stopwatch clock,
        TimeSpan limit,
        ImmutableHashSet<CompetitorId>? avoidInFirstGroup = null)
    {
        var currentMax = pairCount.Count == 0 ? 0 : pairCount.Values.Max();
        var lowestCeiling = Math.Max(1, currentMax);

        return Enumerable.Range(lowestCeiling, currentMax + 2 - lowestCeiling)
            .Select(ceiling => TryBuildRound(sizes, 0, field, pairCount, ceiling, protectedPairs, violationBudget, clock, limit, avoidInFirstGroup))
            .FirstOrDefault(attempt => attempt is not null);
    }

    private static ImmutableArray<ImmutableArray<CompetitorId>>? TryBuildRound(
        ImmutableArray<int> sizes,
        int groupIndex,
        ImmutableArray<CompetitorId> unplaced,
        Dictionary<(CompetitorId, CompetitorId), int> pairCount,
        int ceiling,
        HashSet<(CompetitorId, CompetitorId)> protectedPairs,
        int remainingBudget,
        Stopwatch clock,
        TimeSpan limit,
        ImmutableHashSet<CompetitorId>? avoidInFirstGroup = null)
    {
        if (groupIndex == sizes.Length)
        {
            return ImmutableArray<ImmutableArray<CompetitorId>>.Empty;
        }

        var forbidden = groupIndex == 0 ? avoidInFirstGroup : null;

        foreach (var (group, rest, violations) in CandidateGroups(
            unplaced, sizes[groupIndex], pairCount, ceiling, protectedPairs, remainingBudget, clock, limit, forbidden))
        {
            var tail = TryBuildRound(
                sizes, groupIndex + 1, rest, pairCount, ceiling, protectedPairs, remainingBudget - violations, clock, limit, avoidInFirstGroup);
            if (tail is not null)
            {
                return tail.Value.Insert(0, group);
            }
        }

        return null;
    }

    private static IEnumerable<(ImmutableArray<CompetitorId> Group, ImmutableArray<CompetitorId> Remaining, int Violations)> CandidateGroups(
        ImmutableArray<CompetitorId> unplaced,
        int size,
        Dictionary<(CompetitorId, CompetitorId), int> pairCount,
        int ceiling,
        HashSet<(CompetitorId, CompetitorId)> protectedPairs,
        int remainingBudget,
        Stopwatch clock,
        TimeSpan limit,
        ImmutableHashSet<CompetitorId>? forbiddenInThisGroup = null)
    {
        var candidates = new List<(ImmutableArray<CompetitorId> Group, int WorstPairing, int Sum, int Violations)>();

        foreach (var combo in Combinations(unplaced, size))
        {
            if (clock.Elapsed > limit)
            {
                throw new TimeoutException();
            }

            if (forbiddenInThisGroup is not null && combo.Any(member => forbiddenInThisGroup.Contains(member)))
            {
                continue;
            }

            var resultants = combo.PairsOf()
                .Select(pair => PairKey(pair.First, pair.Second))
                .Select(key => (Key: key, Resultant: pairCount.GetValueOrDefault(key) + 1))
                .ToList();

            if (resultants.Exists(pair => pair.Resultant > ceiling))
            {
                continue;
            }

            var violations = resultants.Count(pair => protectedPairs.Contains(pair.Key));
            if (violations > remainingBudget)
            {
                continue;
            }

            var worst = resultants.Select(pair => pair.Resultant).DefaultIfEmpty(0).Max();
            var sum = resultants.Sum(pair => pair.Resultant);
            candidates.Add((combo, worst, sum, violations));
        }

        // OrderBy is stable, so ties stay in field order.
        foreach (var (group, _, _, violations) in candidates.OrderBy(c => c.WorstPairing).ThenBy(c => c.Sum))
        {
            var rest = unplaced.Where(c => !group.Contains(c)).ToImmutableArray();
            yield return (group, rest, violations);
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

    private static void RecordPairings(
        ImmutableArray<ImmutableArray<CompetitorId>> groups,
        Dictionary<(CompetitorId, CompetitorId), int> pairCount)
    {
        foreach (var key in groups.SelectMany(group => group.PairsOf()).Select(pair => PairKey(pair.First, pair.Second)))
        {
            pairCount[key] = pairCount.GetValueOrDefault(key) + 1;
        }
    }

    private static (CompetitorId, CompetitorId) PairKey(CompetitorId a, CompetitorId b) =>
        a.Value.CompareTo(b.Value) <= 0 ? (a, b) : (b, a);
}
