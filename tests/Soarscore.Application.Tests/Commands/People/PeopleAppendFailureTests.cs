// A refused append reaches the caller as the store's own failure code, never as a success.

using AwesomeAssertions;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Tests.Common;
using Soarscore.Application.Tests.Common.People;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.Application.Tests.Commands.People;

public class PeopleAppendFailureTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 15, 10, 0, 0, TimeSpan.Zero);
    private static readonly ContactDetails Contact = new() { Email = "pete@example.org" };

    private static (AppendFailingEventStore Store, PersonId Id) Seeded(params PersonEvent[] afterRegistration)
    {
        var inner = new FakeEventStore();
        var id = PersonId.New();
        var events = new List<IDomainEvent> { new PersonRegistered(id, "Pete Moss", Contact, null, Now) };
        events.AddRange(afterRegistration);
        inner.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, events, TestContext.Current.CancellationToken)
            .GetAwaiter().GetResult();
        return (new AppendFailingEventStore(inner), id);
    }

    private static void ShouldBeRefused(Result<PersonId> result) =>
        (result.IsFailure, result.Code).Should().Be((true, AppendFailingEventStore.DefaultCode));

    [Fact]
    public async Task RegisterPerson_surfaces_a_refused_append()
    {
        var store = new AppendFailingEventStore(new FakeEventStore());
        var handler = new RegisterPersonHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        ShouldBeRefused(await handler.HandleAsync(new RegisterPerson("Pete Moss", Contact, null), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task RenamePerson_surfaces_a_refused_append()
    {
        var (store, id) = Seeded();
        var handler = new RenamePersonHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        ShouldBeRefused(await handler.HandleAsync(new RenamePerson(id, "Peter Moss"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ChangePersonContactDetails_surfaces_a_refused_append()
    {
        var (store, id) = Seeded();
        var handler = new ChangePersonContactDetailsHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        ShouldBeRefused(await handler.HandleAsync(
            new ChangePersonContactDetails(id, Contact with { HomeCity = "Wellington" }), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ChangePersonContactDetails_appends_the_new_details_when_the_store_accepts()
    {
        var inner = new FakeEventStore();
        var id = PersonId.New();
        await inner.AppendAsync(
            id.Value, ExpectedVersion.NoStream, TestActor.Value, [new PersonRegistered(id, "Pete Moss", Contact, null, Now)],
            TestContext.Current.CancellationToken);
        var handler = new ChangePersonContactDetailsHandler(inner, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new ChangePersonContactDetails(id, Contact with { HomeCity = "Wellington" }), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        var stream = (await inner.ReadStreamAsync(id.Value, 0, TestContext.Current.CancellationToken)).Value;
        stream.Should().HaveCount(2);
    }

    [Fact]
    public async Task ChangePersonClubAffiliation_surfaces_a_refused_append()
    {
        var (store, id) = Seeded();
        var handler = new ChangePersonClubAffiliationHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        ShouldBeRefused(await handler.HandleAsync(
            new ChangePersonClubAffiliation(id, new ClubAffiliation { ClubName = "Auckland Soaring Club" }),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GrantRole_surfaces_a_refused_append()
    {
        var (store, id) = Seeded();
        var handler = new GrantRoleHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        ShouldBeRefused(await handler.HandleAsync(new GrantRole(id, PersonRole.Competitor), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task RevokeRole_surfaces_a_refused_append()
    {
        var (store, id) = Seeded(new RoleGranted(PersonRole.Competitor, Now));
        var handler = new RevokeRoleHandler(store, new FakePeopleQuery(), new FakeClock(Now), TestActor.CurrentUser);

        ShouldBeRefused(await handler.HandleAsync(new RevokeRole(id, PersonRole.Competitor), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task BindIdentity_surfaces_a_refused_append()
    {
        var (store, id) = Seeded();
        var handler = new BindIdentityHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        ShouldBeRefused(await handler.HandleAsync(new BindIdentity(id, "google-oauth2", "sub-9"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task RevokeRole_of_the_only_Organiser_is_refused_with_lastOrganiser_and_appends_nothing()
    {
        var (store, id) = Seeded(new RoleGranted(PersonRole.Organiser, Now));
        var people = new FakePeopleQuery();
        people.SeedRoleCount(PersonRole.Organiser, 1);
        var handler = new RevokeRoleHandler(store, people, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(new RevokeRole(id, PersonRole.Organiser), TestContext.Current.CancellationToken);

        (result.IsFailure, result.Code, store.AppendCalls).Should().Be((true, "person.lastOrganiser", 0));
    }
}
