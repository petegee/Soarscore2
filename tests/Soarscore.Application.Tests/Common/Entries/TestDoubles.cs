// Hand-written fakes (LADR-0003 "Doubles") for the WI-6/WI-7 handler tests —
// a real DI container and a real store are Infrastructure/Api's composition
// concerns (WI-9), not something a handler test needs. Local to this
// namespace rather than reused from People/TestDoubles.cs or
// Competitions/TestDoubles.cs, following the same precedent
// Competitions/TestDoubles.cs's header records for not sharing People's copy.

using System.Diagnostics.CodeAnalysis;
using Soarscore.Application.Auth;
using Soarscore.Application.Queries.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;


namespace Soarscore.Application.Tests.Common.Entries;

internal sealed class FakeClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

internal sealed class FakeEventStore : IEventStore
{
    private readonly Dictionary<Guid, List<IDomainEvent>> streams = [];
    private readonly Dictionary<Guid, List<Actor?>> actors = [];

    public IReadOnlyDictionary<Guid, List<IDomainEvent>> Streams => this.streams;

    public Task<Result<long>> AppendAsync(
        Guid streamId, ExpectedVersion expected, Actor actor, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken = default)
        => AppendCoreAsync(streamId, expected, actor, events);

    // WI-5: append with no actor header — the shape of a pre-existing row (or
    // an absent header). The port always stamps (WI-3), so the endpoint's
    // null-actor rendering needs a fake-only way to write a headerless row.
    public Task<Result<long>> AppendWithoutActorAsync(
        Guid streamId, ExpectedVersion expected, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken = default)
        => AppendCoreAsync(streamId, expected, null, events);

    private Task<Result<long>> AppendCoreAsync(
        Guid streamId, ExpectedVersion expected, Actor? actor, IReadOnlyList<IDomainEvent> events)
    {
        var stream = this.streams.GetValueOrDefault(streamId) ?? [];

        if (expected.IsNoStream && stream.Count != 0)
        {
            return Task.FromResult(Result<long>.Failure("eventStore.streamAlreadyExists", $"Stream {streamId} already exists."));
        }

        if (expected.IsExact && expected.Version != stream.Count)
        {
            return Task.FromResult(Result<long>.Failure("eventStore.concurrencyConflict", $"Expected version {expected.Version} but stream {streamId} is at {stream.Count}."));
        }

        var updated = new List<IDomainEvent>(stream);
        updated.AddRange(events);
        this.streams[streamId] = updated;

        // WI-4: record the actor per appended event so the fake round-trips it
        // through RecordedEvent like a real store does.
        var streamActors = this.actors.GetValueOrDefault(streamId) ?? [];
        streamActors.AddRange(events.Select(_ => actor));
        this.actors[streamId] = streamActors;

        return Task.FromResult(Result<long>.Success(updated.Count));
    }

    public Task<Result<IReadOnlyList<RecordedEvent>>> ReadStreamAsync(
        Guid streamId, long fromVersion, CancellationToken cancellationToken = default)
    {
        var stream = this.streams.GetValueOrDefault(streamId) ?? [];
        var streamActors = this.actors.GetValueOrDefault(streamId) ?? [];
        IReadOnlyList<RecordedEvent> slice = [.. stream
            .Select((e, index) => new RecordedEvent(streamId, index + 1, index + 1, streamActors.ElementAtOrDefault(index), e, FakeRecordedAt.Of(index)))
            .Skip((int)fromVersion)];
        return Task.FromResult(Result<IReadOnlyList<RecordedEvent>>.Success(slice));
    }

    public Task<Result<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>> ReadStreamsAsync(
        IReadOnlyCollection<Guid> streamIds, CancellationToken cancellationToken = default) =>
        EventStoreReads.ReadStreamsAsync(this, streamIds, cancellationToken);

    public Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
        long fromPosition, int batchSize, CancellationToken cancellationToken = default)
    {
        var all = this.streams
            .SelectMany(stream => stream.Value.Select((e, index) => new RecordedEvent(
                stream.Key, index + 1, index + 1,
                this.actors.GetValueOrDefault(stream.Key)?.ElementAtOrDefault(index), e, FakeRecordedAt.Of(index))))
            .Skip((int)fromPosition)
            .Take(batchSize)
            .ToList();

        return Task.FromResult(Result<IReadOnlyList<RecordedEvent>>.Success(all));
    }
}

/// <summary>In-memory stand-in for the Marten-backed `entry_index` read model (WI-9).</summary>
internal sealed class FakeEntryQuery : IEntryQuery
{
    private readonly List<EntrySummary> entries = [];

    public void Seed(EntrySummary summary) => this.entries.Add(summary);

    public Task<IReadOnlyList<EntrySummary>> FindAsync(
        CompetitionId competitionRef,
        int? phaseOrdinal,
        int? roundOrdinal,
        int? taskRoundOrdinal,
        GroupId? groupRef,
        CompetitorId? competitorRef,
        EntryId? entryRef = null,
        CancellationToken cancellationToken = default)
    {
        // entryRef (authentication-and-authorisation.md WI-5) is a complete
        // key on its own — mirrored from IEntryQuery.cs/DocumentEntryQuery.cs
        // so the fake and the adapter cannot drift.
        var query = entryRef is { } singleEntry
            ? this.entries.Where(e => e.Id == singleEntry)
            : this.entries.Where(e => e.CompetitionRef == competitionRef);

        if (entryRef is null && phaseOrdinal is { } phase)
        {
            query = query.Where(e => e.PhaseOrdinal == phase);
        }

        if (entryRef is null && roundOrdinal is { } round)
        {
            query = query.Where(e => e.RoundOrdinal == round);
        }

        if (entryRef is null && taskRoundOrdinal is { } taskRound)
        {
            query = query.Where(e => e.TaskRoundOrdinal == taskRound);
        }

        if (entryRef is null && groupRef is { } group)
        {
            query = query.Where(e => e.GroupRef == group);
        }

        if (entryRef is null && competitorRef is { } competitor)
        {
            query = query.Where(e => e.CompetitorRef == competitor);
        }

        return Task.FromResult<IReadOnlyList<EntrySummary>>([.. query]);
    }
}

/// <summary>Hand-written fake (LADR-0003 "Doubles") — resolves handlers from a fixed dictionary, no real DI container.</summary>
[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
    Justification = "Per-namespace duplicate of the sibling Common folders' FakeServiceProvider; current callers bind the Competitions/People copies via alias or using, so this copy is presently uninstantiated.")]
internal sealed class FakeServiceProvider(Dictionary<Type, object> services) : IServiceProvider
{
    public object? GetService(Type serviceType) => services.GetValueOrDefault(serviceType);
}
