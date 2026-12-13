using System.Collections.Immutable;

namespace Soarscore.Domain.Competitions;

public static class PhaseDraw
{
    /// <summary>The fewest groups meeting <paramref name="minPerGroup"/>, as full as possible (F3K.9.1 / 5.5.11.8),
    /// minimising repeat pairings round by round within a step budget. Deterministic.</summary>
    public static ImmutableArray<ImmutableArray<ImmutableArray<CompetitorId>>> BuildGroups(
        ImmutableArray<CompetitorId> field, int minPerGroup, int roundCount, bool allowBackToBack = true) =>
        BuildGroups(field, [.. Enumerable.Repeat(minPerGroup, roundCount)], allowBackToBack);

    /// <summary>One minimum per task-round (round-major), so group shape may vary; each partition
    /// avoids every earlier co-grouping.</summary>
    public static ImmutableArray<ImmutableArray<ImmutableArray<CompetitorId>>> BuildGroups(
        ImmutableArray<CompetitorId> field, ImmutableArray<int> minPerGroupByRound, bool allowBackToBack = true) =>
        BuildGroups(field, minPerGroupByRound, [], allowBackToBack);

    /// <summary>Also keeps <paramref name="protectedPairs"/> apart where feasible, never failing.
    /// Priority: protection, then no back-to-back (unless <paramref name="allowBackToBack"/>), then repeats.</summary>
    public static ImmutableArray<ImmutableArray<ImmutableArray<CompetitorId>>> BuildGroups(
        ImmutableArray<CompetitorId> field,
        ImmutableArray<int> minPerGroupByRound,
        ImmutableArray<ProtectedPair> protectedPairs,
        bool allowBackToBack = true) =>
        DrawPartitions(field, minPerGroupByRound, protectedPairs, allowBackToBack, DummySetting.Off).Partitions;

    /// <summary>Full groups of the requested size plus one short group padded with dummies
    /// (<paramref name="setting"/>); each dummy goes to the outside pilot with fewest so far.</summary>
    public static ImmutableArray<ImmutableArray<Group>> BuildGroups(
        ImmutableArray<CompetitorId> field,
        ImmutableArray<int> minPerGroupByRound,
        ImmutableArray<ProtectedPair> protectedPairs,
        DummySetting setting,
        bool allowBackToBack = true)
    {
        var partitions = DrawPartitions(field, minPerGroupByRound, protectedPairs, allowBackToBack, setting).Partitions;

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

    /// <summary>Per task-round, the dummy slots that found no flyer; zero for any setting but Drawn.</summary>
    public static ImmutableArray<int> OpenDrawnSlots(DummySetting setting, ImmutableArray<ImmutableArray<Group>> taskRounds) =>
        [.. taskRounds.Select(taskRound => setting == DummySetting.Drawn
            ? taskRound.Sum(g => g.Dummies.Count(d => d.Flyer is null))
            : 0)];

    /// <summary>
    /// The partitions plus how many rounds reached the search step limit and were finished
    /// greedily rather than by a completed search.
    /// </summary>
    internal static (ImmutableArray<ImmutableArray<ImmutableArray<CompetitorId>>> Partitions, int ExhaustedRounds) DrawPartitions(
        ImmutableArray<CompetitorId> field,
        ImmutableArray<int> minPerGroupByRound,
        ImmutableArray<ProtectedPair> protectedPairs,
        bool allowBackToBack,
        DummySetting setting)
    {
        var position = field.Index().GroupBy(entry => entry.Item).ToDictionary(group => group.Key, group => group.First().Index);
        var search = new RoundSearch(
            field.Length,
            protectedPairs
                .Where(pair => position.ContainsKey(pair.A) && position.ContainsKey(pair.B))
                .Select(pair => (position[pair.A], position[pair.B])));

        var violationBudget = 0;
        while (true)
        {
            search.StartPhase();
            var rounds = new List<int[][]>(minPerGroupByRound.Length);
            int[]? previousLastGroup = null;

            foreach (var minPerGroup in minPerGroupByRound)
            {
                var sizes = setting == DummySetting.Off
                    ? GroupSizes(field.Length, Math.Max(1, field.Length / minPerGroup))
                    : FullGroupsThenShort(field.Length, minPerGroup);

                var avoid = allowBackToBack ? null : previousLastGroup;
                var groups = BuildRound(search, sizes, violationBudget, avoid);

                if (groups is null)
                {
                    break;
                }

                rounds.Add(groups);
                search.Record(groups);
                previousLastGroup = groups[^1];
            }

            if (rounds.Count == minPerGroupByRound.Length)
            {
                return (
                    [.. rounds.Select(round => ImmutableArray.CreateRange(
                        round.Select(group => ImmutableArray.CreateRange(group.Select(pilot => field[pilot])))))],
                    search.ExhaustedRounds);
            }

            violationBudget++;
        }
    }

    private static int[][]? BuildRound(RoundSearch search, ImmutableArray<int> sizes, int violationBudget, int[]? avoid) =>
        (avoid is { Length: > 0 } ? search.BuildRound(sizes, violationBudget, avoid) : null)
        ?? search.BuildRound(sizes, violationBudget, null);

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

    /// <summary>Sizes summing to <paramref name="fieldSize"/>, the remainder spread over the
    /// first groups. No rule asks for equal groups.</summary>
    private static ImmutableArray<int> GroupSizes(int fieldSize, int groupCount)
    {
        var baseSize = fieldSize / groupCount;
        var remainder = fieldSize % groupCount;

        return [.. Enumerable.Range(0, groupCount).Select(g => g < remainder ? baseSize + 1 : baseSize)];
    }
}
