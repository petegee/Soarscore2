// Each adoption check names the slot it found the defect in (the path a client highlights) and
// fires at every slot that can hold the construct it checks, boundaries included.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;
using static Soarscore.Application.Tests.Common.CompetitionClasses.ClassDefinitionFixtures;

namespace Soarscore.Application.Tests.Commands.CompetitionClasses;

public class ClassDefinitionValidationLocationTests
{
    private const string TaskPath = "$.phases[0].tasks[0]";

    private static ClassDefinition WithTask(Func<TaskDefinition, TaskDefinition> edit, ClassDefinition? baseline = null)
    {
        var definition = baseline ?? Minimal();
        return WithSingleTask(definition, edit(definition.Phases[0].Tasks[0]));
    }

    private static ClassDefinition WithPhase(Func<PhaseDefinition, PhaseDefinition> edit, ClassDefinition? baseline = null)
    {
        var definition = baseline ?? Minimal();
        return definition with { Phases = [edit(definition.Phases[0])] };
    }

    private static void ShouldBeOneDefect(ClassDefinition definition, string code, string path) =>
        ClassDefinitionValidation.Validate(definition).Select(d => (d.Code, d.Path)).Should().Equal((code, path));

    private static readonly ClassDefinition Undeclared = Minimal();

    private static IEnumerable<(string Slot, string Path, ClassDefinition Definition)> UndeclaredParameterRefs()
    {
        var x = NumberOrParam.Param("x");
        var promotion = new PromotionRule { Kind = PromotionKind.TopN };
        yield return ("reflight", "$.reflight.minNewGroupSize",
            Undeclared with { Reflight = Undeclared.Reflight with { MinNewGroupSize = x } });
        yield return ("minRounds", "$.phases[0].validity.minRounds",
            WithPhase(p => p with { Validity = new ValidityRule { MinRounds = x } }));
        yield return ("topN", "$.phases[0].promotion.topN", WithPhase(p => p with { Promotion = promotion with { TopN = x } }));
        yield return ("promotion min", "$.phases[0].promotion.minGroupSize",
            WithPhase(p => p with { Promotion = promotion with { MinGroupSize = x } }));
        yield return ("promotion max", "$.phases[0].promotion.maxGroupSize",
            WithPhase(p => p with { Promotion = promotion with { MaxGroupSize = x } }));
        yield return ("carryPenalties", "$.phases[0].promotion.carryPenalties",
            WithPhase(p => p with { Promotion = promotion with { CarryPenalties = FlagOrParam.Param("x") } }));
        yield return ("workingTime", $"{TaskPath}.timing.workingTime",
            WithTask(t => t with { Timing = t.Timing with { WorkingTime = x } }));
        yield return ("minPerGroup", $"{TaskPath}.group.minPerGroup",
            WithTask(t => t with { Group = new GroupConstraint { MinPerGroup = x } }));
        yield return ("task reflight", $"{TaskPath}.reflight.minNewGroupSize",
            WithTask(t => t with { Reflight = Undeclared.Reflight with { MinNewGroupSize = x } }));
        yield return ("cap", $"{TaskPath}.score[0].cap",
            WithTask(t => t with { Score = [new RateTerm { MetricRef = "flightTime", Rate = 1, Cap = x }] }));
        yield return ("origin", $"{TaskPath}.score[0].origin",
            WithTask(t => t with { Score = [new PiecewiseTerm { MetricRef = "flightTime", Origin = x, Bands = [new Band(null, null, 1)] }] }));
        yield return ("band from", $"{TaskPath}.score[0].bands[0].from",
            WithTask(t => t with { Score = [new PiecewiseTerm { MetricRef = "flightTime", Bands = [new Band(x, null, 1)] }] }));
        yield return ("band to", $"{TaskPath}.score[0].bands[0].to",
            WithTask(t => t with { Score = [new PiecewiseTerm { MetricRef = "flightTime", Bands = [new Band(null, x, 1)] }] }));
    }

    [Fact]
    public void An_undeclared_parameter_is_reported_at_every_slot_that_can_name_one()
    {
        foreach (var (slot, path, definition) in UndeclaredParameterRefs())
        {
            ClassDefinitionValidation.Validate(definition).Select(d => (d.Code, d.Path))
                .Should().Equal([("class-definition.check-3.unresolved-parameter-ref", path)], slot);
        }
    }

    private static readonly ImmutableArray<Parameter> MetreParameter = [new() { Name = "m", Unit = "m" }];

    private static IEnumerable<(string Slot, string Path, ClassDefinition Definition)> UnitMismatches()
    {
        var m = NumberOrParam.Param("m");
        var baseline = Minimal() with { Parameters = MetreParameter };
        yield return ("cap", $"{TaskPath}.score[0].cap",
            WithTask(t => t with { Score = [new RateTerm { MetricRef = "flightTime", Rate = 1, Cap = m }] }, baseline));
        yield return ("origin", $"{TaskPath}.score[0].origin",
            WithTask(t => t with { Score = [new PiecewiseTerm { MetricRef = "flightTime", Origin = m, Bands = [new Band(null, null, 1)] }] }, baseline));
        yield return ("band from", $"{TaskPath}.score[0].bands[0].from",
            WithTask(t => t with { Score = [new PiecewiseTerm { MetricRef = "flightTime", Bands = [new Band(m, null, 1)] }] }, baseline));
        yield return ("band to", $"{TaskPath}.score[0].bands[0].to",
            WithTask(t => t with { Score = [new PiecewiseTerm { MetricRef = "flightTime", Bands = [new Band(null, m, 1)] }] }, baseline));
    }

    [Fact]
    public void A_parameter_whose_unit_differs_from_the_metrics_is_reported_at_each_slot_that_consumes_it()
    {
        foreach (var (slot, path, definition) in UnitMismatches())
        {
            ClassDefinitionValidation.Validate(definition).Select(d => (d.Code, d.Path))
                .Should().Equal([("class-definition.check-7.parameter-unit-mismatch", path)], slot);
        }
    }

    [Fact]
    public void A_unitless_parameter_in_a_slot_with_a_unit_is_a_unit_mismatch()
    {
        var definition = WithTask(
            t => t with { Timing = t.Timing with { WorkingTime = NumberOrParam.Param("p") } },
            Minimal() with { Parameters = [new Parameter { Name = "p" }] });

        ShouldBeOneDefect(definition, "class-definition.check-7.parameter-unit-mismatch", $"{TaskPath}.timing.workingTime");
    }

    [Fact]
    public void A_metric_without_a_unit_imposes_none_on_the_parameters_that_fill_its_slots()
    {
        var unitless = Minimal() with { Parameters = MetreParameter };
        var definition = WithTask(
            t => t with
            {
                Metrics = [new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number }],
                Score =
                [
                    new RateTerm { MetricRef = "flightTime", Rate = 1, Cap = NumberOrParam.Param("m") },
                    new PiecewiseTerm { MetricRef = "flightTime", Origin = NumberOrParam.Param("m"), Bands = [new Band(NumberOrParam.Param("m"), NumberOrParam.Param("m"), 1)] },
                ],
            },
            unitless);

        ClassDefinitionValidation.Validate(definition).Should().BeEmpty();
    }

    [Fact]
    public void Three_piecewise_bands_are_compared_pairwise_and_only_the_gap_is_reported()
    {
        var parameters = ImmutableArray.Create(
            new Parameter { Name = "a", Unit = "s" }, new Parameter { Name = "b", Unit = "s" });
        var definition = WithTask(
            t => t with
            {
                Score =
                [
                    new PiecewiseTerm
                    {
                        MetricRef = "flightTime",
                        Bands =
                        [
                            new Band(null, NumberOrParam.Param("a"), 1),
                            new Band(NumberOrParam.Param("b"), NumberOrParam.Param("b"), 1),
                            new Band(NumberOrParam.Param("b"), null, 1),
                        ],
                    },
                ],
            },
            Minimal() with { Parameters = parameters });

        ShouldBeOneDefect(definition, "class-definition.check-8.piecewise-bands-do-not-meet", $"{TaskPath}.score[0].bands[1].from");
    }

    [Fact]
    public void Lookup_rows_with_equal_upper_bounds_do_not_ascend_strictly()
    {
        var definition = WithTask(t => t with
        {
            Score = [new LookupTerm { MetricRef = "flightTime", Rows = [new LookupRow(50, 10), new LookupRow(50, 20), new LookupRow(60, 30)] }],
        });

        ShouldBeOneDefect(definition, "class-definition.check-9.rows-not-ascending", $"{TaskPath}.score[0].rows[1]");
    }

    private static ClassDefinition WithDrops(params int[] resultsGates) =>
        WithPhase(p => p with
        {
            Drops = [.. resultsGates.Select(g => new DropPolicy { Dimension = DropDimension.ByRound, DropCount = 1, ApplyWhenResultsAtLeast = g })],
        });

    [Fact]
    public void Drop_gates_on_results_must_strictly_descend_equal_and_ascending_both_fail()
    {
        ShouldBeOneDefect(WithDrops(8, 8), "class-definition.check-10.drops-not-descending", "$.phases[0].drops[1]");
        ShouldBeOneDefect(WithDrops(4, 6), "class-definition.check-10.drops-not-descending", "$.phases[0].drops[1]");
        ClassDefinitionValidation.Validate(WithDrops(8, 4)).Should().BeEmpty();
    }

    [Fact]
    public void Drop_gates_on_rounds_completed_must_strictly_descend_equal_and_descending_boundaries()
    {
        ClassDefinition WithRounds(params int[] gates) => WithPhase(p => p with
        {
            Drops = [.. gates.Select(g => new DropPolicy { Dimension = DropDimension.ByRound, DropCount = 1, ApplyWhenRoundsCompletedAtLeast = g })],
        });

        ShouldBeOneDefect(WithRounds(6, 6), "class-definition.check-10.drops-not-descending", "$.phases[0].drops[1]");
        ClassDefinitionValidation.Validate(WithRounds(6, 4)).Should().BeEmpty();
    }

    [Fact]
    public void A_single_phase_may_state_SinglePhase_final_ranking_and_a_second_phase_may_not()
    {
        ClassDefinitionValidation.Validate(Minimal() with { FinalRanking = FinalRankingKind.SinglePhase }).Should().BeEmpty();
        ShouldBeOneDefect(
            NPhases(2) with { FinalRanking = FinalRankingKind.SinglePhase },
            "class-definition.check-11.single-phase-final-ranking-with-multiple-phases", "$.finalRanking");
    }

    [Fact]
    public void A_missing_final_ranking_is_reported_at_the_final_ranking_path()
    {
        ShouldBeOneDefect(NPhases(2), "class-definition.check-12.missing-final-ranking", "$.finalRanking");
    }

    [Fact]
    public void A_new_group_size_with_no_reflight_permitted_is_reported_for_the_class_and_for_a_task_override()
    {
        var none = new ReflightRule
        {
            EntitledScores = ReflightSelection.NotPermitted,
            OthersScore = ReflightSelection.NotPermitted,
            MinNewGroupSize = 3,
        };

        ShouldBeOneDefect(Minimal() with { Reflight = none }, "class-definition.check-13.minnewgroupsize-with-no-reflight", "$.reflight.minNewGroupSize");
        ShouldBeOneDefect(
            WithTask(t => t with { Reflight = none }),
            "class-definition.check-13.minnewgroupsize-with-no-reflight", $"{TaskPath}.reflight.minNewGroupSize");
    }

    [Fact]
    public void An_unresolved_metric_in_a_comparison_is_reported_on_each_side()
    {
        ClassDefinition Gated(Predicate predicate) => WithTask(t => t with { ValidWhen = predicate });

        ShouldBeOneDefect(
            Gated(new Comparison { LeftMetricRef = "ghost", Op = Comparator.EqualTo, RightValue = MeasuredValue.Of(0m) }),
            "class-definition.check-1.unresolved-metric-ref", $"{TaskPath}.validWhen.leftMetricRef");
        ShouldBeOneDefect(
            Gated(new Comparison { LeftMetricRef = "flightTime", Op = Comparator.EqualTo, RightMetricRef = "ghost" }),
            "class-definition.check-1.unresolved-metric-ref", $"{TaskPath}.validWhen.rightMetricRef");
    }

    [Fact]
    public void An_unresolved_metric_in_a_normalised_term_or_a_conditional_else_branch_is_reported()
    {
        ShouldBeOneDefect(
            WithTask(t => t with { ScoreNormalised = [new RateTerm { MetricRef = "ghost", Rate = 1 }], Normalise = new Normalisation { Direction = NormalisationDirection.HigherIsBetter, WinnerScore = 1000, Round = new Rounding(RoundingMode.HalfUp, 1m) }, Group = new GroupConstraint { MinPerGroup = 2 } }),
            "class-definition.check-1.unresolved-metric-ref", $"{TaskPath}.scoreNormalised[0].metricRef");

        var conditional = new ConditionalTerm
        {
            When = new Comparison { LeftMetricRef = "flightTime", Op = Comparator.EqualTo, RightValue = MeasuredValue.Of(0m) },
            Then = new ConstantTerm { Value = 1 },
            Else = new RateTerm { MetricRef = "ghost", Rate = 1 },
        };
        ShouldBeOneDefect(
            WithTask(t => t with { Score = [conditional] }),
            "class-definition.check-1.unresolved-metric-ref", $"{TaskPath}.score[0].else.metricRef");
    }

    [Fact]
    public void An_undroppable_infraction_that_is_not_declared_is_reported_at_its_list_position()
    {
        var definition = WithPhase(p => p with
        {
            Drops = [new DropPolicy { Dimension = DropDimension.ByRound, DropCount = 1, UndroppableInfractions = ["ghost"] }],
        });

        ShouldBeOneDefect(definition, "class-definition.check-28.undroppable-infraction-undeclared", "$.phases[0].drops[0].undroppableInfractions[0]");
    }

    [Fact]
    public void A_best_dropped_score_tie_break_without_a_drop_policy_says_it_needs_one()
    {
        var definition = WithPhase(p => p with { TieBreaks = [new BestDroppedScore()] });

        var defect = ClassDefinitionValidation.Validate(definition).Should().ContainSingle().Subject;

        (defect.Code, defect.Path, defect.Message).Should().Be(
            ("class-definition.check-19.best-dropped-score-without-drop-policy", "$.phases[0].tieBreaks[0]",
                "bestDroppedScore requires the phase to declare at least one drop policy."));
    }
}
