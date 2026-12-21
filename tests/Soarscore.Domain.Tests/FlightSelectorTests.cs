using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Black-box tests for flight selection, target assignment, validWhen, PerTask
/// caps, rounding and capture-order independence through ScoreGroup.</summary>
public class FlightSelectorTests
{
    // ------------------------------------------------------ LastFlight selection

    [Fact]
    public void LastFlight_selection_keeps_only_last()
    {
        var task = ResolveF3KTaskA();
        var flights = CreateFlights(task, [100m, 200m, 300m]);

        var result = FlightSelector.SelectAndScore(
            null, task, flights);

        result.State.Should().Be(TaskResultState.Valid);
        result.RawScore.Should().Be(300m);
        result.Selection.Should().NotBeNull();
        result.Selection!.Flights.Should().ContainSingle();
    }

    // ------------------------------------------------------ SingleFlight selection

    [Fact]
    public void SingleFlight_selection_scores_the_one_flight()
    {
        // One flight per round, period (F5J 5.5.11.5 b, F3F.1.5, NZ.3.6(a)):
        // well-formed data holds a single complete flight and it scores whole.
        var task = MakeSingleFlightTask();
        var flights = CreateFlights(task, [250m]);

        var result = FlightSelector.SelectAndScore(
            null, task, flights);

        result.State.Should().Be(TaskResultState.Valid);
        result.RawScore.Should().Be(250m);
        result.Selection.Should().NotBeNull();
        result.Selection!.Flights.Should().ContainSingle();
    }

    [Fact]
    public void SingleFlight_selection_with_surplus_flights_keeps_the_last_without_moving_a_score()
    {
        // A surplus flight predates the MaxLaunches = 1 limit, never a re-flight (those are
        // separate Entries): keeping the last matches LastFlight, so no score moves.
        var task = MakeSingleFlightTask();
        var flights = CreateFlights(task, [100m, 200m, 300m]);

        var result = FlightSelector.SelectAndScore(
            null, task, flights);

        result.State.Should().Be(TaskResultState.Valid);
        result.RawScore.Should().Be(300m);
        result.Selection!.Flights.Should().ContainSingle();
    }

    private static ResolvedTask MakeSingleFlightTask()
    {
        return ResolveF3KTaskA() with
        {
            Flights = new SingleFlight(),
            ValidWhen = null,
            FlightValidWhen = null,
            // Remove 300s cap so flights score their full flight time
            Score = [new RateTerm
            {
                MetricRef = "flightTime",
                Rate = 1,
                Cap = null,
                CapScope = CapScope.PerFlight,
            }],
        };
    }

    // ------------------------------------------------------ LastNFlights

    [Fact]
    public void LastNFlights_2_keeps_last_two()
    {
        var task = MakeLastNTask(2);
        var flights = CreateFlights(task, [100m, 200m, 300m, 400m]);

        var result = FlightSelector.SelectAndScore(
            null, task, flights);

        result.State.Should().Be(TaskResultState.Valid);
        result.RawScore.Should().Be(700m); // 300 + 400
    }

    // ------------------------------------------------------ AllFlights

    [Fact]
    public void AllFlights_selects_all_flights()
    {
        var task = MakeAllFlightsTask();
        var flights = CreateFlights(task, [100m, 200m, 300m]);

        var result = FlightSelector.SelectAndScore(
            null, task, flights);

        result.State.Should().Be(TaskResultState.Valid);
        result.RawScore.Should().Be(600m); // 100 + 200 + 300
    }

    // ------------------------------------------------------ BestNFlights by score

    [Fact]
    public void BestNFlights_3_by_score_keeps_best_3()
    {
        var task = MakeBestNByScoreTask(3);
        var flights = CreateFlights(task, [50m, 150m, 100m, 200m]);

        var result = FlightSelector.SelectAndScore(
            null, task, flights);

        result.State.Should().Be(TaskResultState.Valid);
        // Best 3 by score: 200, 150, 100 = 450
        result.RawScore.Should().Be(450m);
    }

    // ------------------------------------------------------ F5K Task A/D any-order pairing

    [Fact]
    public void F5K_TaskA_any_order_targets_pair_by_longest_flight_not_best_score()
    {
        // Any-order targets pair with the LONGEST flights, so Task A/D rank by flightTime;
        // a launch penalty can push a long flight's score below a short one's.
        var task = ResolveF5KTaskA();

        var flights = new List<InterpretedFlight>
        {
            // 240 s at NLH+50: 10 × 1.0 + 40 × 3.0 = 130 deduction → 110,
            // below the clean 180 s flight's score though the longest flight.
            InterpretFlight(task, 1, flightTime: 240m, launchAltitude: 110m),
            InterpretFlight(task, 2, flightTime: 180m, launchAltitude: 60m),
            InterpretFlight(task, 3, flightTime: 120m, launchAltitude: 60m),
            InterpretFlight(task, 4, flightTime: 55m, launchAltitude: 60m),
        };

        var result = FlightSelector.SelectAndScore(
            null, task, [.. flights]);

        result.State.Should().Be(TaskResultState.Valid);
        // Longest first scores 110, 180, 120, 55, under the 599 cap. Score-ranked, the
        // long flight would take the 120 target and land on -10.
        result.Selection!.Flights.Select(f => f.Score).Should().Equal(110m, 180m, 120m, 55m);
        result.RawScore.Should().Be(465m);
    }

    // ------------------------------------------------------ F3K Task E Poker

    [Fact]
    public void F3K_TaskE_Poker_best_3_by_score()
    {
        // F3K.11.5: an achieved target credits the target and the best 3 count:
        // flights 45, 0, 50, 47 give 50 + 47 + 45 = 142.
        var task = ResolveF3KTaskE();

        var flights = new List<InterpretedFlight>
        {
            // Flight 1: achieved 45
            InterpretFlight(task, 1, flightTime: 47m, targetTime: 45m),
            // Flight 2: missed
            InterpretFlight(task, 2, flightTime: 30m, targetTime: 60m),
            // Flight 3: achieved 50
            InterpretFlight(task, 3, flightTime: 52m, targetTime: 50m),
            // Flight 4: achieved 47
            InterpretFlight(task, 4, flightTime: 50m, targetTime: 47m),
        };

        var result = FlightSelector.SelectAndScore(
            null, task, [.. flights]);

        result.State.Should().Be(TaskResultState.Valid);
        result.RawScore.Should().Be(142m);
    }

    // ------------------------------------------------------ validWhen

    [Fact]
    public void ValidWhen_failing_returns_NoResult()
    {
        // F3B Task C has validWhen on courseCompleted and landedInDefinedArea
        var task = ResolveF3BTaskC();

        // Flight with courseCompleted=false → validWhen fails
        var flights = new List<InterpretedFlight>
        {
            InterpretFlight(task, 1, courseTime: 45m, courseCompleted: false, landedInDefinedArea: true),
        };

        var result = FlightSelector.SelectAndScore(
            null, task, [.. flights]);

        result.State.Should().Be(TaskResultState.NoResult);
        result.RawScore.Should().Be(0m);
        result.Selection.Should().BeNull();
    }

    // ------------------------------------------------------ Empty flights

    [Fact]
    public void Empty_flights_returns_NoResult()
    {
        var task = ResolveF3KTaskA();

        var result = FlightSelector.SelectAndScore(
            null, task,
            []);

        result.State.Should().Be(TaskResultState.NoResult);
        result.RawScore.Should().Be(0m);
    }

    // One real task per positional selection kind, with the raw score of [100.5, 300.75, 250.25].
    // ScoreGroup's RawScore is normalised, so the raw value is read from the selection.
    private static readonly IReadOnlyList<(TaskDefinition Task, ClassDefinition ClassDef, IReadOnlyDictionary<string, MeasuredValue> Bindings, decimal ExpectedRawScore)>
        PositionalTaskCases =
        [
            (F3KTask("A"), SeedF3K.Definition,
                new Dictionary<string, MeasuredValue> { ["workingTime.A"] = MeasuredValue.Of(600m) },
                250.25m),
            (F3KTask("B"), SeedF3K.Definition,
                new Dictionary<string, MeasuredValue>
                {
                    ["workingTime.B"] = MeasuredValue.Of(600m),
                    ["maxFlight.B"] = MeasuredValue.Of(240m),
                },
                480m),
            (F3KTask("M"), SeedF3K.Definition,
                new Dictionary<string, MeasuredValue>(),
                650.75m),
        ];

    /// <summary>Selection is capture-order independent: shuffled events score through ScoreGroup
    /// the same as launch order, for every positional selection kind in the corpus.</summary>
    [Fact]
    public void Selection_is_capture_order_independent_for_every_positional_kind()
    {
        (from caseIndex in Gen.Int[0, PositionalTaskCases.Count - 1]
         from order in Gen.Shuffle(LaunchOrder)
         select (caseIndex, order))
        .Sample(t =>
        {
            var (task, classDef, bindings, expectedRawScore) = PositionalTaskCases[t.caseIndex];

            var sorted = ScoreThroughPipeline(task, classDef, bindings, [1, 2, 3]);
            var shuffled = ScoreThroughPipeline(task, classDef, bindings, t.order);

            sorted.State.Should().Be(shuffled.State);
            shuffled.RawScore.Should().Be(sorted.RawScore);
            sorted.Selection.Should().NotBeNull();
            shuffled.Selection.Should().NotBeNull();
            SelectedSequences(shuffled).Should().Equal(SelectedSequences(sorted));
            shuffled.Selection!.Flights.Select(f => f.Score)
                .Should().Equal(sorted.Selection!.Flights.Select(f => f.Score));

            // The concrete oracle: the selected flights' per-flight scores sum
            // to the expected raw value, whichever way the card was typed.
            sorted.Selection!.Flights.Sum(f => f.Score).Should().Be(expectedRawScore);
        });
    }

    private static IEnumerable<int> SelectedSequences(TaskResult result) =>
        result.Selection!.Flights.Select(f => (int)f.Metrics["flight.sequence"].Number!.Value);

    private static TaskDefinition F3KTask(string code) =>
        SeedF3K.Definition.Phases.SelectMany(p => p.Tasks).First(t => t.Code == code);

    // Distinct per-launch times whose best flight is NOT the last one, so a
    // positional misread of an unsorted flight list cannot pass by accident.
    private static readonly decimal[] FlightTimes = [100.5m, 300.75m, 250.25m];
    private static readonly int[] LaunchOrder = [1, 2, 3];

    private static TaskResult ScoreThroughPipeline(
        TaskDefinition task,
        ClassDefinition classDef,
        IReadOnlyDictionary<string, MeasuredValue> bindings,
        int[] openOrder)
    {
        var groupRef = GroupId.New();
        var competitorRef = CompetitorId.New();
        var at = new DateTimeOffset(2026, 8, 24, 9, 0, 0, TimeSpan.Zero);
        var entryKey = competitorRef.ToString();

        // Each launch folds as a block in arrival order, so one launch's captures
        // may precede another launch's open.
        var entry = Entry.Create(new EntryOpened(
            EntryId.New(), CompetitionId.New(), 1, 1, 1,
            groupRef, competitorRef, ReflightRole.Original, at));

        foreach (var sequence in openOrder)
        {
            entry = entry.Apply(new FlightOpened(sequence, at.AddSeconds(sequence)));
            entry = entry.Apply(new MeasurementCaptured(sequence,
                new Measurement { Metric = "flightTime", Value = MeasuredValue.Of(FlightTimes[sequence - 1]), CapturedAt = at }));
            entry = entry.Apply(new MeasurementCaptured(sequence,
                new Measurement { Metric = "landedWithinWindow", Value = MeasuredValue.Of(true), CapturedAt = at }));
            entry = entry.Apply(new MeasurementCaptured(sequence,
                new Measurement { Metric = "launchedInWorkingTime", Value = MeasuredValue.Of(true), CapturedAt = at }));
        }

        var entries = ImmutableDictionary<string, Entry>.Empty.Add(entryKey, entry);
        var group = ScoringService.ScoreGroup(groupRef.ToString(), task, classDef, entries, bindings);
        return group.Results[entryKey];
    }

    // ------------------------------------------------------ helpers

    private static ResolvedTask ResolveF3KTaskA()
    {
        var f3K = SeedF3K.Definition;
        var taskA = f3K.Phases[0].Tasks.Single(t => t.Code == "A");
        return ParameterResolver.ResolveTask(taskA, new Dictionary<string, MeasuredValue>
        {
            ["workingTime.A"] = MeasuredValue.Of(600m),
        }, []);
    }

    private static ResolvedTask ResolveF3KTaskE()
    {
        var f3K = SeedF3K.Definition;
        var taskE = f3K.Phases[0].Tasks.Single(t => t.Code == "E");
        return ParameterResolver.ResolveTask(taskE, new Dictionary<string, MeasuredValue>
        {
            ["workingTime.E"] = MeasuredValue.Of(600m),
        }, []);
    }

    private static ResolvedTask ResolveF3BTaskC()
    {
        var f3B = SeedF3B.Definition;
        var taskC = f3B.Phases[0].Tasks.Single(t => t.Code == "C");
        return ParameterResolver.ResolveTask(taskC, new Dictionary<string, MeasuredValue>(), []);
    }

    private static ResolvedTask ResolveF5KTaskA()
    {
        var f5K = SeedF5K.Definition;
        var taskA = f5K.Phases[0].Tasks.Single(t => t.Code == "A");
        return ParameterResolver.ResolveTask(taskA, new Dictionary<string, MeasuredValue>
        {
            ["nlh"] = MeasuredValue.Of(60m),
            ["minPerGroup"] = MeasuredValue.Of(5m),
        }, []);
    }

    private static ResolvedTask MakeLastNTask(int count)
    {
        return ResolveF3KTaskA() with
        {
            Flights = new LastNFlights(count),
            ValidWhen = null,
            FlightValidWhen = null,
            // Remove 300s cap so flights score their full flight time
            Score = [new RateTerm
            {
                MetricRef = "flightTime",
                Rate = 1,
                Cap = null,
                CapScope = CapScope.PerFlight,
            }],
        };
    }

    private static ResolvedTask MakeAllFlightsTask()
    {
        return ResolveF3KTaskA() with
        {
            Flights = new AllFlights(),
            ValidWhen = null,
            FlightValidWhen = null,
            Score = [new RateTerm
            {
                MetricRef = "flightTime",
                Rate = 1,
                Cap = null,
                CapScope = CapScope.PerFlight,
            }],
        };
    }

    private static ResolvedTask MakeBestNByScoreTask(int count)
    {
        return ResolveF3KTaskA() with
        {
            Flights = new BestNFlights { Count = count },
            ValidWhen = null,
            FlightValidWhen = null,
            Score = [new RateTerm
            {
                MetricRef = "flightTime",
                Rate = 1,
                Cap = null,
                CapScope = CapScope.PerFlight,
            }],
        };
    }

    // ------------------------------------------------------ PerTask cap test fixture

    [Fact]
    public void CapScope_PerTask_caps_total_metric_across_flights()
    {
        // Simple rate 1 pt/s cap 599 perTask. 4 flights at 150s → total 600, capped 599.
        var task = MakePerTaskCappedTask();

        var flights = new List<InterpretedFlight>();
        foreach (var i in Enumerable.Range(1, 4))
        {
            flights.Add(InterpretFlightSimple(task, i, 150m));
        }

        var result = FlightSelector.SelectAndScore(
            null, task,
            [.. flights]);

        // 4 × 150 = 600, PerTask cap 599 → reduction (600-599)*1 = 1 → 599
        result.State.Should().Be(TaskResultState.Valid);
        result.RawScore.Should().Be(599m);
    }

    private static ResolvedTask MakePerTaskCappedTask()
    {
        return new ResolvedTask(
            Code: "T", Name: "Test",
            Metrics: [],
            Flights: new AllFlights(),
            Timing: new ResolvedTiming(WorkingTimeKind.Fixed, null, null, null),
            Group: null, Normalise: null, ValidWhen: null, FlightValidWhen: null,
            RawScore: null, Reflight: null,
            Score: [new RateTerm
            {
                MetricRef = "flightTime",
                Rate = 1,
                Cap = 599m,  // implicit conversion to NumberOrParam.Literal
                CapScope = CapScope.PerTask,
            }],
            ScoreNormalised: []
        );
    }

    private static ImmutableArray<InterpretedFlight> CreateFlights(ResolvedTask task, decimal[] flightTimes)
    {
        return [.. flightTimes.Select((ft, i) =>
            InterpretFlightSimple(task, i + 1, ft)
        )];
    }

    private static InterpretedFlight InterpretFlightSimple(ResolvedTask task, int seq, decimal flightTime)
    {
        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(flightTime),
            ["landedWithinWindow"] = MeasuredValue.Of(true),
            ["launchedInWorkingTime"] = MeasuredValue.Of(true),
            ["flight.sequence"] = MeasuredValue.Of(seq),
        };
        return FlightInterpreter.Interpret(task, seq, metrics);
    }

    private static InterpretedFlight InterpretFlight(
        ResolvedTask task, int seq,
        decimal flightTime = 0, decimal targetTime = 0,
        decimal courseTime = 0, bool courseCompleted = true, bool landedInDefinedArea = true,
        decimal launchAltitude = 60m)
    {
        var metrics = new Dictionary<string, MeasuredValue>();
        if (task.Code == "E") // Poker
        {
            metrics["flightTime"] = MeasuredValue.Of(flightTime);
            metrics["targetTime"] = MeasuredValue.Of(targetTime);
            metrics["landedWithinWindow"] = MeasuredValue.Of(true);
            metrics["launchedInWorkingTime"] = MeasuredValue.Of(true);
        }
        else if (task.Code == "C") // F3B Speed
        {
            metrics["courseTime"] = MeasuredValue.Of(courseTime);
            metrics["courseCompleted"] = MeasuredValue.Of(courseCompleted);
            metrics["landedInDefinedArea"] = MeasuredValue.Of(landedInDefinedArea);
        }
        else if (task.Code == "A") // F5K
        {
            metrics["flightTime"] = MeasuredValue.Of(flightTime);
            metrics["launchAltitude"] = MeasuredValue.Of(launchAltitude);
            metrics["landedOnField"] = MeasuredValue.Of(true);
            metrics["landedInPilotArea"] = MeasuredValue.Of(true);
            metrics["overflewLandingWindow"] = MeasuredValue.Of(false);
        }
        return FlightInterpreter.Interpret(task, seq, metrics);
    }

    [Fact]
    public void CapScope_PerTask_reduction_scales_with_the_rate()
    {
        // 4 flights of 150 s at 2 pt/s score 1200; the 599 s cap removes the 1 s excess at 2 pt/s.
        var task = MakePerTaskCappedTask() with
        {
            Score = [new RateTerm { MetricRef = "flightTime", Rate = 2, Cap = 599m, CapScope = CapScope.PerTask }],
        };

        var result = FlightSelector.SelectAndScore(null, task, CreateFlights(task, [150m, 150m, 150m, 150m]));

        result.RawScore.Should().Be(1198m);
    }

    [Fact]
    public void BestNFlights_with_a_target_mode_but_no_target_values_scores_the_flights_unclamped()
    {
        var task = MakeBestNByScoreTask(2) with
        {
            Flights = new BestNFlights { Count = 2, Targets = TargetAssignment.InOrder, TargetValues = [] },
        };

        var result = FlightSelector.SelectAndScore(null, task, CreateFlights(task, [100m, 300m, 200m]));

        result.RawScore.Should().Be(500m);
        result.Selection!.Flights.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(false, 599)]
    [InlineData(true, 599)]
    public void CapScope_PerTask_on_either_branch_of_a_conditional_term_caps_the_branch_that_scored(bool capOnThen, int expected)
    {
        // A false condition scores the Else branch; a true one scores Then. Only the capped branch has an excess.
        var capped = new RateTerm { MetricRef = "flightTime", Rate = 1, Cap = 599m, CapScope = CapScope.PerTask };
        var plain = new RateTerm { MetricRef = "flightTime", Rate = 1 };
        var task = MakePerTaskCappedTask() with
        {
            Score =
            [
                new ConditionalTerm
                {
                    When = new Comparison { LeftMetricRef = "flightTime", Op = Comparator.LessThan, RightValue = MeasuredValue.Of(capOnThen ? 1000m : 0m) },
                    Then = capOnThen ? capped : plain,
                    Else = capOnThen ? plain : capped,
                },
            ],
        };

        var result = FlightSelector.SelectAndScore(null, task, CreateFlights(task, [150m, 150m, 150m, 150m]));

        result.RawScore.Should().Be(expected);
    }
}
