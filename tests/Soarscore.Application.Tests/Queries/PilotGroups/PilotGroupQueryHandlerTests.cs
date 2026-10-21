// kanban/completed/pilot-groups.md WI-4. Handler tests for the two picker
// queries: FindMyPilotGroups returns the caller's groups only (anonymous
// denial owned by the pipeline, asserted in the policy-table tests, not
// here); GetPilotGroup folds the stream, maps deleted to notFound, and denies
// non-owners with auth.forbidden.

using AwesomeAssertions;
using Soarscore.Application.Queries.People;
using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Application.Tests.Auth;
using Soarscore.Application.Tests.Common.People;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Xunit;

namespace Soarscore.Application.Tests.Queries.PilotGroups;

public class PilotGroupQueryHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 17, 9, 0, 0, TimeSpan.Zero);

    private static FakeEventStore StoreWith(PilotGroupId id, params PilotGroupEvent[] events)
    {
        var store = new FakeEventStore();
        store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, events, TestContext.Current.CancellationToken).GetAwaiter().GetResult();
        return store;
    }

    [Fact]
    public async Task FindMyPilotGroups_returns_only_the_callers_groups()
    {
        var owner = PersonId.New();
        var other = PersonId.New();
        var mine = new PilotGroupSummary(PilotGroupId.New(), owner, "Mine", []);
        var theirs = new PilotGroupSummary(PilotGroupId.New(), other, "Theirs", []);
        var peopleQuery = new FakePeopleQuery();
        peopleQuery.SeedPilotGroup(mine);
        peopleQuery.SeedPilotGroup(theirs);
        var handler = new FindMyPilotGroupsHandler(
            new FakeCurrentUser(IsAuthenticated: true, PersonId: owner), peopleQuery);

        var result = await handler.HandleAsync(new FindMyPilotGroups(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Equal(mine);
    }

    [Fact]
    public async Task FindMyPilotGroups_with_no_linked_person_returns_empty_without_denial()
    {
        var peopleQuery = new FakePeopleQuery();
        peopleQuery.SeedPilotGroup(new PilotGroupSummary(PilotGroupId.New(), PersonId.New(), "Someone's", []));
        // Anonymous under none, unlinked under mock/oidc — vacuity, not
        // denial, and no store contact the fake could observe.
        var handler = new FindMyPilotGroupsHandler(new FakeCurrentUser(), peopleQuery);

        var result = await handler.HandleAsync(new FindMyPilotGroups(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task GetPilotGroup_folds_the_stream_and_joins_member_names()
    {
        var owner = PersonId.New();
        var alice = PersonId.New();
        var bob = PersonId.New();
        var id = PilotGroupId.New();
        var store = StoreWith(id,
            new PilotGroupCreated(id, owner, "NZ Pilots", [alice], Now),
            new PilotGroupMemberAdded(bob, Now));
        var peopleQuery = new FakePeopleQuery();
        peopleQuery.Seed(new PersonSummary(alice, "Alice", "alice@example.com", null, null, null, []));
        peopleQuery.Seed(new PersonSummary(bob, "Bob", "bob@example.com", null, null, null, []));
        var handler = new GetPilotGroupHandler(
            store, peopleQuery, new FakeCurrentUser(IsAuthenticated: true, PersonId: owner));

        var result = await handler.HandleAsync(new GetPilotGroup(id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(id);
        result.Value.Owner.Should().Be(owner);
        result.Value.Name.Should().Be("NZ Pilots");
        result.Value.Members.Should().Equal(
            new PilotGroupMemberView(alice, "Alice"),
            new PilotGroupMemberView(bob, "Bob"));
    }

    [Fact]
    public async Task GetPilotGroup_of_a_deleted_group_is_notFound()
    {
        var owner = PersonId.New();
        var id = PilotGroupId.New();
        var store = StoreWith(id,
            new PilotGroupCreated(id, owner, "Gone", [], Now),
            new PilotGroupDeleted(Now));
        var handler = new GetPilotGroupHandler(
            store, new FakePeopleQuery(), new FakeCurrentUser(IsAuthenticated: true, PersonId: owner));

        var result = await handler.HandleAsync(new GetPilotGroup(id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.notFound");
    }

    [Fact]
    public async Task GetPilotGroup_of_an_unknown_id_is_notFound()
    {
        var handler = new GetPilotGroupHandler(
            new FakeEventStore(), new FakePeopleQuery(),
            new FakeCurrentUser(IsAuthenticated: true, PersonId: PersonId.New()));

        var result = await handler.HandleAsync(new GetPilotGroup(PilotGroupId.New()), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.notFound");
    }

    [Fact]
    public async Task GetPilotGroup_of_another_owners_group_is_forbidden()
    {
        var owner = PersonId.New();
        var intruder = PersonId.New();
        var id = PilotGroupId.New();
        var store = StoreWith(id, new PilotGroupCreated(id, owner, "Private", [], Now));
        var handler = new GetPilotGroupHandler(
            store, new FakePeopleQuery(), new FakeCurrentUser(IsAuthenticated: true, PersonId: intruder));

        var result = await handler.HandleAsync(new GetPilotGroup(id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("auth.forbidden");
    }
}
