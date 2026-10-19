// kanban/completed/pilot-groups.md WI-3. Handler tests against
// FakeEventStore with a stub ICurrentUser carrying a fixed PersonId and a
// fake IPeopleQuery: success appends exactly one event at the right version;
// unknown group → pilotGroup.notFound; unknown member →
// pilotGroup.unknownPerson; duplicate add / absent remove / blank rename
// surface the domain codes unchanged (blank-name cases assert no store
// contact preceded the refusal); organiser B mutating organiser A's group →
// auth.forbidden with no append; stale version →
// eventStore.concurrencyConflict. Pipeline rows (OrganiserPolicy deny paths)
// are covered by the policy-table tests, not here.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application;
using Soarscore.Application.Commands.PilotGroups;
using Soarscore.Application.Queries.People;
using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Application.Tests.Auth;
using Soarscore.Application.Tests.Shared.People;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Xunit;

namespace Soarscore.Application.Tests.Commands.PilotGroups;

public class PilotGroupCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 17, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Decorator over <see cref="FakeEventStore"/> counting reads and
    /// appends, so tests can prove a refusal spent no store contact.</summary>
    private sealed class RecordingEventStore(FakeEventStore inner) : IEventStore
    {
        public int ReadCalls { get; private set; }

        public int AppendCalls { get; private set; }

        /// <summary>When true, the next append goes out with a wrong expected
        /// version — the stale-version shape, whatever the handler sent.</summary>
        public bool CorruptNextAppendVersion { get; set; }

        public Task<Result<long>> AppendAsync(
            Guid streamId, ExpectedVersion expected, Actor actor, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken = default)
        {
            AppendCalls++;
            if (CorruptNextAppendVersion)
            {
                CorruptNextAppendVersion = false;
                expected = ExpectedVersion.Exact(-1);
            }

            return inner.AppendAsync(streamId, expected, actor, events, cancellationToken);
        }

        public Task<Result<IReadOnlyList<RecordedEvent>>> ReadStreamAsync(
            Guid streamId, long fromVersion, CancellationToken cancellationToken = default)
        {
            ReadCalls++;
            return inner.ReadStreamAsync(streamId, fromVersion, cancellationToken);
        }

        public Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
            long fromPosition, int batchSize, CancellationToken cancellationToken = default) =>
            inner.ReadAllAsync(fromPosition, batchSize, cancellationToken);
    }

    private sealed record Fixture(PersonId Owner, FakeEventStore Store, FakePeopleQuery People, FakeCurrentUser User)
    {
        public FakeClock Clock { get; } = new(Now);
    }

    private static Fixture NewFixture()
    {
        var owner = PersonId.New();
        return new Fixture(
            owner,
            new FakeEventStore(),
            new FakePeopleQuery(),
            new FakeCurrentUser(IsAuthenticated: true, PersonId: owner));
    }

    private static PersonId SeedPerson(Fixture f, string? email = null)
    {
        var id = PersonId.New();
        f.Store.AppendAsync(
            id.Value,
            ExpectedVersion.NoStream, TestActor.Value,
            [new PersonRegistered(id, "Pilot", new ContactDetails { Email = email ?? $"{id.Value}@example.com" }, null, Now)])
            .GetAwaiter().GetResult();
        var summary = new PersonSummary(id, "Pilot", email ?? $"{id.Value}@example.com", null, null, null, []);
        f.People.Seed(summary);
        return id;
    }

    private static PilotGroupId SeedGroup(Fixture f, string name, params PersonId[] members)
    {
        var id = PilotGroupId.New();
        f.Store.AppendAsync(
            id.Value,
            ExpectedVersion.NoStream, TestActor.Value,
            [new PilotGroupCreated(id, f.Owner, name, members, Now)])
            .GetAwaiter().GetResult();
        f.People.SeedPilotGroup(new PilotGroupSummary(id, f.Owner, name, members));
        return id;
    }

    [Fact]
    public async Task Create_with_members_appends_exactly_one_event_at_NoStream_and_returns_the_new_id()
    {
        var f = NewFixture();
        var alice = SeedPerson(f);
        var bob = SeedPerson(f);
        var handler = new CreatePilotGroupHandler(f.Store, f.People, f.User, f.Clock);

        var result = await handler.HandleAsync(new CreatePilotGroup("NZ Pilots", [alice, bob]), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var events = await f.Store.ReadStreamAsync(result.Value.Value, 0, CancellationToken.None);
        events.Value.Should().HaveCount(1);
        var created = events.Value[0].Event.Should().BeOfType<PilotGroupCreated>().Subject;
        created.Id.Should().Be(result.Value);
        created.Owner.Should().Be(f.Owner);
        created.Name.Should().Be("NZ Pilots");
        created.Members.Should().Equal([alice, bob]);
        created.At.Should().Be(Now);
    }

    [Fact]
    public async Task Create_with_a_blank_name_refuses_before_any_store_contact()
    {
        var inner = new FakeEventStore();
        var store = new RecordingEventStore(inner);
        var f = NewFixture();
        var handler = new CreatePilotGroupHandler(store, f.People, f.User, f.Clock);

        var result = await handler.HandleAsync(new CreatePilotGroup("   ", []), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.name.blank");
        store.ReadCalls.Should().Be(0);
        store.AppendCalls.Should().Be(0);
    }

    [Fact]
    public async Task Create_without_a_linked_person_refuses_ownerMissing_before_any_store_contact()
    {
        var inner = new FakeEventStore();
        var store = new RecordingEventStore(inner);
        var f = NewFixture();
        var handler = new CreatePilotGroupHandler(
            store, f.People, new FakeCurrentUser(IsAuthenticated: true), f.Clock);

        var result = await handler.HandleAsync(new CreatePilotGroup("NZ Pilots", []), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.ownerMissing");
        store.ReadCalls.Should().Be(0);
        store.AppendCalls.Should().Be(0);
    }

    [Fact]
    public async Task Create_naming_an_unregistered_person_refuses_unknownPerson()
    {
        var f = NewFixture();
        SeedPerson(f);
        var handler = new CreatePilotGroupHandler(f.Store, f.People, f.User, f.Clock);

        var result = await handler.HandleAsync(
            new CreatePilotGroup("NZ Pilots", [PersonId.New()]), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.unknownPerson");
    }

    [Fact]
    public async Task Create_with_a_taken_name_refuses_nameTaken()
    {
        var f = NewFixture();
        SeedGroup(f, "NZ Pilots");
        var handler = new CreatePilotGroupHandler(f.Store, f.People, f.User, f.Clock);

        var result = await handler.HandleAsync(new CreatePilotGroup("NZ Pilots", []), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.nameTaken");
    }

    [Fact]
    public async Task Create_with_duplicate_members_surfaces_the_domain_code()
    {
        var f = NewFixture();
        var alice = SeedPerson(f);
        var handler = new CreatePilotGroupHandler(f.Store, f.People, f.User, f.Clock);

        var result = await handler.HandleAsync(new CreatePilotGroup("NZ Pilots", [alice, alice]), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.members.duplicate");
    }

    [Fact]
    public async Task Rename_appends_and_echoes_the_id()
    {
        var f = NewFixture();
        var id = SeedGroup(f, "Old");
        var handler = new RenamePilotGroupHandler(f.Store, f.User, f.Clock);

        var result = await handler.HandleAsync(new RenamePilotGroup(id, "New"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(id);
        var events = await f.Store.ReadStreamAsync(id.Value, 0, CancellationToken.None);
        events.Value.Should().HaveCount(2);
        events.Value[1].Event.Should().Be(new PilotGroupRenamed("New", Now));
    }

    [Fact]
    public async Task Rename_with_a_blank_name_surfaces_the_domain_code()
    {
        var f = NewFixture();
        var id = SeedGroup(f, "Old");
        var handler = new RenamePilotGroupHandler(f.Store, f.User, f.Clock);

        var result = await handler.HandleAsync(new RenamePilotGroup(id, "  "), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.name.blank");
    }

    [Fact]
    public async Task AddMember_appends_and_echoes_the_id()
    {
        var f = NewFixture();
        var id = SeedGroup(f, "NZ Pilots");
        var alice = SeedPerson(f);
        var handler = new AddPilotGroupMemberHandler(f.Store, f.User, f.Clock);

        var result = await handler.HandleAsync(new AddPilotGroupMember(id, alice), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(id);
        var events = await f.Store.ReadStreamAsync(id.Value, 0, CancellationToken.None);
        events.Value.Should().HaveCount(2);
        events.Value[1].Event.Should().Be(new PilotGroupMemberAdded(alice, Now));
    }

    [Fact]
    public async Task AddMember_of_an_unregistered_person_refuses_unknownPerson()
    {
        var f = NewFixture();
        var id = SeedGroup(f, "NZ Pilots");
        var handler = new AddPilotGroupMemberHandler(f.Store, f.User, f.Clock);

        var result = await handler.HandleAsync(new AddPilotGroupMember(id, PersonId.New()), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.unknownPerson");
    }

    [Fact]
    public async Task AddMember_of_a_present_member_surfaces_the_domain_code()
    {
        var f = NewFixture();
        var alice = SeedPerson(f);
        var id = SeedGroup(f, "NZ Pilots", alice);
        var handler = new AddPilotGroupMemberHandler(f.Store, f.User, f.Clock);

        var result = await handler.HandleAsync(new AddPilotGroupMember(id, alice), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.memberAlreadyPresent");
    }

    [Fact]
    public async Task RemoveMember_appends_and_echoes_the_id()
    {
        var f = NewFixture();
        var alice = SeedPerson(f);
        var id = SeedGroup(f, "NZ Pilots", alice);
        var handler = new RemovePilotGroupMemberHandler(f.Store, f.User, f.Clock);

        var result = await handler.HandleAsync(new RemovePilotGroupMember(id, alice), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(id);
    }

    [Fact]
    public async Task RemoveMember_of_an_absent_member_surfaces_the_domain_code()
    {
        var f = NewFixture();
        var id = SeedGroup(f, "NZ Pilots");
        var handler = new RemovePilotGroupMemberHandler(f.Store, f.User, f.Clock);

        var result = await handler.HandleAsync(new RemovePilotGroupMember(id, PersonId.New()), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.memberNotFound");
    }

    [Fact]
    public async Task Delete_appends_and_echoes_the_id()
    {
        var f = NewFixture();
        var alice = SeedPerson(f);
        var id = SeedGroup(f, "NZ Pilots", alice);
        var handler = new DeletePilotGroupHandler(f.Store, f.User, f.Clock);

        var result = await handler.HandleAsync(new DeletePilotGroup(id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(id);
        var events = await f.Store.ReadStreamAsync(id.Value, 0, CancellationToken.None);
        events.Value.Should().HaveCount(2);
        events.Value[1].Event.Should().Be(new PilotGroupDeleted(Now));
    }

    [Fact]
    public async Task Mutating_an_unknown_group_refuses_notFound()
    {
        var f = NewFixture();
        var unknown = PilotGroupId.New();

        (await new RenamePilotGroupHandler(f.Store, f.User, f.Clock)
            .HandleAsync(new RenamePilotGroup(unknown, "New"), CancellationToken.None))
            .Code.Should().Be("pilotGroup.notFound");
        (await new AddPilotGroupMemberHandler(f.Store, f.User, f.Clock)
            .HandleAsync(new AddPilotGroupMember(unknown, PersonId.New()), CancellationToken.None))
            .Code.Should().Be("pilotGroup.notFound");
        (await new RemovePilotGroupMemberHandler(f.Store, f.User, f.Clock)
            .HandleAsync(new RemovePilotGroupMember(unknown, PersonId.New()), CancellationToken.None))
            .Code.Should().Be("pilotGroup.notFound");
        (await new DeletePilotGroupHandler(f.Store, f.User, f.Clock)
            .HandleAsync(new DeletePilotGroup(unknown), CancellationToken.None))
            .Code.Should().Be("pilotGroup.notFound");
    }

    [Fact]
    public async Task Organiser_B_mutating_organiser_As_group_is_forbidden_with_no_append()
    {
        var f = NewFixture();
        var alice = SeedPerson(f);
        var id = SeedGroup(f, "A's Group", alice);
        var inner = f.Store;
        var store = new RecordingEventStore(inner);
        var intruder = new FakeCurrentUser(IsAuthenticated: true, PersonId: PersonId.New());

        var rename = await new RenamePilotGroupHandler(store, intruder, f.Clock)
            .HandleAsync(new RenamePilotGroup(id, "Stolen"), CancellationToken.None);
        var add = await new AddPilotGroupMemberHandler(store, intruder, f.Clock)
            .HandleAsync(new AddPilotGroupMember(id, alice), CancellationToken.None);
        var remove = await new RemovePilotGroupMemberHandler(store, intruder, f.Clock)
            .HandleAsync(new RemovePilotGroupMember(id, alice), CancellationToken.None);
        var delete = await new DeletePilotGroupHandler(store, intruder, f.Clock)
            .HandleAsync(new DeletePilotGroup(id), CancellationToken.None);

        rename.Code.Should().Be("auth.forbidden");
        add.Code.Should().Be("auth.forbidden");
        remove.Code.Should().Be("auth.forbidden");
        delete.Code.Should().Be("auth.forbidden");
        store.AppendCalls.Should().Be(0, "a forbidden mutation must not reach the store");
        var events = await inner.ReadStreamAsync(id.Value, 0, CancellationToken.None);
        events.Value.Should().HaveCount(1, "the group stream is unchanged");
    }

    [Fact]
    public async Task Stale_version_surfaces_concurrencyConflict()
    {
        var f = NewFixture();
        var id = SeedGroup(f, "NZ Pilots");
        var inner = f.Store;
        var store = new RecordingEventStore(inner) { CorruptNextAppendVersion = true };
        var handler = new RenamePilotGroupHandler(store, f.User, f.Clock);

        var result = await handler.HandleAsync(new RenamePilotGroup(id, "New"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("eventStore.concurrencyConflict");
    }
}
