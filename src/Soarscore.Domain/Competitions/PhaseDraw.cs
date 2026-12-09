using System.Collections.Immutable;

namespace Soarscore.Domain.Competitions;

public static class PhaseDraw
{
    /// <summary>
    /// For each of <paramref name="roundCount"/> rounds, a partition of <paramref name="field"/>
    /// into the fewest groups that meet <paramref name="minPerGroup"/> (F3K.9.1 / 5.5.11.8: the
    /// fewest groups, each as full as possible). Membership is chosen round by round, minimising
    /// repeat pairings within a fixed step budget (past it a round is filled greedily and may repeat
    /// sooner); the result is not a joint optimum across rounds. The same inputs give the same draw.
    /// </summary>
    public static ImmutableArray<ImmutableArray<ImmutableArray<CompetitorId>>> BuildGroups(
        ImmutableArray<CompetitorId> field, int minPerGroup, int roundCount, bool allowBackToBack = true) =>
        BuildGroups(field, [.. Enumerable.Repeat(minPerGroup, roundCount)], allowBackToBack);

    /// <summary>
    /// One <paramref name="minPerGroupByRound"/> entry per round, so its length is the round
    /// count and group shape may change between rounds. A multi-task round passes one entry per
    /// task-round, round-major then task order; each gets its own partition and later ones
    /// avoid every earlier co-grouping, including those of the same round.
    /// </summary>
    public static ImmutableArray<ImmutableArray<ImmutableArray<CompetitorId>>> BuildGroups(
        ImmutableArray<CompetitorId> field, ImmutableArray<int> minPerGroupByRound, bool allowBackToBack = true) =>
        BuildGroups(field, minPerGroupByRound, [], allowBackToBack);

    /// <summary>
    /// The two-input overload plus <paramref name="protectedPairs"/>, pairs the draw tries to keep
    /// apart. The draw knows nothing of protection groups or teams, only this flat pair set.
    /// <para>
    /// Each round allows at most v protected pairs together, where v is the smallest budget (0, 1,
    /// 2, ...) for which every round has a partition; infeasible protection returns the
    /// least-violating draw rather than failing. Among partitions with the same violation count
    /// the repeat objective decides. A protected pair can share a group once per round, so v never
    /// needs to exceed the pair count.
    /// </para>
    /// <para>
    /// With <paramref name="allowBackToBack"/> false, a round tries first to keep the previous
    /// task-round's last group out of its first group (group position is flying order). When none
    /// exists at the current protection budget and repeat ceiling, the round takes the best
    /// partition without that constraint. Priority: protection, then boundary, then repeats.
    /// </para>
    /// <para>
    /// A round's search for a partition under its repeat ceiling is capped at a fixed number of
    /// steps; past that the round fills its groups greedily at the top ceiling, which constrains
    /// no repeats, so a draw is never held up proving that no repeat-free partition exists.
    /// </para>
    /// </summary>
    public static ImmutableArray<ImmutableArray<ImmutableArray<CompetitorId>>> BuildGroups(
        ImmutableArray<CompetitorId> field,
        ImmutableArray<int> minPerGroupByRound,
        ImmutableArray<ProtectedPair> protectedPairs,
        bool allowBackToBack = true) =>
        DrawPartitions(field, minPerGroupByRound, protectedPairs, allowBackToBack, DummySetting.Off).Partitions;

    /// <summary>
    /// The protected-pair overload plus <paramref name="setting"/>: full groups of the requested
    /// size, then one short group made up with dummy slots up to that size. A drawn dummy's pilot
    /// is the one with the fewest dummies in earlier task-rounds, not in the group, ties by field
    /// order. Groups carry fresh ids and ordinals.
    /// </summary>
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

    /// <summary>
    /// <paramref name="groupCount"/> sizes summing to <paramref name="fieldSize"/>: the quotient,
    /// with the remainder spread one per group over the first groups. No rule asks for exactly
    /// equal groups, only fewer, fuller ones.
    /// </summary>
    private static ImmutableArray<int> GroupSizes(int fieldSize, int groupCount)
    {
        var baseSize = fieldSize / groupCount;
        var remainder = fieldSize % groupCount;

        return [.. Enumerable.Range(0, groupCount).Select(g => g < remainder ? baseSize + 1 : baseSize)];
    }
}
