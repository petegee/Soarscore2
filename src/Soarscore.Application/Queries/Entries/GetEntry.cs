// ss_entry-measurements-read: one entry's flights and measurements, folded
// from its stream. Mirrors Competitions/GetCompetition.cs (fold, never the
// entry_index read model) and People/GetPerson.cs (record struct bound via
// [AsParameters], EntryId.Parse above).
//
// The Entry -> EntryView projection lives in EntryViewBuilder, shared with
// GetTaskRoundEntries (kanban/in-progress/ui_task-round-entries-read.md WI-1).

using System.Collections.Immutable;
using Soarscore.Application.Common.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;

namespace Soarscore.Application.Queries.Entries;

/// <summary>One measurement's current value, capture, and correction history.</summary>
public sealed record EntryMeasurementView(
    string Metric,
    MeasuredValue Value,
    MeasuredValue Original,
    string? Instrument,
    DateTimeOffset CapturedAt,
    ImmutableArray<Amendment> Amendments);

/// <summary>One flight with every captured measurement, in capture order.</summary>
public sealed record EntryFlightView(
    int Sequence,
    ImmutableArray<EntryMeasurementView> Measurements);

/// <summary>The GET /entry response shape: the folded entry plus per-flight measurements.</summary>
public sealed record EntryView(
    EntryId Id,
    CompetitionId CompetitionRef,
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    GroupId GroupRef,
    CompetitorId CompetitorRef,
    ReflightRole Role,
    int? CountsForRoundOrdinal,
    string? Reason,
    Annulment? Annulment,
    ImmutableArray<EntryFlightView> Flights);

public readonly record struct GetEntry(EntryId Id) : IQuery<EntryView>;

public sealed class GetEntryHandler(IEventStore eventStore) : IQueryHandler<GetEntry, EntryView>
{
    public async Task<Result<EntryView>> HandleAsync(GetEntry query, CancellationToken cancellationToken)
    {
        var loaded = await EntryLoader.LoadAsync(eventStore, query.Id, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<EntryView>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        return Result<EntryView>.Success(EntryViewBuilder.From(loaded.Value.Entry));
    }
}
