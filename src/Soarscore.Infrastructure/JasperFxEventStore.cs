// Store-agnostic half of IEventStore. Beware: expectedVersion on the version-checked Append means the
// version after the new events on Marten but before them on Fisher; see AppendExpectedVersion.

using System.Text.Json;
using JasperFx.Events;
using JasperFx.Events.Documents;
using Soarscore.Application;
using Soarscore.Application.Auth;
using Soarscore.Domain;

namespace Soarscore.Infrastructure;

/// <summary>
/// Store-agnostic <see cref="Soarscore.Application.IEventStore"/> over <see cref="IDocumentSessionFactory"/>.
/// The port is written in full because JasperFx has an unrelated <c>IEventStore</c>.
/// </summary>
public abstract class JasperFxEventStore(IDocumentSessionFactory sessions) : Application.IEventStore
{
    public async Task<Result<long>> AppendAsync(
        Guid streamId,
        ExpectedVersion expected,
        Actor actor,
        IReadOnlyList<IDomainEvent> events,
        CancellationToken cancellationToken = default)
    {
        if (streamId == Guid.Empty)
        {
            return RejectEmptyStreamId<long>();
        }

        await using var session = sessions.LightweightSession();
        var eventOperations = EventOperationsOf(session);

        // Stamp the actor as a header on each event. Both stores take a built IEvent as-is, so the same
        // stamped list is portable; only configuration differs.
        var stamped = events.Select<IDomainEvent, object>(e =>
        {
            var wrapped = eventOperations.BuildEvent(e);
            wrapped.SetHeader(ActorJson.HeaderKey, ActorJson.Serialize(actor));
            return wrapped;
        }).ToList();

        if (expected.IsNoStream)
        {
            eventOperations.StartStream(streamId, stamped);
        }
        else if (expected.IsExact)
        {
            eventOperations.Append(streamId, AppendExpectedVersion(expected.Version, stamped.Count), stamped);
        }
        else
        {
            eventOperations.Append(streamId, stamped);
        }

        // Unrecognised exceptions propagate from the filter itself, so the stack is never rethrown.

        try
        {
            await session.SaveChangesAsync(cancellationToken);
        }
        catch (EventStreamUnexpectedMaxEventIdException)
        {
            // Checked before the store-specific translation, since a store may wrap a constraint violation
            // inside a concurrency failure.
            return Result<long>.Failure(
                "eventStore.concurrencyConflict",
                $"Stream {streamId} was modified since it was last read.");
        }
        catch (Exception ex) when (TryTranslateAppendException(ex, streamId, out var translated))
        {
            // Anything the backend recognises, it translates; anything it does
            // not is not ours to turn into a made-up failure code.
            return translated!.Value;
        }

        // IEventStoreOperations derives from IQueryEventStore, so the write
        // session's own accessor answers this — no second cast.
        var state = await eventOperations.FetchStreamStateAsync(streamId, cancellationToken);
        return Result<long>.Success(state!.Version);
    }

    public async Task<Result<IReadOnlyList<RecordedEvent>>> ReadStreamAsync(
        Guid streamId,
        long fromVersion,
        CancellationToken cancellationToken = default)
    {
        if (streamId == Guid.Empty)
        {
            return RejectEmptyStreamId<IReadOnlyList<RecordedEvent>>();
        }

        await using var session = sessions.QuerySession();
        var events = await EventQueriesOf(session)
            .FetchStreamAsync(streamId, fromVersion: fromVersion, token: cancellationToken);

        // A store's marker events can interleave a real stream (Marten's do) and must not reach the
        // Application layer. The read also carries the actor and global Position.
        IReadOnlyList<RecordedEvent> result = [.. events
            .Where(e => e.Data is IDomainEvent)
            .Select(e => RecordedOf(e))];
        return Result<IReadOnlyList<RecordedEvent>>.Success(result);
    }

    public async Task<Result<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>> ReadStreamsAsync(
        IReadOnlyCollection<Guid> streamIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(streamIds);

        if (streamIds.Contains(Guid.Empty))
        {
            return RejectEmptyStreamId<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>();
        }

        var wanted = streamIds.Distinct().ToArray();
        var found = new Dictionary<Guid, IReadOnlyList<RecordedEvent>>();

        if (wanted.Length > 0)
        {
            var events = await QueryStreamsAsync(wanted, cancellationToken);

            // Tombstones are filtered as in ReadStreamAsync; version order is
            // restored here because the filter query promises no ordering.
            found = events
                .Where(e => e.Data is IDomainEvent)
                .GroupBy(e => e.StreamId)
                .ToDictionary(
                    g => g.Key,
                    g => (IReadOnlyList<RecordedEvent>)[.. g.OrderBy(e => e.Version).Select(e => RecordedOf(e))]);
        }

        IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>> result = wanted.ToDictionary(
            id => id,
            id => found.TryGetValue(id, out var list) ? list : []);
        return Result<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>.Success(result);
    }

    /// <summary>
    /// Per-store: the portable QueryEventsAsync has no sequence cursor, so no replay ordering.
    /// </summary>
    public abstract Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
        long fromPosition,
        int batchSize,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Per-store, as the shared EventQuery filters one stream only. Any order, tombstones included.
    /// </summary>
    protected abstract Task<IReadOnlyList<IEvent>> QueryStreamsAsync(
        IReadOnlyCollection<Guid> streamIds,
        CancellationToken cancellationToken);

    /// <summary>
    /// No shared session contract exposes <c>.Events</c>, so each backend casts it once.
    /// </summary>
    protected abstract IEventStoreOperations EventOperationsOf(IDocumentSessionOperations session);

    /// <summary>The read-only counterpart of <see cref="EventOperationsOf"/>.</summary>
    protected abstract IQueryEventStore EventQueriesOf(IDocumentReadOperations session);

    /// <summary>
    /// The number this store's Append wants for a stream holding <paramref name="currentVersion"/> events.
    /// No safe default: a wrong answer never throws, it silently disables or inverts the check.
    /// </summary>
    protected abstract long AppendExpectedVersion(long currentVersion, int eventCount);

    /// <summary>
    /// Translates a store-specific append failure to a domain code; null leaves it to propagate.
    /// </summary>
    protected abstract Result<long>? TranslateAppendException(Exception exception, Guid streamId);

    private bool TryTranslateAppendException(Exception exception, Guid streamId, out Result<long>? translated)
    {
        translated = TranslateAppendException(exception, streamId);
        return translated is not null;
    }

    /// <summary>
    /// No store is trusted to treat Guid.Empty as a missing stream, so reads and appends reject it.
    /// </summary>
    protected static Result<T> RejectEmptyStreamId<T>() =>
        Result<T>.Failure("eventStore.emptyStreamId", "A stream id must not be Guid.Empty.");

    /// <summary>
    /// Reads the actor header, which a store may return as a string or a <see cref="JsonElement"/>;
    /// anything else, including no header, is null ("unknown").
    /// </summary>
    protected static RecordedEvent RecordedOf(IEvent e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return new RecordedEvent(
            e.StreamId, e.Version, e.Sequence, ActorOf(e), (IDomainEvent)e.Data, e.Timestamp.ToUniversalTime());
    }

    protected static Actor? ActorOf(IEvent e)
    {
        ArgumentNullException.ThrowIfNull(e);
        var header = e.GetHeader(ActorJson.HeaderKey);

        var value = header switch
        {
            string s => s,
            JsonElement { ValueKind: JsonValueKind.String } json => json.GetString(),
            _ => null,
        };

        return ActorJson.TryParse(value);
    }
}
