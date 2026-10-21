// The event-store port — kanban/completed/command-side-steel-thread-plan.md WI-3,
// LADR-0001 §4.1, amended by §9 (kanban/completed/event-actor-attribution.md).
// Exactly the three methods the ADR permits, and no more: no IQueryable, no
// Marten type appears above Soarscore.Infrastructure, which is the only project
// allowed to implement this interface (WI-7). §9 adds one required argument —
// the acting identity on AppendAsync, WI-3 — and its read-side widening lands
// in WI-4; the three methods survive in name and number.

using Soarscore.Application.Auth;
using Soarscore.Domain;

namespace Soarscore.Application;

/// <summary>
/// The concurrency check for <see cref="IEventStore.AppendAsync"/>. Backed by
/// the store's <c>(stream_id, version)</c> uniqueness constraint, never by a
/// read-check-write (LADR-0001 §4.4) — this type only states the caller's
/// expectation, it does not perform the check.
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
    public static ExpectedVersion Any { get; } = new(Kind.Any, default);

    /// <summary>The stream must not already exist — the shape of every aggregate's first append.</summary>
    public static ExpectedVersion NoStream { get; } = new(Kind.NoStream, default);

    /// <summary>The stream must be at exactly this version — the shape of every mutation, per the WI-6 handler template.</summary>
    public static ExpectedVersion Exact(long version) => new(Kind.Exact, version);
}

/// <summary>
/// One event as read back from the store, carrying the addressing metadata and
/// the append-time provenance that a fold does not need but a replay and an
/// audit read do. Both read paths populate <see cref="Position"/> from the
/// store's global sequence (<c>IEvent.Sequence</c>) — including
/// <see cref="IEventStore.ReadStreamAsync"/>, which previously returned bare
/// events — so it stays meaningful and non-nullable everywhere. LADR-0001 §9
/// inverted the old rationale that a single-stream read need not carry
/// addressing metadata: a stream read now carries provenance
/// (<see cref="Actor"/>), and <see cref="IEventStore.ReadAllAsync"/> spans
/// every stream in the log (LADR-0001 §4.10's full read-model replay) and must
/// also say which stream each event belongs to. <see cref="RecordedAt"/> is the
/// store's append time (UTC) — an infrastructure fact, not a domain time
/// (LADR-0001 §4.7); a replay need not preserve it.
/// </summary>
public sealed record RecordedEvent(
    Guid StreamId, long Version, long Position, Actor? Actor, IDomainEvent Event, DateTimeOffset RecordedAt);

public interface IEventStore
{
    /// <summary>
    /// Appends <paramref name="events"/> to <paramref name="streamId"/>.
    /// <paramref name="actor"/> is the acting identity for this append, recorded
    /// as store-level metadata on the immutable log (LADR-0001 §9) — required,
    /// never ambient and never defaulted, so every site states its provenance.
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

    Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
        long fromPosition,
        int batchSize,
        CancellationToken cancellationToken = default);
}
