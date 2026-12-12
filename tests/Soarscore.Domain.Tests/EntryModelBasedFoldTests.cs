using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Entry's fold against a reference model of shape only: flights, measurements and
/// amendment counts, with flights inserted in Sequence order.</summary>
public class EntryModelBasedFoldTests
{
    private sealed class MeasurementModel
    {
        public required string Metric { get; init; }

        public int AmendmentCount { get; set; }
    }

    private sealed class FlightModel
    {
        public required int Sequence { get; init; }

        public required List<MeasurementModel> Measurements { get; init; }
    }

    private sealed class Model
    {
        public List<FlightModel> Flights { get; } = [];

        public int PenaltyCount { get; set; }

        public string? LastAnnulmentReason { get; set; }
    }

    private sealed class Actual
    {
        public required Entry Value { get; set; }
    }

    // Reduced modulo the live flight count when the operation runs,
    // since the count isn't known when the Gen is built.
    private static readonly Gen<int> Pick = Gen.Int[0, 999];

    // Wide enough to produce gaps and out-of-order inserts; once every
    // value is taken the operation is a no-op on both sides.
    private const int GeneratedSequenceRange = 8;

    private static readonly Gen<int> SequenceAttempt = Gen.Int[1, GeneratedSequenceRange];

    private static readonly Gen<string> MetricGen = Gen.OneOf("flightTime", "landingBonus", "distance");

    private static readonly Gen<decimal> NumericValue = Gen.Int[0, 100_000].Select(i => i / 100m);

    private static readonly Gen<string> AnnulmentReason =
        Gen.OneOf("outside course", "late launch", "boundary violation");

    private static readonly GenOperation<Actual, Model> OpenFlight =
        SequenceAttempt.Operation<Actual, Model>(
            pick => $"OpenFlight({pick}→unused)",
            (actual, pick) =>
            {
                if (actual.Value.Flights.Length >= GeneratedSequenceRange)
                {
                    return;
                }

                var sequence = NextUnused(pick, actual.Value.Flights.Select(f => f.Sequence));
                actual.Value = actual.Value.Apply(new FlightOpened(sequence, DateTimeOffset.UtcNow));
            },
            (model, pick) =>
            {
                if (model.Flights.Count >= GeneratedSequenceRange)
                {
                    return;
                }

                InsertFlight(model, NextUnused(pick, model.Flights.Select(f => f.Sequence)));
            });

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

    /// <summary>Mirrors Entry.Apply(FlightOpened): insert at the first flight whose Sequence is greater.</summary>
    private static void InsertFlight(Model model, int sequence)
    {
        var index = model.Flights.FindIndex(f => f.Sequence > sequence);
        model.Flights.Insert(index < 0 ? model.Flights.Count : index,
            new FlightModel { Sequence = sequence, Measurements = [] });
    }

    private static readonly GenOperation<Actual, Model> CaptureMeasurement =
        (from pick in Pick from metric in MetricGen from value in NumericValue select (pick, metric, value))
        .Operation<Actual, Model>(
            p => $"CaptureMeasurement(#{p.pick}, {p.metric})",
            (actual, p) =>
            {
                if (actual.Value.Flights.Length == 0)
                {
                    return;
                }

                // Pick by position in the sorted list: with gaps, a count no longer names a flight.
                var sequence = actual.Value.Flights[p.pick % actual.Value.Flights.Length].Sequence;
                actual.Value = actual.Value.Apply(new MeasurementCaptured(
                    sequence,
                    new Measurement { Metric = p.metric, Value = MeasuredValue.Of(p.value), CapturedAt = DateTimeOffset.UtcNow }));
            },
            (model, p) =>
            {
                if (model.Flights.Count == 0)
                {
                    return;
                }

                var flight = model.Flights[p.pick % model.Flights.Count];
                flight.Measurements.Add(new MeasurementModel { Metric = p.metric, AmendmentCount = 0 });
            });

    private static readonly GenOperation<Actual, Model> AmendMeasurement =
        (from pick in Pick from metric in MetricGen from value in NumericValue select (pick, metric, value))
        .Operation<Actual, Model>(
            p => $"AmendMeasurement(#{p.pick}, {p.metric})",
            (actual, p) =>
            {
                if (actual.Value.Flights.Length == 0)
                {
                    return;
                }

                var sequence = actual.Value.Flights[p.pick % actual.Value.Flights.Length].Sequence;
                actual.Value = actual.Value.Apply(new MeasurementAmended(
                    sequence,
                    p.metric,
                    new Amendment { NewValue = MeasuredValue.Of(p.value), Reason = "property-test amendment", By = "PBT", At = DateTimeOffset.UtcNow }));
            },
            (model, p) =>
            {
                if (model.Flights.Count == 0)
                {
                    return;
                }

                var flight = model.Flights[p.pick % model.Flights.Count];
                foreach (var measurement in flight.Measurements.Where(m => m.Metric == p.metric))
                {
                    measurement.AmendmentCount++;
                }
            });

    private static readonly GenOperation<Actual, Model> RecordPenalty =
        Gen.Operation<Actual, Model>(
            "RecordPenalty",
            actual => actual.Value = actual.Value.Apply(new Entries.PenaltyRecorded(new Penalty { InfractionType = "test", Scope = PenaltyScope.Flight })),
            model => model.PenaltyCount++);

    private static readonly GenOperation<Actual, Model> Annul =
        AnnulmentReason.Operation<Actual, Model>(
            reason => $"Annul({reason})",
            (actual, reason) => actual.Value = actual.Value.Apply(new EntryAnnulled(new Annulment { Reason = reason, By = "PBT", At = DateTimeOffset.UtcNow })),
            (model, reason) => model.LastAnnulmentReason = reason);

    private static readonly Gen<(Actual actual, Model model)> Initial =
        Gen.Int[0, 0].Select(_ =>
        {
            var entry = Entry.Create(new EntryOpened(
                EntryId.New(), CompetitionId.New(), 1, 1, 1,
                GroupId.New(), CompetitorId.New(), ReflightRole.Original, DateTimeOffset.UtcNow));

            return (new Actual { Value = entry }, new Model());
        });

    [Fact]
    public void Random_event_sequences_fold_to_the_structurally_matching_reference_model()
    {
        Initial.SampleModelBased(
            [OpenFlight, CaptureMeasurement, AmendMeasurement, RecordPenalty, Annul],
            StructurallyEqual);
    }

    private static bool StructurallyEqual(Actual actual, Model model)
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
                if (flight.Measurements[j].Metric != flightModel.Measurements[j].Metric
                    || flight.Measurements[j].Amendments.Length != flightModel.Measurements[j].AmendmentCount)
                {
                    return false;
                }
            }
        }

        return actual.Value.Penalties.Length == model.PenaltyCount
            && actual.Value.Annulment?.Reason == model.LastAnnulmentReason;
    }
}
