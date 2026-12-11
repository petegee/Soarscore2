// The Fisher/SQLite half of the IEventStore adapter: only what JasperFx's shared contracts do not
// reach. Fisher and SQLite exceptions are caught nowhere else.

using Microsoft.Data.Sqlite;
using Soarscore.Application;
using Soarscore.Domain;

namespace Soarscore.Infrastructure;

public sealed class FisherEventStore(Fisher.IDocumentStore store) : JasperFxEventStore(store)
{
    /// <summary>
    /// Fisher's <c>IDocumentSession.Events</c>: no shared session contract exposes <c>.Events</c>.
    /// </summary>
    protected override JasperFx.Events.IEventStoreOperations EventOperationsOf(
        JasperFx.Events.Documents.IDocumentSessionOperations session) =>
        ((Fisher.IDocumentSession)session).Events;

    /// <summary>The read-only counterpart. A Fisher <c>IDocumentSession</c> is
    /// also an <see cref="Fisher.IQuerySession"/>, so this serves both.</summary>
    protected override JasperFx.Events.IQueryEventStore EventQueriesOf(
        JasperFx.Events.Documents.IDocumentReadOperations session) =>
        ((Fisher.IQuerySession)session).Events;

    /// <summary>
    /// Fisher wants the version the stream holds before the append, the opposite of Marten, so it
    /// passes straight through and <paramref name="eventCount"/> is unused.
    /// </summary>
    protected override long AppendExpectedVersion(long currentVersion, int eventCount) =>
        currentVersion;

    /// <summary>
    /// The append failures with a domain meaning, mapped to the same codes on every backend.
    /// </summary>
    protected override Result<long>? TranslateAppendException(Exception exception, Guid streamId)
    {
        if (exception is Fisher.Exceptions.ExistingStreamIdCollisionException)
        {
            return Result<long>.Failure(
                "eventStore.streamAlreadyExists",
                $"Stream {streamId} already exists — expected no stream.");
        }

        if (FindUniqueViolation(exception) is { } violation)
        {
            return Result<long>.Failure(
                "eventStore.uniqueConstraintViolation",
                $"A unique constraint was violated: {violation.Message}.");
        }

        return null;
    }

    protected override async Task<IReadOnlyList<JasperFx.Events.IEvent>> QueryStreamsAsync(
        IReadOnlyCollection<Guid> streamIds,
        CancellationToken cancellationToken)
    {
        var wanted = streamIds.ToList();
        await using var session = store.QuerySession();
        return await session.Events.QueryEventsAsync(e => wanted.Contains(e.StreamId), cancellationToken);
    }

    /// <summary>
    /// Fisher can filter raw events but not order or limit them, so both happen in memory: every event
    /// from <paramref name="fromPosition"/> is read. Incremental paging would need hand-written SQL.
    /// </summary>
    public override async Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
        long fromPosition,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        await using var session = store.QuerySession();

        var events = await session.Events.QueryEventsAsync(
            e => e.Sequence >= fromPosition, cancellationToken);

        // A store's marker events must never reach the Application layer; then order and page.
        IReadOnlyList<RecordedEvent> result = [.. events
            .Where(e => e.Data is IDomainEvent)
            .OrderBy(e => e.Sequence)
            .Take(batchSize)
            .Select(e => RecordedOf(e))];
        return Result<IReadOnlyList<RecordedEvent>>.Success(result);
    }

    /// <summary>
    /// Finds the inner <see cref="SqliteException"/> for a unique or primary-key violation (extended
    /// codes 2067, 1555); other constraint failures propagate untranslated.
    /// </summary>
    private static SqliteException? FindUniqueViolation(Exception ex)
    {
        const int sqliteConstraintUnique = 2067;
        const int sqliteConstraintPrimaryKey = 1555;

        return ex.SelfAndInner()
            .OfType<SqliteException>()
            .FirstOrDefault(sqlite => sqlite.SqliteExtendedErrorCode is sqliteConstraintUnique or sqliteConstraintPrimaryKey);
    }
}
