// Local fakes, as the other namespaces' are internal. The event store reports a NoStream
// collision as "eventStore.streamAlreadyExists", like the real adapter.

using Soarscore.Application.Auth;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;


namespace Soarscore.Application.Tests.Common.Competitions;

internal sealed class FakeClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

internal sealed class FakeEventStore : IEventStore
{
    private readonly Dictionary<Guid, List<IDomainEvent>> streams = [];
    private readonly Dictionary<Guid, List<Actor>> actors = [];

    public IReadOnlyDictionary<Guid, List<IDomainEvent>> Streams => this.streams;

    /// <summary>How many times AppendAsync was called — proves "one append" and "no append on a no-op".</summary>
    public int AppendCallCount { get; private set; }

    public Task<Result<long>> AppendAsync(
        Guid streamId, ExpectedVersion expected, Actor actor, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken = default)
    {
        AppendCallCount++;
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

/// <summary>In-memory stand-in for the `competitions` read model.</summary>
internal sealed class FakeCompetitionsQuery : ICompetitionsQuery
{
    private readonly List<CompetitionSummary> competitions = [];

    public void Seed(CompetitionSummary summary) => this.competitions.Add(summary);

    public Task<IReadOnlyList<CompetitionSummary>> SearchAsync(
        DateOnly? onOrAfter, string? classContentHash, CancellationToken cancellationToken = default)
    {
        IEnumerable<CompetitionSummary> query = this.competitions;
        if (onOrAfter is { } threshold)
        {
            query = query.Where(c => c.StartDate >= threshold);
        }

        if (!string.IsNullOrWhiteSpace(classContentHash))
        {
            query = query.Where(c => c.ClassContentHash == classContentHash);
        }

        return Task.FromResult<IReadOnlyList<CompetitionSummary>>([.. query]);
    }

    // A missing key means no configured policy, which the capture policy treats as OrganisersOnly.
    private readonly Dictionary<CompetitionId, CapturePolicy?> capturePolicies = [];

    public void SeedCapturePolicy(CompetitionId competitionRef, CapturePolicy? policy) =>
        this.capturePolicies[competitionRef] = policy;

    public Task<CapturePolicy?> FindCapturePolicyAsync(CompetitionId competitionRef, CancellationToken cancellationToken = default) =>
        Task.FromResult(this.capturePolicies.GetValueOrDefault(competitionRef));

    // A missing (competition, person) key means "holds no competitor", which the policy denies.
    private readonly Dictionary<(CompetitionId CompetitionRef, PersonId PersonRef), CompetitorLookup> competitors = [];

    public void SeedCompetitor(CompetitionId competitionRef, PersonId personId, CompetitorLookup lookup) =>
        this.competitors[(competitionRef, personId)] = lookup;

    public Task<CompetitorLookup?> FindCompetitorForPersonAsync(CompetitionId competitionRef, PersonId personId, CancellationToken cancellationToken = default) =>
        Task.FromResult(this.competitors.GetValueOrDefault((competitionRef, personId)));

    public Task<IReadOnlyList<CompetitionCompetitorRow>> FindCompetitorRowsForPersonAsync(PersonId personId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<CompetitionCompetitorRow>>(
        [
            .. this.competitors
                .Where(c => c.Key.PersonRef == personId)
                .Select(c => new CompetitionCompetitorRow(c.Value.CompetitorRef, c.Key.CompetitionRef, personId, c.Value.WithdrawnAt)),
        ]);
}

/// <summary>Hand-written fake (LADR-0003 "Doubles") — resolves handlers from a fixed dictionary, no real DI container.</summary>
internal sealed class FakeServiceProvider(Dictionary<Type, object> services) : IServiceProvider
{
    public object? GetService(Type serviceType) => services.GetValueOrDefault(serviceType);
}
