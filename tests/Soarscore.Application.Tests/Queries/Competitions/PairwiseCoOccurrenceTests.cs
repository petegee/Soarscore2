// Hand-computed counts over 3 rounds x 2 groups of 3. Membership varies each round,
// so this exercises summation across rounds and not just within one.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;
using Xunit;

namespace Soarscore.Application.Tests.Queries.Competitions;

public class PairwiseCoOccurrenceTests
{
    [Fact]
    public void Compute_against_a_hand_built_three_round_fixture_matches_hand_computed_counts()
    {
        var a = CompetitorId.New();
        var b = CompetitorId.New();
        var c = CompetitorId.New();
        var d = CompetitorId.New();
        var e = CompetitorId.New();
        var f = CompetitorId.New();

        // Round1: {A,B,C} {D,E,F}
        // Round2: {A,D,E} {B,C,F}  Round3: {A,F,B} {C,D,E}
        var rounds = ImmutableArray.Create(
            Round(1, Group(1, a, b, c), Group(2, d, e, f)),
            Round(2, Group(1, a, d, e), Group(2, b, c, f)),
            Round(3, Group(1, a, f, b), Group(2, c, d, e)));

        var entries = PairwiseCoOccurrence.ComputeEntries(rounds);

        var byPair = entries.ToDictionary(x => (x.CompetitorA, x.CompetitorB), x => x.Count);

        // AB=2, AC=1, AD=1, AE=1, AF=1, BC=2, BF=2, CD=1, CE=1, CF=1,
        // DE=3, DF=1, EF=1. BD and BE are never co-grouped, so absent.
        Lookup(byPair, a, b).Should().Be(2);
        Lookup(byPair, a, c).Should().Be(1);
        Lookup(byPair, a, d).Should().Be(1);
        Lookup(byPair, a, e).Should().Be(1);
        Lookup(byPair, a, f).Should().Be(1);
        Lookup(byPair, b, c).Should().Be(2);
        Lookup(byPair, b, f).Should().Be(2);
        Lookup(byPair, c, d).Should().Be(1);
        Lookup(byPair, c, e).Should().Be(1);
        Lookup(byPair, c, f).Should().Be(1);
        Lookup(byPair, d, e).Should().Be(3);
        Lookup(byPair, d, f).Should().Be(1);
        Lookup(byPair, e, f).Should().Be(1);

        byPair.Should().NotContainKey(PairKey(b, d));
        byPair.Should().NotContainKey(PairKey(b, e));
        entries.Sum(x => x.Count).Should().Be(18); // 3 rounds x 2 groups x C(3,2) pairs

        entries.Should().BeInAscendingOrder(x => x.CompetitorA.Value).And.OnlyHaveUniqueItems();
        entries.Select(x => (x.CompetitorA.Value, x.CompetitorB.Value)).Should().BeInAscendingOrder();
    }

    [Fact]
    public void Compute_against_a_phase_with_no_rounds_returns_no_entries()
    {
        var entries = PairwiseCoOccurrence.ComputeEntries([]);

        entries.Should().BeEmpty();
    }

    private static int Lookup(Dictionary<(CompetitorId, CompetitorId), int> byPair, CompetitorId x, CompetitorId y) =>
        byPair.GetValueOrDefault(PairKey(x, y));

    private static (CompetitorId, CompetitorId) PairKey(CompetitorId x, CompetitorId y) =>
        x.Value.CompareTo(y.Value) <= 0 ? (x, y) : (y, x);

    private static Group Group(int ordinal, params CompetitorId[] members) =>
        new() { Id = GroupId.New(), Ordinal = ordinal, CompetitorRefs = [.. members] };

    private static Round Round(int ordinal, params Group[] groups) =>
        new()
        {
            Ordinal = ordinal,
            TaskRounds = [new TaskRound { Ordinal = 1, State = TaskRoundState.Drawn, TaskRef = "D", Groups = [.. groups] }],
        };
}
