// kanban/in-progress/rem_pilot-groups-test-coverage-gaps.md WI-5. Property
// test for named invariant 5 (OptimisticConcurrency) at the handler layer:
// every mutation handler sends ExpectedVersion.Exact(folded.Version) — never
// Any — and the loser of a load-then-append race (delete-vs-edit included)
// receives eventStore.concurrencyConflict.
//
// The helpers in this file (WI-5's test surface, per the contract):
//   - RecordingEventStore — a decorator over FakeEventStore recording the
//     ExpectedVersion actually sent per append, so the assertion can fail if a
//     handler sends Any; NoStream is legal only for create.
//   - GatedEventStore — a decorator that parks every append at a gate until
//     released, so two handlers that both load version v then append race
//     deterministically and the loser must receive the conflict.
//
// Stale_version_surfaces_concurrencyConflict (PilotGroupCommandHandlerTests)
// was replaced by this file's properties: that old test corrupted the
// expected version AFTER the handler sent it, so it was trivially true.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.PilotGroups;
using Soarscore.Application.Queries.People;
using Soarscore.Application.Tests.Auth;
using Soarscore.Application.Tests.Common.People;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Xunit;

namespace Soarscore.Application.Tests.Commands.PilotGroups;

public class PilotGroupConcurrencyPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 17, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Generous bound for a parked append; expiry means the handler never reached its append.</summary>
    private static readonly TimeSpan GateTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Decorator over FakeEventStore recording the ExpectedVersion actually
    /// sent per append, so the assertion can fail if a handler sends Any.
    /// </summary>
    private sealed class RecordingEventStore(FakeEventStore inner) : IEventStore
    {
        private readonly List<ExpectedVersion> sent = [];

        public IReadOnlyList<ExpectedVersion> SentVersions => this.sent;

        public Task<Result<long>> AppendAsync(
            Guid streamId, ExpectedVersion expected, Actor actor, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken = default)
        {
            this.sent.Add(expected);
            return inner.AppendAsync(streamId, expected, actor, events, cancellationToken);
        }

        public Task<Result<IReadOnlyList<RecordedEvent>>> ReadStreamAsync(
            Guid streamId, long fromVersion, CancellationToken cancellationToken = default) =>
            inner.ReadStreamAsync(streamId, fromVersion, cancellationToken);

        public Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
            long fromPosition, int batchSize, CancellationToken cancellationToken = default) =>
            inner.ReadAllAsync(fromPosition, batchSize, cancellationToken);
    }

    /// <summary>
    /// Decorator parking every append at a gate until released, so two
    /// handlers that both load version v then append race deterministically:
    /// both appends are conditioned on the same Exact(v), and after release
    /// they serialize — the first lands, the second loses.
    /// </summary>
    private sealed class GatedEventStore(FakeEventStore inner) : IEventStore, IDisposable
    {
        private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly SemaphoreSlim appendGate = new(1, 1);
        private int parked;

        public int Parked => Volatile.Read(ref this.parked);

        public async Task<Result<long>> AppendAsync(
            Guid streamId, ExpectedVersion expected, Actor actor, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref this.parked);
            await this.release.Task;
            await this.appendGate.WaitAsync(cancellationToken);
            try
            {
                return await inner.AppendAsync(streamId, expected, actor, events, cancellationToken);
            }
            finally
            {
                this.appendGate.Release();
            }
        }

        public Task<Result<IReadOnlyList<RecordedEvent>>> ReadStreamAsync(
            Guid streamId, long fromVersion, CancellationToken cancellationToken = default) =>
            inner.ReadStreamAsync(streamId, fromVersion, cancellationToken);

        public Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
            long fromPosition, int batchSize, CancellationToken cancellationToken = default) =>
            inner.ReadAllAsync(fromPosition, batchSize, cancellationToken);

        public void Release() => this.release.TrySetResult();

        public void Dispose() => this.appendGate.Dispose();
    }

    private static async Task<(FakeEventStore Store, FakePeopleQuery People, PersonId Owner)> SeedAsync()
    {
        var store = new FakeEventStore();
        var people = new FakePeopleQuery();
        var owner = PersonId.New();
        await store.AppendAsync(
            owner.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new PersonRegistered(owner, "Pilot 0", new ContactDetails { Email = $"pilot-{owner.Value}@example.com" }, null, Now)],
            TestContext.Current.CancellationToken);
        people.Seed(new PersonSummary(owner, "Pilot 0", $"pilot-{owner.Value}@example.com", null, null, null, []));
        return (store, people, owner);
    }

    // A static helper keeps the parked-count lambda off the `gated` local the
    // test's finally disposes — a closure capturing a variable disposed in an
    // outer scope is exactly the disposed-closure shape inspections refuse.
    private static void WaitUntilParked(GatedEventStore store, int parkedCount, string because) =>
        SpinWait.SpinUntil(() => store.Parked >= parkedCount, GateTimeout)
            .Should().BeTrue(because);

    [Fact]
    public async Task Every_mutation_handler_sends_Exact_folded_version_never_Any()
    {
        var (store, people, owner) = await SeedAsync();
        var recording = new RecordingEventStore(store);
        var user = new FakeCurrentUser(IsAuthenticated: true, PersonId: owner);
        var clock = new FakeClock(Now);

        var created = await new CreatePilotGroupHandler(recording, people, user, clock)
            .HandleAsync(new CreatePilotGroup("Version Test", []), CancellationToken.None);
        created.IsSuccess.Should().BeTrue();
        var id = created.Value;

        // After the create lands (one event on the new stream), each successive
        // mutation must send Exact(v) where v is exactly the folded version the
        // handler loaded — never Any.
        (await new RenamePilotGroupHandler(recording, user, clock)
            .HandleAsync(new RenamePilotGroup(id, "Renamed"), CancellationToken.None))
            .IsSuccess.Should().BeTrue();
        (await new AddPilotGroupMemberHandler(recording, user, clock)
            .HandleAsync(new AddPilotGroupMember(id, owner), CancellationToken.None))
            .IsSuccess.Should().BeTrue();
        (await new RemovePilotGroupMemberHandler(recording, user, clock)
            .HandleAsync(new RemovePilotGroupMember(id, owner), CancellationToken.None))
            .IsSuccess.Should().BeTrue();
        (await new DeletePilotGroupHandler(recording, user, clock)
            .HandleAsync(new DeletePilotGroup(id), CancellationToken.None))
            .IsSuccess.Should().BeTrue();

        var sent = recording.SentVersions;
        sent.Count.Should().Be(5, "create + rename + add + remove + delete");
        sent[0].IsNoStream.Should().BeTrue("create mints the stream: NoStream is legal exactly there");
        for (var i = 1; i < sent.Count; i++)
        {
            sent[i].IsAny.Should().BeFalse("ExpectedVersion.Any is the defect the invariant pins");
            sent[i].IsExact.Should().BeTrue("every mutation handler sends Exact(folded.Version)");
            sent[i].Version.Should().Be(i,
                "the {0}th mutation must be conditioned on the version it loaded ({0} events had landed)", i);
        }
    }

    [Fact]
    public async Task Race_load_append_loser_gets_concurrencyConflict_delete_vs_edit()
    {
        var (store, people, owner) = await SeedAsync();
        var user = new FakeCurrentUser(IsAuthenticated: true, PersonId: owner);
        var clock = new FakeClock(Now);

        // The contested group is created through the real handler, ungated.
        var created = await new CreatePilotGroupHandler(store, people, user, clock)
            .HandleAsync(new CreatePilotGroup("Race Group", []), CancellationToken.None);
        created.IsSuccess.Should().BeTrue();
        var id = created.Value;

        var gated = new GatedEventStore(store);
        try
        {
            var renameHandler = new RenamePilotGroupHandler(gated, user, clock);
            var deleteHandler = new DeletePilotGroupHandler(gated, user, clock);

            // Both handlers load version 1, then park at the append gate before
            // either append lands — a deterministic last-writer race.
            var renameTask = Task.Run(() =>
                renameHandler.HandleAsync(new RenamePilotGroup(id, "Winner Name"), CancellationToken.None));
            WaitUntilParked(gated, 1, "the rename handler must reach the gated append");
            var deleteTask = Task.Run(() =>
                deleteHandler.HandleAsync(new DeletePilotGroup(id), CancellationToken.None));
            WaitUntilParked(gated, 2, "the delete handler must reach the gated append while the rename is still parked");
            gated.Release();

            var rename = await renameTask;
            var delete = await deleteTask;

            // Exactly one of the two landed; the loser reports the conflict.
            (rename.IsSuccess ^ delete.IsSuccess).Should().BeTrue(
                "two appends both conditioned on Exact(1) cannot both land");
            var loser = rename.IsSuccess ? delete : rename;
            loser.Code.Should().Be("eventStore.concurrencyConflict");

            // The stream holds exactly the winner's single event (version 2),
            // and that event is the winner's — the loser's edit is nowhere in
            // the log.
            var stream = await store.ReadStreamAsync(id.Value, 0, CancellationToken.None);
            stream.IsSuccess.Should().BeTrue();
            stream.Value.Should().HaveCount(2);
            if (rename.IsSuccess)
            {
                stream.Value[1].Event.Should().BeOfType<PilotGroupRenamed>("the rename won the race");
            }
            else
            {
                stream.Value[1].Event.Should().BeOfType<PilotGroupDeleted>("the delete won the race");
            }
        }
        finally
        {
            gated.Dispose();
        }
    }
}
