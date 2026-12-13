// Hand-written fakes for the handler tests.

using Soarscore.Application.Auth;
using Soarscore.Application.Queries.People;
using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;


namespace Soarscore.Application.Tests.Common.People;

internal sealed class FakeClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

/// <summary>In-memory event store enforcing only NoStream and Exact. Email uniqueness lives in the
/// database's unique index and is not enforced here.</summary>
internal sealed class FakeEventStore : IEventStore
{
    private readonly Dictionary<Guid, List<IDomainEvent>> streams = [];
    private readonly Dictionary<Guid, List<Actor>> actors = [];

    public Task<Result<long>> AppendAsync(
        Guid streamId, ExpectedVersion expected, Actor actor, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken = default)
    {
        var stream = this.streams.GetValueOrDefault(streamId) ?? [];

        if (expected.IsNoStream && stream.Count != 0)
        {
            return Task.FromResult(Result<long>.Failure("eventStore.streamExists", $"Stream {streamId} already exists."));
        }

        if (expected.IsExact && expected.Version != stream.Count)
        {
            return Task.FromResult(Result<long>.Failure("eventStore.concurrencyConflict", $"Expected version {expected.Version} but stream {streamId} is at {stream.Count}."));
        }

        var updated = new List<IDomainEvent>(stream);
        updated.AddRange(events);
        this.streams[streamId] = updated;

        // The actor is recorded per event, so RecordedEvent round-trips it like a real store.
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

/// <summary>In-memory stand-in for the `people` read model, folded with the real
/// PeopleProjection.</summary>
internal sealed class FakePeopleQuery : IPeopleQuery
{
    private readonly List<PersonSummary> people = [];

    public void Seed(PersonSummary summary) => this.people.Add(summary);

    public Task<PersonSummary?> FindByEmailAsync(string email, CancellationToken cancellationToken = default) =>
        Task.FromResult(this.people.FirstOrDefault(p => p.Email == Person.NormaliseEmail(email)));

    public Task<IReadOnlyList<PersonSummary>> SearchByNameAsync(string name, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PersonSummary>>(
            [.. this.people.Where(p => p.Name.Contains(name, StringComparison.OrdinalIgnoreCase))]);

    public Task<IReadOnlyList<PersonSummary>> FindByIdsAsync(IReadOnlyList<PersonId> ids, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PersonSummary>>([.. this.people.Where(p => ids.Contains(p.Id))]);

    // Seeded dictionaries, not folds of IdentityLinked and RoleGranted: this stands in for the
    // read model, and the projection has its own tests.
    private readonly Dictionary<(string Provider, string Subject), PersonIdentityMatch> identities = [];

    public void SeedIdentity(string provider, string subject, PersonId personId, params PersonRole[] roles) =>
        this.identities[(provider, subject)] = new PersonIdentityMatch(personId, roles);

    public Task<PersonIdentityMatch?> FindIdentityAsync(string provider, string subject, CancellationToken cancellationToken = default) =>
        Task.FromResult(this.identities.GetValueOrDefault((provider, subject)));

    private readonly Dictionary<PersonRole, int> roleCounts = [];

    public void SeedRoleCount(PersonRole role, int count) => this.roleCounts[role] = count;

    public Task<int> CountByRoleAsync(PersonRole role, CancellationToken cancellationToken = default) =>
        Task.FromResult(this.roleCounts.GetValueOrDefault(role, 0));

    // Owner-scoped listing: seeded rows filtered in memory.
    private readonly List<PilotGroupSummary> pilotGroups = [];

    public void SeedPilotGroup(PilotGroupSummary summary) => this.pilotGroups.Add(summary);

    /// <summary>Applies a rename to the seeded row, as the projection would, so the create pre-read
    /// sees the new name. No-op for an unseeded id.</summary>
    public void MirrorRename(PilotGroupId id, string name)
    {
        var index = this.pilotGroups.FindIndex(g => g.Id == id);
        if (index >= 0)
        {
            this.pilotGroups[index] = this.pilotGroups[index] with { Name = name };
        }
    }

    public Task<IReadOnlyList<PilotGroupSummary>> FindPilotGroupsByOwnerAsync(PersonId owner, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PilotGroupSummary>>([.. this.pilotGroups.Where(g => g.Owner == owner)]);
}

/// <summary>The sign-in race: the first <see cref="FindIdentityAsync"/> misses and later ones hit,
/// as the winner's row appears only after the loser's append is rejected.</summary>
internal sealed class RaceWinnerIdentityQuery(FakePeopleQuery inner) : IPeopleQuery
{
    public FakePeopleQuery Inner => inner;

    public int IdentityLookups { get; private set; }

    public Task<PersonSummary?> FindByEmailAsync(string email, CancellationToken cancellationToken = default) =>
        inner.FindByEmailAsync(email, cancellationToken);

    public Task<IReadOnlyList<PersonSummary>> SearchByNameAsync(string name, CancellationToken cancellationToken = default) =>
        inner.SearchByNameAsync(name, cancellationToken);

    public Task<IReadOnlyList<PersonSummary>> FindByIdsAsync(IReadOnlyList<PersonId> ids, CancellationToken cancellationToken = default) =>
        inner.FindByIdsAsync(ids, cancellationToken);

    public Task<int> CountByRoleAsync(PersonRole role, CancellationToken cancellationToken = default) =>
        inner.CountByRoleAsync(role, cancellationToken);

    public Task<IReadOnlyList<PilotGroupSummary>> FindPilotGroupsByOwnerAsync(PersonId owner, CancellationToken cancellationToken = default) =>
        inner.FindPilotGroupsByOwnerAsync(owner, cancellationToken);

    public Task<PersonIdentityMatch?> FindIdentityAsync(string provider, string subject, CancellationToken cancellationToken = default)
    {
        IdentityLookups++;
        return IdentityLookups == 1
            ? Task.FromResult<PersonIdentityMatch?>(null)
            : inner.FindIdentityAsync(provider, subject, cancellationToken);
    }
}

/// <summary>Fails the first <c>violations</c> appends as the adapters report a unique-index clash,
/// counting all appends so the single retry can be proved.</summary>
internal sealed class FakeUniqueIndexEventStore(FakeEventStore inner, int violations) : IEventStore
{
    public int AppendCalls { get; private set; }

    public Task<Result<long>> AppendAsync(
        Guid streamId, ExpectedVersion expected, Actor actor, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken = default)
    {
        AppendCalls++;
        if (AppendCalls <= violations)
        {
            return Task.FromResult(Result<long>.Failure(
                "eventStore.uniqueConstraintViolation",
                $"A unique index in the people projection rejected the append to stream {streamId}."));
        }

        return inner.AppendAsync(streamId, expected, actor, events, cancellationToken);
    }

    public Task<Result<IReadOnlyList<RecordedEvent>>> ReadStreamAsync(
        Guid streamId, long fromVersion, CancellationToken cancellationToken = default) =>
        inner.ReadStreamAsync(streamId, fromVersion, cancellationToken);

    public Task<Result<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>> ReadStreamsAsync(
        IReadOnlyCollection<Guid> streamIds, CancellationToken cancellationToken = default) =>
        inner.ReadStreamsAsync(streamIds, cancellationToken);

    public Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
        long fromPosition, int batchSize, CancellationToken cancellationToken = default) =>
        inner.ReadAllAsync(fromPosition, batchSize, cancellationToken);
}

/// <summary>Hand-written fake (LADR-0003 "Doubles") — resolves handlers from a fixed dictionary, no real DI container.</summary>
internal sealed class FakeServiceProvider(Dictionary<Type, object> services) : IServiceProvider
{
    public object? GetService(Type serviceType) => services.GetValueOrDefault(serviceType);
}
