// The audit log of the competition and its entry streams, grouped per stream, not interleaved.
// Read models are used only to find entry streams and person names (LADR-0001 §3).

using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using Soarscore.Application.Auth;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Queries.People;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;

namespace Soarscore.Application.Queries.Competitions;

/// <summary>The GET /competition-event-log response shape.</summary>
public sealed record CompetitionEventLogView(
    CompetitionId Id,
    string Name,
    ImmutableArray<EventLogStreamView> Streams);

/// <summary>
/// One stream's events in version order. <see cref="Kind"/> is competition, entry, person or
/// classDefinition; <see cref="Label"/> names an entry stream.
/// </summary>
public sealed record EventLogStreamView(
    Guid StreamId,
    string Kind,
    string? Label,
    ImmutableArray<EventLogEventView> Events);

/// <summary>
/// One event; <see cref="Version"/> is 1-based in its stream, <see cref="Summary"/> and
/// <see cref="Actor"/> may be null, <see cref="RecordedAt"/> is store append time (UTC).
/// </summary>
public sealed record EventLogEventView(
    long Version,
    string Name,
    string? Summary,
    JsonElement? Payload,
    Actor? Actor,
    DateTimeOffset RecordedAt);

/// <summary>Reads one competition's merged log; IncludePayload adds each full event.</summary>
public readonly record struct GetCompetitionEventLog(CompetitionId Id, bool IncludePayload = false) : IQuery<CompetitionEventLogView>;

public sealed class GetCompetitionEventLogHandler(
    IEventStore eventStore,
    IEntryQuery entryQuery,
    IPeopleQuery peopleQuery) : IQueryHandler<GetCompetitionEventLog, CompetitionEventLogView>
{
    public async Task<Result<CompetitionEventLogView>> HandleAsync(GetCompetitionEventLog query, CancellationToken cancellationToken)
    {
        // Existence and the competitor map come from the fold, never a read
        // model — the same competition.notFound CompetitionLoader produces.
        var competitionRead = await eventStore.ReadStreamAsync(query.Id.Value, 0, cancellationToken);
        if (competitionRead.IsFailure)
        {
            return Result<CompetitionEventLogView>.Failure(competitionRead.Code!, competitionRead.Message!, competitionRead.Defects);
        }

        var competitionEvents = competitionRead.Value.Select(r => r.Event).ToList();
        if (competitionEvents.Count == 0)
        {
            return Result<CompetitionEventLogView>.Failure(
                "competition.notFound", $"No competition found with id {query.Id}.");
        }

        var competition = competitionEvents.Aggregate(
            (Competition?)null, (current, e) => Competition.Apply(current, (CompetitionEvent)e))!;

        var numbersByCompetitor = competition.Competitors.ToDictionary(c => c.Id, c => c.CompetitorNumber);
        var names = await EventLogNames.LoadAsync(competition, peopleQuery, cancellationToken);

        // Only entry_index knows which entry streams exist (LADR-0001 §3); competitor numbers come
        // from the competition fold.
        var entries = await entryQuery.FindAsync(query.Id, null, null, null, null, null, cancellationToken: cancellationToken);
        var orderedEntries = entries
            .OrderBy(e => e.PhaseOrdinal)
            .ThenBy(e => e.RoundOrdinal)
            .ThenBy(e => e.TaskRoundOrdinal)
            .ThenBy(e => numbersByCompetitor.GetValueOrDefault(e.CompetitorRef, int.MaxValue))
            .ThenBy(e => e.Id.Value)
            .ToImmutableArray();

        var streams = ImmutableArray.CreateBuilder<EventLogStreamView>();
        streams.Add(StreamView(
            query.Id.Value, "competition", null, competitionRead.Value, query.IncludePayload, names));

        foreach (var entry in orderedEntries)
        {
            var entryRead = await eventStore.ReadStreamAsync(entry.Id.Value, 0, cancellationToken);
            if (entryRead.IsFailure)
            {
                return Result<CompetitionEventLogView>.Failure(entryRead.Code!, entryRead.Message!, entryRead.Defects);
            }

            streams.Add(StreamView(
                entry.Id.Value, "entry", LabelFor(entry, names), entryRead.Value, query.IncludePayload, names));
        }

        return Result<CompetitionEventLogView>.Success(
            new CompetitionEventLogView(query.Id, competition.Name, streams.ToImmutable()));
    }

    internal static EventLogStreamView StreamView(
        Guid streamId,
        string kind,
        string? label,
        IReadOnlyList<RecordedEvent> events,
        bool includePayload,
        EventLogNames names)
    {
        var views = events.Select((recorded, i) => new EventLogEventView(
            i + 1,
            EventName.Of(recorded.Event),
            EventLogSummariser.Summarise(recorded.Event, names),
            includePayload ? Payload(recorded.Event) : null,
            recorded.Actor,
            recorded.RecordedAt));

        return new EventLogStreamView(streamId, kind, label, [.. views]);
    }

    private static JsonElement Payload(IDomainEvent @event)
    {
        // Serialised as the union base type, which carries the discriminator, so "$kind" is emitted.
        return JsonSerializer.SerializeToElement(@event, @event.GetType().BaseType!, SoarscoreEventJson.Options);
    }

    private static string LabelFor(EntrySummary entry, EventLogNames names) =>
        string.Create(CultureInfo.InvariantCulture, $"{names.Competitor(entry.CompetitorRef)} — task-round {entry.PhaseOrdinal}.{entry.RoundOrdinal}.{entry.TaskRoundOrdinal}")
        + (entry.Role is ReflightRole.Original ? "" : $" ({entry.Role})");
}
