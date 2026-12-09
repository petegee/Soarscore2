using System.Collections.Immutable;
using System.Diagnostics;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>
/// A full-size draw finishes in seconds: 65 pilots over 16 rounds at every group size, and a
/// 16-round F3B draw. Each draw also places every pilot once per round in groups of the requested
/// sizes, the check that holds past the search step limit. The class runs apart from the other
/// tests in this project, so their load cannot lengthen a measured draw.
/// </summary>
[Trait("Category", "Timing")]
[Collection(TimingGuards.Name)]
public class PhaseDrawTimingTests
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(10);

    public static TheoryData<int> GroupSizes => [.. Enumerable.Range(2, 9)];

    [Theory]
    [MemberData(nameof(GroupSizes))]
    public void A_65_pilot_16_round_draw_places_everyone_once_per_round_in_under_ten_seconds(int groupSize)
    {
        ImmutableArray<CompetitorId> field = [.. Enumerable.Range(0, 65).Select(_ => CompetitorId.New())];

        var clock = Stopwatch.StartNew();
        var rounds = PhaseDraw.BuildGroups(field, groupSize, 16, allowBackToBack: false);
        clock.Stop();

        rounds.Should().HaveCount(16);
        var groupCount = 65 / groupSize;
        foreach (var round in rounds)
        {
            round.Should().HaveCount(groupCount);
            round.Select(group => group.Length).Should().OnlyContain(length => length >= groupSize);
            round.SelectMany(group => group).Should().BeEquivalentTo(field);
        }

        clock.Elapsed.Should().BeLessThan(Budget);
    }

    [Fact]
    public void A_65_pilot_16_round_draw_in_groups_of_5_reaches_the_step_limit_and_still_finishes()
    {
        ImmutableArray<CompetitorId> field = [.. Enumerable.Range(0, 65).Select(_ => CompetitorId.New())];

        var drawn = PhaseDraw.DrawPartitions(field, [.. Enumerable.Repeat(5, 16)], [], false, DummySetting.Off);

        drawn.ExhaustedRounds.Should().BeGreaterThan(0);
        drawn.Partitions.Should().HaveCount(16);
    }

    [Fact]
    public void A_65_pilot_16_round_F3B_draw_places_every_pilot_in_every_task_round_in_under_ten_seconds()
    {
        var competition = F3BSeedMinimumAndPenaltyTests.CompetitionAdopting(SeedF3B.Definition, 65);
        var pilots = F3BSeedMinimumAndPenaltyTests.EligibleField(competition);

        var clock = Stopwatch.StartNew();
        var drawn = competition.DrawPhase(16, [], F3BSeedMinimumAndPenaltyTests.Now);
        clock.Stop();

        drawn.IsSuccess.Should().BeTrue(drawn.Code);
        var taskRounds = drawn.Value.Rounds.SelectMany(round => round.TaskRounds).ToList();
        taskRounds.Should().HaveCount(48);
        foreach (var taskRound in taskRounds)
        {
            taskRound.Groups.SelectMany(g => g.CompetitorRefs).Should().BeEquivalentTo(pilots);
        }

        clock.Elapsed.Should().BeLessThan(Budget);
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TimingGuards
{
    public const string Name = "Timing";
}
