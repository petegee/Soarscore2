// WI-9 (kanban/completed/command-side-steel-thread-plan.md) — the store-backed
// tests that carry real weight, run against a real store rather than the
// FakeEventStore/FakePeopleQuery doubles WI-6's handler tests use.
//
// kanban/completed/multi-backend-deployment.md WI-6 made these generic over
// the fixture, and they now run against every backend Soarscore supports. These
// in particular are what the Fisher claim rests on: between them they cover
// event-alias round-tripping and per-stream ordering (test 1), the
// version-checked append and its stale-version rejection (test 2 — the one
// Marten needs AppendMode.Rich for and Fisher needs nothing for), the unique
// index enforced inside the append transaction with the whole thing rolled back
// (test 3, LADR-0001 §2's entire premise), drop-and-replay of a read model
// through the same Inline projection under the same registered name (test 4,
// §4.10), the append-time actor staying out of the payload (test 5,
// kanban/completed/event-actor-attribution.md WI-3, LADR-0001 §9), and — WI-4
// of the same story — the actor reading back off both read paths for every
// ActorKind (tests 6-7) and a headerless row reading back as no actor (test 8).
// A backend that passes all of these unchanged has earned the support claim.
//
// The Postgres subclass keeps Trait("Category", "Storage") so it can be filtered
// out of a fast local loop (`dotnet test --filter Category!=Storage`) — it needs
// Docker. The SQLite subclass carries no trait: it is a temp file, and belongs
// in the fast loop.

using AwesomeAssertions;
using System.Text.Json;
using Soarscore.Application;
using Soarscore.Application.Auth;
using Soarscore.Application.Queries.People;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public abstract class EventStoreTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    private static readonly DateTimeOffset At = new(2026, 8, 5, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Append_then_read_round_trips_order_and_payload()
    {
        var id = PersonId.New();
        var registered = new PersonRegistered(
            id, "Ada Lovelace", new ContactDetails { Email = "ada@round-trip.test", Phone = "021", HomeCity = "Wellington" },
            new ClubAffiliation { ClubName = "Wellington MAC" }, At);
        var renamed = new PersonRenamed("Ada King", At.AddMinutes(1));

        var append1 = await fixture.EventStore.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, [registered], TestContext.Current.CancellationToken);
        append1.IsSuccess.Should().BeTrue();

        var append2 = await fixture.EventStore.AppendAsync(id.Value, ExpectedVersion.Exact(1), TestActor.Value, [renamed], TestContext.Current.CancellationToken);
        append2.IsSuccess.Should().BeTrue();

        var read = await fixture.EventStore.ReadStreamAsync(id.Value, 0, TestContext.Current.CancellationToken);

        read.IsSuccess.Should().BeTrue();
        read.Value.Select(r => r.Event).Should().Equal(registered, renamed);
    }

    [Fact]
    public async Task Stale_expected_version_is_rejected_and_the_earlier_append_survives()
    {
        var id = PersonId.New();
        var registered = new PersonRegistered(
            id, "Grace Hopper", new ContactDetails { Email = "grace@stale-version.test" }, null, At);
        var renamed = new PersonRenamed("Grace Murray Hopper", At.AddMinutes(1));

        await fixture.EventStore.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, [registered], TestContext.Current.CancellationToken);
        var rename = await fixture.EventStore.AppendAsync(id.Value, ExpectedVersion.Exact(1), TestActor.Value, [renamed], TestContext.Current.CancellationToken);
        rename.IsSuccess.Should().BeTrue();

        // Stale: acts as though the rename above was never read.
        var staleChange = new ContactDetailsChanged(new ContactDetails { Email = "grace@stale-version.test" }, At.AddMinutes(2));
        var stale = await fixture.EventStore.AppendAsync(id.Value, ExpectedVersion.Exact(1), TestActor.Value, [staleChange], TestContext.Current.CancellationToken);

        stale.IsFailure.Should().BeTrue();
        stale.Code.Should().Be("eventStore.concurrencyConflict");

        var read = await fixture.EventStore.ReadStreamAsync(id.Value, 0, TestContext.Current.CancellationToken);
        read.Value.Select(r => r.Event).Should().Equal(registered, renamed);
    }

    [Fact]
    public async Task Duplicate_email_is_rejected_in_the_append_transaction_and_the_first_registration_survives()
    {
        const string email = "shared@duplicate-email.test";
        var firstId = PersonId.New();
        var secondId = PersonId.New();
        var first = new PersonRegistered(firstId, "First Person", new ContactDetails { Email = email }, null, At);
        var second = new PersonRegistered(secondId, "Second Person", new ContactDetails { Email = email }, null, At);

        var firstAppend = await fixture.EventStore.AppendAsync(firstId.Value, ExpectedVersion.NoStream, TestActor.Value, [first], TestContext.Current.CancellationToken);
        firstAppend.IsSuccess.Should().BeTrue();

        var secondAppend = await fixture.EventStore.AppendAsync(secondId.Value, ExpectedVersion.NoStream, TestActor.Value, [second], TestContext.Current.CancellationToken);

        secondAppend.IsFailure.Should().BeTrue();
        secondAppend.Code.Should().Be("eventStore.uniqueConstraintViolation");

        // The whole transaction rolled back — the second stream was never appended.
        var secondRead = await fixture.EventStore.ReadStreamAsync(secondId.Value, 0, TestContext.Current.CancellationToken);
        secondRead.Value.Should().BeEmpty();

        var summary = await fixture.PeopleQuery.FindByEmailAsync(email, TestContext.Current.CancellationToken);
        summary.Should().NotBeNull();
        summary!.Id.Should().Be(firstId);
        summary.Name.Should().Be("First Person");
    }

    [Fact]
    public async Task Read_model_dropped_and_fully_replayed_lands_identical()
    {
        var id = PersonId.New();
        var registered = new PersonRegistered(
            id, "Katherine Johnson", new ContactDetails { Email = "katherine@replay.test", HomeCity = "Hampton" },
            new ClubAffiliation { ClubName = "Hampton Roads" }, At);
        await fixture.EventStore.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, [registered], TestContext.Current.CancellationToken);

        var before = await fixture.PeopleQuery.FindByEmailAsync("katherine@replay.test", TestContext.Current.CancellationToken);
        before.Should().NotBeNull();

        // Drop the read model's data only — the event log is untouched (§4.10:
        // read models are dropped and replayed, never migrated).
        await fixture.DropDocumentsAsync<PersonSummary>(TestContext.Current.CancellationToken);

        var afterDrop = await fixture.PeopleQuery.FindByEmailAsync("katherine@replay.test", TestContext.Current.CancellationToken);
        afterDrop.Should().BeNull();

        // Replay the whole log through the same Inline projection, on demand —
        // never the continuously-running async daemon (LADR-0001 §2). The name is
        // the one each store's composition root pins at registration, and the
        // fact that ONE name works on both is part of what this test proves.
        await fixture.RebuildProjectionAsync("PersonSummaryProjection", TestContext.Current.CancellationToken);

        var afterRebuild = await fixture.PeopleQuery.FindByEmailAsync("katherine@replay.test", TestContext.Current.CancellationToken);
        // Deep content equality, not record Be: PersonSummary carries
        // IReadOnlyList<PersonRole> Roles since authentication-and-authorisation.md
        // WI-6, and record Equals degrades to reference equality on collection
        // members — every store read materialises a fresh list, so two
        // deserialised summaries can never be reference-equal on it. What this
        // test has always proved is that the replay lands the same *document*.
        afterRebuild.Should().BeEquivalentTo(before);
    }

    // kanban/completed/event-actor-attribution.md WI-3 — the non-invasiveness
    // half of the actor contract (LADR-0001 §9): the actor is store-level
    // metadata, so it must never appear inside a domain event's payload. The
    // header round-trip assertion (actor read back equals actor written) is
    // WI-4's, below; this test only proves the write mechanism did not leak into
    // the payload.
    [Fact]
    public async Task Appended_actor_is_store_metadata_not_a_payload_field()
    {
        var id = PersonId.New();
        var actor = Actor.ForPerson(PersonId.New(), "test-provider", "test-subject");
        var registered = new PersonRegistered(
            id, "Ada Lovelace", new ContactDetails { Email = "ada@actor-non-invasive.test" }, null, At);

        var append = await fixture.EventStore.AppendAsync(
            id.Value, ExpectedVersion.NoStream, actor, [registered], TestContext.Current.CancellationToken);
        append.IsSuccess.Should().BeTrue();

        var read = await fixture.EventStore.ReadStreamAsync(id.Value, 0, TestContext.Current.CancellationToken);
        read.IsSuccess.Should().BeTrue();
        var @event = read.Value.Select(r => r.Event).Single();

        // The exact path GetCompetitionEventLog.Payload uses: serialise the
        // read-back event through its union base with the domain options. The
        // actor rides a header on the stored row, so no `actor` key may appear.
        var payload = JsonSerializer.SerializeToElement(@event, @event.GetType().BaseType!, SoarscoreEventJson.Options);
        payload.GetRawText().Should().NotContain("\"actor\"");
    }

    // kanban/completed/event-actor-attribution.md WI-4 — the read-side half of
    // the actor contract (LADR-0001 §9): the actor written at append time is
    // read back off the stream for every ActorKind the story names. This is the
    // round-trip WI-3 deferred (TestActor.cs), proven on each real store rather
    // than assumed from the write side.
    [Fact]
    public async Task Appended_actor_round_trips_on_a_stream_read_for_every_kind()
    {
        Actor[] actors =
        [
            Actor.Anonymous,
            Actor.System,
            Actor.Machine("machine-client-1"),
            Actor.ForPerson(PersonId.New(), "test-provider", "test-subject"),
        ];

        foreach (var actor in actors)
        {
            var id = PersonId.New();
            var registered = new PersonRegistered(
                id, "Actor Round Trip", new ContactDetails { Email = $"{id.Value}@actor-round-trip.test" }, null, At);

            var append = await fixture.EventStore.AppendAsync(
                id.Value, ExpectedVersion.NoStream, actor, [registered], TestContext.Current.CancellationToken);
            append.IsSuccess.Should().BeTrue();

            var read = await fixture.EventStore.ReadStreamAsync(id.Value, 0, TestContext.Current.CancellationToken);
            read.IsSuccess.Should().BeTrue();

            var recorded = read.Value.Should().ContainSingle().Subject;
            recorded.Actor.Should().Be(actor, "the actor written at append time must read back identically");
            recorded.Event.Should().Be(registered);

            // Position now comes from the store's global sequence on the stream
            // read too, and stays meaningful (LADR-0001 §9's inversion of the
            // old "single-stream reads return bare events" rationale).
            recorded.Version.Should().Be(1);
            recorded.Position.Should().BeGreaterThan(0);
        }
    }

    // The cross-stream read path (LADR-0001 §4.10's replay) carries the actor
    // through the same ActorOf helper — proven separately because the two
    // stores implement ReadAllAsync in their own subclass.
    [Fact]
    public async Task Appended_actor_round_trips_on_a_global_read()
    {
        var actor = Actor.ForPerson(PersonId.New(), "test-provider", "read-all-subject");
        var id = PersonId.New();
        var registered = new PersonRegistered(
            id, "Global Read", new ContactDetails { Email = $"{id.Value}@actor-global-read.test" }, null, At);

        var append = await fixture.EventStore.AppendAsync(
            id.Value, ExpectedVersion.NoStream, actor, [registered], TestContext.Current.CancellationToken);
        append.IsSuccess.Should().BeTrue();

        var all = await fixture.EventStore.ReadAllAsync(0, 10_000, TestContext.Current.CancellationToken);
        all.IsSuccess.Should().BeTrue();

        var recorded = all.Value.Should().ContainSingle(r => r.StreamId == id.Value).Subject;
        recorded.Actor.Should().Be(actor);
        recorded.Event.Should().Be(registered);
    }

    // Decision 5: pre-existing/headerless rows read back with no actor, rendered
    // honestly as "unknown". The port always stamps (WI-3), so the headerless
    // row is written through the store directly — a fixture operation, not port
    // surface (IStoreFixture.AppendWithoutActorHeaderAsync).
    [Fact]
    public async Task A_row_with_no_actor_header_reads_back_as_null()
    {
        var id = PersonId.New();
        var registered = new PersonRegistered(
            id, "No Actor", new ContactDetails { Email = $"{id.Value}@actor-absent.test" }, null, At);

        await fixture.AppendWithoutActorHeaderAsync(
            id.Value, [registered], TestContext.Current.CancellationToken);

        var read = await fixture.EventStore.ReadStreamAsync(id.Value, 0, TestContext.Current.CancellationToken);
        read.IsSuccess.Should().BeTrue();
        read.Value.Should().ContainSingle().Which.Actor.Should().BeNull("a pre-existing row carries no attribution");
    }
}

[Trait("Category", "Storage")]
public sealed class PostgresEventStoreTests(PostgresFixture fixture) : EventStoreTests<PostgresFixture>(fixture);

public sealed class SqliteEventStoreTests(SqliteFixture fixture) : EventStoreTests<SqliteFixture>(fixture);
