// The one Entry -> EntryView projection, shared by GET /entry and
// GET /task-round-entries so both build the view one way
// (kanban/in-progress/ui_task-round-entries-read.md WI-1). Moved out of
// GetEntryHandler unchanged.
//
// Per-measurement fields follow the settled decisions: value is the
// MeasurementDigest effective value (latest-by-At, last-appended tiebreak),
// instrument is Measurement.EffectiveInstrument (last-appended restatement),
// original is the initial capture Value, amendments ride in stream order.
// Flights ascend by Sequence (the fold already holds that; sorted
// defensively), measurements keep capture order, empty flights included.
// Annulment is the full ruling or null; penalties are out of scope.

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
                // The canonical amendment resolution (MeasurementDigest):
                // value follows latest-by-At, instrument follows
                // EffectiveInstrument. Resolved once per flight, not
                // re-derived per measurement.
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
