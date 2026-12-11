// The one Entry to EntryView projection: effective value and instrument, flights by
// Sequence with empty ones kept, annulment but no penalties.

using System.Collections.Immutable;
using Soarscore.Domain.Entries;
using Soarscore.Domain.Scoring;

namespace Soarscore.Application.Queries.Entries;

internal static class EntryViewBuilder
{
    public static EntryView From(Entry entry)
    {
        var flights = entry.Flights
            .OrderBy(f => f.Sequence)
            .Select(flight =>
            {
                // Value follows latest-by-At, instrument follows EffectiveInstrument; resolved once per
                // flight.
                var resolved = MeasurementDigest.Resolve(flight);
                var measurements = flight.Measurements
                    .Select(m => new EntryMeasurementView(
                        m.Metric,
                        resolved.Metrics[m.Metric],
                        m.Value,
                        m.EffectiveInstrument,
                        m.CapturedAt,
                        m.Amendments))
                    .ToImmutableArray();
                return new EntryFlightView(flight.Sequence, measurements);
            })
            .ToImmutableArray();

        return new EntryView(
            entry.Id,
            entry.CompetitionRef,
            entry.PhaseOrdinal,
            entry.RoundOrdinal,
            entry.TaskRoundOrdinal,
            entry.GroupRef,
            entry.CompetitorRef,
            entry.Role,
            entry.CountsForRoundOrdinal,
            entry.Reason,
            entry.Annulment,
            flights);
    }
}
