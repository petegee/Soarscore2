// Hand-written fakes (LADR-0003 "Doubles") for the WI-6 handler tests — a
// real DI container and a real store are Infrastructure/Api's composition
// concerns (WI-7/WI-9), not something a handler test needs.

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

/// <summary>
/// In-memory stand-in for the event store. Enforces exactly the two things
/// ExpectedVersion promises to check — NoStream and Exact — so handler tests
/// can prove the concurrency/first-append shape without a real store. It does
/// not enforce email uniqueness: that invariant lives at the Marten unique
/// index (WI-7) and is proved against a real Postgres in WI-9, not here.
/// </summary>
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

/// <summary>In-memory stand-in for the Marten-backed `people` read model (WI-7), folded with the real PeopleProjection.</summary>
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

    // WI-5 port additions (authentication-and-authorisation.md). Seeded
    // dictionaries rather than folds of IdentityLinked/RoleGranted events:
    // this fake stands in for the read model, and the projection that derives
    // those rows is WI-6/WI-8's subject with its own tests. FindIdentityAsync
    // is exercised by the WI-9 middleware tests' successors (WI-7's
    // LinkSignIn); CountByRoleAsync by the last-organiser guard. The port
    // returns PersonIdentityMatch — WI-8's adapter swap retired the interim
    // IdentityMatch shape (the two records were structurally identical).
    private readonly Dictionary<(string Provider, string Subject), PersonIdentityMatch> identities = [];

    public void SeedIdentity(string provider, string subject, PersonId personId, params PersonRole[] roles) =>
        this.identities[(provider, subject)] = new PersonIdentityMatch(personId, roles);

    public Task<PersonIdentityMatch?> FindIdentityAsync(string provider, string subject, CancellationToken cancellationToken = default) =>
        Task.FromResult(this.identities.GetValueOrDefault((provider, subject)));

    private readonly Dictionary<PersonRole, int> roleCounts = [];

    public void SeedRoleCount(PersonRole role, int count) => this.roleCounts[role] = count;

    public Task<int> CountByRoleAsync(PersonRole role, CancellationToken cancellationToken = default) =>
        Task.FromResult(this.roleCounts.GetValueOrDefault(role, 0));

    // pilot-groups.md WI-4 — the port's first owner-scoped listing. Seeded
    // rows, filtered in memory like every other id-typed read on this fake.
    private readonly List<PilotGroupSummary> pilotGroups = [];

    public void SeedPilotGroup(PilotGroupSummary summary) => this.pilotGroups.Add(summary);

    /// <summary>
    /// Folds a rename into the fake's seeded row so the create handler's
    /// owner-list pre-read sees post-rename names — the read-model equivalent
    /// of the PilotGroupRenamed fold (PilotGroupProjection.Apply's rename arm).
    /// No-op for an id the fake never seeded: the real projection would behave
    /// the same (a change event on no current row is not folded).
    /// </summary>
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

/// <summary>
/// D5's race in a can (authentication-and-authorisation.md WI-7): the
/// concurrent winner's identity row becomes readable only after the loser's
/// first append has been rejected — the first <see cref="FindIdentityAsync"/>
/// call misses, every later one delegates (and hits). <see cref="Inner"/> is
/// exposed so a test seeds the winner's row up front.
/// </summary>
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

/// <summary>
/// Decorator over <see cref="FakeEventStore"/> that fails the first
/// <c>violations</c> appends with the adapters' unique-index translation
/// (MartenEventStore.cs / FisherEventStore.cs surface the people projection's
/// email and (provider, subject) unique indexes as exactly this failure).
/// Counts every append so a test can prove the retry happened exactly once.
/// </summary>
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
