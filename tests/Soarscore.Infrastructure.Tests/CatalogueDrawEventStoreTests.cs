// Catalogue-choice draws against a real store, on both backends, using F3K and F5K.
// F5K's minPerGroup has no declared default, so it must be bound before a draw.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public abstract class CatalogueDrawEventStoreTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    private static readonly ClassDefinition F3KDefinition = Corpus.All.Single(c => c.FileName == "10-f3k").Definition;
    private static readonly ClassDefinition F5KDefinition = Corpus.All.Single(c => c.FileName == "40-f5k").Definition;

    private static async Task<CompetitionId> CreateCompetitionAsync(IStoreFixture fixture, ClassDefinition definition, string name)
    {
        var publishHandler = new PublishClassDefinitionHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var published = await publishHandler.HandleAsync(new PublishClassDefinition(definition), TestContext.Current.CancellationToken);
        published.IsSuccess.Should().BeTrue();

        var createHandler = new CreateCompetitionHandler(fixture.EventStore, TimeProvider.System, new SystemCurrentUser());
        var created = await createHandler.HandleAsync(
            new CreateCompetition(name, "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), published.Value),
            TestContext.Current.CancellationToken);
        created.IsSuccess.Should().BeTrue();

        return created.Value;
    }

    private static async Task<CompetitorId> RegisterCompetitorAsync(IStoreFixture fixture, CompetitionId competitionId, string email)
    {
        var registerPersonHandler = new RegisterPersonHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var person = await registerPersonHandler.HandleAsync(
            new RegisterPerson("Test Pilot", new ContactDetails { Email = email }, Club: null),
            TestContext.Current.CancellationToken);
        person.IsSuccess.Should().BeTrue();

        var registerCompetitorHandler = new RegisterCompetitorHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var competitor = await registerCompetitorHandler.HandleAsync(
            new RegisterCompetitor(competitionId, person.Value), TestContext.Current.CancellationToken);
        competitor.IsSuccess.Should().BeTrue();

        return competitor.Value;
    }

    private static async Task<List<CompetitorId>> RegisterFieldAsync(IStoreFixture fixture, CompetitionId competitionId, string tag, int count)
    {
        var competitorIds = new List<CompetitorId>();
        foreach (var i in Enumerable.Range(0, count))
        {
            competitorIds.Add(await RegisterCompetitorAsync(fixture, competitionId, $"pilot-{tag}-{i}@example.com"));
        }

        return competitorIds;
    }

    // ---- 1. The F3K payoff ---------------------------------------------------

    [Fact]
    public async Task DrawPhase_real_corpus_F3K_five_distinct_catalogue_tasks_succeeds_with_the_right_task_per_round()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F3KDefinition, "F3K Catalogue Payoff");

        // F3K task A's MinPerGroup 5 is inherited by every catalogue task, so a field
        // of exactly 5 gives one group per round whichever task is drawn.
        await RegisterFieldAsync(fixture, competitionId, "f3k", 5);

        var taskRefs = new[] { "A", "B", "C", "D", "E" };
        var drawHandler = new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var drawn = await drawHandler.HandleAsync(
            new DrawPhase(competitionId, 5, taskRefs), TestContext.Current.CancellationToken);
        drawn.IsSuccess.Should().BeTrue($"{drawn.Code}: {drawn.Message}");

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();

        var rounds = fetched.Value.Competition.Phases.Single().Rounds;
        rounds.Should().HaveCount(5);
        rounds.OrderBy(r => r.Ordinal).Select(r => r.TaskRounds.Single().TaskRef).Should().Equal(taskRefs);

        foreach (var round in rounds)
        {
            var taskRound = round.TaskRounds.Single();
            taskRound.Groups.Should().HaveCount(1);
            taskRound.Groups.Single().CompetitorRefs.Should().HaveCount(5);
        }
    }

    // ---- 2. The F5K payoff — the leg BindParameterEventStoreTests abandoned --

    [Fact]
    public async Task DrawPhase_real_corpus_F5K_without_binding_minPerGroup_fails_then_binding_and_naming_tasks_succeeds()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F5KDefinition, "F5K Catalogue Payoff");

        await RegisterFieldAsync(fixture, competitionId, "f5k", 5);

        var drawHandler = new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);

        // Before binding: minPerGroup has no declared default (SeedF5K.cs),
        // so even a valid task selection cannot resolve group sizing.
        var beforeBind = await drawHandler.HandleAsync(
            new DrawPhase(competitionId, 3, ["A", "B", "C"]), TestContext.Current.CancellationToken);
        beforeBind.IsFailure.Should().BeTrue();
        beforeBind.Code.Should().Be("drawPhase.parameterUnbound");

        var bindHandler = new BindParameterHandler(fixture.EventStore, fixture.EntryQuery, TimeProvider.System, TestActor.CurrentUser);
        var bound = await bindHandler.HandleAsync(
            new BindParameter(competitionId, "minPerGroup", MeasuredValue.Of(5m), "cd"), TestContext.Current.CancellationToken);
        bound.IsSuccess.Should().BeTrue($"{bound.Code}: {bound.Message}");

        var taskRefs = new[] { "A", "B", "C" };
        var afterBind = await drawHandler.HandleAsync(
            new DrawPhase(competitionId, 3, taskRefs), TestContext.Current.CancellationToken);
        afterBind.IsSuccess.Should().BeTrue($"{afterBind.Code}: {afterBind.Message}");

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();

        var rounds = fetched.Value.Competition.Phases.Single().Rounds;
        rounds.Should().HaveCount(3);
        rounds.OrderBy(r => r.Ordinal).Select(r => r.TaskRounds.Single().TaskRef).Should().Equal(taskRefs);
        rounds.Should().OnlyContain(r => r.TaskRounds.Single().Groups.Single().CompetitorRefs.Length == 5);
    }

    // ---- 3. Replay: the per-round TaskRef survives a drop and rebuild -------

    [Fact]
    public async Task Competitions_read_model_dropped_and_replayed_with_a_catalogue_draw_lands_identical_including_every_TaskRef()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F3KDefinition, "F3K Catalogue Replay");

        await RegisterFieldAsync(fixture, competitionId, "f3k-replay", 5);

        var taskRefs = new[] { "A", "D", "E" };
        var drawHandler = new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var drawn = await drawHandler.HandleAsync(
            new DrawPhase(competitionId, 3, taskRefs), TestContext.Current.CancellationToken);
        drawn.IsSuccess.Should().BeTrue($"{drawn.Code}: {drawn.Message}");

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var before = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        before.IsSuccess.Should().BeTrue();
        before.Value.Competition.Phases.Single().Rounds
            .OrderBy(r => r.Ordinal).Select(r => r.TaskRounds.Single().TaskRef).Should().Equal(taskRefs);

        // Drop only the read model's data: the event log, and so GetCompetition's fold,
        // is untouched.
        await fixture.DropDocumentsAsync<CompetitionSummary>(TestContext.Current.CancellationToken);

        await fixture.RebuildProjectionAsync("CompetitionSummaryProjection", TestContext.Current.CancellationToken);

        var after = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        after.IsSuccess.Should().BeTrue();
        after.Value.Should().BeEquivalentTo(before.Value);

        after.Value.Competition.Phases.Single().Rounds
            .OrderBy(r => r.Ordinal).Select(r => r.TaskRounds.Single().TaskRef).Should().Equal(taskRefs);
    }

    // ---- 4. Capture and score through the catalogue phase --------------------

    [Fact]
    public async Task Capturing_and_scoring_two_rounds_with_different_catalogue_tasks_succeeds_end_to_end()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F3KDefinition, "F3K Catalogue Capture");

        var competitorIds = await RegisterFieldAsync(fixture, competitionId, "f3k-capture", 5);

        // Tasks A and D: both Fixed timing with the same three flight metrics, so they
        // give "a different task per round" without further catalogue complications.
        var taskRefs = new[] { "A", "D" };
        var drawHandler = new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var drawn = await drawHandler.HandleAsync(
            new DrawPhase(competitionId, 2, taskRefs), TestContext.Current.CancellationToken);
        drawn.IsSuccess.Should().BeTrue($"{drawn.Code}: {drawn.Message}");

        // Entries need an accepted draw; the tests that never accept guard that a drawn
        // but unaccepted competition still reads correctly.
        var accepted = await new AcceptDrawHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser)
            .HandleAsync(new AcceptDraw(competitionId), TestContext.Current.CancellationToken);
        accepted.IsSuccess.Should().BeTrue($"{accepted.Code}: {accepted.Message}");

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();

        var rounds = fetched.Value.Competition.Phases.Single().Rounds.OrderBy(r => r.Ordinal).ToList();
        rounds.Should().HaveCount(2);
        rounds[0].TaskRounds.Single().TaskRef.Should().Be("A");
        rounds[1].TaskRounds.Single().TaskRef.Should().Be("D");

        var openEntryHandler = new OpenEntryHandler(fixture.EventStore, fixture.EntryQuery, TimeProvider.System, TestActor.CurrentUser);
        var openFlightHandler = new OpenFlightHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var captureHandler = new CaptureMeasurementHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);

        foreach (var round in rounds)
        {
            var taskRound = round.TaskRounds.Single();
            var group = taskRound.Groups.Single();

            foreach (var (competitorRef, index) in group.CompetitorRefs.Select((c, i) => (c, i)))
            {
                var opened = await openEntryHandler.HandleAsync(
                    new OpenEntry(competitionId, 0, round.Ordinal, taskRound.Ordinal, group.Id, competitorRef),
                    TestContext.Current.CancellationToken);
                opened.IsSuccess.Should().BeTrue($"{opened.Code}: {opened.Message}");
                var entryId = opened.Value;

                var openedFlight = await openFlightHandler.HandleAsync(
                    new OpenFlight(entryId), TestContext.Current.CancellationToken);
                openedFlight.IsSuccess.Should().BeTrue($"{openedFlight.Code}: {openedFlight.Message}");

                async Task CaptureAsync(string metric, MeasuredValue value)
                {
                    var captured = await captureHandler.HandleAsync(
                        new CaptureMeasurement(entryId, 1, metric, value), TestContext.Current.CancellationToken);
                    captured.IsSuccess.Should().BeTrue($"{captured.Code}: {captured.Message}");
                }

                await CaptureAsync("flightTime", MeasuredValue.Of(150m + index * 10));
                await CaptureAsync("landedWithinWindow", MeasuredValue.Of(true));
                await CaptureAsync("launchedInWorkingTime", MeasuredValue.Of(true));
            }
        }

        // Scoring across both task-rounds proves the per-task-round path against the store.
        var scoreHandler = new ScoreCompetitionHandler(fixture.EventStore, fixture.EntryQuery);
        var scored = await scoreHandler.HandleAsync(new ScoreCompetition(competitionId), TestContext.Current.CancellationToken);
        scored.IsSuccess.Should().BeTrue($"{scored.Code}: {scored.Message}");

        scored.Value.Scores.Should().HaveCount(5);
        scored.Value.Scores.Select(s => s.CompetitorRef).Should().BeEquivalentTo(competitorIds);
        scored.Value.Scores.Should().OnlyContain(s => !s.Disqualified && s.Placing != null);
    }
}

[Trait("Category", "Storage")]
public sealed class PostgresCatalogueDrawEventStoreTests(PostgresFixture fixture) : CatalogueDrawEventStoreTests<PostgresFixture>(fixture);

public sealed class SqliteCatalogueDrawEventStoreTests(SqliteFixture fixture) : CatalogueDrawEventStoreTests<SqliteFixture>(fixture);
