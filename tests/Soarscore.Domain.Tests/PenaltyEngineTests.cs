using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Black-box tests for PenaltyEngine: raw-score and aggregate penalties,
/// exclusion-group suppression, accrual and single-pass semantics.</summary>
public class PenaltyEngineTests
{
    // ------------------------------------------------------ ZeroFlight

    [Fact]
    public void ZeroFlight_penalty_zeroes_result()
    {
        var penalties = new[] { new RecordedPenalty("motorRestart", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition { InfractionType = "motorRestart",
                Effects = [new PenaltyEffectSpec(PenaltyEffect.ZeroFlight)] },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions).Result;

        applied.State.Should().Be(TaskResultState.NoResult);
        applied.RawScore.Should().Be(0m);
        applied.Selection.Should().BeNull();
    }

    // ------------------------------------------------------ No raw penalties

    [Fact]
    public void No_raw_penalties_returns_result_unchanged()
    {
        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(
            result, [],
            []).Result;

        applied.State.Should().Be(TaskResultState.Valid);
        applied.RawScore.Should().Be(500m);
    }

    // ------------------------------------------------------ DeductPoints

    [Fact]
    public void DeductPoints_reduces_aggregate_score()
    {
        var penalties = new[] { new RecordedPenalty("safetyViolation", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition { InfractionType = "safetyViolation",
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 300)] },
        }.ToImmutableArray();

        var result = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, definitions);

        result.Deduction.Should().Be(300m);
        result.Disqualified.Should().BeFalse();
    }

    // ------------------------------------------------------ Disqualify

    [Fact]
    public void Disqualify_effect_flags_competitor()
    {
        var penalties = new[] { new RecordedPenalty("grossMisconduct", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition { InfractionType = "grossMisconduct",
                Effects = [new PenaltyEffectSpec(PenaltyEffect.Disqualify)] },
        }.ToImmutableArray();

        var result = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, definitions);

        result.Disqualified.Should().BeTrue();
        result.Deduction.Should().Be(0m);
    }

    // ------------------------------------------------------ PerOccurrence accrual

    [Fact]
    public void PerOccurrence_multiplies_by_occurrence_count()
    {
        var penalties = new[] { new RecordedPenalty("crossing", null, 2) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "crossing",
                Accrual = PenaltyAccrual.PerOccurrence,
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)],
            },
        }.ToImmutableArray();

        var result = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, definitions);

        result.Deduction.Should().Be(200m); // 2 × 100
    }

    // ------------------------------------------------------ Exclusion group suppression

    [Fact]
    public void Exclusion_group_only_largest_survives()
    {
        // safetyGroup: contact(100) and personContact(300) → only 300 applied
        var penalties = new[]
        {
            new RecordedPenalty("objectContact", null, 1),
            new RecordedPenalty("personContact", null, 1),
        }.ToImmutableArray();

        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "objectContact",
                ExclusionGroups = ["safetyGroup"],
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)],
            },
            new PenaltyDefinition
            {
                InfractionType = "personContact",
                ExclusionGroups = ["safetyGroup"],
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 300)],
            },
        }.ToImmutableArray();

        var result = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, definitions);

        result.Deduction.Should().Be(300m);
    }

    // ------------------------------------------------------ Single-pass suppression

    [Fact]
    public void Single_pass_suppression_is_order_independent()
    {
        // A in [X], B in [X, Y], C in [Y]; 500, 300, 400.
        // A suppresses B in X, so C wins Y; survivors A + C = 900.
        var penalties = new[]
        {
            new RecordedPenalty("a", null, 1),
            new RecordedPenalty("b", null, 1),
            new RecordedPenalty("c", null, 1),
        }.ToImmutableArray();

        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "a",
                ExclusionGroups = ["X"],
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 500)],
            },
            new PenaltyDefinition
            {
                InfractionType = "b",
                ExclusionGroups = ["X", "Y"],
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 300)],
            },
            new PenaltyDefinition
            {
                InfractionType = "c",
                ExclusionGroups = ["Y"],
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 400)],
            },
        }.ToImmutableArray();

        var result = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, definitions);

        // A=500 (survives), C=400 (survives, B suppressed in Y), B=300 (suppressed)
        result.Deduction.Should().Be(900m);
    }

    // ------------------------------------------------------ Both effects in one penalty

    [Fact]
    public void Penalty_with_both_raw_and_aggregate_effects_applies_both()
    {
        // F3B.2.2 p: nonConformingWinch → ZeroFlight AND DeductPoints 1000
        var penalties = new[] { new RecordedPenalty("nonConformingWinch", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "nonConformingWinch",
                Effects =
                [
                    new PenaltyEffectSpec(PenaltyEffect.ZeroFlight),
                    new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 1000),
                ],
            },
        }.ToImmutableArray();

        // Raw stage
        var taskResult = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var raw = PenaltyEngine.ApplyRawPenalties(taskResult, penalties, definitions).Result;
        raw.State.Should().Be(TaskResultState.NoResult);
        raw.RawScore.Should().Be(0m);

        // Aggregate stage
        var agg = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, definitions);
        agg.Deduction.Should().Be(1000m);
        agg.Disqualified.Should().BeFalse();
    }

    // ------------------------------------------------------ Untracked penalty

    [Fact]
    public void Penalty_not_in_definitions_is_ignored()
    {
        var penalties = new[] { new RecordedPenalty("unknown", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition { InfractionType = "known",
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)] },
        }.ToImmutableArray();

        var result = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, definitions);

        result.Deduction.Should().Be(0m);
        result.Disqualified.Should().BeFalse();
    }

    // --------------------- Entry-scoped DeductPoints at the raw stage
    // Same accrual and exclusion-group semantics as the aggregate stage.

    [Fact]
    public void DeductPoints_at_raw_stage_accrues_per_occurrence_per_record()
    {
        // Two records of one type, count 2 each, accrue through one definition: 400.
        var penalties = new[]
        {
            new RecordedPenalty("lateLanding", null, 2),
            new RecordedPenalty("lateLanding", null, 2),
        }.ToImmutableArray();

        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "lateLanding",
                Accrual = PenaltyAccrual.PerOccurrence,
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)],
            },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions).Result;

        applied.State.Should().Be(TaskResultState.Valid);
        applied.RawScore.Should().Be(100m); // 500 − 400
    }

    [Fact]
    public void OncePerAttempt_at_raw_stage_ignores_occurrence_count()
    {
        var penalties = new[] { new RecordedPenalty("x", null, 3) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "x",
                Accrual = PenaltyAccrual.OncePerAttempt,
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 50)],
            },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions).Result;

        applied.State.Should().Be(TaskResultState.Valid);
        applied.RawScore.Should().Be(450m); // exactly 50, regardless of count 3
    }

    [Fact]
    public void Exclusion_group_only_largest_survives_at_raw_stage()
    {
        // Same shape as the aggregate test above: safetyGroup holds
        // objectContact(100) and personContact(300); only 300 is subtracted.
        var penalties = new[]
        {
            new RecordedPenalty("objectContact", null, 1),
            new RecordedPenalty("personContact", null, 1),
        }.ToImmutableArray();

        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "objectContact",
                ExclusionGroups = ["safetyGroup"],
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)],
            },
            new PenaltyDefinition
            {
                InfractionType = "personContact",
                ExclusionGroups = ["safetyGroup"],
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 300)],
            },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions).Result;

        applied.State.Should().Be(TaskResultState.Valid);
        applied.RawScore.Should().Be(200m); // 500 − 300
    }

    [Fact]
    public void Zeroing_effect_wins_over_deduction_in_one_definition_at_raw_stage()
    {
        // D3: zero-dominance early-out beats any accrued deduction.
        var penalties = new[] { new RecordedPenalty("grossMisconduct", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "grossMisconduct",
                Effects =
                [
                    new PenaltyEffectSpec(PenaltyEffect.ZeroFlight),
                    new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 1000),
                ],
            },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions).Result;

        applied.State.Should().Be(TaskResultState.NoResult);
        applied.RawScore.Should().Be(0m);
        applied.Selection.Should().BeNull();
    }

    [Fact]
    public void Deduction_pushing_raw_negative_floors_at_zero()
    {
        // D4: a deducted HigherIsBetter raw never goes below zero (FAI General
        // §6 / C.19 analogue) — state stays Valid, Selection untouched.
        var penalties = new[] { new RecordedPenalty("crossing", null, 2) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "crossing",
                Accrual = PenaltyAccrual.PerOccurrence,
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 300)],
            },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions).Result;

        applied.State.Should().Be(TaskResultState.Valid);
        applied.RawScore.Should().Be(0m); // max(0, 500 − 600)
        applied.Selection.Should().NotBeNull();
    }

    [Fact]
    public void Pure_deduct_penalty_keeps_state_valid_and_selection_intact()
    {
        var penalties = new[] { new RecordedPenalty("lateLanding", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "lateLanding",
                Accrual = PenaltyAccrual.PerOccurrence,
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)],
            },
        }.ToImmutableArray();

        var selection = new SelectedFlights([],
            new Dictionary<int, decimal?>());
        var result = new TaskResult(TaskResultState.Valid, selection, RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions).Result;

        applied.State.Should().Be(TaskResultState.Valid);
        applied.RawScore.Should().Be(400m);
        applied.Selection.Should().NotBeNull();
    }

    [Fact]
    public void NoResult_input_stays_untouched_even_with_matching_penalties()
    {
        // Penalties have nothing to act on when the input carries no result.
        var penalties = new[] { new RecordedPenalty("lateLanding", null, 2) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "lateLanding",
                Accrual = PenaltyAccrual.PerOccurrence,
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)],
            },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.NoResult,
            Selection: null,
            RawScore: 777m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions).Result;

        applied.State.Should().Be(TaskResultState.NoResult);
        applied.RawScore.Should().Be(777m); // returned unchanged, not floored
        applied.Selection.Should().BeNull();
    }

    // --------------------- Disqualify at the raw stage
    // Definitions are ungrouped: only all-DeductPoints definitions may join an exclusion group.

    [Fact]
    public void Pure_disqualify_at_raw_stage_flags_without_touching_the_score()
    {
        // The flag is flag-only: state stays Valid and RawScore is untouched.
        var penalties = new[] { new RecordedPenalty("grossMisconduct", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition { InfractionType = "grossMisconduct",
                Effects = [new PenaltyEffectSpec(PenaltyEffect.Disqualify)] },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions);

        applied.Disqualified.Should().BeTrue();
        applied.Result.State.Should().Be(TaskResultState.Valid);
        applied.Result.RawScore.Should().Be(500m);
        applied.Result.Selection.Should().NotBeNull();
    }

    [Fact]
    public void DeductPoints_and_Disqualify_in_one_definition_reduces_and_flags()
    {
        // The deduction subtracts pre-normalisation and the flag is carried out of the same call.
        var penalties = new[] { new RecordedPenalty("unsafeLaunch", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition { InfractionType = "unsafeLaunch",
                Effects =
                [
                    new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 200),
                    new PenaltyEffectSpec(PenaltyEffect.Disqualify),
                ] },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions);

        applied.Disqualified.Should().BeTrue();
        applied.Result.State.Should().Be(TaskResultState.Valid);
        applied.Result.RawScore.Should().Be(300m); // 500 − 200, flag on top
        applied.Result.Selection.Should().NotBeNull();
    }

    [Fact]
    public void Zero_effect_and_Disqualify_in_one_definition_zeroes_and_flags()
    {
        // Disqualify accrues before the Zero* scan, so the early-out yields NoResult and the flag.
        var penalties = new[] { new RecordedPenalty("grossMisconduct", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition { InfractionType = "grossMisconduct",
                Effects =
                [
                    new PenaltyEffectSpec(PenaltyEffect.ZeroFlight),
                    new PenaltyEffectSpec(PenaltyEffect.Disqualify),
                ] },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions);

        applied.Disqualified.Should().BeTrue();
        applied.Result.State.Should().Be(TaskResultState.NoResult);
        applied.Result.RawScore.Should().Be(0m);
        applied.Result.Selection.Should().BeNull();
    }

    // ================== Cross-group dominance boundary (CD-1..CD-5) ==========
    // A definition survives only if it wins every exclusion group it belongs to.

    private static PenaltyDefinition BoundaryDef(
        string infractionType, decimal points, params string[] exclusionGroups) => new()
        {
            InfractionType = infractionType,
            Accrual = PenaltyAccrual.PerOccurrence,
            ExclusionGroups = [.. exclusionGroups],
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points)],
        };

    private static TaskResult ValidRaw(decimal rawScore) => new(
        TaskResultState.Valid,
        new SelectedFlights([], new Dictionary<int, decimal?>()),
        RawScore: rawScore);

    // CD-1: x, y (100) in groups A and B, z (500) in B. z beats both in B,
    // so A deducts 0 and the total is 500, not 700.
    private static readonly ImmutableArray<PenaltyDefinition> StrictlyDominatedDefinitions =
    [
        BoundaryDef("xDominated", 100m, "groupA", "groupB"),
        BoundaryDef("yDominated", 100m, "groupA", "groupB"),
        BoundaryDef("zWinner", 500m, "groupB"),
    ];

    private static readonly ImmutableArray<RecordedPenalty> StrictlyDominatedPenalties =
    [
        new("xDominated", null, 1),
        new("yDominated", null, 1),
        new("zWinner", null, 1),
    ];

    // CD-2: tieWinner (100 x 3) and tieLoser (300) tie; declaration order picks tieWinner, so
    // tieLoser's overlapGroup deducts 0. Total 300, not 600.
    private static readonly ImmutableArray<PenaltyDefinition> TieInducedDefinitions =
    [
        BoundaryDef("tieWinner", 100m, "tieGroup"),
        BoundaryDef("tieLoser", 300m, "tieGroup", "overlapGroup"),
    ];

    private static readonly ImmutableArray<RecordedPenalty> TieInducedPenalties =
    [
        new("tieWinner", null, 3),
        new("tieLoser", null, 1),
    ];

    // CD-3(c)/CD-5: early wins the 300 tie; late loses overlapPair to big (400): total 700.
    // Breaking ties the other way would give 400, so this pins the direction.
    private static readonly ImmutableArray<PenaltyDefinition> TieBreakDirectionDefinitions =
    [
        BoundaryDef("early", 300m, "tieGroup"),
        BoundaryDef("late", 300m, "tieGroup", "overlapPair"),
        BoundaryDef("big", 400m, "overlapPair"),
    ];

    private static readonly ImmutableArray<RecordedPenalty> TieBreakDirectionPenalties =
    [
        new("early", null, 1),
        new("late", null, 1),
        new("big", null, 1),
    ];

    private static List<ImmutableArray<RecordedPenalty>> Permutations(RecordedPenalty[] items)
    {
        var results = new List<ImmutableArray<RecordedPenalty>>();
        Permute(items, 0, results);
        return results;
    }

    private static void Permute(RecordedPenalty[] items, int index, List<ImmutableArray<RecordedPenalty>> results)
    {
        if (index == items.Length)
        {
            results.Add([.. items]);
            return;
        }
        foreach (var i in Enumerable.Range(index, items.Length - index))
        {
            (items[index], items[i]) = (items[i], items[index]);
            Permute(items, index + 1, results);
            (items[index], items[i]) = (items[i], items[index]);
        }
    }

    [Fact]
    public void Strictly_dominated_definition_is_suppressed_from_all_groups_leaving_its_other_group_at_zero()
    {
        // CD-1, F3K.4.3 "only the highest applies": x and y lose groupB to z,
        // so groupA deducts 0. Total 500.
        PenaltyEngine.ApplyAggregatePenalties(
                1000m, StrictlyDominatedPenalties, StrictlyDominatedDefinitions)
            .Deduction.Should().Be(500m);
    }

    [Fact]
    public void Tie_induced_group_hole_deducts_zero_despite_its_largest_contribution()
    {
        // CD-2: tieLoser loses the tieGroup tie, so it is suppressed from both groups
        // and overlapGroup deducts 0. Total 300, not 600.
        PenaltyEngine.ApplyAggregatePenalties(
                1000m, TieInducedPenalties, TieInducedDefinitions)
            .Deduction.Should().Be(300m);
    }

    [Fact]
    public void Conjunctive_rule_member_must_win_every_group_or_is_suppressed_everywhere()
    {
        // CD-3(a): winning one group but losing another suppresses a member from both (F3K.4.3).
        PenaltyEngine.ApplyAggregatePenalties(
                1000m,
                [
                    new RecordedPenalty("solo", null, 1),
                    new RecordedPenalty("outranker", null, 1),
                ],
                [
                    BoundaryDef("solo", 100m, "soloGroup", "pairGroup"),
                    BoundaryDef("outranker", 500m, "pairGroup"),
                ])
            .Deduction.Should().Be(500m);

        // CD-3, direction (b): a member that wins EVERY group it belongs to is
        // charged once — never once per group.
        PenaltyEngine.ApplyAggregatePenalties(
                1000m,
                [new RecordedPenalty("overlapWinner", null, 1)],
                [BoundaryDef("overlapWinner", 300m, "firstGroup", "secondGroup")])
            .Deduction.Should().Be(300m);

        // CD-3(c): ties go to the earlier declaration: early wins tieGroup and late loses
        // overlapPair, total 700. The other direction would give 400.
        PenaltyEngine.ApplyAggregatePenalties(
                1000m, TieBreakDirectionPenalties, TieBreakDirectionDefinitions)
            .Deduction.Should().Be(700m);
    }

    [Fact]
    public void Raw_and_aggregate_stages_agree_on_the_boundary_cases()
    {
        // CD-4: both stages share Accrue and ResolveExclusion, so their deductions are equal.
        foreach (var (penalties, definitions) in new[]
                 {
                     (StrictlyDominatedPenalties, StrictlyDominatedDefinitions),
                     (TieInducedPenalties, TieInducedDefinitions),
                     (TieBreakDirectionPenalties, TieBreakDirectionDefinitions),
                 })
        {
            var expected = PenaltyEngine.ApplyAggregatePenalties(
                2000m, penalties, definitions).Deduction;

            var raw = PenaltyEngine.ApplyRawPenalties(
                ValidRaw(2000m), penalties, definitions).Result;

            raw.State.Should().Be(TaskResultState.Valid);
            raw.RawScore.Should().Be(2000m - expected);
        }
    }

    [Fact]
    public void Boundary_case_deduction_is_invariant_under_recording_order()
    {
        // CD-5: the deduction does not depend on recording order.
        foreach (var (penalties, definitions, expected) in new[]
                 {
                     (StrictlyDominatedPenalties, StrictlyDominatedDefinitions, 500m),
                     (TieInducedPenalties, TieInducedDefinitions, 300m),
                     (TieBreakDirectionPenalties, TieBreakDirectionDefinitions, 700m),
                 })
        {
            foreach (var permuted in Permutations([.. penalties]))
            {
                PenaltyEngine.ApplyAggregatePenalties(1000m, permuted, definitions)
                    .Deduction.Should().Be(expected);
                PenaltyEngine.ApplyRawPenalties(ValidRaw(1000m), permuted, definitions)
                    .Result.RawScore.Should().Be(1000m - expected);
            }
        }
    }

    // --------------------- F3F.1.10 cap (MaxDeduction)
    // F3F.1.10: 100 per crossing, 1000 for person contact, at most 1000 deducted; capped per flight attempt.

    private static ImmutableArray<PenaltyDefinition> F3FShapedSafety() =>
    [
        new()
        {
            InfractionType = "safetyPlaneCrossing",
            ExclusionGroups = ["safetyMax"],
            Accrual = PenaltyAccrual.PerOccurrence,
            MaxDeduction = 1000m,                                       // F3F.1.10 "only 1000 points will be deducted"
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100m)],
        },
        new()
        {
            InfractionType = "safetyAreaObjectContact",
            ExclusionGroups = ["contact"],
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100m)],
        },
        new()
        {
            InfractionType = "safetyAreaPersonContact",
            ExclusionGroups = ["contact", "safetyMax"],
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 1000m)],
        },
    ];

    private static ImmutableArray<RecordedPenalty> Crossings(int count, int? flightSequence) =>
        [.. Enumerable.Range(0, count).Select(_ => new RecordedPenalty("safetyPlaneCrossing", flightSequence, 1))];

    [Fact]
    public void F3F_1_10_11_crossings_plus_person_contact_deduct_1000_not_1100()
    {
        // 11 crossings accrue 1100, capped to 1000; person contact ties at the cap
        // and loses to the first-declared crossing: exactly 1000.
        var penalties = Crossings(11, null).Add(new RecordedPenalty("safetyAreaPersonContact", null, 1));

        var result = PenaltyEngine.ApplyAggregatePenalties(2000m, penalties, F3FShapedSafety());

        result.Deduction.Should().Be(1000m, "F3F.1.10: only 1000 points will be deducted");
    }

    [Fact]
    public void F3F_1_10_11_crossings_alone_are_capped_at_1000()
    {
        var penalties = Crossings(11, null);

        var result = PenaltyEngine.ApplyAggregatePenalties(2000m, penalties, F3FShapedSafety());

        result.Deduction.Should().Be(1000m, "11 × 100 = 1100 exceeds the F3F.1.10 cap (D4/D5)");
    }

    [Fact]
    public void F3F_1_10_cap_binds_per_flight_attempt_not_per_entry()
    {
        // D1-B: each attempt's accrued set caps independently — 11 crossings on
        // each of two attempts deduct 1000 + 1000, not one shared 1000.
        var penalties = Crossings(11, 1).AddRange(Crossings(11, 2));

        var result = PenaltyEngine.ApplyAggregatePenalties(5000m, penalties, F3FShapedSafety());

        result.Deduction.Should().Be(2000m, "the cap binds per attempt: 2 × 1000");
    }

    [Fact]
    public void F3F_1_10_10_crossings_plus_person_contact_tie_resolved_by_declaration_order()
    {
        // 10 crossings tie person contact at 1000; the first declared wins: 1000, not 2000.
        var penalties = Crossings(10, null).Add(new RecordedPenalty("safetyAreaPersonContact", null, 1));

        var result = PenaltyEngine.ApplyAggregatePenalties(2000m, penalties, F3FShapedSafety());

        result.Deduction.Should().Be(1000m, "the tie at the cap deducts once, first-declared wins");
    }

    [Fact]
    public void F3F_1_10_2_crossings_object_and_person_contact_deduct_1000()
    {
        // Person contact (1000) beats 2 crossings and object contact: exactly 1000.
        var penalties = Crossings(2, null)
            .Add(new RecordedPenalty("safetyAreaObjectContact", null, 1))
            .Add(new RecordedPenalty("safetyAreaPersonContact", null, 1));

        var result = PenaltyEngine.ApplyAggregatePenalties(2000m, penalties, F3FShapedSafety());

        result.Deduction.Should().Be(1000m);
    }

    [Fact]
    public void F3F_1_10_capped_deduction_lands_on_the_raw_score_at_the_task_round_stage()
    {
        var penalties = Crossings(11, null).Add(new RecordedPenalty("safetyAreaPersonContact", null, 1));
        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([], new Dictionary<int, decimal?>()),
            RawScore: 2000m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, F3FShapedSafety()).Result;

        applied.State.Should().Be(TaskResultState.Valid);
        applied.RawScore.Should().Be(1000m, "2000 − capped 1000");
    }

    [Fact]
    public void MaxDeduction_null_keeps_the_uncapped_accrual()
    {
        // CAP-2 regression guard: no cap → 5 × 100 = 500 exactly as before
        // (passes on the pre-cap engine too).
        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "crossing",
                Accrual = PenaltyAccrual.PerOccurrence,
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100m)],
            },
        }.ToImmutableArray();
        ImmutableArray<RecordedPenalty> penalties = [.. Enumerable.Range(0, 5).Select(_ => new RecordedPenalty("crossing", null, 1))];

        var result = PenaltyEngine.ApplyAggregatePenalties(2000m, penalties, definitions);

        result.Deduction.Should().Be(500m);
    }
}
