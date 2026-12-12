using System.Collections.Immutable;
// A flight zeroed by `flightValidWhen` does not take part in the `task.ValidWhen` gate, which judges countable
// (flight-gate-passing) selected flights only. Invariant: a flightValidWhen failure zeroes just that flight; a task failure voids the cell.

using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

public class FlightZeroingTaskGateTests
{
    // ------------------------------------------------------ F5K Task A shape

    [Fact]
    public void F5K_TaskA_one_flight_off_field_zeroes_only_that_flight()
    {
        // 5.5.10.12 flight penalty b: "zero points for that flight only". The off-field 55 s flight stays selected
        // at 0 and the cell stays Valid; it is below its 60 s target, so no clamp re-scores it.
        var task = ResolveF5KTaskA();

        var flights = new List<InterpretedFlight>
        {
            InterpretF5K(task, 1, flightTime: 240m),
            InterpretF5K(task, 2, flightTime: 180m),
            InterpretF5K(task, 3, flightTime: 120m),
            InterpretF5K(task, 4, flightTime: 55m, landedOnField: false),
        };

        var result = FlightSelector.SelectAndScore(
            null, task, [.. flights]);

        result.State.Should().Be(TaskResultState.Valid);
        result.RawScore.Should().Be(540m); // 240 + 180 + 120, zeroed flight contributes 0
        result.Selection.Should().NotBeNull();
        result.Selection!.Flights.Should().HaveCount(4); // zeroed flight still selected
        ScoreOf(result, 4).Should().Be(0m);
        ScoreOf(result, 1).Should().Be(240m);
        ScoreOf(result, 2).Should().Be(180m);
        ScoreOf(result, 3).Should().Be(120m);
    }

    [Fact]
    public void F5K_TaskB_last_flight_off_field_is_valid_zero_not_NoResult()
    {
        // F5K Task B / F3K.9.3: a zeroed LAST flight scores 0, stays selected,
        // never promotes its predecessor, and never voids the cell.
        var task = ResolveF5KTaskB();

        var flights = new List<InterpretedFlight>
        {
            InterpretF5K(task, 1, flightTime: 100m),
            InterpretF5K(task, 2, flightTime: 90m),
            InterpretF5K(task, 3, flightTime: 80m, landedOnField: false),
        };

        var result = FlightSelector.SelectAndScore(
            null, task, [.. flights]);

        result.State.Should().Be(TaskResultState.Valid);
        result.RawScore.Should().Be(0m);
        result.Selection.Should().NotBeNull();
        result.Selection!.Flights.Should().ContainSingle(); // predecessor NOT promoted
        ScoreOf(result, 3).Should().Be(0m);
    }

    // ------------------------------------------------------ both-gate combination

    [Fact]
    public void Both_gate_task_zeroed_flight_does_not_void_the_cell()
    {
        // A flight zeroed by flightValidWhen is skipped by the task gate even when its original metrics would fail it.
        // Flight 2 is zeroed and fails the task gate; countable flight 1 passes, so the cell is Valid with flight 1's score.
        var task = MakeTwoGateTask(new AllFlights());

        var flights = new List<InterpretedFlight>
        {
            InterpretTwoGate(task, 1, flightTime: 100m, onField: true, inZone: true),
            InterpretTwoGate(task, 2, flightTime: 200m, onField: false, inZone: false),
        };

        var result = FlightSelector.SelectAndScore(
            null, task, [.. flights]);

        result.State.Should().Be(TaskResultState.Valid);
        result.RawScore.Should().Be(100m);
        result.Selection.Should().NotBeNull();
        result.Selection!.Flights.Should().HaveCount(2); // zeroed flight still selected
        ScoreOf(result, 2).Should().Be(0m);
        ScoreOf(result, 1).Should().Be(100m);
    }

    [Fact]
    public void Both_gate_task_flight_failing_only_flight_gate_never_trips_task_gate()
    {
        // Disjoint-predicate carve-out: a flight failing ONLY flightValidWhen
        // (its task-gate metric is compliant) must not trip the task gate.
        var task = MakeTwoGateTask(new AllFlights());

        var flights = new List<InterpretedFlight>
        {
            InterpretTwoGate(task, 1, flightTime: 100m, onField: true, inZone: true),
            InterpretTwoGate(task, 2, flightTime: 200m, onField: false, inZone: true),
        };

        var result = FlightSelector.SelectAndScore(
            null, task, [.. flights]);

        result.State.Should().Be(TaskResultState.Valid);
        result.RawScore.Should().Be(100m);
        result.Selection!.Flights.Should().HaveCount(2);
        ScoreOf(result, 2).Should().Be(0m);
    }

    [Fact]
    public void Both_gate_task_countable_flight_failing_task_gate_still_voids_cell()
    {
        // Negative control: a countable flight failing the task gate voids the whole cell, even with a zeroed flight
        // beside it that would have passed (the F3B-C/F3F semantics).
        var task = MakeTwoGateTask(new AllFlights());

        var flights = new List<InterpretedFlight>
        {
            InterpretTwoGate(task, 1, flightTime: 100m, onField: true, inZone: false),
            InterpretTwoGate(task, 2, flightTime: 200m, onField: false, inZone: true),
        };

        var result = FlightSelector.SelectAndScore(
            null, task, [.. flights]);

        result.State.Should().Be(TaskResultState.NoResult);
        result.RawScore.Should().Be(0m);
        result.Selection.Should().BeNull();
    }

    [Fact]
    public void Both_gate_task_lone_zeroed_LastFlight_is_valid_zero_not_NoResult()
    {
        // The F3K.9.3 precedent on a both-gate task: a lone zeroed LastFlight
        // yields Valid 0, never NoResult, predecessor not promoted.
        var task = MakeTwoGateTask(new LastFlight());

        var flights = new List<InterpretedFlight>
        {
            InterpretTwoGate(task, 1, flightTime: 100m, onField: true, inZone: true),
            InterpretTwoGate(task, 2, flightTime: 80m, onField: false, inZone: false),
        };

        var result = FlightSelector.SelectAndScore(
            null, task, [.. flights]);

        result.State.Should().Be(TaskResultState.Valid);
        result.RawScore.Should().Be(0m);
        result.Selection.Should().NotBeNull();
        result.Selection!.Flights.Should().ContainSingle();
        ScoreOf(result, 2).Should().Be(0m); // last flight stays last
    }

    // ------------------------------------------------------ ClampAndRecompute regression

    [Fact]
    public void Clamp_recompute_does_not_un_zero_a_flight_zeroed_by_flight_gate()
    {
        // F5K Task A: the off-field 300 s flight ranks longest but, zeroed, takes no target, so the 200 s flight moves up
        // to 240 s. The clamp re-score must not un-zero it: the other three score at their moved-up targets, 60 s left unfilled.
        var task = ResolveF5KTaskA();

        var flights = new List<InterpretedFlight>
        {
            InterpretF5K(task, 1, flightTime: 300m, landedOnField: false), // zeroed: takes no target
            InterpretF5K(task, 2, flightTime: 200m),                       // takes the 240 s target
            InterpretF5K(task, 3, flightTime: 110m),                       // takes the 180 s target
            InterpretF5K(task, 4, flightTime: 50m),                        // takes the 120 s target
        };

        var result = FlightSelector.SelectAndScore(
            null, task, [.. flights]);

        result.State.Should().Be(TaskResultState.Valid);
        result.Selection!.Flights.Should().HaveCount(4);
        ScoreOf(result, 1).Should().Be(0m);
        ScoreOf(result, 2).Should().Be(200m); // clamping still applies to countable flights
        ScoreOf(result, 3).Should().Be(110m);
        ScoreOf(result, 4).Should().Be(50m);
        result.RawScore.Should().Be(360m); // 200 + 110 + 50
    }

    // ------------------------------------------------------ the invariant as a property

    /// <summary>
    /// Over random flag-vectors on a fixed two-gate task: raw is the sum of countable flights' scores, zeroed flights score 0
    /// and stay selected, and the cell is NoResult iff a countable selected flight fails the task gate.
    /// </summary>
    [Fact]
    public void Zeroing_and_task_gate_invariant_holds_over_random_flag_vectors()
    {
        var task = MakeTwoGateTask(new AllFlights());
        decimal[] flightTimes = [100m, 200m, 150m];

        (from onField in Gen.Bool.Array[3]
         from inZone in Gen.Bool.Array[3]
         select (onField, inZone))
        .Sample(flags =>
        {
            var flights = Enumerable.Range(1, 3)
                .Select(i => InterpretTwoGate(task, i, flightTimes[i - 1],
                    flags.onField[i - 1], flags.inZone[i - 1]))
                .ToImmutableArray();

            var result = FlightSelector.SelectAndScore(
                null, task, flights);

            var voids = flags.onField.Zip(flags.inZone, (on, inZ) => on && !inZ).Any(v => v);

            if (voids)
            {
                result.State.Should().Be(TaskResultState.NoResult);
                result.Selection.Should().BeNull();
                result.RawScore.Should().Be(0m);
            }
            else
            {
                result.State.Should().Be(TaskResultState.Valid);
                result.Selection.Should().NotBeNull();
                result.Selection!.Flights.Should().HaveCount(3);
                result.RawScore.Should().Be(flags.onField
                    .Select((on, i) => on ? flightTimes[i] : 0m).Sum());
                foreach (var flight in result.Selection!.Flights)
                {
                    var sequence = (int)flight.Metrics["flight.sequence"].Number!.Value;
                    if (!flags.onField[sequence - 1])
                        flight.Score.Should().Be(0m);
                }
            }
        });
    }

    // ------------------------------------ recordedness zeroing

    /// <summary>
    /// The flight with no start height recorded (5.5.11.7 e) is flown: it is Valid at 0 and consumes its slot. Under LastFlight
    /// it is the selection and its predecessor is not promoted (F3K.9.3); under AllFlights it sits in the selection at 0.
    /// </summary>
    [Fact]
    public void Recordedness_gate_zeroed_flight_is_the_selected_flight_at_zero()
    {
        var task = RecordednessFixtures.Task with { Flights = new LastFlight() };
        var classDef = RecordednessFixtures.Class(task);

        // Flight 1: a clean 200 m-launch round — 600 + 50 − 100 = 550.
        // Flight 2: everything but the start height recorded → the 5.5.11.7 e zero.
        var entry = MetricAbsenceFixtures.OpenEntry(flightCount: 2);
        entry = CaptureRecordednessRound(entry, 1, flightTime: 600m, startHeight: 200m, landing: 1m);
        entry = CaptureRecordednessRound(entry, 2, flightTime: 600m, startHeight: null, landing: 1m);

        var row = MetricAbsenceFixtures.Score(task, classDef, entry).Results[MetricAbsenceFixtures.RowKey(0)];

        row.State.Should().Be(TaskResultState.Valid);
        row.RawScore.Should().Be(0m, "the zeroed flight is the LastFlight selection — its predecessor is not promoted (F3K.9.3)");
        row.Selection.Should().NotBeNull();
        row.Selection!.Flights.Should().ContainSingle();
        ScoreOf(row, 2).Should().Be(0m);
        row.AwaitingCapture.Should().BeEmpty();
    }

    /// <summary>
    /// The recordedness zero takes no target: the height-less 300 s flight ranks longest but consumes none, so the 200 s flight
    /// takes the freed 240 s target. Its zero stands because the gate re-evaluates on metrics where no start height was inserted.
    /// </summary>
    [Fact]
    public void Recordedness_gate_zeroed_flight_survives_the_target_clamp()
    {
        var task = RecordednessFixtures.Task with
        {
            Flights = new BestNFlights
            {
                Count = 2,
                RankByMetric = "flightTime",
                Targets = TargetAssignment.AnyOrder,
                // Written ascending: rank 0 (longest) takes the largest.
                TargetValues = [120m, 240m],
            },
        };
        var classDef = RecordednessFixtures.Class(task);

        // Ranked by flightTime: the zeroed height-less 300 s flight takes no target, so the 200 s flight takes the freed
        // 240 s target and the 100 s flight goes unselected.
        var entry = MetricAbsenceFixtures.OpenEntry(flightCount: 3);
        entry = CaptureRecordednessRound(entry, 1, flightTime: 200m, startHeight: 0m, landing: 1m);
        entry = CaptureRecordednessRound(entry, 2, flightTime: 100m, startHeight: 0m, landing: 1m);
        entry = CaptureRecordednessRound(entry, 3, flightTime: 300m, startHeight: null, landing: 1m);

        var row = MetricAbsenceFixtures.Score(task, classDef, entry).Results[MetricAbsenceFixtures.RowKey(0)];

        row.State.Should().Be(TaskResultState.Valid);
        row.Selection!.Flights.Should().HaveCount(2, "the zeroed flight is FLOWN and consumes a BestN slot");
        ScoreOf(row, 3).Should().Be(0m, "the gate re-evaluates on the post-insertion metrics — no height was inserted, so the zero stands");
        ScoreOf(row, 1).Should().Be(250m, "the 200 s flight takes the freed 240 s target: 200 flight + 0 height + 50 landing");
        row.RawScore.Should().Be(250m);
        row.AwaitingCapture.Should().BeEmpty();
    }

    // ------------------------------------------------------ helpers

    /// <summary>
    /// Captures one recordedness-shape flight; a null startHeight is the blank the gate judges. The exception metrics are
    /// left blank too, so the shape's assumptions resolve them compliant.
    /// </summary>
    private static Entry CaptureRecordednessRound(Entry entry, int sequence, decimal flightTime, decimal? startHeight, decimal landing)
    {
        entry = MetricAbsenceFixtures.Capture(entry, sequence, "flightTime", MeasuredValue.Of(flightTime), RecordednessFixtures.Task.Metrics);
        if (startHeight is { } height)
            entry = MetricAbsenceFixtures.Capture(entry, sequence, "startHeight", MeasuredValue.Of(height), RecordednessFixtures.Task.Metrics);
        entry = MetricAbsenceFixtures.Capture(entry, sequence, "landingDistance", MeasuredValue.Of(landing), RecordednessFixtures.Task.Metrics);
        return entry;
    }

    private static decimal ScoreOf(TaskResult result, int sequence) =>
        result.Selection!.Flights.Single(f =>
            (int)f.Metrics["flight.sequence"].Number!.Value == sequence).Score;

    /// <summary>
    /// A synthetic task with both gates on disjoint flag metrics: the flight gate reads "onField" (zeroes one flight),
    /// the task gate reads "inZone" (voids the cell).
    /// </summary>
    private static ResolvedTask MakeTwoGateTask(FlightSelection flights) => new(
        Code: "ZT", Name: "Two-gate synthetic",
        Metrics: [],
        Flights: flights,
        Timing: new ResolvedTiming(WorkingTimeKind.Fixed, null, null, null),
        Group: null, Normalise: null,
        ValidWhen: FlagIs("inZone", true),
        FlightValidWhen: FlagIs("onField", true),
        RawScore: null, Reflight: null,
        Score: [new RateTerm
        {
            MetricRef = "flightTime",
            Rate = 1,
            Cap = null,
            CapScope = CapScope.PerFlight,
        }],
        ScoreNormalised: []
    );

    private static Comparison FlagIs(string metric, bool value) => new()
    {
        LeftMetricRef = metric,
        Op = Comparator.EqualTo,
        RightValue = MeasuredValue.Of(value),
    };

    private static InterpretedFlight InterpretTwoGate(
        ResolvedTask task, int seq, decimal flightTime, bool onField, bool inZone)
    {
        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(flightTime),
            ["onField"] = MeasuredValue.Of(onField),
            ["inZone"] = MeasuredValue.Of(inZone),
        };
        return FlightInterpreter.Interpret(task, seq, metrics);
    }

    private static InterpretedFlight InterpretF5K(
        ResolvedTask task, int seq, decimal flightTime, bool landedOnField = true)
    {
        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(flightTime),
            ["launchAltitude"] = MeasuredValue.Of(60m), // exactly at NLH → no adjustment
            ["landedOnField"] = MeasuredValue.Of(landedOnField),
            ["landedInPilotArea"] = MeasuredValue.Of(true),
            ["overflewLandingWindow"] = MeasuredValue.Of(false),
        };
        return FlightInterpreter.Interpret(task, seq, metrics);
    }

    private static ResolvedTask ResolveF5KTaskA()
    {
        var taskA = SeedF5K.Definition.Phases[0].Tasks.Single(t => t.Code == "A");
        return ParameterResolver.ResolveTask(taskA, new Dictionary<string, MeasuredValue>
        {
            ["nlh"] = MeasuredValue.Of(60m),
            ["minPerGroup"] = MeasuredValue.Of(5m),
        }, []);
    }

    private static ResolvedTask ResolveF5KTaskB()
    {
        var taskB = SeedF5K.Definition.Phases[0].Tasks.Single(t => t.Code == "B");
        return ParameterResolver.ResolveTask(taskB, new Dictionary<string, MeasuredValue>
        {
            ["nlh"] = MeasuredValue.Of(60m),
            ["minPerGroup"] = MeasuredValue.Of(5m),
        }, []);
    }
}
