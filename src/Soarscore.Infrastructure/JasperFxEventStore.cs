// The portable half of the IEventStore adapter —
// kanban/completed/jasperfx-shared-store-contracts.md WI-4, originally
// kanban/completed/command-side-steel-thread-plan.md WI-7, LADR-0001
// §4.1/§4.4/§4.8.
//
// Everything here is written against the JasperFx.Events shared contracts that
// Marten, Polecat and Fisher each implement as their own types — no wrapper, no
// adapter. A subclass supplies only the things the shared contracts do not
// reach (see the abstract members below); nothing store-shaped appears in this
// file, and nothing store-shaped escapes the pair to the Application layer.
//
// !!! The `expectedVersion` argument of the version-checked
// Append(streamId, expectedVersion, events) overload MEANS DIFFERENT THINGS ON
// DIFFERENT STORES, and the shared contract does not say which. On Marten it is
// the stream version AFTER the new events land (current + events.Count); on
// Fisher it is the current version BEFORE they land. Get it backwards and every
// mutation after the first silently asserts the wrong version — always
// succeeding or always failing, with no error to read.
//
// This is the one place kanban/completed/jasperfx-shared-store-contracts.md was
// wrong, and it was wrong in the most dangerous available way: it recorded the
// Marten reading as "the semantics of the shared JasperFx.Events.IEventOperations
// contract, so it holds for every store implementing it". It does not. Both
// readings were established empirically, each against its own running store, and
// neither is documented by the package.
//
// ExpectedVersion.Exact(v) here always means "the stream currently has v events"
// (PersonLoader.cs's convention — v is events.Count from a prior read), so the
// translation into whatever the store wants is AppendExpectedVersion below, and
// it is abstract for exactly this reason.
//
// The safety property is unaffected either way: the guard runs inside the write
// transaction on both stores, and both signal a violation as
// EventStreamUnexpectedMaxEventIdException, which this class translates once.
//
// A store must also be configured so that the version-checked overload is
// actually honoured — on Marten that is StoreOptions.Events.AppendMode = Rich,
// and MartenEventStore.cs records what happens when it is not. Fisher has no
// such setting (FisherConfig.cs).

using System.Text.Json;
using JasperFx.Events;
using JasperFx.Events.Documents;
using Soarscore.Application;
using Soarscore.Application.Auth;
using Soarscore.Domain;

namespace Soarscore.Infrastructure;

/// <summary>
/// Store-agnostic <see cref="Soarscore.Application.IEventStore"/> implementation
/// over <see cref="IDocumentSessionFactory"/>. Subclass per backend and supply
/// the abstract members.
/// </summary>
/// <remarks>
/// The port is written out in full because JasperFx.Events has an
/// <c>IEventStore</c> of its own — an unrelated interface, and not the one this
/// class implements.
/// </remarks>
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

        // The write mechanism of kanban/completed/event-actor-attribution.md
        // WI-3: stamp the actor as a header on each event, then append the
        // stamped objects. BuildEvent returns an IEvent ("Helper to create an
        // event wrapper ... when custom metadata is needed"); both stores take
        // an IEvent argument as-is rather than rewrapping it, so the same
        // stamped list is portable across backends. The per-store difference
        // is configuration only (MartenConfig.cs / FisherConfig.cs).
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

        // Assigned from inside the exception filter below so that an exception
        // the backend does not recognise is left to propagate from the filter
        // itself — the stack is never unwound and rethrown here, which is what
        // the single-class version of this method did with `catch (Exception)
        // when (...)`.

        try
        {
            await session.SaveChangesAsync(cancellationToken);
        }
        catch (EventStreamUnexpectedMaxEventIdException)
        {
            // The one append failure the shared contract names, so the one this
            // base translates itself. It is checked before the store-specific
            // translation because that is the order the Marten-only version of
            // this method used, and a store may well wrap a lower-level
            // constraint violation inside a concurrency failure.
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

        // Same Tombstone-filtering rule as ReadAllAsync — a store's own
        // bookkeeping marker events can be interleaved into a real stream's row
        // set (confirmed on Marten, whose high-water-mark agent does exactly
        // that), and they must not reach the Application layer.
        //
        // The read mechanism of kanban/completed/event-actor-attribution.md
        // WI-4: a stream read now carries the append-time actor and the store's
        // global sequence (Position), exactly as the cross-stream read does —
        // FetchStreamAsync returns the same IEvent rows either way, so Sequence
        // is available and meaningful here too.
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
    /// Per-store: there is no shared global-sequence read.
    /// kanban/completed/jasperfx-shared-store-contracts.md WI-4 "Decision"
    /// weighed the portable <c>QueryEventsAsync</c> and rejected it — no
    /// sequence cursor, so no replay ordering guarantee, which is the whole
    /// point of LADR-0001 §4.10's replay path.
    /// </summary>
    public abstract Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
        long fromPosition,
        int batchSize,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Per-store: the shared <c>EventQuery</c> filters on a single stream id, so
    /// a many-stream read needs each backend's own set filter. Returns every
    /// event of the given streams, in any order, tombstones included.
    /// </summary>
    protected abstract Task<IReadOnlyList<IEvent>> QueryStreamsAsync(
        IReadOnlyCollection<Guid> streamIds,
        CancellationToken cancellationToken);

    /// <summary>
    /// The <c>.Events</c> accessor is the one thing WI-4 found is not on any
    /// shared session contract: each store exposes it as its own derived type
    /// (Marten's <c>IDocumentSession.Events</c> is
    /// <c>Marten.Events.IEventStoreOperations</c>, which derives from the
    /// JasperFx interface of the same simple name). One cast per backend, in
    /// place of wrapping anything.
    /// </summary>
    protected abstract IEventStoreOperations EventOperationsOf(IDocumentSessionOperations session);

    /// <summary>The read-only counterpart of <see cref="EventOperationsOf"/>.</summary>
    protected abstract IQueryEventStore EventQueriesOf(IDocumentReadOperations session);

    /// <summary>
    /// Translates <c>ExpectedVersion.Exact(currentVersion)</c> — "the stream
    /// currently holds <paramref name="currentVersion"/> events" — into the
    /// number this store's version-checked <c>Append</c> overload wants.
    /// </summary>
    /// <remarks>
    /// Abstract, and deliberately not defaulted, because the shared contract
    /// does not fix this and the two implementations we have disagree: Marten
    /// wants the post-append version, Fisher the pre-append one. There is no
    /// safe default — a wrong answer here does not throw, it quietly disables or
    /// inverts the concurrency check — so every backend is made to state its
    /// answer, and to prove it with the stale-version test in
    /// tests/Soarscore.Infrastructure.Tests/EventStoreTests.cs, which fails
    /// loudly on either mistake.
    /// </remarks>
    protected abstract long AppendExpectedVersion(long currentVersion, int eventCount);

    /// <summary>
    /// Translates a store-specific append failure into a domain failure code
    /// (LADR-0001 §4.1 — nothing store-shaped escapes this project). Returns
    /// <see langword="null"/> for an exception the backend does not recognise, which
    /// <see cref="AppendAsync"/> then leaves to propagate untouched.
    /// </summary>
    protected abstract Result<long>? TranslateAppendException(Exception exception, Guid streamId);

    private bool TryTranslateAppendException(Exception exception, Guid streamId, out Result<long>? translated)
    {
        translated = TranslateAppendException(exception, streamId);
        return translated is not null;
    }

    /// <summary>
    /// See MartenEventStore.cs's Guid.Empty note. No store is trusted to treat
    /// Guid.Empty as "a stream that does not exist", so both read and append
    /// reject it before the backend ever sees it.
    /// </summary>
    protected static Result<T> RejectEmptyStreamId<T>() =>
        Result<T>.Failure("eventStore.emptyStreamId", "A stream id must not be Guid.Empty.");

    /// <summary>
    /// Reads the append-time actor off an event row — kanban/in-progress/
    /// event-actor-attribution.md WI-4, LADR-0001 §9. The header value is the
    /// opaque JSON string <see cref="ActorJson.Serialize"/> wrote, but a store
    /// may hand it back as that string or as a parsed <see cref="JsonElement"/>,
    /// so both are accepted rather than guessed at; a missing header, or any
    /// other shape, reads as <see langword="null"/> ("unknown" — pre-existing rows have no
    /// header at all, per the story's Decision 5).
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
