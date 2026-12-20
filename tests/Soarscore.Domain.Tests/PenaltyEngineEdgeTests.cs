using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Penalty engine edges: what is never flagged, and which effects carry an amount.</summary>
public class PenaltyEngineEdgeTests
{
    private static readonly ImmutableArray<PenaltyDefinition> DisqualifyDefinition =
    [
        new() { InfractionType = "grossMisconduct", Effects = [new(PenaltyEffect.Disqualify)] },
    ];

    private static TaskResult ResultOf(TaskResultState state, decimal raw) =>
        new(state, new SelectedFlights([], new Dictionary<int, decimal?>()), RawScore: raw);

    [Fact]
    public void A_task_round_with_no_result_is_neither_changed_nor_disqualified_by_a_recorded_disqualification()
    {
        var noResult = ResultOf(TaskResultState.NoResult, 0m);

        var applied = PenaltyEngine.ApplyRawPenalties(
            noResult, [new RecordedPenalty("grossMisconduct", null, 1)], DisqualifyDefinition);

        applied.Result.Should().Be(noResult);
        applied.Disqualified.Should().BeFalse();
    }

    [Fact]
    public void A_penalty_the_class_does_not_declare_changes_nothing_and_disqualifies_nobody()
    {
        var valid = ResultOf(TaskResultState.Valid, 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(
            valid, [new RecordedPenalty("undeclaredInfraction", null, 1)], DisqualifyDefinition);

        applied.Result.Should().Be(valid);
        applied.Disqualified.Should().BeFalse();
    }

    [Fact]
    public void A_disqualify_effect_with_an_amount_deducts_nothing_and_a_deduction_without_one_deducts_nothing()
    {
        ImmutableArray<PenaltyDefinition> definitions =
        [
            new() { InfractionType = "dq", Effects = [new(PenaltyEffect.Disqualify, 50m)] },
            new() { InfractionType = "noAmount", Effects = [new(PenaltyEffect.DeductPoints)] },
        ];
        ImmutableArray<RecordedPenalty> recorded =
        [
            new("dq", null, 1),
            new("noAmount", 2, 1),
        ];

        var aggregate = PenaltyEngine.ApplyAggregatePenalties(1000m, recorded, definitions);
        var raw = PenaltyEngine.ApplyRawPenalties(ResultOf(TaskResultState.Valid, 500m), recorded, definitions);

        aggregate.Deduction.Should().Be(0m);
        aggregate.Disqualified.Should().BeTrue();
        raw.Result.RawScore.Should().Be(500m);
        raw.Disqualified.Should().BeTrue();
    }
}
