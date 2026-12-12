// The event-store port: no IQueryable, no store type. Every append carries the acting identity.

using Soarscore.Application.Auth;
using Soarscore.Domain;

namespace Soarscore.Application;

/// <summary>
/// The caller's expectation for an append, enforced by the store's (stream_id, version)
/// uniqueness, never by read-check-write (LADR-0001 §4.4).
/// </summary>
public readonly record struct ExpectedVersion
{
    private enum Kind { Any, NoStream, Exact }

    private readonly Kind kind;

    private ExpectedVersion(Kind kind, long version)
    {
        this.kind = kind;
        Version = version;
    }

    /// <summary>The version being appended after, meaningful only when this is <see cref="Exact"/>.</summary>
    public long Version { get; }

    public bool IsAny => this.kind == Kind.Any;

    public bool IsNoStream => this.kind == Kind.NoStream;

    public bool IsExact => this.kind == Kind.Exact;

    /// <summary>No concurrency check — the caller does not care what else has happened to the stream.</summary>
    public static ExpectedVersion Any { get; } = new(Kind.Any, 0);

    /// <summary>The stream must not already exist — the shape of every aggregate's first append.</summary>
    public static ExpectedVersion NoStream { get; } = new(Kind.NoStream, 0);

    /// <summary>The stream must be at exactly this version: the shape of every mutation.</summary>
    public static ExpectedVersion Exact(long version) => new(Kind.Exact, version);
}

/// <summary>
/// An event read back with its position, stream and actor provenance (LADR-0001 §9).
/// <see cref="RecordedAt"/> is store append time, not domain time.
/// </summary>
public sealed record RecordedEvent(
    Guid StreamId, long Version, long Position, Actor? Actor, IDomainEvent Event, DateTimeOffset RecordedAt);

public interface IEventStore
{
    /// <summary>
    /// Appends <paramref name="events"/> to <paramref name="streamId"/>; <paramref name="actor"/>
    /// is required, recorded as log metadata (LADR-0001 §9).
    /// </summary>
    Task<Result<long>> AppendAsync(
        Guid streamId,
        ExpectedVersion expected,
        Actor actor,
        IReadOnlyList<IDomainEvent> events,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<RecordedEvent>>> ReadStreamAsync(
        Guid streamId,
        long fromVersion,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads many streams from version 0 (empty if missing). Duplicate ids collapse; any
    /// <see cref="Guid.Empty"/> fails the whole call.
    /// </summary>
    Task<Result<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>> ReadStreamsAsync(
        IReadOnlyCollection<Guid> streamIds,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
        long fromPosition,
        int batchSize,
        CancellationToken cancellationToken = default);
}
