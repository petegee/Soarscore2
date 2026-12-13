using System.Collections.Immutable;
using System.Globalization;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;

namespace Soarscore.Domain.Entries;

public sealed partial record Entry
{
    // An instrument reading follows capture's rule: exact membership in the
    // named tape's reading set, no precision inherited.
    private static Result<MeasurementAmended> AmendWithInstrument(
        int flightSequence,
        string metric,
        MeasuredValue newValue,
        string reason,
        string by,
        DateTimeOffset at,
        string instrument,
        ImmutableArray<DeclaredInstrument> declaredInstruments)
    {
        if (ResolveInstrument(instrument, metric, declaredInstruments, "amendMeasurement") is { } defect)
        {
            return Result<MeasurementAmended>.Failure(defect.Code, defect.Message);
        }

        var scale = declaredInstruments.First(d => d.Instrument == instrument).Scale;
        if (newValue.Number is not { } reading || !scale.ContainsReading(reading))
        {
            return Result<MeasurementAmended>.Failure(
                "amendMeasurement.readingNotOnScale",
                $"'{newValue.Number?.ToString(CultureInfo.InvariantCulture) ?? "no reading"}' is not a mark on instrument '{instrument}' — " +
                "a reading is an exact member of the named tape's reading set.");
        }

        var readAmendment = new Amendment
        {
            NewValue = newValue,
            Instrument = instrument,
            Reason = reason,
            By = by,
            At = at,
        };

        return Result<MeasurementAmended>.Success(new MeasurementAmended(flightSequence, metric, readAmendment));
    }

    // Rounded to the metric's precision, as capture stores it.
    private static Result<MeasurementAmended> AmendWithoutInstrument(
        int flightSequence,
        string metric,
        MeasuredValue newValue,
        string reason,
        string by,
        DateTimeOffset at,
        MetricDefinition metricDefinition)
    {
        var correctedValue = metricDefinition.Precision is { } precision && newValue.Number is { } number
            ? newValue with { Number = RoundingSupport.ApplyRounding(number, precision) }
            : newValue;

        var amendment = new Amendment
        {
            NewValue = correctedValue,
            Instrument = null,
            Reason = reason,
            By = by,
            At = at,
        };

        return Result<MeasurementAmended>.Success(new MeasurementAmended(flightSequence, metric, amendment));
    }
}
