// rem_auth-test-coverage-gaps.md WI-7/WI-8 — the D5 sign-in retry and the
// concurrent sign-in race, driven through the real LinkSignInHandler against
// the real event store (IStoreFixture, one subclass per backend). The handler
// exists and its retry is proven with fakes elsewhere; what no test yet
// proves is the store-backed shape:
//
//   I5 — the bounded retry. The pre-reads are best-effort and the
//   (Provider, Subject) unique index is the arbiter (LADR-0001 §4.4's
//   read-check-write ban untouched), so a violation means a concurrent
//   sign-in won the race. The handler re-runs the resolution EXACTLY once
//   and a second violation propagates. The race is staged deterministically
//   by wrapping the real ports: the first FindIdentityAsync misses (the read
//   model has not caught up — the race's loser's view) and the first append
//   returns the adapter's uniqueConstraintViolation; every other call is the
//   real store's, unchanged.
//
//   I6 — two concurrent first sign-ins for the same identity through the
//   real handler and the real store: one creates, the loser's append
//   violates the index, its retry resolves the winner — both return the
//   same PersonId, no duplicate person, no 500.
//
// The wrappers wrap, never reimplement: only the staged call differs, so
// what passes here is the handler's contract over the real store's
// behaviour, not a fake's idea of it.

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

    /// <summary>
    /// The sign-in principal: a validated identity token with a verified
    /// email — the shape arms 2 and 3 need (the verification gate refuses an
    /// unverified email before any append).
    /// </summary>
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
    /// Wraps the real store: the first <paramref name="failures"/> AppendAsync
    /// calls return the adapter's uniqueConstraintViolation (the race loser's
    /// view of the index); everything else — including every later append and
    /// both reads — is the real store's behaviour unchanged.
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
    /// Wraps the real people query: the first <paramref name="misses"/> reads
    /// of one (provider, subject) miss — the read model lagging the winner's
    /// commit, the exact shape a race loser observes. Every other member,
    /// and every later read of the key, is the real query's.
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
        // The race's winner already committed: person B holds the identity
        // link. The loser's view (first read) misses it; the loser's append
        // violates the index; the retry's re-resolution finds B — no second
        // person, no duplicate link.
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
        // Nobody holds the identity and nobody matches the email: the first
        // pass's create append is refused by the index (the race loser's
        // view), the retry re-runs the whole resolution and creates fresh —
        // a new stream, a new NoStream append, one person.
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
        // The bound the D5 decision names: the retry is resolution, not
        // enforcement. Two violations in a row propagate — the handler does
        // not loop.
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
        // The race's winner committed the person, the identity link and the
        // email in one place. The loser's first read misses the link, so arm 2
        // finds that same person by email: it already holds this identity, so
        // the sign-in is the same identity resolving, not a second link.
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
