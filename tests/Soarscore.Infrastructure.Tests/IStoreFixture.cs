// Every store-backed test is written against this, so one suite runs on every
// backend. Dropping and replaying a read model has no port, so it lives here too.

using Soarscore.Application;
using Soarscore.Application.Queries.CompetitionClasses;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Queries.People;
using Soarscore.Domain;

namespace Soarscore.Infrastructure.Tests;

public interface IStoreFixture
{
    IEventStore EventStore { get; }

    IPeopleQuery PeopleQuery { get; }

    IClassLibraryQuery ClassLibraryQuery { get; }

    ICompetitionsQuery CompetitionsQuery { get; }

    /// <summary>The entry_index query port.</summary>
    IEntryQuery EntryQuery { get; }

    /// <summary>
    /// Drops one read model's documents, leaving the event log untouched. An
    /// operator's action, so no application port exposes it.
    /// </summary>
    Task DropDocumentsAsync<TDocument>(CancellationToken cancellationToken)
        where TDocument : notnull;

    /// <summary>
    /// Replays the event log through one named Inline projection, on demand, never
    /// the async daemon. The pinned name means the same on every backend.
    /// </summary>
    Task RebuildProjectionAsync(string projectionName, CancellationToken cancellationToken);

    /// <summary>
    /// Appends to a fresh stream with no actor header, which the port cannot do.
    /// A store operation, so it lives only on the fixture.
    /// </summary>
    Task AppendWithoutActorHeaderAsync(
        Guid streamId, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken);

    /// <summary>
    /// Reads a stored document's JSON through the store's own serializer, as a query does,
    /// so legacy documents can be replayed without raw SQL.
    /// </summary>
    TDocument ReadStoredDocument<TDocument>(string json);

    /// <summary>
    /// The JSON the store's own event serializer writes for an event, as it is stored.
    /// </summary>
    string WriteStoredEvent<TEvent>(TEvent storedEvent)
        where TEvent : IDomainEvent;

    /// <summary>
    /// Reads stored event JSON through the store's own event serializer, so earlier
    /// payload shapes can be replayed without raw SQL.
    /// </summary>
    TEvent ReadStoredEvent<TEvent>(string json)
        where TEvent : IDomainEvent;
}
