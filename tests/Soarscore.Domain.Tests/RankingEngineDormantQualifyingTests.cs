using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>A qualifying position separates pilots only when both have one, and the lower place wins,
/// whether the rung runs before a halt or dormant behind a recorded tie-break outcome.</summary>
public class RankingEngineDormantQualifyingTests
{
    private static FinalCompetitorScore Tied(string @ref) => new(@ref, 1000m, 1000m, 0m, false);

    private static ImmutableDictionary<string, int> Positions(params (string Ref, int Place)[] places) =>
        places.ToImmutableDictionary(p => p.Ref, p => p.Place);

    private static TieBreakContext Dormant(ImmutableDictionary<string, int> positions, params string[] recordedTied) =>
        new(
            [new ClassificationRounds(), new QualifyingPosition { SourcePhaseOrdinal = 0 }],
            positions,
            [new ResolvedTieBreakOutcome(new ClassificationRounds(), recordedTied.ToImmutableDictionary(r => r, _ => 1))]);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_recorded_tie_is_split_by_the_dormant_qualifying_position_whichever_order_they_arrive(bool reversed)
    {
        ImmutableArray<FinalCompetitorScore> scores = reversed ? [Tied("B"), Tied("A")] : [Tied("A"), Tied("B")];

        var result = RankingEngine.Rank(scores, null, null, Dormant(Positions(("A", 2), ("B", 1)), "A", "B"));

        result.Placings["B"].Should().Be(1);
        result.Placings["A"].Should().Be(2);
    }

    [Fact]
    public void A_recorded_tie_stays_shared_when_only_one_pilot_has_a_dormant_qualifying_position()
    {
        ImmutableArray<FinalCompetitorScore> scores = [Tied("A"), Tied("B")];

        var result = RankingEngine.Rank(scores, null, null, Dormant(Positions(("A", 5)), "A", "B"));

        result.Placings["A"].Should().Be(1);
        result.Placings["B"].Should().Be(1);
    }

    [Fact]
    public void A_qualifying_position_rung_before_the_halt_leaves_a_pilot_without_one_tied()
    {
        ImmutableArray<FinalCompetitorScore> scores = [Tied("A"), Tied("B")];
        var context = new TieBreakContext([new QualifyingPosition { SourcePhaseOrdinal = 0 }], Positions(("A", 5)));

        var result = RankingEngine.Rank(scores, null, null, context);

        result.Placings["A"].Should().Be(1);
        result.Placings["B"].Should().Be(1);
    }
}
