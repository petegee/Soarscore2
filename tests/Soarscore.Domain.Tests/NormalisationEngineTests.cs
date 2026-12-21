using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Black-box tests for NormalisationEngine: both directions, pass-through, NoResult
/// exclusion, ScoreNormalised terms, annulment and rounding.</summary>
public class NormalisationEngineTests
{
    // ------------------------------------------------------ HigherIsBetter

    [Fact]
    public void HigherIsBetter_winner_1000_correct_scaling()
    {
        // A=600, B=500 → A=1000, B=833 (1000×500/600)
        var task = MakeNormalisedTask(HigherIsBetter(1000));
        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResult(600m),
            ["B"] = ValidResult(500m),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.WinnerRef.Should().Be("A");
        group.ValidCount.Should().Be(2);
        group.Results["A"].RawScore.Should().Be(1000m);
        Math.Floor(group.Results["B"].RawScore).Should().Be(833m);
    }

    // ------------------------------------------------------ LowerIsBetter

    [Fact]
    public void LowerIsBetter_winner_1000_correct_scaling()
    {
        // A=15s, B=20s → A=1000, B=750 (1000×15/20)
        var task = MakeNormalisedTask(LowerIsBetter(1000));
        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResult(15m),
            ["B"] = ValidResult(20m),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.WinnerRef.Should().Be("A");
        group.ValidCount.Should().Be(2);
        group.Results["A"].RawScore.Should().Be(1000m);
        group.Results["B"].RawScore.Should().Be(750m);
    }

    // A zero raw is normally crowned winner under LowerIsBetter and zeroes the group first. A raw
    // of -5 reaches the divide-by-zero guard: a negative winner with another competitor at zero.
    [Fact]
    public void LowerIsBetter_non_winning_zero_raw_score_scores_zero_without_dividing_by_zero()
    {
        var task = MakeNormalisedTask(LowerIsBetter(1000));
        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResult(-5m),
            ["B"] = ValidResult(0m),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.WinnerRef.Should().Be("A");
        group.Results["A"].RawScore.Should().Be(1000m);
        group.Results["B"].RawScore.Should().Be(0m);
    }

    // ------------------------------------------------------ No normalisation pass-through

    [Fact]
    public void No_normalisation_passes_raw_scores_through()
    {
        var task = MakeUnnormalisedTask();
        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResult(600m),
            ["B"] = ValidResult(500m),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.WinnerRef.Should().BeNull();
        group.ValidCount.Should().Be(2);
        group.Results["A"].RawScore.Should().Be(600m);
        group.Results["B"].RawScore.Should().Be(500m);
    }

    // ------------------------------------------------------ NoResult exclusion

    [Fact]
    public void NoResult_competitor_excluded_from_winner_finding()
    {
        var task = MakeNormalisedTask(HigherIsBetter(1000));
        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResult(600m),
            ["B"] = ValidResult(500m),
            ["C"] = NoResultResult(),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.WinnerRef.Should().Be("A");
        group.ValidCount.Should().Be(2);
        group.Results["C"].RawScore.Should().Be(0m);
    }

    // ------------------------------------------------------ All NoResult

    [Fact]
    public void All_NoResult_returns_null_winner_and_zero_scores()
    {
        var task = MakeNormalisedTask(HigherIsBetter(1000));
        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = NoResultResult(),
            ["B"] = NoResultResult(),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.WinnerRef.Should().BeNull();
        group.ValidCount.Should().Be(0);
        group.Results["A"].RawScore.Should().Be(0m);
        group.Results["B"].RawScore.Should().Be(0m);
    }

    // ------------------------------------------------------ Rounding

    [Fact]
    public void Normalised_score_rounding_applied()
    {
        // F3K style: HigherIsBetter, winner 1000, round HalfUp to 0.1
        var normalise = new Normalisation
        {
            Direction = NormalisationDirection.HigherIsBetter,
            WinnerScore = 1000,
            Round = new Rounding(RoundingMode.HalfUp, 0.1m),
        };

        var task = MakeNormalisedTask(normalise);
        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResult(400m),
            ["B"] = ValidResult(333m),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        // B = 1000 × 333 / 400 = 832.5 → HalfUp to 0.1 = 832.5
        group.Results["B"].RawScore.Should().Be(832.5m);
    }

    // A raw of −2026 on basis 502.5 would normalise to −4031.8; it must clamp to 0
    // (F5J 5.5.11.12 f), never observable before the clamp.
    [Fact]
    public void Negative_normalised_score_is_floored_at_zero()
    {
        var normalise = new Normalisation
        {
            Direction = NormalisationDirection.HigherIsBetter,
            WinnerScore = 1000,
            Round = new Rounding(RoundingMode.HalfUp, 0.1m),
        };

        var task = MakeNormalisedTask(normalise);
        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResult(502.5m),
            ["B"] = ValidResult(-2026m),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.Results["A"].RawScore.Should().Be(1000m);
        group.Results["B"].RawScore.Should().Be(0m);
    }

    // The clamp sits after the ScoreNormalised terms, so −100 + 130 scores 30,
    // not 40 (clamp first) nor 0 (terms floored away).
    [Fact]
    public void Clamp_applies_after_score_normalised_terms_so_a_rescue_survives()
    {
        var task = MakeNormalisedTask(HigherIsBetter(1000)) with
        {
            ScoreNormalised = [new ConstantTerm { Value = 130m }],
        };

        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResultWithFlight(100m),
            ["B"] = ValidResultWithFlight(-10m),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.Results["A"].RawScore.Should().Be(1130m);  // 1000 + 130
        group.Results["B"].RawScore.Should().Be(30m);    // −100 + 130, above the floor
    }

    // A value just below zero rounds to decimal negative zero, serialised "-0.0";
    // the clamp's `<=` guarantees a literal positive zero.
    [Fact]
    public void Negative_zero_boundary_clamps_to_literal_zero()
    {
        var normalise = new Normalisation
        {
            Direction = NormalisationDirection.HigherIsBetter,
            WinnerScore = 1000,
            Round = new Rounding(RoundingMode.HalfUp, 0.1m),
        };

        var task = MakeNormalisedTask(normalise);
        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResult(100m),
            ["B"] = ValidResult(-0.004m),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.Results["B"].RawScore.Should().Be(0m);
        group.Results["B"].RawScore
            .ToString(System.Globalization.CultureInfo.InvariantCulture)
            .Should().Be("0");
        decimal.IsNegative(group.Results["B"].RawScore).Should().BeFalse();  // a surviving negative zero keeps its sign bit
    }

    [Fact]
    public void A_valid_row_with_no_selected_flights_takes_no_score_normalised_term()
    {
        var task = MakeNormalisedTask(HigherIsBetter(1000)) with
        {
            ScoreNormalised = [new ConstantTerm { Value = 130m }],
        };

        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResultWithFlight(100m),
            ["B"] = new(TaskResultState.Valid, null, 50m),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.Results["B"].RawScore.Should().Be(500m);
        group.NormalisedTermScores["B"].Should().BeEmpty();
    }

    [Fact]
    public void A_task_with_no_score_normalised_terms_records_none_for_a_row_with_a_selected_flight()
    {
        var task = MakeNormalisedTask(HigherIsBetter(1000));
        var results = new Dictionary<string, TaskResult> { ["A"] = ValidResultWithFlight(100m) };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.NormalisedTermScores["A"].Should().BeEmpty();
    }

    // With no Normalisation the raw passes through unchanged, negative included:
    // flooring would change raw-grain semantics.
    [Fact]
    public void No_normalisation_passes_negative_raw_through_unfloored()
    {
        var task = MakeUnnormalisedTask();
        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResult(600m),
            ["B"] = ValidResult(-2026m),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.Results["A"].RawScore.Should().Be(600m);
        group.Results["B"].RawScore.Should().Be(-2026m);
    }

    // ------------------------------------------------------ Group annulment

    [Fact]
    public void Group_annulled_when_valid_count_below_min()
    {
        var task = MakeNormalisedTask(HigherIsBetter(1000)) with
        {
            Group = new ResolvedGroupConstraint(MinPerGroup: 3, MinValidResults: 3),
        };

        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResult(600m),
            ["B"] = ValidResult(500m),  // only 2 valid, min is 3
            ["C"] = NoResultResult(),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.IsAnnulled.Should().BeTrue();
        group.ValidCount.Should().Be(2);
    }

    [Fact]
    public void Group_is_not_annulled_when_valid_count_equals_min()
    {
        var task = MakeNormalisedTask(HigherIsBetter(1000)) with
        {
            Group = new ResolvedGroupConstraint(MinPerGroup: 3, MinValidResults: 3),
        };

        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResult(600m),
            ["B"] = ValidResult(500m),
            ["C"] = ValidResult(400m),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.IsAnnulled.Should().BeFalse();
        group.ValidCount.Should().Be(3);
    }

    // The map carries each row's incoming RawScore through every overwrite branch,
    // with the same key set as Results.

    [Fact]
    public void PreNormalisationScores_pass_through_task_equals_inputs()
    {
        var task = MakeUnnormalisedTask();
        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResult(600m),
            ["B"] = NoResultResult(),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.PreNormalisationScores["A"].Should().Be(600m);
        group.PreNormalisationScores["B"].Should().Be(0m);
        group.PreNormalisationScores.Keys.Should().BeEquivalentTo("A", "B");
    }

    [Fact]
    public void PreNormalisationScores_winner_keeps_input_raw_through_rounding()
    {
        // Same numbers as Normalised_score_rounding_applied: A=400, B=333,
        // B = 1000 × 333 / 400 = 832.5 → HalfUp to 0.1.
        var normalise = new Normalisation
        {
            Direction = NormalisationDirection.HigherIsBetter,
            WinnerScore = 1000,
            Round = new Rounding(RoundingMode.HalfUp, 0.1m),
        };

        var task = MakeNormalisedTask(normalise);
        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResult(400m),
            ["B"] = ValidResult(333m),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.WinnerRef.Should().Be("A");
        group.Results["A"].RawScore.Should().Be(1000m);
        group.Results["B"].RawScore.Should().Be(832.5m);
        group.PreNormalisationScores["A"].Should().Be(400m);
        group.PreNormalisationScores["B"].Should().Be(333m);
        group.PreNormalisationScores.Keys.Should().BeEquivalentTo("A", "B");
    }

    // The record permits a NoResult with a non-zero raw: the zero guard
    // overwrites the final to 0 while the pre-value survives.
    [Fact]
    public void PreNormalisationScores_NoResult_row_keeps_non_zero_input_raw()
    {
        var task = MakeNormalisedTask(HigherIsBetter(1000));
        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResult(600m),
            ["B"] = ValidResult(500m),
            ["C"] = new(TaskResultState.NoResult, null, 7m),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.WinnerRef.Should().Be("A");
        group.Results["C"].RawScore.Should().Be(0m);
        group.PreNormalisationScores["C"].Should().Be(7m);
        group.PreNormalisationScores["A"].Should().Be(600m);
        group.PreNormalisationScores.Keys.Should().BeEquivalentTo("A", "B", "C");
    }

    // Zero-winner guard: results overwritten to 0, pre-values are whatever
    // came in — not special-cased in the map builder (story trap 2).
    [Fact]
    public void PreNormalisationScores_all_NoResult_group_keeps_input_raws()
    {
        var task = MakeNormalisedTask(HigherIsBetter(1000));
        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = NoResultResult(),
            ["B"] = new(TaskResultState.NoResult, null, 9m),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.WinnerRef.Should().BeNull();
        group.Results["A"].RawScore.Should().Be(0m);
        group.Results["B"].RawScore.Should().Be(0m);
        group.PreNormalisationScores["A"].Should().Be(0m);
        group.PreNormalisationScores["B"].Should().Be(9m);
        group.PreNormalisationScores.Keys.Should().BeEquivalentTo("A", "B");
    }

    // The backstopped row's final stays 0 (no division) while its pre-value
    // and the negative winner's survive in the map.
    [Fact]
    public void PreNormalisationScores_LowerIsBetter_backstop_row_keeps_input_raw()
    {
        var task = MakeNormalisedTask(LowerIsBetter(1000));
        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResult(-5m),
            ["B"] = ValidResult(0m),
        };

        var group = NormalisationEngine.Normalise(
            "G1", results.ToImmutableDictionary(), task);

        group.WinnerRef.Should().Be("A");
        group.Results["A"].RawScore.Should().Be(1000m);
        group.Results["B"].RawScore.Should().Be(0m);
        group.PreNormalisationScores["A"].Should().Be(-5m);
        group.PreNormalisationScores["B"].Should().Be(0m);
        group.PreNormalisationScores.Keys.Should().BeEquivalentTo("A", "B");
    }

    // Examples the property misses. ALES 200 landing table (NZ.4.13): 1 m awards 50,
    // added after normalising (NZ.7.4(b)(v)).
    private static readonly ImmutableArray<LookupRow> AlesLandingRows =
    [
        new(0, 0),
        new(1, 50),
        new(2, 45),
        new(3, 40),
        new(4, 35),
        new(5, 30),
        new(6, 25),
        new(7, 20),
        new(8, 15),
        new(9, 10),
        new(10, 5),
        new(null, 0),
    ];

    /// <summary>ALES 200 task D in miniature: the landing lookup is added after
    /// normalising, gated on no damage and no touch (NZ.7.4(c)(iv)–(v)).</summary>
    private static ResolvedTask AlesShapedTask() => new(
        Code: "D", Name: "Thermal Duration",
        Metrics:
        [
            new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" },
            new MetricDefinition { Name = "landingDistance", Kind = MeasuredKind.Number, Unit = "m" },
            new MetricDefinition { Name = "damagedAndNotSafelyFlyable", Kind = MeasuredKind.Flag, WhenNotRecorded = MeasuredValue.Of(false) },
            new MetricDefinition { Name = "touchedByCompetitor", Kind = MeasuredKind.Flag, WhenNotRecorded = MeasuredValue.Of(false) },
            new MetricDefinition { Name = "landedWithin75m", Kind = MeasuredKind.Flag, WhenNotRecorded = MeasuredValue.Of(true) },
        ],
        Flights: new SingleFlight(),
        Timing: new ResolvedTiming(WorkingTimeKind.UntilAllFlightsComplete, null, null, 1),
        Group: null,
        Normalise: new Normalisation { Direction = NormalisationDirection.HigherIsBetter, WinnerScore = 1000 },
        ValidWhen: null,
        FlightValidWhen: null,
        RawScore: null,
        Reflight: null,
        Score: [],
        ScoreNormalised:
        [
            new ConditionalTerm
            {
                When = new AllOf
                {
                    Children =
                    [
                        new Comparison
                        {
                            LeftMetricRef = "damagedAndNotSafelyFlyable",
                            Op = Comparator.EqualTo,
                            RightValue = MeasuredValue.Of(false),
                        },
                        new Comparison
                        {
                            LeftMetricRef = "touchedByCompetitor",
                            Op = Comparator.EqualTo,
                            RightValue = MeasuredValue.Of(false),
                        },
                    ],
                },
                Then = new LookupTerm { MetricRef = "landingDistance", Rows = AlesLandingRows },
            },
        ]);

    // The best raw (595) normalises to 1000 and the 1 m landing adds 50:
    // rawScore 1050 beside preNormalisationScore 595.
    [Fact]
    public void NormalisedTermScores_carry_the_ales_landing_award_of_50()
    {
        var task = AlesShapedTask();
        var results = new Dictionary<string, TaskResult>
        {
            ["Winner"] = ValidResultWithMetrics(
                595m,
                ("flightTime", MeasuredValue.Of(595m)),
                ("landingDistance", MeasuredValue.Of(1m)),
                ("damagedAndNotSafelyFlyable", MeasuredValue.Of(false)),
                ("touchedByCompetitor", MeasuredValue.Of(false))),
            ["Runner"] = ValidResultWithMetrics(
                400m,
                ("flightTime", MeasuredValue.Of(400m)),
                ("landingDistance", MeasuredValue.Of(100m)),
                ("damagedAndNotSafelyFlyable", MeasuredValue.Of(false)),
                ("touchedByCompetitor", MeasuredValue.Of(false))),
        };

        var group = NormalisationEngine.Normalise("G1", results.ToImmutableDictionary(), task);

        group.WinnerRef.Should().Be("Winner");
        group.Results["Winner"].RawScore.Should().Be(1050m);
        group.PreNormalisationScores["Winner"].Should().Be(595m);
        group.NormalisedTermScores.Keys.Should().BeEquivalentTo("Winner", "Runner");

        var carrier = group.NormalisedTermScores["Winner"];
        carrier.Should().ContainSingle();
        var contribution = carrier[0].Should().ContainSingle().Subject;
        contribution.MetricConsumed.Should().Be(1m);
        contribution.Points.Should().Be(50m);
    }

    // A gated-out conditional with no Else contributes the engine's own (0, 0)
    // — still surfaced, never dropped and never a client-side lookup.
    [Fact]
    public void NormalisedTermScores_surface_a_gated_out_terms_engine_zero()
    {
        var task = AlesShapedTask();
        var results = new Dictionary<string, TaskResult>
        {
            ["Solo"] = ValidResultWithMetrics(
                595m,
                ("flightTime", MeasuredValue.Of(595m)),
                ("landingDistance", MeasuredValue.Of(1m)),
                ("damagedAndNotSafelyFlyable", MeasuredValue.Of(false)),
                ("touchedByCompetitor", MeasuredValue.Of(true))),
        };

        var group = NormalisationEngine.Normalise("G1", results.ToImmutableDictionary(), task);

        group.NormalisedTermScores.Keys.Should().BeEquivalentTo("Solo");
        var carrier = group.NormalisedTermScores["Solo"];
        carrier.Should().ContainSingle();
        var contribution = carrier[0].Should().ContainSingle().Subject;
        contribution.MetricConsumed.Should().Be(0m);
        contribution.Points.Should().Be(0m);
    }

    [Fact]
    public void NormalisedTermScores_are_empty_for_a_NoResult_row()
    {
        var task = AlesShapedTask();
        var results = new Dictionary<string, TaskResult>
        {
            ["Winner"] = ValidResultWithMetrics(
                595m,
                ("flightTime", MeasuredValue.Of(595m)),
                ("landingDistance", MeasuredValue.Of(1m)),
                ("damagedAndNotSafelyFlyable", MeasuredValue.Of(false)),
                ("touchedByCompetitor", MeasuredValue.Of(false))),
            ["Absent"] = NoResultResult(),
        };

        var group = NormalisationEngine.Normalise("G1", results.ToImmutableDictionary(), task);

        group.NormalisedTermScores.Keys.Should().BeEquivalentTo("Winner", "Absent");
        group.NormalisedTermScores["Absent"].Should().BeEmpty();
        group.NormalisedTermScores["Winner"].Should().NotBeEmpty();
    }

    // The all-zero-winner guard zeroes the group before step 7, so every
    // row carries an empty array, never a synthesised zero.
    [Fact]
    public void NormalisedTermScores_are_empty_for_an_all_zero_winner_group()
    {
        var task = AlesShapedTask();
        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResultWithMetrics(
                0m,
                ("flightTime", MeasuredValue.Of(0m)),
                ("landingDistance", MeasuredValue.Of(1m)),
                ("damagedAndNotSafelyFlyable", MeasuredValue.Of(false)),
                ("touchedByCompetitor", MeasuredValue.Of(false))),
            ["B"] = ValidResultWithMetrics(
                0m,
                ("flightTime", MeasuredValue.Of(0m)),
                ("landingDistance", MeasuredValue.Of(1m)),
                ("damagedAndNotSafelyFlyable", MeasuredValue.Of(false)),
                ("touchedByCompetitor", MeasuredValue.Of(false))),
        };

        var group = NormalisationEngine.Normalise("G1", results.ToImmutableDictionary(), task);

        group.NormalisedTermScores.Keys.Should().BeEquivalentTo("A", "B");
        group.NormalisedTermScores.Values.Should().OnlyContain(carrier => carrier.IsEmpty);
    }

    // A task with no Normalisation passes raw scores through and never reaches
    // step 7, even when it declares ScoreNormalised terms.
    [Fact]
    public void NormalisedTermScores_are_empty_for_a_pass_through_task()
    {
        var task = MakeUnnormalisedTask() with
        {
            ScoreNormalised = [new ConstantTerm { Value = 50m }],
        };

        var results = new Dictionary<string, TaskResult>
        {
            ["A"] = ValidResultWithMetrics(600m, ("flightTime", MeasuredValue.Of(600m))),
            ["B"] = ValidResultWithMetrics(500m, ("flightTime", MeasuredValue.Of(500m))),
        };

        var group = NormalisationEngine.Normalise("G1", results.ToImmutableDictionary(), task);

        group.NormalisedTermScores.Keys.Should().BeEquivalentTo("A", "B");
        group.NormalisedTermScores.Values.Should().OnlyContain(carrier => carrier.IsEmpty);
    }

    // A flight zeroed by flightValidWhen stays selected, so step 7 evaluates its
    // ScoreNormalised terms beside its empty pre-normalisation terms.
    [Fact]
    public void Flight_gate_zeroed_flight_keeps_its_evaluated_normalised_terms_beside_empty_pre_normalisation_terms()
    {
        var task = AlesShapedTask() with
        {
            ScoreNormalised = [new ConstantTerm { Value = 50m }],
            FlightValidWhen = new Comparison
            {
                LeftMetricRef = "landedWithin75m",
                Op = Comparator.EqualTo,
                RightValue = MeasuredValue.Of(true),
            },
        };

        var zeroed = FlightInterpreter.Interpret(
            task, 1,
            new Dictionary<string, MeasuredValue>
            {
                ["flightTime"] = MeasuredValue.Of(595m),
                ["landingDistance"] = MeasuredValue.Of(1m),
                ["damagedAndNotSafelyFlyable"] = MeasuredValue.Of(false),
                ["touchedByCompetitor"] = MeasuredValue.Of(false),
                ["landedWithin75m"] = MeasuredValue.Of(false),
            });

        zeroed.Score.Should().Be(0m);
        zeroed.TermContributions.Should().BeEmpty();

        var results = new Dictionary<string, TaskResult>
        {
            ["Solo"] = new(
                TaskResultState.Valid,
                new SelectedFlights([zeroed], new Dictionary<int, decimal?>()),
                595m),
        };

        var group = NormalisationEngine.Normalise("G1", results.ToImmutableDictionary(), task);

        group.NormalisedTermScores.Keys.Should().BeEquivalentTo("Solo");
        var carrier = group.NormalisedTermScores["Solo"];
        carrier.Should().ContainSingle();
        carrier[0].Should().ContainSingle().Which.Points.Should().Be(50m);
    }

    // ------------------------------------------------------ helpers

    private static TaskResult ValidResult(decimal rawScore) => new(
        TaskResultState.Valid,
        new SelectedFlights(
            [],
            new Dictionary<int, decimal?>()),
        rawScore);

    // One valid result carrying a single selected flight with empty metrics —
    // enough for a ConstantTerm ScoreNormalised term to contribute once.
    private static TaskResult ValidResultWithFlight(decimal rawScore) => new(
        TaskResultState.Valid,
        new SelectedFlights(
            [new InterpretedFlight(
                new FlightResult(
                    FlightResultState.Valid,
                    new ResolvedMeasurements(new Dictionary<string, MeasuredValue>())),
                Score: 0m,
                TermContributions: new Dictionary<int, TermContribution>())],
            new Dictionary<int, decimal?>()),
        rawScore);

    // One valid result carrying a single selected flight with the given resolved
    // metrics — the shape step 7 evaluates ScoreNormalised terms against.
    private static TaskResult ValidResultWithMetrics(
        decimal rawScore,
        params (string Metric, MeasuredValue Value)[] measurements)
    {
        var metrics = new Dictionary<string, MeasuredValue>(StringComparer.Ordinal);
        foreach (var (metric, value) in measurements)
            metrics[metric] = value;

        return new TaskResult(
            TaskResultState.Valid,
            new SelectedFlights(
                [new InterpretedFlight(
                    new FlightResult(
                        FlightResultState.Valid,
                        new ResolvedMeasurements(metrics)),
                    Score: 0m,
                    TermContributions: new Dictionary<int, TermContribution>())],
                new Dictionary<int, decimal?>()),
            rawScore);
    }

    private static TaskResult NoResultResult() => new(
        TaskResultState.NoResult, null, 0m);

    private static Normalisation HigherIsBetter(int winnerScore) => new()
    {
        Direction = NormalisationDirection.HigherIsBetter,
        WinnerScore = winnerScore,
    };

    private static Normalisation LowerIsBetter(int winnerScore) => new()
    {
        Direction = NormalisationDirection.LowerIsBetter,
        WinnerScore = winnerScore,
    };

    private static ResolvedTask MakeNormalisedTask(Normalisation norm) => new(
        Code: "T", Name: "Test",
        Metrics: [],
        Flights: new AllFlights(),
        Timing: new ResolvedTiming(WorkingTimeKind.Fixed, null, null, null),
        Group: null,
        Normalise: norm,
        ValidWhen: null,
        FlightValidWhen: null,
        RawScore: null,
        Reflight: null,
        Score: [],
        ScoreNormalised: []
    );

    private static ResolvedTask MakeUnnormalisedTask() => new(
        Code: "T", Name: "Test",
        Metrics: [],
        Flights: new AllFlights(),
        Timing: new ResolvedTiming(WorkingTimeKind.Fixed, null, null, null),
        Group: null,
        Normalise: null,
        ValidWhen: null,
        FlightValidWhen: null,
        RawScore: null,
        Reflight: null,
        Score: [],
        ScoreNormalised: []
    );
}
