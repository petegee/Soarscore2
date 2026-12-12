using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Absence semantics over four shapes with assumptions: transparency, explicit
/// capture wins, and pending flights are arithmetically invisible.</summary>
public class MetricAbsenceSemanticsPropertyTests
{
    // The seed snapshots must precede Shapes: static field initializers run in
    // declaration order, and the Shapes entries close over these instances.

    private static readonly ClassDefinition F3JClass = SeedF3J.Definition;
    private static readonly TaskDefinition F3JTaskD = F3JClass.Phases[0].Tasks[0];   // Code "D"

    private static readonly ClassDefinition F3KClass = SeedF3K.Definition;
    private static readonly TaskDefinition F3KTaskC = F3KClass.Phases[0].Tasks.Single(t => t.Code == "C");
    private static readonly TaskDefinition F3KTaskE = F3KClass.Phases[0].Tasks.Single(t => t.Code == "E");

    /// <summary>One fully-captured synthetic flight, in declared metric order.</summary>
    private static readonly Gen<MeasuredValue[]> SyntheticCompleteFlight =
        from flightTime in MetricAbsenceFixtures.Number(1, 600)
        from landing in MetricAbsenceFixtures.Number(0, 15)
        from landedOut in MetricAbsenceFixtures.Flag
        from overfly in MetricAbsenceFixtures.Number(0, 90)
        select new[] { flightTime, landing, landedOut, overfly };

    /// <summary>
    /// The generator of values ≠ assumed for each of a shape's assumed metrics:
    /// per metric, a value generator whose range excludes the assumption.
    /// </summary>
    private static Gen<(string Metric, MeasuredValue Value)> DisplaceOne(
        params (string Name, Gen<MeasuredValue> Values)[] metrics) =>
        Gen.OneOf([.. metrics.Select(m => m.Values.Select(v => (m.Name, v)))]);

    private static readonly AbsenceShape[] Shapes =
    [
        new(
            "synthetic",
            MetricAbsenceFixtures.SyntheticTask,
            MetricAbsenceFixtures.SyntheticClass(MetricAbsenceFixtures.SyntheticTask),
            from flightTime in MetricAbsenceFixtures.Opt(MetricAbsenceFixtures.Number(1, 600))
            from landing in MetricAbsenceFixtures.Opt(MetricAbsenceFixtures.Number(0, 15))
            from landedOut in MetricAbsenceFixtures.Opt(MetricAbsenceFixtures.Flag)
            from overfly in MetricAbsenceFixtures.Opt(MetricAbsenceFixtures.Number(0, 90))
            select new[] { flightTime, landing, landedOut, overfly },
            SyntheticCompleteFlight,
            DisplaceOne(
                ("landedOut", Gen.Const(MeasuredValue.Of(true))),
                ("overflySeconds", MetricAbsenceFixtures.Number(0, 90).Where(v => v.Number!.Value != 10m)))),

        new(
            "F3J/D",
            F3JTaskD,
            F3JClass,
            from flightTime in MetricAbsenceFixtures.Opt(MetricAbsenceFixtures.Number(1, 600))
            from landing in MetricAbsenceFixtures.Opt(MetricAbsenceFixtures.Number(0, 15))
            from overfly in MetricAbsenceFixtures.Opt(MetricAbsenceFixtures.Number(0, 60))
            from touched in MetricAbsenceFixtures.Opt(MetricAbsenceFixtures.Flag)
            from rested in MetricAbsenceFixtures.Opt(MetricAbsenceFixtures.Flag)
            select new[] { flightTime, landing, overfly, touched, rested },
            from flightTime in MetricAbsenceFixtures.Number(1, 600)
            from landing in MetricAbsenceFixtures.Number(0, 15)
            from overfly in MetricAbsenceFixtures.Number(0, 60)
            from touched in MetricAbsenceFixtures.Flag
            from rested in MetricAbsenceFixtures.Flag
            select new[] { flightTime, landing, overfly, touched, rested },
            DisplaceOne(
                ("overflySeconds", MetricAbsenceFixtures.Number(1, 60)),
                ("touchedByCompetitor", Gen.Const(MeasuredValue.Of(true))),
                ("restedWithin75m", Gen.Const(MeasuredValue.Of(false))))),

        new(
            "F3K/C",
            F3KTaskC,
            F3KClass,
            from flightTime in MetricAbsenceFixtures.Opt(MetricAbsenceFixtures.Number(1, 180))
            from window in MetricAbsenceFixtures.Opt(MetricAbsenceFixtures.Flag)
            from launch in MetricAbsenceFixtures.Opt(MetricAbsenceFixtures.Flag)
            from signal in MetricAbsenceFixtures.Opt(MetricAbsenceFixtures.Flag)
            select new[] { flightTime, window, launch, signal },
            from flightTime in MetricAbsenceFixtures.Number(1, 180)
            from window in MetricAbsenceFixtures.Flag
            from launch in MetricAbsenceFixtures.Flag
            from signal in MetricAbsenceFixtures.Flag
            select new[] { flightTime, window, launch, signal },
            DisplaceOne(
                ("landedWithinWindow", Gen.Const(MeasuredValue.Of(false))),
                ("launchedInWorkingTime", Gen.Const(MeasuredValue.Of(false))),
                ("launchedOnSignal", Gen.Const(MeasuredValue.Of(false))))),

        new(
            "F3K/E",
            F3KTaskE,
            F3KClass,
            from flightTime in MetricAbsenceFixtures.Opt(MetricAbsenceFixtures.Number(1, 180))
            from window in MetricAbsenceFixtures.Opt(MetricAbsenceFixtures.Flag)
            from launch in MetricAbsenceFixtures.Opt(MetricAbsenceFixtures.Flag)
            from target in MetricAbsenceFixtures.Opt(MetricAbsenceFixtures.Number(1, 180))
            select new[] { flightTime, window, launch, target },
            from flightTime in MetricAbsenceFixtures.Number(1, 180)
            from window in MetricAbsenceFixtures.Flag
            from launch in MetricAbsenceFixtures.Flag
            from target in MetricAbsenceFixtures.Number(1, 180)
            select new[] { flightTime, window, launch, target },
            DisplaceOne(
                ("landedWithinWindow", Gen.Const(MeasuredValue.Of(false))),
                ("launchedInWorkingTime", Gen.Const(MeasuredValue.Of(false))))),
    ];

    // ================================================== invariant 1: Transparency
    /// <summary>Capturing an assumed metric at its assumed value or not at all yields the
    /// same state, raw score, final score and awaited diagnostics.</summary>
    [Fact]
    public void P_AbsenceTransparency_scoring_with_explicit_assumed_captures_equals_scoring_without()
    {
        (from shape in Gen.OneOf(Shapes)
         from flightCount in Gen.Int[1, 3]
         from plans in shape.FlightPlan.Array[flightCount]
         select (shape, plans))
        .Sample(t =>
        {
            var bare = MetricAbsenceFixtures.Score(
                t.shape.Task, t.shape.Class,
                BuildEntry(t.shape.Task, t.plans, explicitAssumptions: false));

            var explicitAssumed = MetricAbsenceFixtures.Score(
                t.shape.Task, t.shape.Class,
                BuildEntry(t.shape.Task, t.plans, explicitAssumptions: true));

            AssertSameOutcome(explicitAssumed, bare, $"shape={t.shape.Label}");
        });
    }

    // ============================================= invariant 2: Explicit-wins
    /// <summary>A captured value differing from the assumed one scores exactly as in the
    /// same class without the assumption: it never displaces an observation.</summary>
    [Fact]
    public void P_ExplicitCaptureWins_a_captured_value_scores_as_it_does_without_the_assumption()
    {
        (from shape in Gen.OneOf(Shapes)
         from displaced in shape.Displaced
         from complete in shape.CompleteFlight
         select (shape, displaced, complete))
        .Sample(t =>
        {
            // One flight capturing every referenced metric, the chosen assumed
            // one at a value different from its assumption.
            var plan = (MeasuredValue[])t.complete.Clone();
            plan[IndexOfMetric(t.shape.Task, t.displaced.Metric)] = t.displaced.Value;
            var entry = BuildEntry(t.shape.Task, [plan], explicitAssumptions: false);

            var (twinTask, twinClass) = WithoutAssumption(t.shape.Task, t.shape.Class, t.displaced.Metric);

            var withAssumption = MetricAbsenceFixtures.Score(t.shape.Task, t.shape.Class, entry);
            var withoutAssumption = MetricAbsenceFixtures.Score(twinTask, twinClass, entry);

            AssertSameOutcome(withAssumption, withoutAssumption, $"shape={t.shape.Label}, {t.displaced.Metric}={t.displaced.Value}");
        });
    }

    // ================== invariant 3 (sweep half): Pending-then-filled
    /// <summary>An entry with flights pending scores as one holding only the complete flights,
    /// since pending flights are filtered before selection for every selection kind.</summary>
    [Fact]
    public void P_PendingArithmeticallyInvisible_a_partially_pending_entry_scores_its_complete_flights_only()
    {
        (from selection in Gen.OneOf<FlightSelection>(
             new AllFlights(),
             new LastFlight(),
             new LastNFlights(2),
             new ExactlyNInOrder { Count = 2 },
             new BestNFlights { Count = 2 },
             new LadderFlights { StartTarget = 1, Step = 1, Count = 2 })
         from flightCount in Gen.Int[1, 3]
         from completeMask in Gen.Bool.Array[flightCount]
         from completePlans in SyntheticCompleteFlight.Array[flightCount]
         select (selection, flightCount, completeMask, completePlans))
        .Sample(t =>
        {
            var task = MetricAbsenceFixtures.SyntheticTask with { Flights = t.selection };
            var classDef = MetricAbsenceFixtures.SyntheticClass(task);

            var partial = EntryFromMask(t.completePlans, t.completeMask, pendingFlightsOutsideSubset: true);
            var exact = EntryFromMask(t.completePlans, t.completeMask, pendingFlightsOutsideSubset: false);

            var partialGroup = MetricAbsenceFixtures.Score(task, classDef, partial);
            var exactGroup = MetricAbsenceFixtures.Score(task, classDef, exact);
            var because = $"selection={t.selection.GetType().Name}, S={DescribeSubset(t.completeMask)}";

            partialGroup.Results[MetricAbsenceFixtures.RowKey(0)].State
                .Should().Be(exactGroup.Results[MetricAbsenceFixtures.RowKey(0)].State, because);
            partialGroup.Results[MetricAbsenceFixtures.RowKey(0)].RawScore
                .Should().Be(exactGroup.Results[MetricAbsenceFixtures.RowKey(0)].RawScore, because);
            SelectedShouldMatch(
                partialGroup.Results[MetricAbsenceFixtures.RowKey(0)].Selection,
                exactGroup.Results[MetricAbsenceFixtures.RowKey(0)].Selection,
                because);
        });
    }

    // ------------------------------------------------------------- helpers
    /// <summary>Folds an entry carrying the plan's captures; <paramref name="explicitAssumptions"/>
    /// also captures each absent assumed metric at its assumed value.</summary>
    private static Entry BuildEntry(TaskDefinition task, MeasuredValue?[][] plans, bool explicitAssumptions)
    {
        var entry = MetricAbsenceFixtures.OpenEntry(flightCount: plans.Length);

        foreach (var flightIndex in Enumerable.Range(0, plans.Length))
        {
            var sequence = flightIndex + 1;

            foreach (var metricIndex in Enumerable.Range(0, task.Metrics.Length))
            {
                var metric = task.Metrics[metricIndex];
                var captured = plans[flightIndex][metricIndex]
                    ?? (explicitAssumptions ? metric.WhenNotRecorded : null);

                if (captured is { } value)
                    entry = MetricAbsenceFixtures.Capture(entry, sequence, metric.Name, value, task.Metrics);
            }
        }

        return entry;
    }

    /// <summary>Subset flights carry their whole plan. With <paramref name="pendingFlightsOutsideSubset"/>
    /// the rest pend without flightTime; otherwise they are not opened.</summary>
    private static Entry EntryFromMask(MeasuredValue[][] completePlans, bool[] completeMask, bool pendingFlightsOutsideSubset)
    {
        var entry = MetricAbsenceFixtures.OpenEntry(flightCount: 0);

        foreach (var flightIndex in Enumerable.Range(0, completePlans.Length))
        {
            var inSubset = completeMask[flightIndex];
            if (!inSubset && !pendingFlightsOutsideSubset)
                continue;

            var sequence = flightIndex + 1;
            entry = entry.Apply(new FlightOpened(sequence, MetricAbsenceFixtures.Now));

            foreach (var metricIndex in Enumerable.Range(0, MetricAbsenceFixtures.SyntheticTask.Metrics.Length))
            {
                var metric = MetricAbsenceFixtures.SyntheticTask.Metrics[metricIndex];
                if (!inSubset && metric.Name == PendingMetric)
                    continue;   // flightTime absent → the flight pends

                entry = MetricAbsenceFixtures.Capture(entry, sequence, metric.Name, completePlans[flightIndex][metricIndex]);
            }
        }

        return entry;
    }

    private const string PendingMetric = "flightTime";

    private static string DescribeSubset(bool[] completeMask) =>
        string.Join("", completeMask.Select(inSubset => inSubset ? '1' : '0'));

    /// <summary>
    /// The observational equality of invariants 1 and 2: state, raw score
    /// entering normalisation, final score, awaited-capture diagnostics.
    /// </summary>
    private static void AssertSameOutcome(GroupResult left, GroupResult right, string because)
    {
        var leftRow = left.Results[MetricAbsenceFixtures.RowKey(0)];
        var rightRow = right.Results[MetricAbsenceFixtures.RowKey(0)];

        leftRow.State.Should().Be(rightRow.State, because);
        left.PreNormalisationScores[MetricAbsenceFixtures.RowKey(0)]
            .Should().Be(right.PreNormalisationScores[MetricAbsenceFixtures.RowKey(0)], $"{because}: raw score");
        leftRow.RawScore.Should().Be(rightRow.RawScore, $"{because}: final score");
        leftRow.AwaitingCapture.SequenceEqual(rightRow.AwaitingCapture)
            .Should().BeTrue($"{because}: awaited-capture diagnostics");
    }

    /// <summary>
    /// Selection equivalence for the sweep: same launches (the flight.sequence
    /// intrinsic) and same flight scores — or both null.
    /// </summary>
    private static void SelectedShouldMatch(SelectedFlights? left, SelectedFlights? right, string because)
    {
        if (left is null)
        {
            right.Should().BeNull(because);
            return;
        }

        right.Should().NotBeNull(because);

        static (int Sequence, decimal Score)[] Profile(SelectedFlights selection) =>
            [.. selection.Flights.Select(f => (
                Sequence: (int)f.Metrics["flight.sequence"].Number!.Value,
                 f.Score))];

        Profile(left).Should().Equal(Profile(right), because);
    }

    private static int IndexOfMetric(TaskDefinition task, string metricName)
    {
        foreach (var i in Enumerable.Range(0, task.Metrics.Length))
        {
            if (task.Metrics[i].Name == metricName)
                return i;
        }

        throw new ArgumentException($"'{metricName}' is not declared by task '{task.Code}'.", nameof(metricName));
    }

    /// <summary>
    /// The same class and task with ONE metric's whenNotRecorded stripped — the
    /// assumption-free twin the captured value must be indistinguishable under.
    /// </summary>
    private static (TaskDefinition Task, ClassDefinition Class) WithoutAssumption(
        TaskDefinition task, ClassDefinition classDef, string metricName)
    {
        var twinTask = task with
        {
            Metrics = [.. task.Metrics.Select(m => m.Name == metricName ? m with { WhenNotRecorded = null } : m)],
        };

        var twinClass = classDef with
        {
            Phases = [.. classDef.Phases.Select(phase => phase with
            {
                Tasks = [.. phase.Tasks.Select(declared => declared.Code == twinTask.Code ? twinTask : declared)],
            })],
        };

        return (twinTask, twinClass);
    }
}

/// <summary>A task/class shape with generators for partial capture plans, complete
/// plans and values differing from each assumed one.</summary>
internal sealed record AbsenceShape(
    string Label,
    TaskDefinition Task,
    ClassDefinition Class,
    Gen<MeasuredValue?[]> FlightPlan,
    Gen<MeasuredValue[]> CompleteFlight,
    Gen<(string Metric, MeasuredValue Value)> Displaced);
