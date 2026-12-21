// Sign-in edges: a same-identity race resolves to the person, an unverified bootstrap email
// fails the whole sign-in, and only a unique-index clash is retried.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.People;
using Soarscore.Application.Tests.Auth;
using Soarscore.Application.Tests.Common;
using Soarscore.Application.Tests.Common.People;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.Application.Tests.Commands.People;

public class LinkSignInRefusalTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 15, 10, 0, 0, TimeSpan.Zero);
    private const string Email = "pete@example.org";

    private static FakeCurrentUser SignedIn(bool emailVerified = true) =>
        new(IsAuthenticated: true, Provider: "google-oauth2", Subject: "sub-1", Email: Email, Name: "Pete Moss", EmailVerified: emailVerified);

    private static async Task<PersonId> SeedAsync(FakeEventStore store, params PersonEvent[] afterRegistration)
    {
        var id = PersonId.New();
        List<IDomainEvent> events = [new PersonRegistered(id, "Pete Moss", new ContactDetails { Email = Email }, null, Now), .. afterRegistration];
        await store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, events, TestContext.Current.CancellationToken);
        return id;
    }

    private static LinkSignInHandler Handler(IEventStore store, IPeopleQuery people, FakeCurrentUser user, params string[] bootstrap) =>
        new(store, people, user, new FakeClock(Now), new AuthBootstrap(bootstrap));

    [Fact]
    public async Task An_email_match_whose_person_already_holds_this_exact_identity_resolves_to_that_person()
    {
        var store = new FakeEventStore();
        var id = await SeedAsync(store, new IdentityLinked("google-oauth2", "sub-1", Now));
        var people = new FakePeopleQuery();
        people.Seed(new PersonSummary(id, "Pete Moss", Email, null, null, null, []));

        var result = await Handler(store, people, SignedIn()).HandleAsync(new LinkSignIn(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value.PersonId.Should().Be(id);
        (await store.ReadStreamAsync(id.Value, 0, TestContext.Current.CancellationToken)).Value.Should().HaveCount(2);
    }

    [Fact]
    public async Task A_known_identity_on_a_bootstrap_email_the_provider_has_not_verified_fails_emailNotVerified()
    {
        var store = new FakeEventStore();
        var id = await SeedAsync(store);
        var people = new FakePeopleQuery();
        people.SeedIdentity("google-oauth2", "sub-1", id);

        var result = await Handler(store, people, SignedIn(emailVerified: false), Email)
            .HandleAsync(new LinkSignIn(), TestContext.Current.CancellationToken);

        (result.IsFailure, result.Code).Should().Be((true, "auth.signIn.emailNotVerified"));
        (await store.ReadStreamAsync(id.Value, 0, TestContext.Current.CancellationToken)).Value.Should().HaveCount(1);
    }

    [Fact]
    public async Task A_refused_bootstrap_grant_append_fails_the_sign_in_with_the_stores_code()
    {
        var inner = new FakeEventStore();
        var id = await SeedAsync(inner);
        var people = new FakePeopleQuery();
        people.SeedIdentity("google-oauth2", "sub-1", id);
        var store = new AppendFailingEventStore(inner);

        var result = await Handler(store, people, SignedIn(), Email).HandleAsync(new LinkSignIn(), TestContext.Current.CancellationToken);

        (result.IsFailure, result.Code).Should().Be((true, AppendFailingEventStore.DefaultCode));
    }

    [Fact]
    public async Task A_refused_first_sign_in_append_that_is_not_a_unique_clash_is_not_retried()
    {
        var store = new AppendFailingEventStore(new FakeEventStore());

        var result = await Handler(store, new FakePeopleQuery(), SignedIn()).HandleAsync(new LinkSignIn(), TestContext.Current.CancellationToken);

        (result.Code, store.AppendCalls).Should().Be((AppendFailingEventStore.DefaultCode, 1));
    }

    [Fact]
    public async Task A_refused_bootstrap_grant_after_an_email_match_link_fails_the_sign_in_with_the_stores_code()
    {
        var inner = new FakeEventStore();
        var id = await SeedAsync(inner);
        var people = new FakePeopleQuery();
        people.Seed(new PersonSummary(id, "Pete Moss", Email, null, null, null, []));
        var store = new AppendFailingEventStore(inner, succeedFirst: 1);

        var result = await Handler(store, people, SignedIn(), Email).HandleAsync(new LinkSignIn(), TestContext.Current.CancellationToken);

        (result.IsFailure, result.Code, store.AppendCalls).Should().Be((true, AppendFailingEventStore.DefaultCode, 2));
    }

    [Fact]
    public async Task A_refused_identity_link_append_on_an_email_match_fails_with_the_stores_code()
    {
        var inner = new FakeEventStore();
        var id = await SeedAsync(inner);
        var people = new FakePeopleQuery();
        people.Seed(new PersonSummary(id, "Pete Moss", Email, null, null, null, []));
        var store = new AppendFailingEventStore(inner);

        var result = await Handler(store, people, SignedIn()).HandleAsync(new LinkSignIn(), TestContext.Current.CancellationToken);

        (result.Code, store.AppendCalls).Should().Be((AppendFailingEventStore.DefaultCode, 1));
    }
}
