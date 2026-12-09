// kanban/completed/pilot-groups.md WI-6 — the store-backed tests for the
// pilot-group rows of the `people` read model, against real PostgreSQL via
// Testcontainers and Fisher/SQLite temp files rather than the FakeEventStore
// doubles the Application-layer handler tests use. Written once against
// IStoreFixture so the same suite runs unchanged on both backends (one
// `dotnet test`; the BDD acceptance suite selects its store per run via
// SOARSCORE_TEST_STORE in AcceptanceFixture).
//
// Four proofs, each backend-sensitive in a way fakes cannot give:
//   - create-with-members round-trips through the real handlers into the
//     real read model (Inline, read-your-own-writes for the handler pre-reads);
//   - the exact-ordinal collation theory: "NZ Pilots" vs "nz pilots" coexist
//     under one owner while an exact duplicate second create is rejected by
//     the (Owner, Name) compound index as
//     eventStore.uniqueConstraintViolation — the arbiter surviving the real
//     append path on each backend, not just the fake (the friendly
//     pilotGroup.nameTaken pre-read is Application-tested; here the appends
//     go straight to the store, the AuthenticationEventStoreTests arbiter
//     shape, so the index itself decides);
//   - delete removes the row on both backends (the explicit-delete arms, not
//     the fold) and frees the name for reuse — the reuse boundary is the
//     arbiter, not the fold; the name-reuse assertion is gated on this
//     proof passing on both backends first;
//   - drop-and-replay lands identical (LADR-0001 §4.10).

using AwesomeAssertions;
using Soarscore.Application;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Commands.PilotGroups;
using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Soarscore.Infrastructure.People;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public abstract class PilotGroupEventStoreTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    // The handlers take ICurrentUser for owner attribution / isolation only
    // (WI-3); the suite drives the shipped enforcement path's handler half
    // with fixed PersonIds, the Application.Tests FakeCurrentUser shape, kept
    // local because that fake is internal to another test assembly.
    private sealed record StubCurrentUser(PersonId? PersonId) : ICurrentUser
    {
        public bool IsAuthenticated => PersonId is not null;

        public string? Provider => null;

        public string? Subject => null;

        public string? Email => null;

        public string? Name => null;

        public bool EmailVerified => true;

        public IReadOnlyList<PersonRole> Roles => [];

        public bool HasRole(PersonRole role) => false;

        // The stub carries no Provider/Subject (the suite drives the handler
        // half only), so a set PersonId is the person and a null one is
        // nobody. Fixed identifiers stand in for the missing claims.
        public Actor Actor => PersonId is null
            ? Actor.Anonymous
            : Actor.ForPerson(PersonId, "test", "test");
    }

    private static async Task<PersonId> RegisterPersonAsync(IStoreFixture fixture, string email)
    {
        var registerHandler = new RegisterPersonHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var registered = await registerHandler.HandleAsync(
            new RegisterPerson("Test Pilot", new ContactDetails { Email = email }, Club: null),
            TestContext.Current.CancellationToken);
        registered.IsSuccess.Should().BeTrue();

        return registered.Value;
    }

    [Fact]
    public async Task Create_with_members_round_trips_into_the_owner_scoped_listing()
    {
        var owner = PersonId.New();
        var user = new StubCurrentUser(owner);
        var alice = await RegisterPersonAsync(fixture, "pilot-group-a@example.com");
        var bob = await RegisterPersonAsync(fixture, "pilot-group-b@example.com");

        var createHandler = new CreatePilotGroupHandler(fixture.EventStore, fixture.PeopleQuery, user, TimeProvider.System);
        var created = await createHandler.HandleAsync(
            new CreatePilotGroup("NZ Pilots", [alice, bob]),
            TestContext.Current.CancellationToken);
        created.IsSuccess.Should().BeTrue();

        // The Inline projection made the row readable in the same transaction
        // the append committed — the WI-3 pre-reads' read-your-own-writes.
        var listed = await fixture.PeopleQuery.FindPilotGroupsByOwnerAsync(owner, TestContext.Current.CancellationToken);
        listed.Should().ContainSingle();
        listed[0].Id.Should().Be(created.Value);
        listed[0].Owner.Should().Be(owner);
        listed[0].Name.Should().Be("NZ Pilots");
        listed[0].Members.Should().Equal(alice, bob);

        // Another owner lists nothing — owner isolation over the real adapter.
        var stranger = await fixture.PeopleQuery.FindPilotGroupsByOwnerAsync(
            PersonId.New(), TestContext.Current.CancellationToken);
        stranger.Should().BeEmpty();

        // The fold-backed read joins the member names from the same store.
        var getHandler = new GetPilotGroupHandler(fixture.EventStore, fixture.PeopleQuery, user);
        var fetched = await getHandler.HandleAsync(new GetPilotGroup(created.Value), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();
        fetched.Value.Name.Should().Be("NZ Pilots");
        fetched.Value.Members.Select(m => m.Name).Should().Equal("Test Pilot", "Test Pilot");
    }

    [Fact]
    public async Task Rename_add_remove_fold_through_the_read_model()
    {
        var owner = PersonId.New();
        var user = new StubCurrentUser(owner);
        var alice = await RegisterPersonAsync(fixture, "pilot-group-rename-a@example.com");
        var bob = await RegisterPersonAsync(fixture, "pilot-group-rename-b@example.com");
        var clock = TimeProvider.System;

        var createHandler = new CreatePilotGroupHandler(fixture.EventStore, fixture.PeopleQuery, user, clock);
        var created = await createHandler.HandleAsync(
            new CreatePilotGroup("Working Set", [alice]),
            TestContext.Current.CancellationToken);
        created.IsSuccess.Should().BeTrue();

        var renameHandler = new RenamePilotGroupHandler(fixture.EventStore, user, clock);
        (await renameHandler.HandleAsync(new RenamePilotGroup(created.Value, "Canterbury"), TestContext.Current.CancellationToken))
            .IsSuccess.Should().BeTrue();

        var addHandler = new AddPilotGroupMemberHandler(fixture.EventStore, user, clock);
        (await addHandler.HandleAsync(new AddPilotGroupMember(created.Value, bob), TestContext.Current.CancellationToken))
            .IsSuccess.Should().BeTrue();

        var removeHandler = new RemovePilotGroupMemberHandler(fixture.EventStore, user, clock);
        (await removeHandler.HandleAsync(new RemovePilotGroupMember(created.Value, alice), TestContext.Current.CancellationToken))
            .IsSuccess.Should().BeTrue();

        var listed = await fixture.PeopleQuery.FindPilotGroupsByOwnerAsync(owner, TestContext.Current.CancellationToken);
        var row = listed.Single(g => g.Id == created.Value);
        row.Name.Should().Be("Canterbury");
        row.Members.Should().Equal(bob);
    }

    [Fact]
    public async Task Differently_cased_names_coexist_under_one_owner()
    {
        var owner = PersonId.New();
        var at = DateTimeOffset.UtcNow;
        var firstId = PilotGroupId.New();
        var secondId = PilotGroupId.New();

        // Straight to the store, past the friendly pre-read: the collation
        // question belongs to the index, and only a real append on each
        // backend answers it.
        var first = await fixture.EventStore.AppendAsync(
            firstId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new PilotGroupCreated(firstId, owner, "NZ Pilots", [], at)],
            TestContext.Current.CancellationToken);
        first.IsSuccess.Should().BeTrue();

        var second = await fixture.EventStore.AppendAsync(
            secondId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new PilotGroupCreated(secondId, owner, "nz pilots", [], at)],
            TestContext.Current.CancellationToken);
        second.IsSuccess.Should().BeTrue("names match exactly (ordinal, case-sensitive) — case differs, so no violation");

        var listed = await fixture.PeopleQuery.FindPilotGroupsByOwnerAsync(owner, TestContext.Current.CancellationToken);
        listed.Select(g => g.Name).Should().Contain(["NZ Pilots", "nz pilots"]);
    }

    [Fact]
    public async Task Exact_duplicate_second_create_is_rejected_by_the_unique_index_on_both_backends()
    {
        var owner = PersonId.New();
        var at = DateTimeOffset.UtcNow;
        var firstId = PilotGroupId.New();
        var secondId = PilotGroupId.New();

        var first = await fixture.EventStore.AppendAsync(
            firstId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new PilotGroupCreated(firstId, owner, "Taken Name", [], at)],
            TestContext.Current.CancellationToken);
        first.IsSuccess.Should().BeTrue();

        // A different stream claiming the same (owner, name): the row the
        // Inline projection mints is a NEW document (keyed by the group id),
        // so the compound index — not the document key — is what rejects it,
        // inside the append transaction. The AuthenticationEventStoreTests
        // (Provider, Subject) arbiter shape exactly.
        var second = await fixture.EventStore.AppendAsync(
            secondId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new PilotGroupCreated(secondId, owner, "Taken Name", [], at)],
            TestContext.Current.CancellationToken);

        second.IsFailure.Should().BeTrue();
        second.Code.Should().Be("eventStore.uniqueConstraintViolation");

        // The whole transaction rolled back — the losing stream was never extended.
        var loserRead = await fixture.EventStore.ReadStreamAsync(secondId.Value, 0, TestContext.Current.CancellationToken);
        loserRead.Value.Should().BeEmpty();

        // Same name under a DIFFERENT owner is legitimate — the index is
        // compound, not name-global.
        var otherOwnerId = PilotGroupId.New();
        var otherOwner = await fixture.EventStore.AppendAsync(
            otherOwnerId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new PilotGroupCreated(otherOwnerId, PersonId.New(), "Taken Name", [], at)],
            TestContext.Current.CancellationToken);
        otherOwner.IsSuccess.Should().BeTrue();
    }

    // Arbiter: the rename onto a taken name — the same (Owner, Name)
    // compound index that refuses a second create refuses a rename onto an
    // already-taken name, inside the append transaction, and both rows are
    // unchanged afterwards.

    [Fact]
    public async Task Rename_onto_a_taken_name_is_refused_by_the_index_with_both_rows_unchanged()
    {
        var owner = PersonId.New();
        var at = DateTimeOffset.UtcNow;
        var firstId = PilotGroupId.New();
        var secondId = PilotGroupId.New();

        var first = await fixture.EventStore.AppendAsync(
            firstId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new PilotGroupCreated(firstId, owner, "First", [], at)], TestContext.Current.CancellationToken);
        first.IsSuccess.Should().BeTrue();

        var second = await fixture.EventStore.AppendAsync(
            secondId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new PilotGroupCreated(secondId, owner, "Second", [], at)], TestContext.Current.CancellationToken);
        second.IsSuccess.Should().BeTrue();

        // Rename the first onto the second's taken name — the arbiter refuses.
        var rename = await fixture.EventStore.AppendAsync(
            firstId.Value, ExpectedVersion.Exact(1), TestActor.Value,
            [new PilotGroupRenamed("Second", at)], TestContext.Current.CancellationToken);

        rename.IsFailure.Should().BeTrue();
        rename.Code.Should().Be("eventStore.uniqueConstraintViolation");

        // The refused append rolled back: both rows keep their pre-rename
        // names and the first stream is still at version 1.
        var listed = await fixture.PeopleQuery.FindPilotGroupsByOwnerAsync(owner, TestContext.Current.CancellationToken);
        listed.Should().HaveCount(2);
        listed.Should().Contain(g => g.Id == firstId && g.Name == "First");
        listed.Should().Contain(g => g.Id == secondId && g.Name == "Second");
    }

    [Fact]
    public async Task Case_different_rename_succeeds_under_one_owner()
    {
        var owner = PersonId.New();
        var at = DateTimeOffset.UtcNow;
        var id = PilotGroupId.New();

        var created = await fixture.EventStore.AppendAsync(
            id.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new PilotGroupCreated(id, owner, "Original", [], at)], TestContext.Current.CancellationToken);
        created.IsSuccess.Should().BeTrue();

        // "Original" → "original" differs only in case: the exact-ordinal
        // index admits it (the same rule that lets "NZ Pilots" and
        // "nz pilots" coexist under one owner).
        var renamed = await fixture.EventStore.AppendAsync(
            id.Value, ExpectedVersion.Exact(1), TestActor.Value,
            [new PilotGroupRenamed("original", at)], TestContext.Current.CancellationToken);
        renamed.IsSuccess.Should().BeTrue();

        var listed = await fixture.PeopleQuery.FindPilotGroupsByOwnerAsync(owner, TestContext.Current.CancellationToken);
        listed.Should().ContainSingle();
        listed[0].Name.Should().Be("original");
    }

    // Owner isolation's infrastructure half: the real DocumentPeopleQuery's owner-scoped
    // listing, driven by two organisers whose streams land on the same store —
    // owner A's rows never appear in B's list and vice versa.

    [Fact]
    public async Task Two_organisers_never_see_each_others_rows_in_the_listing()
    {
        var ownerA = PersonId.New();
        var ownerB = PersonId.New();
        var clock = TimeProvider.System;

        // The two groups land through the real create handlers — the same
        // owner-attributed path a contest day uses — so the listing under
        // test reads rows those handlers wrote.
        var createA = new CreatePilotGroupHandler(
            fixture.EventStore, fixture.PeopleQuery, new StubCurrentUser(ownerA), clock);
        var createB = new CreatePilotGroupHandler(
            fixture.EventStore, fixture.PeopleQuery, new StubCurrentUser(ownerB), clock);

        var createdA = await createA.HandleAsync(
            new CreatePilotGroup("A's Group", []), TestContext.Current.CancellationToken);
        createdA.IsSuccess.Should().BeTrue();
        var idA = createdA.Value;

        var createdB = await createB.HandleAsync(
            new CreatePilotGroup("B's Group", []), TestContext.Current.CancellationToken);
        createdB.IsSuccess.Should().BeTrue();
        var idB = createdB.Value;

        var listedA = await fixture.PeopleQuery.FindPilotGroupsByOwnerAsync(ownerA, TestContext.Current.CancellationToken);
        var listedB = await fixture.PeopleQuery.FindPilotGroupsByOwnerAsync(ownerB, TestContext.Current.CancellationToken);

        listedA.Should().ContainSingle();
        listedA[0].Id.Should().Be(idA);
        listedA[0].Name.Should().Be("A's Group");
        listedA.Should().NotContain(g => g.Id == idB, "owner A's rows never land in B's list");

        listedB.Should().ContainSingle();
        listedB[0].Id.Should().Be(idB);
        listedB[0].Name.Should().Be("B's Group");
        listedB.Should().NotContain(g => g.Id == idA, "owner B's rows never land in A's list");
    }

    [Fact]
    public async Task Delete_removes_the_row_and_frees_the_name_for_reuse()
    {
        var owner = PersonId.New();
        var user = new StubCurrentUser(owner);
        var clock = TimeProvider.System;
        var alice = await RegisterPersonAsync(fixture, "pilot-group-delete-a@example.com");

        var createHandler = new CreatePilotGroupHandler(fixture.EventStore, fixture.PeopleQuery, user, clock);
        var created = await createHandler.HandleAsync(
            new CreatePilotGroup("Ephemeral", [alice]),
            TestContext.Current.CancellationToken);
        created.IsSuccess.Should().BeTrue();

        var deleteHandler = new DeletePilotGroupHandler(fixture.EventStore, user, clock);
        (await deleteHandler.HandleAsync(new DeletePilotGroup(created.Value), TestContext.Current.CancellationToken))
            .IsSuccess.Should().BeTrue();

        // The explicit-delete arms (WI-6), not the fold: the row is gone on
        // both backends, so the listing forgets the group while the stream
        // keeps the history.
        var listed = await fixture.PeopleQuery.FindPilotGroupsByOwnerAsync(owner, TestContext.Current.CancellationToken);
        listed.Should().NotContain(g => g.Id == created.Value);

        var getHandler = new GetPilotGroupHandler(fixture.EventStore, fixture.PeopleQuery, user);
        var fetched = await getHandler.HandleAsync(new GetPilotGroup(created.Value), TestContext.Current.CancellationToken);
        fetched.Code.Should().Be("pilotGroup.notFound");

        // The reuse boundary is the arbiter, not the fold: the deleted name's
        // index row is freed, so the same owner may take the name again.
        var recreated = await createHandler.HandleAsync(
            new CreatePilotGroup("Ephemeral", []),
            TestContext.Current.CancellationToken);
        recreated.IsSuccess.Should().BeTrue();
        recreated.Value.Should().NotBe(created.Value);
    }

    [Fact]
    public async Task Pilot_groups_read_model_dropped_and_fully_replayed_lands_identical()
    {
        var owner = PersonId.New();
        var user = new StubCurrentUser(owner);
        var clock = TimeProvider.System;
        var alice = await RegisterPersonAsync(fixture, "pilot-group-replay-a@example.com");
        var bob = await RegisterPersonAsync(fixture, "pilot-group-replay-b@example.com");

        var createHandler = new CreatePilotGroupHandler(fixture.EventStore, fixture.PeopleQuery, user, clock);
        var first = await createHandler.HandleAsync(
            new CreatePilotGroup("Replay One", [alice]), TestContext.Current.CancellationToken);
        var second = await createHandler.HandleAsync(
            new CreatePilotGroup("Replay Two", [bob]), TestContext.Current.CancellationToken);
        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();

        var before = await fixture.PeopleQuery.FindPilotGroupsByOwnerAsync(owner, TestContext.Current.CancellationToken);
        before.Should().HaveCount(2);

        // Drop the read model's data only — the event log is untouched
        // (LADR-0001 §4.10). The stored shape is the storage-owned document,
        // not the Application row.
        await fixture.DropDocumentsAsync<PilotGroupSummaryDocument>(TestContext.Current.CancellationToken);

        var afterDrop = await fixture.PeopleQuery.FindPilotGroupsByOwnerAsync(owner, TestContext.Current.CancellationToken);
        afterDrop.Should().BeEmpty();

        // Replay the whole log through the same Inline projection, on demand,
        // never the async daemon (LADR-0001 §2).
        await fixture.RebuildProjectionAsync("PilotGroupSummaryProjection", TestContext.Current.CancellationToken);

        var after = await fixture.PeopleQuery.FindPilotGroupsByOwnerAsync(owner, TestContext.Current.CancellationToken);
        after.Should().BeEquivalentTo(before);
    }
}

[Trait("Category", "Storage")]
public sealed class PostgresPilotGroupEventStoreTests(PostgresFixture fixture) : PilotGroupEventStoreTests<PostgresFixture>(fixture);

public sealed class SqlitePilotGroupEventStoreTests(SqliteFixture fixture) : PilotGroupEventStoreTests<SqliteFixture>(fixture);
