// Marten half of IEventStore; Marten/Npgsql exceptions are caught only here. AppendMode must be Rich,
// and Guid.Empty must never reach Marten: FetchStreamAsync would return every stream's events.

using Marten;
using Marten.Exceptions;
using Npgsql;
using Soarscore.Application;
using Soarscore.Domain;

namespace Soarscore.Infrastructure;

public sealed class MartenEventStore(IDocumentStore store) : JasperFxEventStore(store)
{
    /// <summary>
    /// Marten's <c>IDocumentSession.Events</c>, which derives from the JasperFx contract.
    /// </summary>
    protected override JasperFx.Events.IEventStoreOperations EventOperationsOf(
        JasperFx.Events.Documents.IDocumentSessionOperations session) =>
        ((IDocumentSession)session).Events;

    /// <summary>
    /// The read-only <c>Events</c>; a Marten document session is also a query session.
    /// </summary>
    protected override JasperFx.Events.IQueryEventStore EventQueriesOf(
        JasperFx.Events.Documents.IDocumentReadOperations session) =>
        ((IQuerySession)session).Events;

    /// <summary>
    /// Marten wants the version the stream will hold after the append.
    /// </summary>
    protected override long AppendExpectedVersion(long currentVersion, int eventCount) =>
        currentVersion + eventCount;

    /// <summary>
    /// The append failures with a domain meaning. Marten's typed collision is checked first, since
    /// the generic unique-violation walk could otherwise claim a wrapped one.
    /// </summary>
    protected override Result<long>? TranslateAppendException(Exception exception, Guid streamId)
    {
        if (exception is ExistingStreamIdCollisionException)
        {
            return Result<long>.Failure(
                "eventStore.streamAlreadyExists",
                $"Stream {streamId} already exists — expected no stream.");
        }

        if (FindUniqueViolation(exception) is { } violation)
        {
            return Result<long>.Failure(
                "eventStore.uniqueConstraintViolation",
                $"A unique constraint was violated: {violation.ConstraintName}.");
        }

        return null;
    }

    protected override async Task<IReadOnlyList<JasperFx.Events.IEvent>> QueryStreamsAsync(
        IReadOnlyCollection<Guid> streamIds,
        CancellationToken cancellationToken)
    {
        var wanted = streamIds.ToList();
        await using var session = store.QuerySession();
        return await session.Events.QueryAllRawEvents()
            .Where(e => wanted.Contains(e.StreamId))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Per-store: the portable query API has no sequence cursor, and ordered replay is its only use.
    /// </summary>
    public override async Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
        long fromPosition,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        await using var session = store.QuerySession();

        var events = await session.Events.QueryAllRawEvents()
            .Where(e => e.Sequence >= fromPosition)
            .OrderBy(e => e.Sequence)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        // Marten's Tombstone events are bookkeeping and must not reach the Application layer.
        IReadOnlyList<RecordedEvent> result = [.. events
            .Where(e => e.Data is IDomainEvent)
            .Select(e => RecordedOf(e))];
        return Result<IReadOnlyList<RecordedEvent>>.Success(result);
    }

    /// <summary>
    /// Finds the inner Postgres unique violation (SqlState 23505) that Marten wraps in its own type.
    /// </summary>
    private static PostgresException? FindUniqueViolation(Exception ex)
    {
        return ex.SelfAndInner()
            .OfType<PostgresException>()
            .FirstOrDefault(pg => pg.SqlState == PostgresErrorCodes.UniqueViolation);
    }
}
