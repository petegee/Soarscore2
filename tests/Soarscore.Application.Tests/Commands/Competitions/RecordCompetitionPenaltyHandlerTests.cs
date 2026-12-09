// kanban/completed/annul-and-penalise-the-second-entry-thread.md WI-7. Covers
// RecordCompetitionPenaltyHandler directly against a FakeEventStore — the plain
// BindParameter template (CompetitionLoader -> decide -> append), same style as
// WithdrawCompetitorHandlerTests.cs. The adopted F5K definition declares
// safetyZone (DeductPoints 300). Covers the payload round-trip, the domain
// codes surfaced unchanged, and the concurrency append.

using AwesomeAssertions;
using CsCheck;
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

public class RecordCompetitionPenaltyHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 8, 9, 0, 0, TimeSpan.Zero);
    private static readonly ClassDefinition F5K = SeedF5K.Definition;

    private static readonly TaskRoundCoordinate Round1 = new(0, 1, 1);

    private static AdoptedRules SampleAdoptedRules(ClassDefinition definition) =>
        new()
        {
            Definition = definition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = definition.Version,
            AdoptedAt = Now,
        };

    /// <summary>CompetitionCreated → CompetitorRegistered → PhaseDrawn, one competitor in one group.</summary>
    private static (FakeEventStore Store, CompetitionId CompetitionId, CompetitorId CompetitorId) SeedCompetition(
        ClassDefinition? definition = null)
    {
        var store = new FakeEventStore();
        var competitionId = CompetitionId.New();
        var created = new CompetitionCreated(
            competitionId, "Club Champs 2026", "Auckland",
            new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13),
            "1", SampleAdoptedRules(definition ?? F5K), Now);
        store.AppendAsync(competitionId.Value, ExpectedVersion.NoStream, TestActor.Value, [created], TestContext.Current.CancellationToken).GetAwaiter().GetResult();

        var competitor = new Competitor
        {
            Id = CompetitorId.New(),
            PersonRef = PersonId.New(),
            CompetitorNumber = 1,
            RegisteredAt = Now,
        };
        store.AppendAsync(competitionId.Value, ExpectedVersion.Exact(1), TestActor.Value, [new CompetitorRegistered(competitor, Now)], TestContext.Current.CancellationToken).GetAwaiter().GetResult();

        var group = new Group { Id = GroupId.New(), Ordinal = 1, CompetitorRefs = [competitor.Id] };
        var taskRound = new TaskRound { Ordinal = 1, State = TaskRoundState.Drawn, TaskRef = "A", Groups = [group] };
        var round = new Round { Ordinal = 1, TaskRounds = [taskRound] };
        store.AppendAsync(competitionId.Value, ExpectedVersion.Exact(2), TestActor.Value,
            [new PhaseDrawn(0, PhaseType.Preliminary, new Draw { CreatedAt = Now, Status = "drawn" }, [round], Now)], TestContext.Current.CancellationToken).GetAwaiter().GetResult();

        return (store, competitionId, competitor.Id);
    }

    [Fact]
    public async Task Recording_a_competition_penalty_appends_a_PenaltyRecorded_with_the_payload()
    {
        var (store, competitionId, competitorId) = SeedCompetition();
        var handler = new RecordCompetitionPenaltyHandler(store, TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new RecordCompetitionPenalty(competitionId, "safetyZone", PenaltyScope.Competition,
                competitorId, new TaskRoundCoordinate(0, 1, 1), "the contest director"),
            TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(competitionId);

        var stream = store.Streams[competitionId.Value];
        stream.Should().HaveCount(4); // Created + Registered + Drawn + PenaltyRecorded
        var recorded = stream[3].Should().BeOfType<PenaltyRecorded>().Subject;
        recorded.Penalty.InfractionType.Should().Be("safetyZone");
        recorded.Penalty.Scope.Should().Be(PenaltyScope.Competition);
        recorded.Penalty.CompetitorRef.Should().Be(competitorId);
        recorded.Penalty.TaskRound.Should().Be(new TaskRoundCoordinate(0, 1, 1));
        recorded.Penalty.By.Should().Be("the contest director");
    }

    [Fact]
    public async Task A_recorded_penalty_carries_the_flight_number_it_was_given()
    {
        var scopes = Gen.OneOf(PenaltyScope.TaskRound, PenaltyScope.Competition);
        var flights = Gen.Frequency((1, Gen.Const((int?)null)), (3, Gen.Int[1, 99].Select(i => (int?)i)));

        await (from scope in scopes
               from flight in flights
               select (scope, flight))
            .SampleAsync(async t =>
            {
                var (store, competitionId, competitorId) = SeedCompetition();
                var handler = new RecordCompetitionPenaltyHandler(store, TestActor.CurrentUser);

                var result = await handler.HandleAsync(
                    new RecordCompetitionPenalty(competitionId, "safetyZone", t.scope, competitorId, Round1, null, t.flight),
                    TestContext.Current.CancellationToken);

                result.IsSuccess.Should().BeTrue(result.Code);
                store.Streams[competitionId.Value][3].Should().BeOfType<PenaltyRecorded>()
                    .Which.Penalty.FlightSequence.Should().Be(t.flight);
            });
    }

    // F3B: winchTornOut costs 1000 points (F3B.1.7 f) and outsideControl disqualifies (F3B.1.7 c).
    [Theory]
    [InlineData("winchTornOut", false, null, "recordPenalty.deductionRequiresTaskRound")]
    [InlineData("winchTornOut", true, 0, "recordPenalty.flightSequenceInvalid")]
    [InlineData("outsideControl", false, 1, "recordPenalty.flightSequenceRequiresTaskRound")]
    public async Task A_refused_recording_appends_nothing(string infractionType, bool namesTaskRound, int? flight, string code)
    {
        var (store, competitionId, competitorId) = SeedCompetition(SeedF3B.Definition);
        var handler = new RecordCompetitionPenaltyHandler(store, TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new RecordCompetitionPenalty(
                competitionId, infractionType, PenaltyScope.Competition, competitorId,
                namesTaskRound ? Round1 : null, null, flight),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be(code);
        store.Streams[competitionId.Value].Should().HaveCount(3);
    }

    [Fact]
    public async Task Recording_against_an_unknown_competition_fails_with_competition_notFound()
    {
        var store = new FakeEventStore();
        var handler = new RecordCompetitionPenaltyHandler(store, TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new RecordCompetitionPenalty(CompetitionId.New(), "safetyZone", PenaltyScope.Competition,
                CompetitorId.New(), null, null),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.notFound");
    }

    [Fact]
    public async Task Recording_against_an_unknown_competitor_fails_with_the_domain_code_surfaced_unchanged()
    {
        var (store, competitionId, _) = SeedCompetition();
        var handler = new RecordCompetitionPenaltyHandler(store, TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new RecordCompetitionPenalty(competitionId, "safetyZone", PenaltyScope.Competition,
                CompetitorId.New(), Round1, null),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.competitor.notFound");
    }

    [Fact]
    public async Task Recording_an_undeclared_infraction_type_fails_with_the_domain_code_surfaced_unchanged()
    {
        var (store, competitionId, competitorId) = SeedCompetition();
        var handler = new RecordCompetitionPenaltyHandler(store, TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new RecordCompetitionPenalty(competitionId, "madeUp", PenaltyScope.Competition, competitorId, Round1, null),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("recordPenalty.infractionTypeNotDeclared");
    }

    [Fact]
    public async Task A_stale_read_version_fails_with_eventStore_concurrencyConflict_on_append()
    {
        var (store, competitionId, competitorId) = SeedCompetition();

        // Another mutation landed for real between this handler's read and its
        // append.
        await store.AppendAsync(
            competitionId.Value, ExpectedVersion.Exact(3), TestActor.Value,
            [new TaskRoundCompleted(0, 1, 1, Now)], TestContext.Current.CancellationToken);

        var staleReadStore = new StaleReadEventStore(store, competitionId.Value, visibleCount: 3);
        var handler = new RecordCompetitionPenaltyHandler(staleReadStore, TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new RecordCompetitionPenalty(competitionId, "safetyZone", PenaltyScope.Competition, competitorId, Round1, null),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("eventStore.concurrencyConflict");
    }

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
