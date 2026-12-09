// Every EntryCollector caller issues a constant number of event-store calls
// whatever the entry count: one competition read, one batched read of the entry
// streams, and for FinaliseCompetition one append.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Application.Tests.Common.CompetitionClasses;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;
using FakeClock = Soarscore.Application.Tests.Common.Competitions.FakeClock;
using FakeEntryQuery = Soarscore.Application.Tests.Common.Entries.FakeEntryQuery;
using FakeEventStore = Soarscore.Application.Tests.Common.Competitions.FakeEventStore;

namespace Soarscore.Application.Tests.Queries.Scoring;

public class ScoringReadCallCountTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 2, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(1)]
    [InlineData(9)]
    public async Task Constant_store_calls_for_ScoreCompetition(int entryCount)
    {
        var (store, entryQuery, competitionId) = await SeedAsync(entryCount, teamsEnabled: false);

        var result = await new ScoreCompetitionHandler(store, entryQuery).HandleAsync(new ScoreCompetition(competitionId), Token);

        result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");
        store.AssertBatchedReadOnly(entryCount);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(9)]
    public async Task Constant_store_calls_for_ScoreTaskRound(int entryCount)
    {
        var (store, entryQuery, competitionId) = await SeedAsync(entryCount, teamsEnabled: false);

        var result = await new ScoreTaskRoundHandler(store, entryQuery)
            .HandleAsync(new ScoreTaskRound(competitionId, 0, 1, 1, null), Token);

        result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");
        store.AssertBatchedReadOnly(entryCount);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(9)]
    public async Task Constant_store_calls_for_GetPendingTieBreaks(int entryCount)
    {
        var (store, entryQuery, competitionId) = await SeedAsync(entryCount, teamsEnabled: false);

        var result = await new GetPendingTieBreaksHandler(store, entryQuery).HandleAsync(new GetPendingTieBreaks(competitionId), Token);

        result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");
        store.AssertBatchedReadOnly(entryCount);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(9)]
    public async Task Constant_store_calls_for_GetCompetitionProgress(int entryCount)
    {
        var (store, entryQuery, competitionId) = await SeedAsync(entryCount, teamsEnabled: false);

        var result = await new GetCompetitionProgressHandler(store, entryQuery).HandleAsync(new GetCompetitionProgress(competitionId), Token);

        result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");
        store.AssertBatchedReadOnly(entryCount);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(9)]
    public async Task Constant_store_calls_for_ScoreTeamStandings_when_teams_are_enabled(int entryCount)
    {
        var (store, entryQuery, competitionId) = await SeedAsync(entryCount, teamsEnabled: true);

        var result = await new ScoreTeamStandingsHandler(store, entryQuery).HandleAsync(new ScoreTeamStandings(competitionId), Token);

        result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");
        store.AssertBatchedReadOnly(entryCount);
    }

    [Fact]
    public async Task ScoreTeamStandings_reads_no_entries_when_teams_are_disabled()
    {
        var (store, entryQuery, competitionId) = await SeedAsync(3, teamsEnabled: false);

        var result = await new ScoreTeamStandingsHandler(store, entryQuery).HandleAsync(new ScoreTeamStandings(competitionId), Token);

        result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");
        store.BatchedReads.Should().BeEmpty();
        store.SingleReads.Should().ContainSingle().Which.Should().Be(competitionId.Value);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(9)]
    public async Task Constant_store_calls_for_FinaliseCompetition(int entryCount)
    {
        var (store, entryQuery, competitionId) = await SeedAsync(entryCount, teamsEnabled: false);
        var version = store.Inner.Streams[competitionId.Value].Count;
        await store.Inner.AppendAsync(
            competitionId.Value, ExpectedVersion.Exact(version), TestActor.Value,
            [new TaskRoundCompleted(0, 1, 1, Now)], Token);

        var result = await new FinaliseCompetitionHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser)
            .HandleAsync(new FinaliseCompetition(competitionId, "CD Jane"), Token);

        result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");
        store.AssertBatchedReadOnly(entryCount);
        store.AppendCalls.Should().Be(1);
    }

    [Fact]
    public async Task Collector_returns_the_entry_EntryLoader_folds_for_every_id()
    {
        var (store, entryQuery, competitionId) = await SeedAsync(5, teamsEnabled: false);

        var collected = await EntryCollector.CollectAsync(store, entryQuery, competitionId, Token);

        collected.IsSuccess.Should().BeTrue();
        collected.Value.Should().HaveCount(5);
        foreach (var (id, entry) in collected.Value)
        {
            var loaded = await Application.Common.Entries.EntryLoader.LoadAsync(store.Inner, id, Token);
            entry.Should().BeEquivalentTo(loaded.Value.Entry);
        }
    }

    [Fact]
    public async Task Collector_fails_with_entry_notFound_when_an_indexed_entry_has_no_events()
    {
        var (store, entryQuery, competitionId) = await SeedAsync(2, teamsEnabled: false);
        entryQuery.Seed(new EntrySummary(
            EntryId.New(), competitionId, 0, 1, 1, GroupId.New(), CompetitorId.New(), ReflightRole.Original));

        var collected = await EntryCollector.CollectAsync(store, entryQuery, competitionId, Token);

        collected.IsFailure.Should().BeTrue();
        collected.Code.Should().Be("entry.notFound");
    }

    private static async Task<(CountingEventStore Store, FakeEntryQuery EntryQuery, CompetitionId CompetitionId)> SeedAsync(
        int entryCount, bool teamsEnabled)
    {
        var inner = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var competitionId = CompetitionId.New();
        var definition = ClassDefinitionFixtures.Minimal();
        var created = new CompetitionCreated(
            competitionId, "Call Count Comp", "Auckland", new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13), "1",
            new AdoptedRules
            {
                Definition = definition,
                SourceClassId = "content-hash-synthetic",
                SourceVersion = definition.Version,
                AdoptedAt = Now,
            },
            Now);

        var competition = Competition.Create(created);
        var events = new List<IDomainEvent> { created };

        var teamId = ScoringTeamId.New();
        if (teamsEnabled)
        {
            var defined = competition.DefineScoringTeam(teamId, "Hawks", Now).Value;
            events.Add(defined);
            competition = competition.Apply(defined);
        }

        var competitors = new List<CompetitorId>();
        foreach (var _ in Enumerable.Range(0, entryCount))
        {
            var competitorId = CompetitorId.New();
            var registered = competition.RegisterCompetitor(competitorId, PersonId.New(), Now).Value;
            events.Add(registered);
            competition = competition.Apply(registered);
            competitors.Add(competitorId);

            if (teamsEnabled)
            {
                var assigned = competition.AssignScoringTeamMembership(competitorId, teamId, true, Now).Value;
                events.Add(assigned);
                competition = competition.Apply(assigned);
            }
        }

        if (teamsEnabled)
        {
            var configured = Competition.ConfigureTeamClassification(enabled: true, by: "CD", Now).Value;
            events.Add(configured);
            competition = competition.Apply(configured);
        }

        var drawn = competition.DrawPhase(1, [], Now);
        drawn.IsSuccess.Should().BeTrue($"{drawn.Code}: {drawn.Message}");
        events.Add(drawn.Value);
        competition = competition.Apply(drawn.Value);

        var accepted = competition.AcceptDraw(Now).Value;
        events.Add(accepted);
        competition = competition.Apply(accepted);

        var group = competition.Phases[0].Rounds[0].TaskRounds[0].Groups.Single();
        var metrics = definition.Phases[0].Tasks[0].Metrics;

        foreach (var (index, competitorId) in competitors.Index())
        {
            var opened = competition.OpenEntry(EntryId.New(), 0, 1, 1, group.Id, competitorId, ReflightRole.Original, Now).Value;
            var entry = Entry.Create(opened);
            var flightOpened = entry.OpenFlight(1, null, Now).Value;
            entry = entry.Apply(flightOpened);
            var captured = entry.CaptureMeasurement(1, "flightTime", MeasuredValue.Of(100m + index), Now, metrics).Value;

            (await inner.AppendAsync(entry.Id.Value, ExpectedVersion.NoStream, TestActor.Value, [opened, flightOpened, captured], Token))
                .IsSuccess.Should().BeTrue();
            entryQuery.Seed(new EntrySummary(entry.Id, competitionId, 0, 1, 1, group.Id, competitorId, ReflightRole.Original));
        }

        (await inner.AppendAsync(competitionId.Value, ExpectedVersion.NoStream, TestActor.Value, events, Token))
            .IsSuccess.Should().BeTrue();

        return (new CountingEventStore(inner), entryQuery, competitionId);
    }

    private sealed class CountingEventStore(FakeEventStore inner) : IEventStore
    {
        public FakeEventStore Inner { get; } = inner;

        public int AppendCalls { get; private set; }

        public List<Guid> SingleReads { get; } = [];

        public List<IReadOnlyCollection<Guid>> BatchedReads { get; } = [];

        public void AssertBatchedReadOnly(int entryCount)
        {
            SingleReads.Should().HaveCount(1, "only the competition stream is read singly");
            BatchedReads.Should().ContainSingle().Which.Should().HaveCount(entryCount);
        }

        public Task<Result<long>> AppendAsync(
            Guid streamId, ExpectedVersion expected, Actor actor, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken = default)
        {
            AppendCalls++;
            return Inner.AppendAsync(streamId, expected, actor, events, cancellationToken);
        }

        public Task<Result<IReadOnlyList<RecordedEvent>>> ReadStreamAsync(
            Guid streamId, long fromVersion, CancellationToken cancellationToken = default)
        {
            SingleReads.Add(streamId);
            return Inner.ReadStreamAsync(streamId, fromVersion, cancellationToken);
        }

        public Task<Result<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>> ReadStreamsAsync(
            IReadOnlyCollection<Guid> streamIds, CancellationToken cancellationToken = default)
        {
            BatchedReads.Add(streamIds);
            return Inner.ReadStreamsAsync(streamIds, cancellationToken);
        }

        public Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
            long fromPosition, int batchSize, CancellationToken cancellationToken = default) =>
            Inner.ReadAllAsync(fromPosition, batchSize, cancellationToken);
    }
}
