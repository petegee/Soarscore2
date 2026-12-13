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

/// <summary>Capture properties for OpenFlight and CaptureMeasurement. Invariants over
/// <see cref="Corpus.All"/> check the core law that no class is special-cased.</summary>
public class EntryCapturePropertyTests
{
    private static readonly EntryId SampleId = EntryId.New();
    private static readonly CompetitionId SampleCompetition = CompetitionId.New();
    private static readonly GroupId SampleGroup = GroupId.New();
    private static readonly CompetitorId SampleCompetitor = CompetitorId.New();

    private static Entry OpenSampleEntry() =>
        Entry.Create(new EntryOpened(
            SampleId, SampleCompetition, 1, 1, 1,
            SampleGroup, SampleCompetitor, ReflightRole.Original, DateTimeOffset.UtcNow));

    private static Entry OpenSampleEntryWithOneFlight() =>
        OpenSampleEntry().Apply(new FlightOpened(1, DateTimeOffset.UtcNow));

    // ============================================================ invariant 1
    // Capture is append-only. Flights are matched by Sequence, as out-of-order opens reorder positions.

    private enum StepKind { OpenFlight, CaptureMeasurement }

    private static readonly ImmutableArray<string> SampleMetricNames = ["flightTime", "landingBonus", "distance"];

    private static readonly ImmutableArray<MetricDefinition> SampleMetricDefs =
        [.. SampleMetricNames.Select(name => new MetricDefinition { Name = name, Kind = MeasuredKind.Number })];

    // Wide enough that a walk produces gaps and out-of-order inserts.
    private const int GeneratedSequenceRange = 8;

    private static readonly Gen<(StepKind Kind, int Pick, int MetricIndex)> AppendOnlyStep =
        from kind in Gen.OneOf(StepKind.OpenFlight, StepKind.CaptureMeasurement)
        from pick in Gen.Int[0, 999]
        from metricIndex in Gen.Int[0, SampleMetricNames.Length - 1]
        select (kind, pick, metricIndex);

    [Fact]
    public void Capture_is_append_only()
    {
        AppendOnlyStep.Array[0, 60].Sample(steps =>
        {
            var entry = OpenSampleEntry();

            foreach (var (kind, pick, metricIndex) in steps)
            {
                var before = entry.Flights;

                entry = kind == StepKind.OpenFlight
                    ? ApplyOpenFlightStep(entry, pick)
                    : ApplyCaptureMeasurementStep(entry, pick, metricIndex);

                var after = entry.Flights;

                // Never shrinks.
                after.Length.Should().BeGreaterThanOrEqualTo(before.Length);

                // Every earlier flight is unchanged and its Measurements only grow.
                foreach (var flightBefore in before)
                {
                    var flightAfter = after.Single(f => f.Sequence == flightBefore.Sequence);

                    flightAfter.Measurements.Length.Should().BeGreaterThanOrEqualTo(flightBefore.Measurements.Length);

                    foreach (var m in Enumerable.Range(0, flightBefore.Measurements.Length))
                    {
                        flightAfter.Measurements[m].Should().Be(flightBefore.Measurements[m]);
                    }
                }
            }
        });
    }

    private static Entry ApplyOpenFlightStep(Entry entry, int pick)
    {
        if (entry.Flights.Length >= GeneratedSequenceRange)
        {
            return entry;
        }

        // An arbitrary unused value, so every attempt is accepted and the walk
        // exercises insertion positions rather than rejections.
        var sequence = NextUnused(pick % GeneratedSequenceRange + 1, entry.Flights.Select(f => f.Sequence));

        var result = entry.OpenFlight(sequence, maxLaunches: null, at: DateTimeOffset.UtcNow);
        return result.IsSuccess ? entry.Apply(result.Value) : entry;
    }

    private static Entry ApplyCaptureMeasurementStep(Entry entry, int pick, int metricIndex)
    {
        if (entry.Flights.Length == 0)
        {
            return entry;
        }

        // Pick a flight by position in the sorted list: gaps mean count arithmetic names none.
        var sequence = entry.Flights[pick % entry.Flights.Length].Sequence;
        var metric = SampleMetricNames[metricIndex];
        var result = entry.CaptureMeasurement(
            sequence, metric, MeasuredValue.Of(pick / 10m), DateTimeOffset.UtcNow, SampleMetricDefs);

        // A rejected capture leaves the entry untouched: that is the invariant.
        return result.IsSuccess ? entry.Apply(result.Value) : entry;
    }

    /// <summary>The first unused sequence at or (wrapping) after <paramref name="start"/>;
    /// callers guarantee a free value, so this terminates.</summary>
    private static int NextUnused(int start, IEnumerable<int> taken)
    {
        var seen = taken.ToHashSet();
        var sequence = start;
        while (seen.Contains(sequence))
        {
            sequence = sequence % GeneratedSequenceRange + 1;
        }

        return sequence;
    }

    // ============================================================ invariant 2
    // Sequences stay positive, unique and ascending. Gaps are legal: they mean "not entered yet".

    private static readonly Gen<int> AttemptedSequence = Gen.Int[1, GeneratedSequenceRange];

    [Fact]
    public void Flight_sequences_are_unique_positive_and_ascending()
    {
        AttemptedSequence.Array[0, 40].Sample(attempts =>
        {
            var entry = OpenSampleEntry();

            foreach (var attemptedSequence in attempts)
            {
                var result = entry.OpenFlight(
                    attemptedSequence, maxLaunches: null, at: DateTimeOffset.UtcNow);

                if (result.IsSuccess)
                {
                    entry = entry.Apply(result.Value);
                }
                else
                {
                    result.Code.Should().Be("openFlight.duplicateSequence");
                }
            }

            var sequences = entry.Flights.Select(f => f.Sequence).ToList();
            sequences.Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
            sequences.Should().OnlyContain(s => s >= 1);
        });
    }

    // ============================================================ invariant 3
    // Every corpus task accepts exactly its resolved MaxLaunches (50 probes if unset), in any order.

    private const int UnboundedProbeCount = 50;

    private static readonly IReadOnlyDictionary<string, MeasuredValue> EmptyBindings =
        new Dictionary<string, MeasuredValue>();

    [Fact]
    public void The_launch_limit_is_exactly_the_classs_for_every_class_in_the_corpus()
    {
        foreach (var seedClass in Corpus.All)
        {
            var definition = seedClass.Definition;
            foreach (var phase in definition.Phases)
            {
                foreach (var task in phase.Tasks)
                {
                    var maxLaunches = ResolveMaxLaunches(task, definition.Parameters);
                    AssertLaunchLimit(maxLaunches);
                }
            }
        }
    }

    private static int? ResolveMaxLaunches(TaskDefinition task, ImmutableArray<Parameter> declaredParameters) =>
        task.Timing.MaxLaunches is { } maxLaunches
            ? (int)ParameterResolver.Resolve(maxLaunches, EmptyBindings, declaredParameters)
            : null;

    private static void AssertLaunchLimit(int? maxLaunches)
    {
        var entry = OpenSampleEntry();
        var acceptCount = maxLaunches ?? UnboundedProbeCount;

        foreach (var sequence in Enumerable.Range(1, acceptCount - 1 + 1))
        {
            var result = entry.OpenFlight(sequence, maxLaunches, at: DateTimeOffset.UtcNow);
            result.IsSuccess.Should().BeTrue();
            entry = entry.Apply(result.Value);
        }

        entry.Flights.Length.Should().Be(acceptCount);

        if (maxLaunches is { } max)
        {
            // The same limit in descending order overflows at the same count.
            var scrambled = OpenSampleEntry();
            foreach (var sequence in Enumerable.Range(1, max).Reverse())
            {
                var descending = scrambled.OpenFlight(sequence, maxLaunches, at: DateTimeOffset.UtcNow);
                descending.IsSuccess.Should().BeTrue();
                scrambled = scrambled.Apply(descending.Value);
            }

            scrambled.Flights.Length.Should().Be(max);

            var overflow = scrambled.OpenFlight(max + 1, maxLaunches, at: DateTimeOffset.UtcNow);
            overflow.Code.Should().Be("openFlight.maxLaunchesExceeded");
        }
    }

    // ============================================================ invariant 4
    // Only declared metrics with matching Kind are ever stored, for every corpus task.

    private static readonly Gen<(int Pick, bool UseDeclaredName, bool UseMatchingKind, decimal NumericValue, bool FlagValue)>
        CaptureAttempt =
            from pick in Gen.Int[0, 999]
            from useDeclaredName in Gen.Bool
            from useMatchingKind in Gen.Bool
            from numericValue in Gen.Int[0, 100_000].Select(i => i / 100m)
            from flagValue in Gen.Bool
            select (pick, useDeclaredName, useMatchingKind, numericValue, flagValue);

    [Fact]
    public void Only_declared_metrics_are_ever_stored()
    {
        foreach (var seedClass in Corpus.All)
        {
            foreach (var phase in seedClass.Definition.Phases)
            {
                foreach (var task in phase.Tasks)
                {
                    if (task.Metrics.IsDefaultOrEmpty)
                    {
                        continue;
                    }

                    AssertOnlyDeclaredMetricsStored(task);
                }
            }
        }
    }

    private static void AssertOnlyDeclaredMetricsStored(TaskDefinition task)
    {
        CaptureAttempt.Sample(
            t =>
            {
                var entry = OpenSampleEntryWithOneFlight();

                string metricName;
                MeasuredKind attemptedKind;

                if (t.UseDeclaredName)
                {
                    var declared = task.Metrics[t.Pick % task.Metrics.Length];
                    metricName = declared.Name;
                    attemptedKind = t.UseMatchingKind ? declared.Kind : Flip(declared.Kind);
                }
                else
                {
                    metricName = $"undeclaredMetric{t.Pick}";
                    attemptedKind = t.Pick % 2 == 0 ? MeasuredKind.Number : MeasuredKind.Flag;
                }

                var value = attemptedKind == MeasuredKind.Number
                    ? MeasuredValue.Of(t.NumericValue)
                    : MeasuredValue.Of(t.FlagValue);

                var result = entry.CaptureMeasurement(1, metricName, value, DateTimeOffset.UtcNow, task.Metrics);

                if (result.IsFailure)
                {
                    return;
                }

                var stored = result.Value.Measurement;
                task.Metrics.Should().Contain(m => m.Name == stored.Metric);
                task.Metrics.First(m => m.Name == stored.Metric).Kind.Should().Be(stored.Value.Kind);
            },
            iter: 15);
    }

    private static MeasuredKind Flip(MeasuredKind kind) =>
        kind == MeasuredKind.Number ? MeasuredKind.Flag : MeasuredKind.Number;

    // ============================================================ invariant 5
    // Folding decided events matches a model mirroring alreadyCaptured and insertion by sequence.

    private sealed class DecideFlightModel
    {
        public required int Sequence { get; init; }

        public required List<string> Measurements { get; init; }
    }

    private sealed class DecideModel
    {
        public List<DecideFlightModel> Flights { get; } = [];
    }

    private sealed class DecideActual
    {
        public required Entry Value { get; set; }
    }

    // Each attempt takes an unused value, so gaps arise, and actual and
    // model derive the same sequence from identical state.

    private static readonly GenOperation<DecideActual, DecideModel> DecideOpenFlight =
        Gen.Int[1, GeneratedSequenceRange].Operation<DecideActual, DecideModel>(
            pick => $"OpenFlight({pick}→unused)",
            (actual, pick) =>
            {
                if (actual.Value.Flights.Length >= GeneratedSequenceRange)
                {
                    return;
                }

                var sequence = NextUnused(pick, actual.Value.Flights.Select(f => f.Sequence));
                var result = actual.Value.OpenFlight(sequence, maxLaunches: null, at: DateTimeOffset.UtcNow);
                actual.Value = actual.Value.Apply(result.Value);
            },
            (model, pick) =>
            {
                if (model.Flights.Count >= GeneratedSequenceRange)
                {
                    return;
                }

                var sequence = NextUnused(pick, model.Flights.Select(f => f.Sequence));
                InsertModelFlight(model.Flights, sequence);
            });

    private static void InsertModelFlight(List<DecideFlightModel> flights, int sequence)
    {
        // Mirrors Entry.Apply(FlightOpened): insert at the first flight whose
        // Sequence is greater, keeping the list ascending by Sequence.
        var index = flights.FindIndex(f => f.Sequence > sequence);
        flights.Insert(index < 0 ? flights.Count : index,
            new DecideFlightModel { Sequence = sequence, Measurements = [] });
    }

    private static readonly GenOperation<DecideActual, DecideModel> DecideCaptureMeasurement =
        (from pick in Gen.Int[0, 999] from metricIndex in Gen.Int[0, SampleMetricNames.Length - 1] select (pick, metricIndex))
        .Operation<DecideActual, DecideModel>(
            p => $"CaptureMeasurement(#{p.pick}, {SampleMetricNames[p.metricIndex]})",
            (actual, p) =>
            {
                if (actual.Value.Flights.Length == 0)
                {
                    return;
                }

                // Pick by position in the sorted list: gaps make count arithmetic meaningless.
                var sequence = actual.Value.Flights[p.pick % actual.Value.Flights.Length].Sequence;
                var metric = SampleMetricNames[p.metricIndex];
                var result = actual.Value.CaptureMeasurement(
                    sequence, metric, MeasuredValue.Of(p.pick / 10m), DateTimeOffset.UtcNow, SampleMetricDefs);

                if (result.IsSuccess)
                {
                    actual.Value = actual.Value.Apply(result.Value);
                }
            },
            (model, p) =>
            {
                if (model.Flights.Count == 0)
                {
                    return;
                }

                var flight = model.Flights[p.pick % model.Flights.Count];
                var metric = SampleMetricNames[p.metricIndex];

                // Mirrors alreadyCaptured: a second value for a captured metric is rejected.
                if (!flight.Measurements.Contains(metric))
                {
                    flight.Measurements.Add(metric);
                }
            });

    private static readonly Gen<(DecideActual actual, DecideModel model)> DecideInitial =
        Gen.Int[0, 0].Select(_ => (new DecideActual { Value = OpenSampleEntry() }, new DecideModel()));

    [Fact]
    public void Decide_and_fold_agree()
    {
        DecideInitial.SampleModelBased([DecideOpenFlight, DecideCaptureMeasurement], DecideStructurallyEqual);
    }

    private static bool DecideStructurallyEqual(DecideActual actual, DecideModel model)
    {
        var flights = actual.Value.Flights;
        if (flights.Length != model.Flights.Count)
        {
            return false;
        }

        foreach (var i in Enumerable.Range(0, flights.Length))
        {
            var flight = flights[i];
            var flightModel = model.Flights[i];
            if (flight.Sequence != flightModel.Sequence || flight.Measurements.Length != flightModel.Measurements.Count)
            {
                return false;
            }

            foreach (var j in Enumerable.Range(0, flight.Measurements.Length))
            {
                if (flight.Measurements[j].Metric != flightModel.Measurements[j])
                {
                    return false;
                }
            }
        }

        return true;
    }

    // ============================================================ P1
    // A card completed in any block order (open, then captures) matches one typed in sequence.

    private sealed record PlannedCapture(string Metric, MeasuredValue Value);

    private sealed record FlightPlan(int Sequence, IReadOnlyList<PlannedCapture> Captures);

    private static readonly int[] SequencePool = [1, 2, 3, 4];

    [Fact]
    public void Capture_order_does_not_change_the_folded_entry()
    {
        (from order in Gen.Shuffle(SequencePool)
         from count in Gen.Int[1, SequencePool.Length]
         from includes in Gen.Bool.Array[SequencePool.Length * SampleMetricNames.Length]
         from values in Gen.Int[0, 100_000].Array[SequencePool.Length * SampleMetricNames.Length]
         select (order, count, includes, values))
        .Sample(t =>
        {
            var plans = new List<FlightPlan>();
            foreach (var i in Enumerable.Range(0, t.count))
            {
                var captures = new List<PlannedCapture>();
                foreach (var m in Enumerable.Range(0, SampleMetricNames.Length))
                {
                    var slot = i * SampleMetricNames.Length + m;
                    if (t.includes[slot])
                    {
                        captures.Add(new PlannedCapture(SampleMetricNames[m], MeasuredValue.Of(t.values[slot] / 100m)));
                    }
                }

                // The first `count` entries are a distinct subset of the pool, so gaps arise.
                plans.Add(new FlightPlan(t.order[i], captures));
            }

            var canonical = FoldPlans(plans.OrderBy(p => p.Sequence));
            var permuted = FoldPlans(plans);

            AssertSameFlightsBySequence(canonical, permuted);
        });
    }

    private static Entry FoldPlans(IEnumerable<FlightPlan> plans)
    {
        var entry = OpenSampleEntry();
        foreach (var plan in plans)
        {
            entry = entry.Apply(new FlightOpened(plan.Sequence, DateTimeOffset.UtcNow));
            foreach (var capture in plan.Captures)
            {
                entry = entry.Apply(new MeasurementCaptured(
                    plan.Sequence,
                    new Measurement { Metric = capture.Metric, Value = capture.Value, CapturedAt = DateTimeOffset.UtcNow }));
            }
        }

        return entry;
    }

    private static void AssertSameFlightsBySequence(Entry expected, Entry actual)
    {
        actual.Flights.Select(f => f.Sequence).Should().Equal(expected.Flights.Select(f => f.Sequence));

        foreach (var i in Enumerable.Range(0, expected.Flights.Length))
        {
            var expectedFlight = expected.Flights[i];
            var actualFlight = actual.Flights[i];

            actualFlight.Measurements.Length.Should().Be(expectedFlight.Measurements.Length);
            foreach (var m in Enumerable.Range(0, expectedFlight.Measurements.Length))
            {
                actualFlight.Measurements[m].Metric.Should().Be(expectedFlight.Measurements[m].Metric);
                actualFlight.Measurements[m].Value.Should().Be(expectedFlight.Measurements[m].Value);
            }
        }
    }

    // ============================================================ P2
    // After any mix of accepted and rejected opens, Flights is strictly ascending by Sequence.

    private static readonly Gen<int> AnySequenceAttempt = Gen.Int[-2, GeneratedSequenceRange];

    [Fact]
    public void Flights_stay_sorted_after_accepted_and_rejected_opens_interleave()
    {
        AnySequenceAttempt.Array[0, 50].Sample(attempts =>
        {
            var entry = OpenSampleEntry();

            foreach (var attempted in attempts)
            {
                var result = entry.OpenFlight(attempted, maxLaunches: null, at: DateTimeOffset.UtcNow);
                if (result.IsSuccess)
                {
                    entry = entry.Apply(result.Value);
                }
                else
                {
                    result.Code.Should().BeOneOf("openFlight.sequenceNotPositive", "openFlight.duplicateSequence");
                }
            }

            var sequences = entry.Flights.Select(f => f.Sequence).ToArray();
            sequences.Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
            sequences.Should().OnlyContain(s => s >= 1);
        });
    }

    // ============================================================ P3
    // The limit is a count: after 1..max in any order, the next open fails whatever its value.

    private static readonly int[] ProbeMaxima = [2, 4, 7];

    [Fact]
    public void The_launch_limit_is_a_count_not_an_ordinal()
    {
        (from max in Gen.OneOf(ProbeMaxima)
         from order in Gen.Shuffle(Enumerable.Range(1, max).ToArray())
         select (max, order))
        .Sample(t =>
        {
            var entry = OpenSampleEntry();

            foreach (var sequence in t.order)
            {
                var result = entry.OpenFlight(sequence, t.max, at: DateTimeOffset.UtcNow);
                result.IsSuccess.Should().BeTrue($"launch {sequence} of {t.max}");
                entry = entry.Apply(result.Value);
            }

            entry.Flights.Length.Should().Be(t.max);

            var overflow = entry.OpenFlight(t.max + 1, t.max, at: DateTimeOffset.UtcNow);
            overflow.Code.Should().Be("openFlight.maxLaunchesExceeded");

            var farOverflow = entry.OpenFlight(t.max * 10, t.max, at: DateTimeOffset.UtcNow);
            farOverflow.Code.Should().Be("openFlight.maxLaunchesExceeded");
        });
    }
}
