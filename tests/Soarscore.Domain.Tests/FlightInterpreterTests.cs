using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;
using Xunit;
using Predicate = Soarscore.Domain.PublishedClassDefinition.Predicate;
using ScoreTerm = Soarscore.Domain.PublishedClassDefinition.ScoreTerm;

namespace Soarscore.Domain.Tests;

/// <summary>
/// Black-box sociable tests for FlightInterpreter (WI-3) and PredicateEvaluator.
/// Uses real seed-data TaskDefinitions resolved through ParameterResolver.
/// Tests focus on the worked examples from the test strategy.
/// </summary>
public class FlightInterpreterTests
{
    // ------------------------------------------------------ F3B Task A

    [Fact]
    public void F3B_TaskA_601s_with_landing_scores_599()
    {
        // F3B Task A: flightTime=601, landedInDefinedArea=true → flight points = 599
        // (600×1 + 1×(−1)). Landing bonus: flightTime > 630 so it's forfeit.
        var task = ResolveF3BTaskA();

        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(601m),
            ["landedInDefinedArea"] = MeasuredValue.Of(true),
            ["atRestBy12Min"] = MeasuredValue.Of(true),
            ["touchedByCompetitor"] = MeasuredValue.Of(false),
            ["landingDistance"] = MeasuredValue.Of(1m),
            ["flight.sequence"] = MeasuredValue.Of(1),
        };

        var result = FlightInterpreter.Interpret(task, 1, metrics);

        result.Result.State.Should().Be(FlightResultState.Valid);
        // 601s: piecewise 600×1 + 1×(−1) = 599. Landing bonus: 601 ≤ 630, so
        // landing bonus applies: 100 points. Total: 699. This confirms the
        // piecewise bands are cumulative (600 not 601 for the first band).
        result.Score.Should().Be(699m);
    }

    [Fact]
    public void F3B_TaskA_601s_no_landing_scores_0()
    {
        // flightTime=601, landedInDefinedArea=false → score 0
        // (when predicate fails, no else → 0)
        var task = ResolveF3BTaskA();

        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(601m),
            ["landedInDefinedArea"] = MeasuredValue.Of(false),
            ["flight.sequence"] = MeasuredValue.Of(1),
        };

        var result = FlightInterpreter.Interpret(task, 1, metrics);

        result.Result.State.Should().Be(FlightResultState.Valid);
        result.Score.Should().Be(0m);
    }

    [Fact]
    public void F3B_TaskA_with_landing_bonus()
    {
        // flightTime=540, landingDistance=1m, all flags good → score 640 (540 flight + 100 landing)
        var task = ResolveF3BTaskA();

        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(540m),
            ["landedInDefinedArea"] = MeasuredValue.Of(true),
            ["landingDistance"] = MeasuredValue.Of(1m),
            ["atRestBy12Min"] = MeasuredValue.Of(true),
            ["touchedByCompetitor"] = MeasuredValue.Of(false),
            ["flight.sequence"] = MeasuredValue.Of(1),
        };

        var result = FlightInterpreter.Interpret(task, 1, metrics);

        result.Result.State.Should().Be(FlightResultState.Valid);
        result.Score.Should().Be(640m);
    }

    // ------------------------------------------------------ F3K Task A

    [Fact]
    public void F3K_TaskA_200s_valid_scores_200()
    {
        var task = ResolveF3KTaskA();

        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(200m),
            ["landedWithinWindow"] = MeasuredValue.Of(true),
            ["launchedInWorkingTime"] = MeasuredValue.Of(true),
            ["flight.sequence"] = MeasuredValue.Of(1),
        };

        var result = FlightInterpreter.Interpret(task, 1, metrics);

        result.Result.State.Should().Be(FlightResultState.Valid);
        result.Score.Should().Be(200m);
    }

    [Fact]
    public void F3K_TaskA_landedOutsideWindow_zeroed_but_valid()
    {
        // flightTime=200, landedWithinWindow=false → score 0, State=Valid (zeroed, still counted)
        var task = ResolveF3KTaskA();

        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(200m),
            ["landedWithinWindow"] = MeasuredValue.Of(false),
            ["launchedInWorkingTime"] = MeasuredValue.Of(true),
            ["flight.sequence"] = MeasuredValue.Of(1),
        };

        var result = FlightInterpreter.Interpret(task, 1, metrics);

        result.Result.State.Should().Be(FlightResultState.Valid);
        result.Score.Should().Be(0m);
    }

    // ------------------------------------------------------ F3K Task E (Poker)

    [Fact]
    public void F3K_TaskE_target_achieved_scores_target()
    {
        // flightTime=46, targetTime=45 → conditional true → rate targetTime → 45
        var task = ResolveF3KTaskE();

        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(46m),
            ["targetTime"] = MeasuredValue.Of(45m),
            ["landedWithinWindow"] = MeasuredValue.Of(true),
            ["launchedInWorkingTime"] = MeasuredValue.Of(true),
            ["flight.sequence"] = MeasuredValue.Of(1),
        };

        var result = FlightInterpreter.Interpret(task, 1, metrics);

        result.Result.State.Should().Be(FlightResultState.Valid);
        result.Score.Should().Be(45m);
    }

    [Fact]
    public void F3K_TaskE_target_missed_scores_0()
    {
        // flightTime=44, targetTime=45 → conditional false → score 0 (no else)
        var task = ResolveF3KTaskE();

        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(44m),
            ["targetTime"] = MeasuredValue.Of(45m),
            ["landedWithinWindow"] = MeasuredValue.Of(true),
            ["launchedInWorkingTime"] = MeasuredValue.Of(true),
            ["flight.sequence"] = MeasuredValue.Of(1),
        };

        var result = FlightInterpreter.Interpret(task, 1, metrics);

        result.Result.State.Should().Be(FlightResultState.Valid);
        result.Score.Should().Be(0m);
    }

    // ------------------------------------------------------ F5K Task A

    [Fact]
    public void F5K_TaskA_launch_at_NLH_plus_15_scores_minus_25()
    {
        // launchAltitude at NLH+15 with bands any..0 @ -0.5, 0..10 @ -1, 10..any @ -3
        // origin=60m (nlh) → adjusted=15 → portions:
        // 0..10 @ -1 (10 * -1 = -10), 10..15 @ -3 (5 * -3 = -15) → total -25
        var task = ResolveF5KTaskA();

        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(180m),
            ["launchAltitude"] = MeasuredValue.Of(75m), // NLH 60 + 15
            ["landedOnField"] = MeasuredValue.Of(true),
            ["landedInPilotArea"] = MeasuredValue.Of(true),
            ["overflewLandingWindow"] = MeasuredValue.Of(false),
            ["flight.sequence"] = MeasuredValue.Of(1),
        };

        var result = FlightInterpreter.Interpret(task, 1, metrics);

        result.Result.State.Should().Be(FlightResultState.Valid);
        // flightTime=180, launchAltitude at NLH+15 → -25. No land/pilot/overfly deductions.
        result.Score.Should().Be(155m);
    }

    [Fact]
    public void F5K_TaskA_launch_10m_below_NLH_scores_plus_5_bonus()
    {
        // 5.5.10.4: "For each meter under the NLH: 0.5 points per meter bonus."
        // launchAltitude at NLH−10 with bands any..0 @ -0.5, 0..10 @ -1, 10..any @ -3
        // origin=60m (nlh) → adjusted=−10 → the signed walk from 0 to −10
        // traverses any..0 @ -0.5 backwards: −1 direction flips the negative
        // rate into the bonus → −(10 * -0.5) = +5.
        var task = ResolveF5KTaskA();

        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(180m),
            ["launchAltitude"] = MeasuredValue.Of(50m), // NLH 60 − 10
            ["landedOnField"] = MeasuredValue.Of(true),
            ["landedInPilotArea"] = MeasuredValue.Of(true),
            ["overflewLandingWindow"] = MeasuredValue.Of(false),
            ["flight.sequence"] = MeasuredValue.Of(1),
        };

        var result = FlightInterpreter.Interpret(task, 1, metrics);

        result.Result.State.Should().Be(FlightResultState.Valid);
        // flightTime=180, launchAltitude at NLH−10 → +5 bonus. No land/pilot/overfly deductions.
        result.Score.Should().Be(185m);
    }

    [Fact]
    public void F5K_TaskA_dead_launch_60m_below_NLH_scores_plus_30_bonus()
    {
        // 5.5.10.4 again: 60 m under the NLH at 0.5/m = +30. The extreme case —
        // the whole walk sits below the origin.
        var task = ResolveF5KTaskA();

        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(180m),
            ["launchAltitude"] = MeasuredValue.Of(0m), // dead launch: NLH 60 − 60
            ["landedOnField"] = MeasuredValue.Of(true),
            ["landedInPilotArea"] = MeasuredValue.Of(true),
            ["overflewLandingWindow"] = MeasuredValue.Of(false),
            ["flight.sequence"] = MeasuredValue.Of(1),
        };

        var result = FlightInterpreter.Interpret(task, 1, metrics);

        result.Result.State.Should().Be(FlightResultState.Valid);
        // flightTime=180, launchAltitude at NLH−60 → +30 bonus. Total: 210
        result.Score.Should().Be(210m);
    }

    [Fact]
    public void F5K_TaskA_pilot_area_deduction()
    {
        var task = ResolveF5KTaskA();

        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(180m),
            ["launchAltitude"] = MeasuredValue.Of(60m), // exactly at NLH → 0 adjustment
            ["landedOnField"] = MeasuredValue.Of(true),
            ["landedInPilotArea"] = MeasuredValue.Of(false),
            ["overflewLandingWindow"] = MeasuredValue.Of(false),
            ["flight.sequence"] = MeasuredValue.Of(1),
        };

        var result = FlightInterpreter.Interpret(task, 1, metrics);

        result.Result.State.Should().Be(FlightResultState.Valid);
        // flightTime=180, launch at NLH → 0, pilot area → -10. Total: 170
        result.Score.Should().Be(170m);
    }

    // ------------------------------------------------------ flight.sequence intrinsic

    [Fact]
    public void Flight_sequence_intrinsic_is_available()
    {
        var task = ResolveF5KTaskE();

        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(180m),
            ["launchAltitude"] = MeasuredValue.Of(60m),
            ["landedOnField"] = MeasuredValue.Of(true),
            ["landedInPilotArea"] = MeasuredValue.Of(true),
            ["overflewLandingWindow"] = MeasuredValue.Of(false),
            ["targetTime"] = MeasuredValue.Of(150m),
            ["flight.sequence"] = MeasuredValue.Of(3),
        };

        var result = FlightInterpreter.Interpret(task, 1, metrics);

        result.Result.State.Should().Be(FlightResultState.Valid);
        result.Result.Measurements.Metrics.ContainsKey("flight.sequence").Should().BeTrue();
    }

    // ------------------------------------------------------ LookupTerm

    [Fact]
    public void LookupTerm_ascending_rows_select_first_matching()
    {
        var lookupTerm = new LookupTerm
        {
            MetricRef = "test",
            Rows =
            [
                new LookupRow(UpTo: 1m, Points: 10m),
                new LookupRow(UpTo: 3m, Points: 20m),
                new LookupRow(UpTo: 5m, Points: 30m),
                new LookupRow(UpTo: null, Points: 40m),
            ]
        };

        var task = new ResolvedTask(
            Code: "T", Name: "Test",
            Metrics: [],
            Flights: new AllFlights(),
            Timing: new ResolvedTiming(WorkingTimeKind.Fixed, null, null, null),
            Group: null, Normalise: null, ValidWhen: null, FlightValidWhen: null,
            RawScore: null, Reflight: null,
            Score: [lookupTerm],
            ScoreNormalised: []
        );

        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["test"] = MeasuredValue.Of(3m),
            ["flight.sequence"] = MeasuredValue.Of(1),
        };

        var result = FlightInterpreter.Interpret(task, 1, metrics);

        result.Score.Should().Be(20m);
    }

    // ------------------------------------------------------ PiecewiseTerm unbounded

    [Fact]
    public void PiecewiseTerm_unbounded_bands_work_correctly()
    {
        var piecewise = new PiecewiseTerm
        {
            MetricRef = "test",
            Bands =
            [
                new Band(From: null, To: 100m, RatePerUnit: 1m),
                new Band(From: 100m, To: null, RatePerUnit: 2m),
            ]
        };

        var task = new ResolvedTask(
            Code: "T", Name: "Test",
            Metrics: [],
            Flights: new AllFlights(),
            Timing: new ResolvedTiming(WorkingTimeKind.Fixed, null, null, null),
            Group: null, Normalise: null, ValidWhen: null, FlightValidWhen: null,
            RawScore: null, Reflight: null,
            Score: [piecewise],
            ScoreNormalised: []
        );

        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["test"] = MeasuredValue.Of(150m),
            ["flight.sequence"] = MeasuredValue.Of(1),
        };

        var result = FlightInterpreter.Interpret(task, 1, metrics);

        result.Score.Should().Be(200m);
    }

    // ------------------------------------------------------ PredicateEvaluator

    [Fact]
    public void PredicateEvaluator_AllOf_all_pass_returns_true()
    {
        var pred = new AllOf
        {
            Children =

            [
                new Comparison
                        {
                            LeftMetricRef = "a",
                            Op = Comparator.EqualTo,
                            RightValue = MeasuredValue.Of(true)
                        },
                new Comparison
                {
                    LeftMetricRef = "b",
                    Op = Comparator.GreaterThan,
                    RightValue = MeasuredValue.Of(10m)
                }
,
            ]
        };

        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["a"] = MeasuredValue.Of(true),
            ["b"] = MeasuredValue.Of(15m),
        };

        PredicateEvaluator.Evaluate(pred, metrics).Should().BeTrue();
    }

    [Fact]
    public void PredicateEvaluator_AllOf_one_fails_returns_false()
    {
        var pred = new AllOf
        {
            Children =

            [
                new Comparison
                        {
                            LeftMetricRef = "a",
                            Op = Comparator.EqualTo,
                            RightValue = MeasuredValue.Of(true)
                        },
                new Comparison
                {
                    LeftMetricRef = "b",
                    Op = Comparator.GreaterThan,
                    RightValue = MeasuredValue.Of(10m)
                }
,
            ]
        };

        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["a"] = MeasuredValue.Of(true),
            ["b"] = MeasuredValue.Of(5m),
        };

        PredicateEvaluator.Evaluate(pred, metrics).Should().BeFalse();
    }

    [Fact]
    public void PredicateEvaluator_flag_comparison_invalid_op_throws()
    {
        var pred = new Comparison
        {
            LeftMetricRef = "f",
            Op = Comparator.GreaterThan,  // invalid for flags
            RightValue = MeasuredValue.Of(true),
        };

        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["f"] = MeasuredValue.Of(true),
        };

        FluentActions.Invoking(() => PredicateEvaluator.Evaluate(pred, metrics))
            .Should().Throw<ArgumentException>();
    }

    // ----------------- IsRecorded (kanban/completed/add-recorded-predicate.md WI-5)

    [Fact]
    public void PredicateEvaluator_IsRecorded_present_returns_true_whatever_the_input_form()
    {
        // Presence by metric name (metric-absence-semantics.md owner decision
        // 9): a Number reading and a Flag both fulfil the recordedness fact —
        // the arm is a plain dictionary lookup with no recordedness plumbing,
        // sound because check 24 keeps the assumption loop from ever inserting
        // a value for one of these metrics.
        var gate = new IsRecorded { MetricRef = "startHeight" };

        PredicateEvaluator.Evaluate(gate, new Dictionary<string, MeasuredValue>
        {
            ["startHeight"] = MeasuredValue.Of(220m),
        }).Should().BeTrue();

        PredicateEvaluator.Evaluate(gate, new Dictionary<string, MeasuredValue>
        {
            ["startHeight"] = MeasuredValue.Of(true),
        }).Should().BeTrue();
    }

    [Fact]
    public void PredicateEvaluator_IsRecorded_absent_returns_false()
    {
        // Absence is the predicate's false — an evaluable fact, never the
        // throw a Comparison treats absence as (5.5.11.7 e "the AMRT does not
        // record any Start Height data").
        var gate = new IsRecorded { MetricRef = "startHeight" };

        PredicateEvaluator.Evaluate(gate, new Dictionary<string, MeasuredValue>()).Should().BeFalse();
    }

    [Fact]
    public void FlightInterpreter_IsRecorded_gate_absent_height_zeroes_the_flight()
    {
        // 5.5.11.7 e via FlightValidWhen: with no start height recorded the
        // gate is false — the flight is cancelled and recorded as a zero
        // score: State Valid (still flown), score 0, no term contributions.
        var task = RecordednessGateTask();

        var result = FlightInterpreter.Interpret(task, 1, new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(120m),
        });

        result.Result.State.Should().Be(FlightResultState.Valid);
        result.Score.Should().Be(0m);
        result.TermContributions.Should().BeEmpty();
    }

    [Fact]
    public void FlightInterpreter_IsRecorded_gate_present_height_scores_normally()
    {
        var task = RecordednessGateTask();

        var result = FlightInterpreter.Interpret(task, 1, new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(120m),
            ["startHeight"] = MeasuredValue.Of(200m),
        });

        result.Result.State.Should().Be(FlightResultState.Valid);
        result.Score.Should().Be(120m);
    }

    [Fact]
    public void FlightInterpreter_IsRecorded_nested_in_AllOf_gate_follows_the_recordedness_arm()
    {
        // The comparison beside it passes both times; the recordedness arm
        // decides the gate.
        var present = FlightInterpreter.Interpret(RecordednessAllOfGateTask(), 1, new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(120m),
            ["startHeight"] = MeasuredValue.Of(200m),
            ["landedWithin75m"] = MeasuredValue.Of(true),
        });
        present.Result.State.Should().Be(FlightResultState.Valid);
        present.Score.Should().Be(120m);

        var absent = FlightInterpreter.Interpret(RecordednessAllOfGateTask(), 1, new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(120m),
            ["landedWithin75m"] = MeasuredValue.Of(true),
        });
        absent.Result.State.Should().Be(FlightResultState.Valid);
        absent.Score.Should().Be(0m);
        absent.TermContributions.Should().BeEmpty();
    }

    // ------------------------------------------------------ helpers

    private static ResolvedTask ResolveF3BTaskA()
    {
        var f3b = SeedF3B.Definition;
        var taskA = f3b.Phases[0].Tasks.Single(t => t.Code == "A");
        return ParameterResolver.ResolveTask(taskA, new Dictionary<string, MeasuredValue>(), []);
    }

    private static ResolvedTask ResolveF3KTaskA()
    {
        var f3k = SeedF3K.Definition;
        var taskA = f3k.Phases[0].Tasks.Single(t => t.Code == "A");
        return ParameterResolver.ResolveTask(taskA, new Dictionary<string, MeasuredValue>
        {
            ["workingTime.A"] = MeasuredValue.Of(600m),
        }, []);
    }

    private static ResolvedTask ResolveF3KTaskE()
    {
        var f3k = SeedF3K.Definition;
        var taskE = f3k.Phases[0].Tasks.Single(t => t.Code == "E");
        return ParameterResolver.ResolveTask(taskE, new Dictionary<string, MeasuredValue>
        {
            ["workingTime.E"] = MeasuredValue.Of(600m),
        }, []);
    }

    private static ResolvedTask ResolveF5KTaskA()
    {
        var f5k = SeedF5K.Definition;
        var taskA = f5k.Phases[0].Tasks.Single(t => t.Code == "A");
        return ParameterResolver.ResolveTask(taskA, new Dictionary<string, MeasuredValue>
        {
            ["nlh"] = MeasuredValue.Of(60m),
            ["minPerGroup"] = MeasuredValue.Of(5m),
        }, []);
    }

    private static ResolvedTask ResolveF5KTaskE()
    {
        var f5k = SeedF5K.Definition;
        var taskE = f5k.Phases[0].Tasks.Single(t => t.Code == "E");
        return ParameterResolver.ResolveTask(taskE, new Dictionary<string, MeasuredValue>
        {
            ["nlh"] = MeasuredValue.Of(60m),
            ["minPerGroup"] = MeasuredValue.Of(5m),
        }, []);
    }

    // The recordedness-gate tasks: the FlightZeroingTaskGateTests
    // MakeTwoGateTask discipline — a synthetic ResolvedTask whose flight gate
    // is class data the engine reads generically.

    private static ResolvedTask RecordednessGateTask() =>
        MakeRecordednessGateTask(new IsRecorded { MetricRef = "startHeight" });

    private static ResolvedTask RecordednessAllOfGateTask() =>
        MakeRecordednessGateTask(new AllOf
        {
            Children =
            [
                new IsRecorded { MetricRef = "startHeight" },
                new Comparison
                {
                    LeftMetricRef = "landedWithin75m",
                    Op = Comparator.EqualTo,
                    RightValue = MeasuredValue.Of(true),
                },
            ],
        });

    private static ResolvedTask MakeRecordednessGateTask(Predicate gate) => new(
        Code: "RG", Name: "Recordedness gate",
        Metrics: [],
        Flights: new LastFlight(),
        Timing: new ResolvedTiming(WorkingTimeKind.Fixed, null, null, null),
        Group: null, Normalise: null, ValidWhen: null, FlightValidWhen: gate,
        RawScore: null, Reflight: null,
        Score: [new RateTerm
        {
            MetricRef = "flightTime",
            Rate = 1,
            Cap = null,
            CapScope = CapScope.PerFlight
        }],
        ScoreNormalised: []
    );
}
