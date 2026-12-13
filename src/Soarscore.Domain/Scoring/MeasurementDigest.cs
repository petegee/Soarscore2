// The only place amendments are resolved: the latest NewValue by At, else the original value.
// Ties on At go to the last-appended amendment, as the event log orders them.

using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

public static class MeasurementDigest
{
    /// <summary>
    /// The amendment-resolved measurements for one flight, with each measurement's effective instrument
    /// alongside; a reading and a distance share the metric's key.
    /// </summary>
    public static ResolvedMeasurements Resolve(Flight flight)
    {
        ArgumentNullException.ThrowIfNull(flight);

        var metrics = new Dictionary<string, MeasuredValue>();
        Dictionary<string, string>? instruments = null;

        foreach (var measurement in flight.Measurements)
        {
            metrics[measurement.Metric] = EffectiveValue(measurement);
            if (measurement.EffectiveInstrument is { } named)
                (instruments ??= [])[measurement.Metric] = named;
        }

        return new ResolvedMeasurements(metrics, instruments);
    }

    private static MeasuredValue EffectiveValue(Measurement measurement)
    {
        if (measurement.Amendments.IsDefaultOrEmpty)
            return measurement.Value;

        return measurement.Amendments
            .Skip(1)
            .Aggregate(measurement.Amendments[0], (latest, candidate) => candidate.At >= latest.At ? candidate : latest)
            .NewValue;
    }
}
