using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Xunit;

namespace Soarscore.Domain.Tests;

public class PhaseDrawProtectedPairTests
{
    [Fact]
    public void A_protected_pair_naming_a_competitor_outside_the_field_is_ignored()
    {
        ImmutableArray<CompetitorId> field = [.. Enumerable.Range(0, 4).Select(_ => CompetitorId.New())];
        ImmutableArray<ProtectedPair> pairs = [new(field[0], CompetitorId.New())];

        var drawn = PhaseDraw.DrawPartitions(field, [2, 2], pairs, false, DummySetting.Off);

        drawn.Partitions.Should().HaveCount(2);
        drawn.Partitions.Select(round => round.SelectMany(group => group))
            .Should().AllSatisfy(round => round.Should().BeEquivalentTo(field));
    }

    [Fact]
    public void A_repeated_competitor_carries_a_protected_pair_at_its_first_position()
    {
        var repeated = CompetitorId.New();
        var partner = CompetitorId.New();
        var other = CompetitorId.New();
        ImmutableArray<CompetitorId> field = [repeated, repeated, partner, other];

        var drawn = PhaseDraw.DrawPartitions(field, [2, 2], [new ProtectedPair(repeated, partner)], true, DummySetting.Off);

        // The first copy is kept from the partner, so only the second copy is grouped with the partner.
        drawn.Partitions[1][0].Should().Equal(repeated, other);
        drawn.Partitions[1][1].Should().Equal(repeated, partner);
    }

    [Fact]
    public void Open_drawn_slots_add_up_every_group_of_a_task_round_that_holds_open_dummies()
    {
        var flyer = CompetitorId.New();
        var round = Round(
            Group(1, new DummySlot("Dummy A"), new DummySlot("Dummy B"), new DummySlot("Dummy C", flyer)),
            Group(2, new DummySlot("Dummy D"), new DummySlot("Dummy E")));

        PhaseDraw.OpenDrawnSlots(DummySetting.Drawn, [round]).Should().Equal(4);
        PhaseDraw.OpenDrawnSlots(DummySetting.Off, [round]).Should().Equal(0);
    }

    private static ImmutableArray<Group> Round(params Group[] groups) => [.. groups];

    private static Group Group(int ordinal, params DummySlot[] dummies) => new()
    {
        Id = GroupId.New(),
        Ordinal = ordinal,
        CompetitorRefs = [],
        Dummies = [.. dummies],
    };
}
