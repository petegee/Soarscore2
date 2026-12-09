// kanban/completed/phase-drawn-steel-thread-plan.md WI-3. Covers DrawPhaseHandler
// directly against a FakeEventStore — same style as
// WithdrawCompetitorHandlerTests.cs: no cross-aggregate read, the adopted
// class definition is already sitting in AdoptedRules.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Tests.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Application.Tests.Commands.Competitions;

public class DrawPhaseHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 6, 9, 0, 0, TimeSpan.Zero);
    private static readonly ClassDefinition F3J = SeedF3J.Definition; // literal MinPerGroup = 6

    private static AdoptedRules SampleAdoptedRules() =>
        new()
        {
            Definition = F3J,
            SourceClassId = "content-hash-abc123",
            SourceVersion = F3J.Version,
            AdoptedAt = Now,
        };

    private static (FakeEventStore Store, CompetitionId CompetitionId) SeedCompetition()
    {
        var store = new FakeEventStore();
        var id = CompetitionId.New();
        var created = new CompetitionCreated(
            id, "Club Champs 2026", "Auckland", new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13),
            "1", SampleAdoptedRules(), Now);
        store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, [created], TestContext.Current.CancellationToken).GetAwaiter().GetResult();
        return (store, id);
    }

    private static void SeedRegisteredCompetitors(FakeEventStore store, CompetitionId competitionId, int count, long startingVersion)
    {
        var version = startingVersion;
        foreach (var i in Enumerable.Range(0, count))
        {
            var competitor = new Competitor
            {
                Id = CompetitorId.New(),
                PersonRef = PersonId.New(),
                CompetitorNumber = i + 1,
                RegisteredAt = Now,
            };
            store.AppendAsync(competitionId.Value, ExpectedVersion.Exact(version), TestActor.Value, [new CompetitorRegistered(competitor, Now)], TestContext.Current.CancellationToken).GetAwaiter().GetResult();
            version++;
        }
    }

    [Fact]
    public async Task Drawing_with_a_sufficient_field_succeeds_and_appends_exactly_one_event_at_the_next_version()
    {
        var (store, competitionId) = SeedCompetition();
        SeedRegisteredCompetitors(store, competitionId, 12, startingVersion: 1);
        var handler = new DrawPhaseHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(new DrawPhase(competitionId, 3), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(competitionId);

        var stream = store.Streams[competitionId.Value];
        stream.Should().HaveCount(14); // 1 created + 12 registered + 1 drawn
        var drawn = stream[13].Should().BeOfType<PhaseDrawn>().Subject;
        drawn.Rounds.Length.Should().Be(3);
    }

    [Fact]
    public async Task Drawing_a_catalogue_choice_phase_succeeds_and_carries_the_named_task_per_round()
    {
        var store = new FakeEventStore();
        var id = CompetitionId.New();
        var f3KAdoptedRules = new AdoptedRules
        {
            Definition = SeedF3K.Definition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = SeedF3K.Definition.Version,
            AdoptedAt = Now,
        };
        var created = new CompetitionCreated(
            id, "Club Champs 2026", "Auckland", new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13),
            "1", f3KAdoptedRules, Now);
        await store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, [created], TestContext.Current.CancellationToken);
        SeedRegisteredCompetitors(store, id, 10, startingVersion: 1);
        var handler = new DrawPhaseHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new DrawPhase(id, 3, ["A", "B", "C"]), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        var stream = store.Streams[id.Value];
        var drawn = stream[^1].Should().BeOfType<PhaseDrawn>().Subject;
        drawn.Rounds.Select(r => r.TaskRounds[0].TaskRef).Should().Equal("A", "B", "C");
    }

    [Fact]
    public async Task Drawing_a_catalogue_choice_phase_with_no_selection_fails_with_taskSelectionRequired()
    {
        var store = new FakeEventStore();
        var id = CompetitionId.New();
        var f3KAdoptedRules = new AdoptedRules
        {
            Definition = SeedF3K.Definition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = SeedF3K.Definition.Version,
            AdoptedAt = Now,
        };
        var created = new CompetitionCreated(
            id, "Club Champs 2026", "Auckland", new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13),
            "1", f3KAdoptedRules, Now);
        await store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, [created], TestContext.Current.CancellationToken);
        SeedRegisteredCompetitors(store, id, 10, startingVersion: 1);
        var handler = new DrawPhaseHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(new DrawPhase(id, 3), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.taskSelectionRequired");
    }

    [Fact]
    public async Task Drawing_a_fixedSequence_phase_with_a_selection_fails_with_taskSelectionNotPermitted()
    {
        var (store, competitionId) = SeedCompetition();
        SeedRegisteredCompetitors(store, competitionId, 12, startingVersion: 1);
        var handler = new DrawPhaseHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new DrawPhase(competitionId, 1, ["D"]), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.taskSelectionNotPermitted");
    }

    [Fact]
    public async Task Drawing_with_a_null_TaskRefs_still_draws_a_fixedSequence_class()
    {
        var (store, competitionId) = SeedCompetition();
        SeedRegisteredCompetitors(store, competitionId, 12, startingVersion: 1);
        var handler = new DrawPhaseHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(new DrawPhase(competitionId, 3), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Drawing_against_an_unknown_competition_fails_with_competition_notFound()
    {
        var store = new FakeEventStore();
        var handler = new DrawPhaseHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(new DrawPhase(CompetitionId.New(), 3), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.notFound");
    }

    [Fact]
    public async Task Drawing_domain_failure_codes_surface_unchanged_through_the_handler()
    {
        var (store, competitionId) = SeedCompetition();
        // No competitors registered — the field is empty.
        var handler = new DrawPhaseHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(new DrawPhase(competitionId, 1), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.fieldEmpty");
    }

    [Fact]
    public async Task Drawing_twice_the_second_time_fails_with_drawPhase_alreadyDrawn()
    {
        var (store, competitionId) = SeedCompetition();
        SeedRegisteredCompetitors(store, competitionId, 6, startingVersion: 1);
        var handler = new DrawPhaseHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        var first = await handler.HandleAsync(new DrawPhase(competitionId, 1), TestContext.Current.CancellationToken);
        first.IsSuccess.Should().BeTrue();

        var second = await handler.HandleAsync(new DrawPhase(competitionId, 1), TestContext.Current.CancellationToken);

        second.IsFailure.Should().BeTrue();
        second.Code.Should().Be("drawPhase.alreadyDrawn");
    }

    [Fact]
    public async Task A_stale_read_version_fails_with_eventStore_concurrencyConflict_on_append()
    {
        var (store, competitionId) = SeedCompetition();
        SeedRegisteredCompetitors(store, competitionId, 6, startingVersion: 1);

        // Another registration landed for real between this handler's read
        // and its append — the append's ExpectedVersion.Exact, computed from
        // the stale seven-event read below, no longer matches the store's
        // actual eight-event stream. Two organisers drawing concurrently is
        // the scenario this guards (WI-3): the loser's retry re-reads
        // Phases non-empty and fails cleanly with drawPhase.alreadyDrawn,
        // never a corrupted schedule — this test covers the append-race
        // itself, one level below that.
        var racingCompetitor = new Competitor
        {
            Id = CompetitorId.New(),
            PersonRef = PersonId.New(),
            CompetitorNumber = 7,
            RegisteredAt = Now,
        };
        await store.AppendAsync(
            competitionId.Value, ExpectedVersion.Exact(7), TestActor.Value, [new CompetitorRegistered(racingCompetitor, Now)],
            TestContext.Current.CancellationToken);

        var staleReadStore = new StaleReadEventStore(store, competitionId.Value, visibleCount: 7);
        var handler = new DrawPhaseHandler(staleReadStore, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(new DrawPhase(competitionId, 1), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("eventStore.concurrencyConflict");
    }

    // per-task-group-sizes WI-2 — the array threads end-to-end through the
    // handler (boundary conversion + decide), including null entries and the
    // omitted list. F3B over 12 pilots: the blank oracle is A [6,6],
    // B [3,3,3,3], C [12].

    private static async Task<(FakeEventStore Store, CompetitionId CompetitionId)> SeedF3BCompetition()
    {
        var store = new FakeEventStore();
        var id = CompetitionId.New();
        var adoptedRules = new AdoptedRules
        {
            Definition = SeedF3B.Definition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = SeedF3B.Definition.Version,
            AdoptedAt = Now,
        };
        var created = new CompetitionCreated(
            id, "F3B Per-task Draw", "Auckland", new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13),
            "1", adoptedRules, Now);
        await store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, [created], TestContext.Current.CancellationToken);
        SeedRegisteredCompetitors(store, id, 12, startingVersion: 1);
        return (store, id);
    }

    [Fact]
    public async Task Drawing_a_multi_task_phase_with_per_task_sizes_threads_the_array_with_null_entries()
    {
        var (store, competitionId) = await SeedF3BCompetition();
        var handler = new DrawPhaseHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new DrawPhase(competitionId, 1, null, null, [null, 3, null]), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        var drawn = store.Streams[competitionId.Value][^1].Should().BeOfType<PhaseDrawn>().Subject;
        var taskRounds = drawn.Rounds.Single().TaskRounds;
        taskRounds.Select(tr => tr.TaskRef).Should().Equal("A", "B", "C");
        taskRounds[0].Groups.Select(g => g.CompetitorRefs.Length).Order().Should().Equal(6, 6);
        taskRounds[1].Groups.Select(g => g.CompetitorRefs.Length).Order().Should().Equal(3, 3, 3, 3);
        taskRounds[2].Groups.Select(g => g.CompetitorRefs.Length).Order().Should().Equal(12);
    }

    [Fact]
    public async Task Drawing_a_multi_task_phase_with_an_omitted_sizes_list_draws_todays_blank_shape()
    {
        var (store, competitionId) = await SeedF3BCompetition();
        var handler = new DrawPhaseHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(new DrawPhase(competitionId, 1), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        var drawn = store.Streams[competitionId.Value][^1].Should().BeOfType<PhaseDrawn>().Subject;
        var taskRounds = drawn.Rounds.Single().TaskRounds;
        taskRounds[0].Groups.Select(g => g.CompetitorRefs.Length).Order().Should().Equal(6, 6);
        taskRounds[1].Groups.Select(g => g.CompetitorRefs.Length).Order().Should().Equal(3, 3, 3, 3);
        taskRounds[2].Groups.Select(g => g.CompetitorRefs.Length).Order().Should().Equal(12);
    }

    [Fact]
    public async Task Drawing_a_multi_task_phase_with_both_arms_fails_with_targetGroupSizesAndSizeBothSupplied()
    {
        var (store, competitionId) = await SeedF3BCompetition();
        var handler = new DrawPhaseHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new DrawPhase(competitionId, 1, null, 6, [null, 3, null]), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.targetGroupSizesAndSizeBothSupplied");
    }

    /// <summary>
    /// Wraps a real FakeEventStore but truncates one stream's ReadStreamAsync
    /// result — standing in for a read that happened before a concurrent
    /// append landed, so the handler under test computes an
    /// ExpectedVersion.Exact that is already stale by the time it appends.
    /// Mirrors RegisterCompetitorHandlerTests's private double of the same name.
    /// </summary>
    private sealed class StaleReadEventStore(IEventStore inner, Guid staleStreamId, int visibleCount) : IEventStore
    {
        public Task<Result<long>> AppendAsync(
            Guid streamId, ExpectedVersion expected, Actor actor, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken = default) =>
            inner.AppendAsync(streamId, expected, actor, events, cancellationToken);

        public async Task<Result<IReadOnlyList<RecordedEvent>>> ReadStreamAsync(
            Guid streamId, long fromVersion, CancellationToken cancellationToken = default)
        {
            var read = await inner.ReadStreamAsync(streamId, fromVersion, cancellationToken);
            if (read.IsFailure || streamId != staleStreamId)
            {
                return read;
            }

            return Result<IReadOnlyList<RecordedEvent>>.Success([.. read.Value.Take(visibleCount)]);
        }

        public Task<Result<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>> ReadStreamsAsync(
            IReadOnlyCollection<Guid> streamIds, CancellationToken cancellationToken = default) =>
            inner.ReadStreamsAsync(streamIds, cancellationToken);

        public Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
            long fromPosition, int batchSize, CancellationToken cancellationToken = default) =>
            inner.ReadAllAsync(fromPosition, batchSize, cancellationToken);
    }
}
