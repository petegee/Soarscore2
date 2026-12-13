// LinkSignInHandler's single retry and the concurrent first sign-in race against
// the real store. The wrappers change only the staged call, never reimplement.

using AwesomeAssertions;
using Soarscore.Application;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.People;
using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public abstract class LinkSignInHandlerTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    private const string SignInProvider = "auth0";

    private static string FreshEmail(string tag) => $"signin-{tag}-{Guid.NewGuid():N}@example.test";

    private static LinkSignInHandler Handler(
        IEventStore eventStore, IPeopleQuery peopleQuery, ICurrentUser user) =>
        new(eventStore, peopleQuery, user, TimeProvider.System, new AuthBootstrap([]));

    private static PersonRegistered Registered(PersonId id, string email) =>
        new(id, $"Person {email}", new ContactDetails { Email = email }, null, DateTimeOffset.UtcNow);

    private static IdentityLinked Linked(string subject) => new(SignInProvider, subject, DateTimeOffset.UtcNow);

    /// <summary>A validated identity token with a verified email; an unverified one is refused.</summary>
    private sealed record SignInUser(string Provider, string Subject, string Email, string? Name = "Rig") : ICurrentUser
    {
        public bool IsAuthenticated => true;

        public bool EmailVerified => true;

        public PersonId? PersonId => null;

        public IReadOnlyList<PersonRole> Roles => [];

        public bool HasRole(PersonRole role) => false;

        public Actor Actor => Actor.ForPerson(null, Provider, Subject);
    }

    /// <summary>
    /// The real store, except the first <paramref name="failures"/> appends return
    /// uniqueConstraintViolation, as a race loser sees the index.
    /// </summary>
    private sealed class FirstAppendsViolateStore(IEventStore inner, int failures) : IEventStore
    {
        private int remaining = failures;

        public Task<Result<long>> AppendAsync(
            Guid streamId, ExpectedVersion expected, Actor actor, IReadOnlyList<IDomainEvent> events,
            CancellationToken cancellationToken = default)
        {
            if (this.remaining > 0)
            {
                this.remaining--;
                return Task.FromResult(Result<long>.Failure(
                    "eventStore.uniqueConstraintViolation",
                    "A concurrent sign-in linked this identity first — the (Provider, Subject) index refused the append."));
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

    /// <summary>
    /// The real people query, except the first <paramref name="misses"/> reads of one
    /// (provider, subject) miss, as for a race loser's lagging read model.
    /// </summary>
    private sealed class LaggingPeopleQuery(IPeopleQuery inner, string keyProvider, string keySubject, int misses) : IPeopleQuery
    {
        private int remaining = misses;

        public Task<PersonIdentityMatch?> FindIdentityAsync(string provider, string subject, CancellationToken cancellationToken = default)
        {
            if (this.remaining > 0
                && string.Equals(provider, keyProvider, StringComparison.Ordinal)
                && string.Equals(subject, keySubject, StringComparison.Ordinal))
            {
                this.remaining--;
                return Task.FromResult<PersonIdentityMatch?>(null);
            }

            return inner.FindIdentityAsync(provider, subject, cancellationToken);
        }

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
    }

    // ---- I5: the bounded retry, both resolutions the retry can find ---------

    [Fact]
    public async Task A_unique_violation_re_resolves_and_returns_the_winning_person()
    {
        // The winner (person B) already holds the link; the loser misses it, its append
        // violates the index, and the retry finds B: no second person or link.
        const string subject = "sub-retry-resolves";
        var winnerId = PersonId.New();
        var seed = await fixture.EventStore.AppendAsync(
            winnerId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [Registered(winnerId, FreshEmail("winner")), Linked(subject)],
            TestContext.Current.CancellationToken);
        seed.IsSuccess.Should().BeTrue();

        var user = new SignInUser(SignInProvider, subject, FreshEmail("loser"));
        var store = new FirstAppendsViolateStore(fixture.EventStore, failures: 1);
        var people = new LaggingPeopleQuery(fixture.PeopleQuery, SignInProvider, subject, misses: 1);

        var result = await Handler(store, people, user).HandleAsync(new LinkSignIn(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue("the retry resolves the winner the first pass could not see");
        result.Value!.PersonId.Should().Be(winnerId);
    }

    [Fact]
    public async Task A_unique_violation_on_the_create_arm_retries_the_append()
    {
        // Nobody holds the identity or email: the first create is refused by the index,
        // and the retry creates one person.
        const string subject = "sub-retry-creates";
        var user = new SignInUser(SignInProvider, subject, FreshEmail("creator"));
        var store = new FirstAppendsViolateStore(fixture.EventStore, failures: 1);
        var people = new LaggingPeopleQuery(fixture.PeopleQuery, SignInProvider, subject, misses: 2);

        var result = await Handler(store, people, user).HandleAsync(new LinkSignIn(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue("the retry's create append is a new stream with a fresh expected version");
        var match = await fixture.PeopleQuery.FindIdentityAsync(SignInProvider, subject, TestContext.Current.CancellationToken);
        match.Should().NotBeNull("the retried create appended the identity link");
        match.PersonId.Should().Be(result.Value!.PersonId);
    }

    [Fact]
    public async Task A_second_unique_violation_propagates()
    {
        // The retry is resolution, not enforcement: a second violation propagates.
        const string subject = "sub-retry-propagates";
        var user = new SignInUser(SignInProvider, subject, FreshEmail("bounded"));
        var store = new FirstAppendsViolateStore(fixture.EventStore, failures: 2);
        var people = new LaggingPeopleQuery(fixture.PeopleQuery, SignInProvider, subject, misses: 2);

        var result = await Handler(store, people, user).HandleAsync(new LinkSignIn(), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue("a second violation propagates — the retry is bounded");
        result.Code.Should().Be("eventStore.uniqueConstraintViolation");
    }

    [Fact]
    public async Task A_sign_in_that_misses_its_own_identity_resolves_to_the_person_the_racing_caller_linked()
    {
        // The loser misses the winner's link but finds that person by email, who already
        // holds the identity, so no second link is made.
        const string subject = "sub-own-identity";
        var email = FreshEmail("own-identity");
        var winnerId = PersonId.New();
        var seed = await fixture.EventStore.AppendAsync(
            winnerId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [Registered(winnerId, email), Linked(subject)],
            TestContext.Current.CancellationToken);
        seed.IsSuccess.Should().BeTrue();

        var user = new SignInUser(SignInProvider, subject, email);
        var people = new LaggingPeopleQuery(fixture.PeopleQuery, SignInProvider, subject, misses: 1);

        var result = await Handler(fixture.EventStore, people, user).HandleAsync(new LinkSignIn(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue("the identity is already this person's, so there is nothing to link");
        result.Value!.PersonId.Should().Be(winnerId);
    }

    // ---- I6: the concurrent race, both callers real --------------------------

    [Fact]
    public async Task Two_concurrent_sign_ins_for_one_identity_resolve_to_one_person()
    {
        const string subject = "sub-concurrent";
        var user = new SignInUser(SignInProvider, subject, FreshEmail("concurrent"));
        var handler = Handler(fixture.EventStore, fixture.PeopleQuery, user);

        var first = handler.HandleAsync(new LinkSignIn(), TestContext.Current.CancellationToken);
        var second = handler.HandleAsync(new LinkSignIn(), TestContext.Current.CancellationToken);
        var results = await Task.WhenAll(first, second);

        results.Should().OnlyContain(r => r.IsSuccess, "the arbiter plus the bounded retry turn the race into idempotence — no 500");
        results.Select(r => r.Value!.PersonId).Distinct().Should().ContainSingle("one person, no duplicate");

        var match = await fixture.PeopleQuery.FindIdentityAsync(SignInProvider, subject, TestContext.Current.CancellationToken);
        match.Should().NotBeNull();
        match.PersonId.Should().Be(results[0].Value!.PersonId);
    }
}

[Trait("Category", "Storage")]
public sealed class PostgresLinkSignInHandlerTests(PostgresFixture fixture) : LinkSignInHandlerTests<PostgresFixture>(fixture);

public sealed class SqliteLinkSignInHandlerTests(SqliteFixture fixture) : LinkSignInHandlerTests<SqliteFixture>(fixture);
