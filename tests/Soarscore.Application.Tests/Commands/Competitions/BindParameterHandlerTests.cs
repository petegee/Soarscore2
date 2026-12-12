// BindParameterHandler against a FakeEventStore, using SeedF3J's flyoffMinRounds: a
// CompetitionSetup Number with no default, so a plain decimal bind succeeds.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Tests.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;
// Aliased because Common/Entries has a FakeEventStore of its own.
using FakeEntryQuery = Soarscore.Application.Tests.Common.Entries.FakeEntryQuery;

namespace Soarscore.Application.Tests.Commands.Competitions;

public class BindParameterHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 8, 9, 0, 0, TimeSpan.Zero);
    private static readonly ClassDefinition F3J = SeedF3J.Definition; // flyoffMinRounds: CompetitionSetup, Number, no default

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

    [Fact]
    public async Task Binding_a_declared_parameter_succeeds_and_appends_exactly_one_event_at_the_next_version()
    {
        var (store, competitionId) = SeedCompetition();
        var handler = new BindParameterHandler(store, new FakeEntryQuery(), new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new BindParameter(competitionId, "flyoffMinRounds", MeasuredValue.Of(3m), "CD Jane"),
            TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(competitionId);

        var stream = store.Streams[competitionId.Value];
        stream.Should().HaveCount(2); // 1 created + 1 bound
        var bound = stream[1].Should().BeOfType<ParameterBound>().Subject;
        bound.Binding.ParameterName.Should().Be("flyoffMinRounds");
        bound.Binding.BoundValue.Should().Be(MeasuredValue.Of(3m));
        bound.Binding.By.Should().Be("CD Jane");

        var folded = Competition.Apply(null, (CompetitionEvent)stream[0]).Apply(bound);
        folded.ParameterBindings.Should().ContainSingle(b => b.ParameterName == "flyoffMinRounds");
    }

    [Fact]
    public async Task Binding_against_an_unknown_competition_fails_with_competition_notFound()
    {
        var store = new FakeEventStore();
        var handler = new BindParameterHandler(store, new FakeEntryQuery(), new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new BindParameter(CompetitionId.New(), "flyoffMinRounds", MeasuredValue.Of(3m), "CD"),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.notFound");
    }

    [Fact]
    public async Task Binding_an_undeclared_parameter_name_surfaces_the_decide_functions_code_unchanged()
    {
        var (store, competitionId) = SeedCompetition();
        var handler = new BindParameterHandler(store, new FakeEntryQuery(), new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new BindParameter(competitionId, "notAThing", MeasuredValue.Of(5m), "CD"),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.parameter.notDeclared");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Binding_with_an_empty_or_whitespace_By_fails_with_competition_parameter_byRequired_before_the_decide_function_runs(string by)
    {
        var (store, competitionId) = SeedCompetition();
        var handler = new BindParameterHandler(store, new FakeEntryQuery(), new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new BindParameter(competitionId, "flyoffMinRounds", MeasuredValue.Of(3m), by),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.parameter.byRequired");

        // Nothing appended — the check runs before BindParameter is even called.
        store.Streams[competitionId.Value].Should().HaveCount(1);
    }

    [Fact]
    public async Task Binding_with_the_wrong_MeasuredKind_surfaces_the_decide_functions_code_unchanged()
    {
        // F3J's carryPenalties is a Flag parameter (SeedF3J.cs).
        var (store, competitionId) = SeedCompetition();
        var handler = new BindParameterHandler(store, new FakeEntryQuery(), new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new BindParameter(competitionId, "carryPenalties", MeasuredValue.Of(5m), "CD"),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.parameter.kindMismatch");
    }

    // Acceptance freezes the parameter; only the DrawAccepted event is needed here, hand-built.

    [Fact]
    public async Task Binding_a_CompetitionSetup_parameter_after_a_draw_but_before_acceptance_succeeds()
    {
        var (store, competitionId) = await SeedRegisteredDrawnCompetitionAsync();
        var handler = new BindParameterHandler(store, new FakeEntryQuery(), new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new BindParameter(competitionId, "flyoffMinRounds", MeasuredValue.Of(3m), "CD"),
            TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Binding_a_CompetitionSetup_parameter_after_the_draw_is_accepted_surfaces_frozen_unchanged()
    {
        var (store, competitionId) = await SeedRegisteredDrawnCompetitionAsync();

        var version = store.Streams[competitionId.Value].Count;
        await store.AppendAsync(
            competitionId.Value, ExpectedVersion.Exact(version), TestActor.Value, [new DrawAccepted(0, Now)],
            TestContext.Current.CancellationToken);

        var handler = new BindParameterHandler(store, new FakeEntryQuery(), new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new BindParameter(competitionId, "flyoffMinRounds", MeasuredValue.Of(3m), "CD"),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.parameter.frozen");
    }

    /// <summary>Enough field to draw: 12 competitors registered, one F3J round drawn.</summary>
    private static async Task<(FakeEventStore Store, CompetitionId CompetitionId)> SeedRegisteredDrawnCompetitionAsync()
    {
        var store = new FakeEventStore();
        var competitionId = CompetitionId.New();
        var created = new CompetitionCreated(
            competitionId, "Club Champs 2026", "Auckland", new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13),
            "1", SampleAdoptedRules(), Now);
        await store.AppendAsync(competitionId.Value, ExpectedVersion.NoStream, TestActor.Value, [created], TestContext.Current.CancellationToken);

        var version = 1L;
        foreach (var i in Enumerable.Range(0, 12))
        {
            var competitor = new Competitor
            {
                Id = CompetitorId.New(),
                PersonRef = Domain.People.PersonId.New(),
                CompetitorNumber = i + 1,
                RegisteredAt = Now,
            };
            await store.AppendAsync(
                competitionId.Value, ExpectedVersion.Exact(version), TestActor.Value, [new CompetitorRegistered(competitor, Now)],
                TestContext.Current.CancellationToken);
            version++;
        }

        var drawHandler = new DrawPhaseHandler(store, new FakeClock(Now), TestActor.CurrentUser);
        var drawn = await drawHandler.HandleAsync(new DrawPhase(competitionId, 1), TestContext.Current.CancellationToken);
        drawn.IsSuccess.Should().BeTrue();

        return (store, competitionId);
    }

    [Fact]
    public async Task A_stale_read_version_fails_with_eventStore_concurrencyConflict_on_append()
    {
        var (store, competitionId) = SeedCompetition();

        // A rebind lands between the handler's read and append, so its ExpectedVersion is stale.
        await store.AppendAsync(
            competitionId.Value, ExpectedVersion.Exact(1), TestActor.Value,
            [new ParameterBound(new ParameterBinding { ParameterName = "flyoffMinRounds", BoundValue = MeasuredValue.Of(4m), By = "Other CD", At = Now })],
            TestContext.Current.CancellationToken);

        var staleReadStore = new StaleReadEventStore(store, competitionId.Value, visibleCount: 1);
        var handler = new BindParameterHandler(staleReadStore, new FakeEntryQuery(), new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new BindParameter(competitionId, "flyoffMinRounds", MeasuredValue.Of(3m), "CD"),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("eventStore.concurrencyConflict");
    }

    [Fact]
    public async Task Appended_ParameterBound_folds_idempotently_when_applied_twice()
    {
        var (store, competitionId) = SeedCompetition();
        var handler = new BindParameterHandler(store, new FakeEntryQuery(), new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new BindParameter(competitionId, "flyoffMinRounds", MeasuredValue.Of(3m), "CD Jane"),
            TestContext.Current.CancellationToken);
        result.IsSuccess.Should().BeTrue();

        var events = store.Streams[competitionId.Value];
        var priorEvents = events.Take(events.Count - 1);
        var priorState = priorEvents.Aggregate((Competition?)null, (current, e) => Competition.Apply(current, (CompetitionEvent)e))!;
        var parameterBound = (ParameterBound)events[^1];

        var first = priorState.Apply(parameterBound);
        var second = priorState.Apply(parameterBound);

        second.ParameterBindings.Should().Equal(first.ParameterBindings);
    }

    // Round scope: only that the handler passes PhaseOrdinal and RoundOrdinal through unchanged.

    [Fact]
    public async Task Binding_round_scoped_against_a_non_PerRound_parameter_surfaces_the_decide_functions_code_unchanged()
    {
        var (store, competitionId) = SeedCompetition();
        var handler = new BindParameterHandler(store, new FakeEntryQuery(), new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new BindParameter(competitionId, "flyoffMinRounds", MeasuredValue.Of(3m), "CD", PhaseOrdinal: 0, RoundOrdinal: 1),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.parameter.roundScopeNotPermitted");
    }

    [Fact]
    public async Task Binding_round_scoped_against_the_round_whose_task_consumes_it_succeeds_and_the_appended_event_carries_the_scope()
    {
        // F3K.11.1: round 1's task (A) references workingTime.A.
        var (store, competitionId) = await SeedDrawnF3KAsync();

        var handler = new BindParameterHandler(store, new FakeEntryQuery(), new FakeClock(Now), TestActor.CurrentUser);
        var result = await handler.HandleAsync(
            new BindParameter(competitionId, "workingTime.A", MeasuredValue.Of(420m), "CD", PhaseOrdinal: 0, RoundOrdinal: 1),
            TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();

        var stream = store.Streams[competitionId.Value];
        var bound = stream[^1].Should().BeOfType<ParameterBound>().Subject;
        bound.Binding.ParameterName.Should().Be("workingTime.A");
        bound.Binding.PhaseOrdinal.Should().Be(0);
        bound.Binding.RoundOrdinal.Should().Be(1);
    }

    // The handler asks IEntryQuery whether the round has started flying and passes the answer in;
    // these two prove that resolution, not the rule.

    [Fact]
    public async Task Binding_round_scoped_against_a_round_with_an_entry_open_fails_with_competition_parameter_roundInProgress()
    {
        var (store, competitionId) = await SeedDrawnF3KAsync();
        var entryQuery = new FakeEntryQuery();
        entryQuery.Seed(new EntrySummary(
            EntryId.New(), competitionId, 0, 1, 1, GroupId.New(), CompetitorId.New(), ReflightRole.Original));
        var handler = new BindParameterHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new BindParameter(competitionId, "workingTime.A", MeasuredValue.Of(420m), "CD", PhaseOrdinal: 0, RoundOrdinal: 1),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.parameter.roundInProgress");

        // Nothing appended: the last event is still the draw.
        store.Streams[competitionId.Value][^1].Should().BeOfType<PhaseDrawn>();
    }

    [Fact]
    public async Task Binding_unscoped_still_succeeds_with_entries_present_because_the_query_is_never_asked()
    {
        var (store, competitionId) = await SeedDrawnF3KAsync();
        var entryQuery = new FakeEntryQuery();
        entryQuery.Seed(new EntrySummary(
            EntryId.New(), competitionId, 0, 1, 1, GroupId.New(), CompetitorId.New(), ReflightRole.Original));
        var handler = new BindParameterHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new BindParameter(competitionId, "workingTime.A", MeasuredValue.Of(420m), "CD"),
            TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        var bound = store.Streams[competitionId.Value][^1].Should().BeOfType<ParameterBound>().Subject;
        bound.Binding.PhaseOrdinal.Should().BeNull();
        bound.Binding.RoundOrdinal.Should().BeNull();
    }

    /// <summary>F3K, 10 competitors, five rounds drawn A-E; round 1's task A consumes the PerRound
    /// parameter workingTime.A (F3K.11.1).</summary>
    private static async Task<(FakeEventStore Store, CompetitionId CompetitionId)> SeedDrawnF3KAsync()
    {
        var store = new FakeEventStore();
        var competitionId = CompetitionId.New();
        var f3KAdoptedRules = new AdoptedRules
        {
            Definition = SeedF3K.Definition,
            SourceClassId = "content-hash-f3k",
            SourceVersion = SeedF3K.Definition.Version,
            AdoptedAt = Now,
        };
        var created = new CompetitionCreated(
            competitionId, "F3K Round Scope Test", "Nowhere", new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13),
            "1", f3KAdoptedRules, Now);
        await store.AppendAsync(competitionId.Value, ExpectedVersion.NoStream, TestActor.Value, [created], TestContext.Current.CancellationToken);

        var version = 1L;
        foreach (var i in Enumerable.Range(0, 10))
        {
            var competitor = new Competitor
            {
                Id = CompetitorId.New(),
                PersonRef = Domain.People.PersonId.New(),
                CompetitorNumber = i + 1,
                RegisteredAt = Now,
            };
            await store.AppendAsync(
                competitionId.Value, ExpectedVersion.Exact(version), TestActor.Value, [new CompetitorRegistered(competitor, Now)],
                TestContext.Current.CancellationToken);
            version++;
        }

        var drawHandler = new DrawPhaseHandler(store, new FakeClock(Now), TestActor.CurrentUser);
        var drawn = await drawHandler.HandleAsync(
            new DrawPhase(competitionId, 5, ["A", "B", "C", "D", "E"]), TestContext.Current.CancellationToken);
        drawn.IsSuccess.Should().BeTrue();

        return (store, competitionId);
    }

    /// <summary>Truncates one stream's reads, standing in for a read made before a concurrent append,
    /// so the handler's ExpectedVersion is already stale.</summary>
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
