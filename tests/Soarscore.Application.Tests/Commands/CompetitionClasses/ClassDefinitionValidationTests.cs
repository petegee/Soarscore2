// One negative fixture per numbered check, each breaking one construct of a valid minimal
// definition, plus all seed classes validating clean.

using AwesomeAssertions;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Domain;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;
using static Soarscore.Application.Tests.Common.CompetitionClasses.ClassDefinitionFixtures;

namespace Soarscore.Application.Tests.Commands.CompetitionClasses;

public class ClassDefinitionValidationTests
{
    [Fact]
    public void Minimal_baseline_validates_clean()
    {
        ClassDefinitionValidation.Validate(Minimal()).Should().BeEmpty();
    }

    [Fact]
    public void Check1_metric_ref_must_resolve_on_the_task()
    {
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Score = [new RateTerm { MetricRef = "bogus", Rate = 1 }],
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-1.unresolved-metric-ref");
    }

    [Fact]
    public void Check2_rankByMetric_must_resolve_on_the_task()
    {
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Flights = new BestNFlights { Count = 1, RankByMetric = "bogus" },
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-2.unresolved-rank-by-metric");
    }

    [Fact]
    public void Check3_parameter_ref_must_resolve_to_a_declared_parameter()
    {
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Timing = definition.Phases[0].Tasks[0].Timing with { MaxLaunches = NumberOrParam.Param("undeclared") },
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-3.unresolved-parameter-ref");
    }

    [Fact]
    public void Check7_parameter_unit_must_agree_with_the_slot_it_is_consumed_in()
    {
        var definition = Minimal() with
        {
            Parameters = [new Parameter { Name = "wt", Unit = "m" }],
        };
        var task = definition.Phases[0].Tasks[0] with
        {
            Timing = definition.Phases[0].Tasks[0].Timing with { WorkingTime = NumberOrParam.Param("wt") },
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-7.parameter-unit-mismatch");
    }

    [Fact]
    public void Check8_adjacent_piecewise_bands_naming_different_parameters_do_not_meet()
    {
        // Unit "s" matches flightTime so check 7 does not also fire, isolating check 8.
        var definition = Minimal() with
        {
            Parameters =
            [
                new Parameter { Name = "a", Unit = "s" },
                new Parameter { Name = "b", Unit = "s" },
            ],
        };
        var task = definition.Phases[0].Tasks[0] with
        {
            Score =
            [
                new PiecewiseTerm
                {
                    MetricRef = "flightTime",
                    Bands =
                    [
                        new Band(null, NumberOrParam.Param("a"), 1),
                        new Band(NumberOrParam.Param("b"), null, -1),
                    ],
                },
            ],
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-8.piecewise-bands-do-not-meet");
    }

    [Fact]
    public void Check9_lookup_rows_must_ascend()
    {
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Score =
            [
                new LookupTerm
                {
                    MetricRef = "flightTime",
                    Rows = [new LookupRow(100, 10), new LookupRow(50, 20)],
                },
            ],
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-9.rows-not-ascending");
    }

    [Fact]
    public void Check9_unbounded_lookup_row_must_be_last()
    {
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Score =
            [
                new LookupTerm
                {
                    MetricRef = "flightTime",
                    Rows = [new LookupRow(null, 10), new LookupRow(100, 20)],
                },
            ],
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-9.unbounded-row-not-last");
    }

    [Fact]
    public void Check10_drop_policy_gates_must_be_strictly_descending()
    {
        var definition = Minimal();
        var phase = definition.Phases[0] with
        {
            Drops =
            [
                new DropPolicy { Dimension = DropDimension.ByRound, DropCount = 1, ApplyWhenRoundsCompletedAtLeast = 4 },
                new DropPolicy { Dimension = DropDimension.ByRound, DropCount = 1, ApplyWhenRoundsCompletedAtLeast = 6 },
            ],
        };
        definition = definition with { Phases = [phase] };

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-10.drops-not-descending");
    }

    [Fact]
    public void Check11_finalRanking_SinglePhase_is_rejected_with_more_than_one_phase()
    {
        var definition = NPhases(2) with { FinalRanking = FinalRankingKind.SinglePhase };

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-11.single-phase-final-ranking-with-multiple-phases");
    }

    [Fact]
    public void Check12_finalRanking_is_required_with_more_than_one_phase()
    {
        var definition = NPhases(2);

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-12.missing-final-ranking");
    }

    [Fact]
    public void Check13_minNewGroupSize_must_not_be_set_when_reflight_is_not_permitted()
    {
        var definition = Minimal() with
        {
            Reflight = new ReflightRule
            {
                EntitledScores = ReflightSelection.NotPermitted,
                OthersScore = ReflightSelection.NotPermitted,
                MinNewGroupSize = 5,
            },
        };

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-13.minnewgroupsize-with-no-reflight");
    }

    [Fact]
    public void Check14_normalised_terms_require_a_normalise_stage()
    {
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            ScoreNormalised = [new ConstantTerm { Value = 1 }],
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-14.normalised-terms-without-normalisation");
    }

    [Fact]
    public void Check15_normalisation_requires_a_group_constraint()
    {
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Normalise = new Normalisation { Direction = NormalisationDirection.HigherIsBetter, WinnerScore = 1000 },
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-15.normalisation-without-group");
    }

    // Hardness is a closed enum with no ParameterRef, so check 3 passes Shall, Should and absent alike.

    [Fact]
    public void GroupConstraint_with_Should_hardness_on_a_literal_minimum_validates_clean()
    {
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Group = new GroupConstraint { MinPerGroup = 6, MinEnforcement = MinEnforcement.Should },
        };
        definition = WithSingleTask(definition, task);

        ClassDefinitionValidation.Validate(definition).Should().BeEmpty();
    }

    [Fact]
    public void GroupConstraint_with_Should_hardness_on_a_parameterised_minimum_validates_clean()
    {
        var definition = Minimal() with
        {
            Parameters = [new Parameter { Name = "minPerGroup", Kind = MeasuredKind.Number }],
        };
        var task = definition.Phases[0].Tasks[0] with
        {
            Group = new GroupConstraint
            {
                MinPerGroup = NumberOrParam.Param("minPerGroup"),
                MinEnforcement = MinEnforcement.Should,
            },
        };
        definition = WithSingleTask(definition, task);

        ClassDefinitionValidation.Validate(definition).Should().BeEmpty();
    }

    [Fact]
    public void GroupConstraint_with_absent_hardness_validates_clean()
    {
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Group = new GroupConstraint { MinPerGroup = 6 },
        };
        definition = WithSingleTask(definition, task);

        ClassDefinitionValidation.Validate(definition).Should().BeEmpty();
    }

    [Fact]
    public void Check16_exclusion_group_members_must_all_be_deduct_points()
    {
        var definition = Minimal() with
        {
            Penalties =
            [
                new PenaltyDefinition
                {
                    InfractionType = "test",
                    ExclusionGroups = ["g"],
                    Effects = [new PenaltyEffectSpec(PenaltyEffect.ZeroFlight)],
                },
            ],
        };

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-16.exclusion-group-non-deduct-effect");
    }

    // Check 20: empty permittedScopes is inert and rejected; absent means unrestricted.

    [Fact]
    public void Check20_populated_permitted_scopes_produces_no_defects()
    {
        var definition = Minimal() with
        {
            Penalties =
            [
                new PenaltyDefinition
                {
                    InfractionType = "test",
                    Effects = [new PenaltyEffectSpec(PenaltyEffect.ZeroFlight)],
                    PermittedScopes = [PenaltyScope.Flight],
                },
            ],
        };

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().NotContain(d => d.Code.StartsWith("class-definition.check-20"));
    }

    [Fact]
    public void Check20_empty_permitted_scopes_is_rejected()
    {
        var definition = Minimal() with
        {
            Penalties =
            [
                new PenaltyDefinition
                {
                    InfractionType = "test",
                    Effects = [new PenaltyEffectSpec(PenaltyEffect.ZeroFlight)],
                    PermittedScopes = [],
                },
            ],
        };

        var defects = ClassDefinitionValidation.Validate(definition);

        var defect = defects.Should().ContainSingle().Which;
        defect.Code.Should().Be("class-definition.check-20.permitted-scopes-empty");
        defect.Path.Should().Be("$.penalties[0].permittedScopes");
    }

    [Fact]
    public void Check20_absent_permitted_scopes_produces_no_defects()
    {
        var definition = Minimal() with
        {
            Penalties =
            [
                new PenaltyDefinition
                {
                    InfractionType = "test",
                    Effects = [new PenaltyEffectSpec(PenaltyEffect.ZeroFlight)],
                },
            ],
        };

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().NotContain(d => d.Code.StartsWith("class-definition.check-20"));
    }

    [Fact]
    public void Check17_qualifying_position_source_must_name_an_existing_earlier_phase()
    {
        // SourcePhaseOrdinal is 1-based, so on phase 1 a source of 0 names no phase at all.
        var definition = Minimal();
        var phase = definition.Phases[0] with
        {
            TieBreaks = [new QualifyingPosition { SourcePhaseOrdinal = 0 }],
        };
        definition = definition with { Phases = [phase] };

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-17.qualifying-position-source-not-earlier");

        // A source that names an existing phase but not a strictly lower one
        // — self-reference — is the same defect.
        var selfReferencing = Minimal();
        var selfPhase = selfReferencing.Phases[0] with
        {
            Ordinal = 1,
            TieBreaks = [new QualifyingPosition { SourcePhaseOrdinal = 1 }],
        };
        selfReferencing = selfReferencing with { Phases = [selfPhase] };

        ClassDefinitionValidation.Validate(selfReferencing)
            .Should().ContainSingle().Which.Code.Should().Be("class-definition.check-17.qualifying-position-source-not-earlier");
    }

    [Fact]
    public void Check18_undefinedRequiresRuling_must_be_the_only_rung_in_a_ladder()
    {
        // A non-BestDroppedScore stated rung so check 19 does not also fire.
        var definition = Minimal();
        var phase = definition.Phases[0] with
        {
            TieBreaks = [new AdditionalFullRound(), new UndefinedRequiresRuling()],
        };
        definition = definition with { Phases = [phase] };

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-18.undefined-requires-ruling-mixed-with-stated");
    }

    [Fact]
    public void Check21_equalPlaces_must_be_the_only_rung_in_a_ladder()
    {
        // Pete's 2026-09-04 NZ ruling: the stated settlement stands alone —
        // any rung beside it could separate what it settles.
        var definition = Minimal();
        var phase = definition.Phases[0] with
        {
            TieBreaks = [new EqualPlaces(), new TieBreakFlyoff()],
        };
        definition = definition with { Phases = [phase] };

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-21.equal-places-mixed-with-stated");
    }

    [Fact]
    public void Check19_bestDroppedScore_requires_a_declared_drop_policy()
    {
        // Minimal()'s phase declares no Drops, so stating bestDroppedScore alone
        // is the smallest violation.
        var definition = Minimal();
        var phase = definition.Phases[0] with
        {
            TieBreaks = [new BestDroppedScore()],
        };
        definition = definition with { Phases = [phase] };

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().ContainSingle().Which.Code.Should().Be("class-definition.check-19.best-dropped-score-without-drop-policy");
    }

    // Check 22: a whenNotRecorded value must carry the metric's own kind; that is the only limit.

    [Fact]
    public void Check22_number_assumption_on_a_flag_metric_is_rejected()
    {
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Metrics =
            [
                new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" },
                new MetricDefinition { Name = "touchedByCompetitor", Kind = MeasuredKind.Flag, WhenNotRecorded = MeasuredValue.Of(0m) },
            ],
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        var defect = defects.Should().ContainSingle().Which;
        defect.Code.Should().Be("class-definition.check-22.when-not-recorded-kind-mismatch");
        defect.Path.Should().Be("$.phases[0].tasks[0].metrics[1].whenNotRecorded");
    }

    [Fact]
    public void Check22_flag_assumption_on_a_number_metric_is_rejected()
    {
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Metrics =
            [
                new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s", WhenNotRecorded = MeasuredValue.Of(false) },
            ],
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        var defect = defects.Should().ContainSingle().Which;
        defect.Code.Should().Be("class-definition.check-22.when-not-recorded-kind-mismatch");
        defect.Path.Should().Be("$.phases[0].tasks[0].metrics[0].whenNotRecorded");
    }

    [Fact]
    public void Check22_kind_matched_assumptions_produce_no_defects()
    {
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Metrics =
            [
                new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s", WhenNotRecorded = MeasuredValue.Of(0m) },
                new MetricDefinition { Name = "touchedByCompetitor", Kind = MeasuredKind.Flag, WhenNotRecorded = MeasuredValue.Of(false) },
            ],
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().NotContain(d => d.Code.StartsWith("class-definition.check-22"));
        defects.Should().BeEmpty();
    }

    [Fact]
    public void Check22_metric_without_an_assumption_produces_no_defect()
    {
        // Minimal()'s flightTime declares no whenNotRecorded — check 22 has
        // nothing to say about a metric with no assumption.
        var defects = ClassDefinitionValidation.Validate(Minimal());

        defects.Should().NotContain(d => d.Code.StartsWith("class-definition.check-22"));
    }

    [Fact]
    public void Check22_assumption_on_a_reporting_only_metric_is_accepted()
    {
        // An assumption on a metric nothing reads is harmless; only its kind is restricted.
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Metrics =
            [
                new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" },
                new MetricDefinition { Name = "touchedByCompetitor", Kind = MeasuredKind.Flag, WhenNotRecorded = MeasuredValue.Of(false) },
            ],
        };
        definition = WithSingleTask(definition, task);

        ClassDefinitionValidation.Validate(definition).Should().BeEmpty();
    }

    [Fact]
    public void Check22_runs_alongside_the_other_checks()
    {
        // Total and non-throwing: the kind mismatch is returned together with
        // the unrelated unresolved-metric-ref defect, not instead of it.
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Score = [new RateTerm { MetricRef = "bogus", Rate = 1 }],
            Metrics =
            [
                new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s", WhenNotRecorded = MeasuredValue.Of(false) },
            ],
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Select(d => d.Code).Should().BeEquivalentTo(
            "class-definition.check-1.unresolved-metric-ref",
            "class-definition.check-22.when-not-recorded-kind-mismatch");
    }

    [Fact]
    public void All_seed_definitions_validate_clean()
    {
        foreach (var (fileName, definition) in Corpus.All)
        {
            var defects = ClassDefinitionValidation.Validate(definition);
            defects.Should().BeEmpty($"{fileName} is part of the model's own test corpus and must validate clean");
        }
    }

    // Checks 23-24 and the check 1 extension: one negative fixture each against the minimal baseline.

    [Fact]
    public void Check1_IsRecorded_over_an_undeclared_metric_is_refused_at_its_metricRef()
    {
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            FlightValidWhen = new IsRecorded { MetricRef = "bogus" },
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        var defect = defects.Should().ContainSingle().Which;
        defect.Code.Should().Be("class-definition.check-1.unresolved-metric-ref");
        defect.Path.Should().Be("$.phases[0].tasks[0].flightValidWhen.metricRef");
    }

    [Fact]
    public void Check1_IsRecorded_over_an_undeclared_metric_is_refused_nested_in_the_gate()
    {
        // The comparison resolves, so the only defect is recordedness, under the flightValidWhen path.
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            FlightValidWhen = new AllOf
            {
                Children =
                [
                    new IsRecorded { MetricRef = "bogus" },
                    new Comparison { LeftMetricRef = "flightTime", Op = Comparator.GreaterThan, RightValue = MeasuredValue.Of(0m) },
                ],
            },
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        var defect = defects.Should().ContainSingle().Which;
        defect.Code.Should().Be("class-definition.check-1.unresolved-metric-ref");
        defect.Path.Should().Be("$.phases[0].tasks[0].flightValidWhen.children[0].metricRef");
    }

    [Fact]
    public void Check23_IsRecorded_in_validWhen_is_refused()
    {
        // Recordedness is flightValidWhen-only: validWhen could reach an absent metric, which throws.
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            ValidWhen = new IsRecorded { MetricRef = "flightTime" },
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        var defect = defects.Should().ContainSingle().Which;
        defect.Code.Should().Be("class-definition.check-23.is-recorded-outside-flight-gate");
        defect.Path.Should().Be("$.phases[0].tasks[0].validWhen");
    }

    [Fact]
    public void Check23_IsRecorded_in_a_conditional_term_s_when_is_refused()
    {
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Score =
            [
                new RateTerm { MetricRef = "flightTime", Rate = 1 },
                new ConditionalTerm
                {
                    When = new IsRecorded { MetricRef = "flightTime" },
                    Then = new ConstantTerm { Value = 1 },
                },
            ],
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        var defect = defects.Should().ContainSingle().Which;
        defect.Code.Should().Be("class-definition.check-23.is-recorded-outside-flight-gate");
        defect.Path.Should().Be("$.phases[0].tasks[0].score[1].when");
    }

    [Fact]
    public void Check23_IsRecorded_at_the_flight_gate_top_level_and_nested_in_its_AllOf_validate_clean()
    {
        // Nesting inside the gate's AllOf stays legal because child paths keep the flightValidWhen prefix.
        var topLevel = Minimal();
        var topTask = topLevel.Phases[0].Tasks[0] with
        {
            FlightValidWhen = new IsRecorded { MetricRef = "flightTime" },
        };
        topLevel = WithSingleTask(topLevel, topTask);
        ClassDefinitionValidation.Validate(topLevel).Should().BeEmpty();

        var nested = Minimal();
        var nestedTask = nested.Phases[0].Tasks[0] with
        {
            FlightValidWhen = new AllOf
            {
                Children =
                [
                    new IsRecorded { MetricRef = "flightTime" },
                    new Comparison { LeftMetricRef = "flightTime", Op = Comparator.GreaterThan, RightValue = MeasuredValue.Of(0m) },
                ],
            },
        };
        nested = WithSingleTask(nested, nestedTask);
        ClassDefinitionValidation.Validate(nested).Should().BeEmpty();
    }

    [Fact]
    public void Check24_whenNotRecorded_on_an_IsRecorded_referenced_metric_is_refused()
    {
        // "Absence resolves to a value" and "absence fails the flight" cannot both hold for one metric.
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Metrics =
            [
                new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" },
                new MetricDefinition { Name = "startHeight", Kind = MeasuredKind.Number, Unit = "m", WhenNotRecorded = MeasuredValue.Of(0m) },
            ],
            FlightValidWhen = new IsRecorded { MetricRef = "startHeight" },
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        var defect = defects.Should().ContainSingle().Which;
        defect.Code.Should().Be("class-definition.check-24.assumption-on-is-recorded-metric");
        defect.Path.Should().Be("$.phases[0].tasks[0].metrics[1].whenNotRecorded");
    }

    [Fact]
    public void Check24_whenNotRecorded_on_an_unrelated_metric_is_accepted()
    {
        // An assumption on a metric no recordedness predicate reads is untouched by check 24.
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Metrics =
            [
                new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" },
                new MetricDefinition { Name = "startHeight", Kind = MeasuredKind.Number, Unit = "m" },
                new MetricDefinition { Name = "touchedByCompetitor", Kind = MeasuredKind.Flag, WhenNotRecorded = MeasuredValue.Of(false) },
            ],
            FlightValidWhen = new IsRecorded { MetricRef = "startHeight" },
        };
        definition = WithSingleTask(definition, task);

        ClassDefinitionValidation.Validate(definition).Should().BeEmpty();
    }

    // Check 25: on a SingleFlight task, LastFlight beside a literal MaxLaunches = 1 states a rule
    // no second attempt can exercise.

    [Fact]
    public void Check25_single_flight_without_a_launch_limit_is_rejected()
    {
        // Absent MaxLaunches means unlimited launches, which contradicts a selection that scores one flight.
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Flights = new SingleFlight(),
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        var defect = defects.Should().ContainSingle().Which;
        defect.Code.Should().Be("class-definition.check-25.single-flight-without-max-launches");
        defect.Path.Should().Be("$.phases[0].tasks[0].timing.maxLaunches");
    }

    [Fact]
    public void Check25_single_flight_with_more_than_one_launch_is_rejected()
    {
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Flights = new SingleFlight(),
            Timing = definition.Phases[0].Tasks[0].Timing with { MaxLaunches = 2 },
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        var defect = defects.Should().ContainSingle().Which;
        defect.Code.Should().Be("class-definition.check-25.single-flight-max-launches-not-one");
        defect.Path.Should().Be("$.phases[0].tasks[0].timing.maxLaunches");
    }

    [Fact]
    public void Check25_last_flight_with_a_single_launch_is_rejected()
    {
        // Where one flight can ever exist, "the last of many" misstates the
        // rule — the single-flight spelling is the truthful one.
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Timing = definition.Phases[0].Tasks[0].Timing with { MaxLaunches = 1 },
        };
        definition = WithSingleTask(definition, task);

        var defects = ClassDefinitionValidation.Validate(definition);

        var defect = defects.Should().ContainSingle().Which;
        defect.Code.Should().Be("class-definition.check-25.last-flight-with-max-launches-one");
        defect.Path.Should().Be("$.phases[0].tasks[0].flights");
    }

    [Fact]
    public void Check25_single_flight_with_max_launches_one_validates_clean()
    {
        var definition = Minimal();
        var task = definition.Phases[0].Tasks[0] with
        {
            Flights = new SingleFlight(),
            Timing = definition.Phases[0].Tasks[0].Timing with { MaxLaunches = 1 },
        };
        definition = WithSingleTask(definition, task);

        ClassDefinitionValidation.Validate(definition).Should().BeEmpty();
    }

    [Fact]
    public void Check25_single_flight_with_a_parameterised_launch_limit_is_accepted()
    {
        // A ParameterRef cannot be resolved at adoption; the competition's binding carries the 1.
        var definition = Minimal() with
        {
            Parameters = [new Parameter { Name = "launches" }],
        };
        var task = definition.Phases[0].Tasks[0] with
        {
            Flights = new SingleFlight(),
            Timing = definition.Phases[0].Tasks[0].Timing with { MaxLaunches = NumberOrParam.Param("launches") },
        };
        definition = WithSingleTask(definition, task);

        ClassDefinitionValidation.Validate(definition).Should().BeEmpty();
    }

    // Check 26: a maxDeduction must be strictly positive, else it clamps every deduction to nothing.

    [Fact]
    public void Check26_zero_max_deduction_is_rejected()
    {
        var definition = Minimal() with
        {
            Penalties =
            [
                new PenaltyDefinition
                {
                    InfractionType = "test",
                    Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)],
                    MaxDeduction = 0m,
                },
            ],
        };

        var defects = ClassDefinitionValidation.Validate(definition);

        var defect = defects.Should().ContainSingle().Which;
        defect.Code.Should().Be("class-definition.check-26.max-deduction-not-positive");
        defect.Path.Should().Be("$.penalties[0].maxDeduction");
    }

    [Fact]
    public void Check26_negative_max_deduction_is_rejected()
    {
        var definition = Minimal() with
        {
            Penalties =
            [
                new PenaltyDefinition
                {
                    InfractionType = "test",
                    Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)],
                    MaxDeduction = -500m,
                },
            ],
        };

        var defects = ClassDefinitionValidation.Validate(definition);

        var defect = defects.Should().ContainSingle().Which;
        defect.Code.Should().Be("class-definition.check-26.max-deduction-not-positive");
        defect.Path.Should().Be("$.penalties[0].maxDeduction");
    }

    [Fact]
    public void Check26_populated_positive_max_deduction_produces_no_defects()
    {
        var definition = Minimal() with
        {
            Penalties =
            [
                new PenaltyDefinition
                {
                    InfractionType = "test",
                    Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)],
                    MaxDeduction = 1000m,
                },
            ],
        };

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().NotContain(d => d.Code.StartsWith("class-definition.check-26"));
    }

    [Fact]
    public void Check26_absent_max_deduction_produces_no_defects()
    {
        var definition = Minimal() with
        {
            Penalties =
            [
                new PenaltyDefinition
                {
                    InfractionType = "test",
                    Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)],
                },
            ],
        };

        var defects = ClassDefinitionValidation.Validate(definition);

        defects.Should().NotContain(d => d.Code.StartsWith("class-definition.check-26"));
    }

    // ------------------------------------------------- checks 29 and 30: the duration flag

    private static TaskDefinition TaskWithMetrics(TaskDefinition task, params MetricDefinition[] metrics) =>
        task with { Metrics = [.. metrics] };

    [Fact]
    public void Check29_two_duration_metrics_in_one_task_are_rejected_at_the_task()
    {
        var baseline = Minimal();
        var task = TaskWithMetrics(
            baseline.Phases[0].Tasks[0],
            new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s", Duration = true },
            new MetricDefinition { Name = "glideTime", Kind = MeasuredKind.Number, Unit = "s", Duration = true });

        var defects = ClassDefinitionValidation.Validate(WithSingleTask(baseline, task));

        var defect = defects.Should().ContainSingle().Subject;
        defect.Code.Should().Be("class-definition.check-29.duration-not-unique");
        defect.Path.Should().Be("$.phases[0].tasks[0]");
    }

    [Fact]
    public void Check29_one_duration_metric_in_each_of_two_tasks_is_accepted()
    {
        var baseline = Minimal();
        var first = TaskWithMetrics(
            baseline.Phases[0].Tasks[0],
            new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s", Duration = true });
        var second = first with { Code = "B", Name = "Task B" };
        var definition = baseline with { Phases = [baseline.Phases[0] with { Tasks = [first, second] }] };

        ClassDefinitionValidation.Validate(definition).Should().BeEmpty();
    }

    [Fact]
    public void Check30_a_duration_metric_with_any_name_that_is_a_number_in_seconds_is_accepted()
    {
        var baseline = Minimal();
        var task = TaskWithMetrics(
            baseline.Phases[0].Tasks[0] with { Score = [new RateTerm { MetricRef = "time", Rate = 1 }] },
            new MetricDefinition { Name = "time", Kind = MeasuredKind.Number, Unit = "s", Duration = true });

        ClassDefinitionValidation.Validate(WithSingleTask(baseline, task)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(MeasuredKind.Flag, null)]
    [InlineData(MeasuredKind.Number, "m")]
    [InlineData(MeasuredKind.Number, null)]
    public void Check30_a_duration_metric_that_is_not_a_number_in_seconds_is_rejected_at_its_flag(
        MeasuredKind kind, string? unit)
    {
        var baseline = Minimal();
        var task = TaskWithMetrics(
            baseline.Phases[0].Tasks[0] with { Score = [] },
            new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" },
            new MetricDefinition { Name = "other", Kind = kind, Unit = unit, Duration = true });

        var defects = ClassDefinitionValidation.Validate(WithSingleTask(baseline, task));

        var defect = defects.Should().ContainSingle().Subject;
        defect.Code.Should().Be("class-definition.check-30.duration-not-seconds-number");
        defect.Path.Should().Be("$.phases[0].tasks[0].metrics[1].duration");
    }

    [Fact]
    public void An_explicit_false_duration_is_not_an_adoption_defect_wherever_it_sits()
    {
        var baseline = Minimal();
        var task = TaskWithMetrics(
            baseline.Phases[0].Tasks[0],
            new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s", Duration = false },
            new MetricDefinition { Name = "height", Kind = MeasuredKind.Number, Unit = "m", Duration = false },
            new MetricDefinition { Name = "landedOut", Kind = MeasuredKind.Flag, Duration = false });

        ClassDefinitionValidation.Validate(WithSingleTask(baseline, task)).Should().BeEmpty();
    }
}
