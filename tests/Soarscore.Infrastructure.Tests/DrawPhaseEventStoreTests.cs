// DrawPhase against a real store, on both backends, calling the handlers
// directly.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public abstract class DrawPhaseEventStoreTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    // Distinct definitions per test avoid content-hash collisions. F3J and F5J have
    // the shape DrawPhase requires; F3F is for the replay test, which never draws.
    private static readonly ClassDefinition F3JDefinition = Corpus.All.Single(c => c.FileName == "50-f3j").Definition;
    private static readonly ClassDefinition F5JDefinition = Corpus.All.Single(c => c.FileName == "30-f5j").Definition;
    private static readonly ClassDefinition F3FDefinition = Corpus.All.Single(c => c.FileName == "70-f3f").Definition;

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

    private static async Task<PersonId> RegisterPersonAsync(IStoreFixture fixture, string email)
    {
        var registerHandler = new RegisterPersonHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var registered = await registerHandler.HandleAsync(
            new RegisterPerson("Test Pilot", new ContactDetails { Email = email }, Club: null),
            TestContext.Current.CancellationToken);
        registered.IsSuccess.Should().BeTrue();

        return registered.Value;
    }

    private static async Task<CompetitorId> RegisterCompetitorAsync(IStoreFixture fixture, CompetitionId competitionId, string email)
    {
        var personId = await RegisterPersonAsync(fixture, email);
        var registerHandler = new RegisterCompetitorHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var registered = await registerHandler.HandleAsync(
            new RegisterCompetitor(competitionId, personId), TestContext.Current.CancellationToken);
        registered.IsSuccess.Should().BeTrue();

        return registered.Value;
    }

    [Fact]
    public async Task DrawPhase_twelve_competitors_three_rounds_folds_to_three_rounds_of_two_groups_of_six()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F3JDefinition, "Draw Of Twelve");

        var competitorIds = new List<CompetitorId>();
        foreach (var i in Enumerable.Range(0, 12))
        {
            competitorIds.Add(await RegisterCompetitorAsync(fixture, competitionId, $"pilot-draw-{i}@example.com"));
        }

        var drawHandler = new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var drawn = await drawHandler.HandleAsync(new DrawPhase(competitionId, 3), TestContext.Current.CancellationToken);
        drawn.IsSuccess.Should().BeTrue();

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();

        var phase = fetched.Value.Competition.Phases.Single();
        phase.Rounds.Should().HaveCount(3);

        foreach (var round in phase.Rounds)
        {
            var taskRound = round.TaskRounds.Single();
            taskRound.Groups.Should().HaveCount(2);
            taskRound.Groups.Should().OnlyContain(g => g.CompetitorRefs.Length == 6);

            // Every competitor placed exactly once per round, no duplicates.
            var placed = taskRound.Groups.SelectMany(g => g.CompetitorRefs).ToList();
            placed.Should().HaveCount(12);
            placed.Should().OnlyHaveUniqueItems();
            placed.Should().BeEquivalentTo(competitorIds);
        }
    }

    [Fact]
    public async Task DrawPhase_a_second_time_is_rejected_against_the_real_store()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F5JDefinition, "Redraw Rejected");

        foreach (var i in Enumerable.Range(0, 6))
        {
            await RegisterCompetitorAsync(fixture, competitionId, $"pilot-redraw-{i}@example.com");
        }

        var drawHandler = new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var first = await drawHandler.HandleAsync(new DrawPhase(competitionId, 2), TestContext.Current.CancellationToken);
        first.IsSuccess.Should().BeTrue();

        // "Only the first, unconditional draw" is a decide check over the folded stream,
        // not a unique index; this proves it survives a real reload.
        var second = await drawHandler.HandleAsync(new DrawPhase(competitionId, 2), TestContext.Current.CancellationToken);
        second.IsFailure.Should().BeTrue();
        second.Code.Should().Be("drawPhase.alreadyDrawn");
    }

    [Fact]
    public async Task DrawPhase_freezes_the_field_only_once_accepted_registration_rejected_withdrawal_still_succeeds()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F3JDefinition, "Field Freeze");

        var competitorIds = new List<CompetitorId>();
        foreach (var i in Enumerable.Range(0, 6))
        {
            competitorIds.Add(await RegisterCompetitorAsync(fixture, competitionId, $"pilot-freeze-{i}@example.com"));
        }

        var drawHandler = new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var drawn = await drawHandler.HandleAsync(new DrawPhase(competitionId, 1), TestContext.Current.CancellationToken);
        drawn.IsSuccess.Should().BeTrue();

        // Between draw and acceptance the field is still open.
        var betweenDrawPerson = await RegisterPersonAsync(fixture, "pilot-freeze-between@example.com");
        var registerHandler = new RegisterCompetitorHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var betweenDrawRegistration = await registerHandler.HandleAsync(
            new RegisterCompetitor(competitionId, betweenDrawPerson), TestContext.Current.CancellationToken);
        betweenDrawRegistration.IsSuccess.Should().BeTrue();

        var acceptHandler = new AcceptDrawHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var accepted = await acceptHandler.HandleAsync(new AcceptDraw(competitionId), TestContext.Current.CancellationToken);
        accepted.IsSuccess.Should().BeTrue();

        // RegisterCompetitor's frozen-field check, reachable only once a draw is accepted.
        var latePerson = await RegisterPersonAsync(fixture, "pilot-freeze-late@example.com");
        var lateRegistration = await registerHandler.HandleAsync(
            new RegisterCompetitor(competitionId, latePerson), TestContext.Current.CancellationToken);
        lateRegistration.IsFailure.Should().BeTrue();
        lateRegistration.Code.Should().Be("competition.field.frozen");

        // Withdrawing, by contrast, still succeeds — the draw records who was
        // put in a group at draw time; it does not block a competitor leaving.
        var withdrawHandler = new WithdrawCompetitorHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var withdrawn = await withdrawHandler.HandleAsync(
            new WithdrawCompetitor(competitionId, competitorIds[0]), TestContext.Current.CancellationToken);
        withdrawn.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Competitions_read_model_dropped_and_fully_replayed_with_phase_drawn_present_lands_identical()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F3FDefinition, "Replay With Phase Drawn");

        foreach (var i in Enumerable.Range(0, 10))
        {
            await RegisterCompetitorAsync(fixture, competitionId, $"pilot-replay-drawn-{i}@example.com");
        }

        var drawHandler = new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var drawn = await drawHandler.HandleAsync(new DrawPhase(competitionId, 2), TestContext.Current.CancellationToken);
        drawn.IsSuccess.Should().BeTrue();

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var before = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        before.IsSuccess.Should().BeTrue();
        before.Value.Competition.Phases.Single().Rounds.Should().HaveCount(2);

        // PhaseDrawn must fold through the Inline projection unrecognised, leaving the
        // summary unchanged by a drop and rebuild.
        var summaryBefore = await fixture.CompetitionsQuery.SearchAsync(null, null, TestContext.Current.CancellationToken);
        var rowBefore = summaryBefore.Single(c => c.Id == competitionId);

        // Drop the read model's data only — the event log, and therefore
        // GetCompetition's fold, is untouched (LADR-0001 §4.10).
        await fixture.DropDocumentsAsync<CompetitionSummary>(TestContext.Current.CancellationToken);

        var afterDrop = await fixture.CompetitionsQuery.SearchAsync(null, null, TestContext.Current.CancellationToken);
        afterDrop.Should().NotContain(c => c.Id == competitionId);

        // Replay the whole log — now including PhaseDrawn — through the same
        // Inline projection, on demand, never the async daemon (LADR-0001 §2).
        await fixture.RebuildProjectionAsync("CompetitionSummaryProjection", TestContext.Current.CancellationToken);

        var summaryAfter = await fixture.CompetitionsQuery.SearchAsync(null, null, TestContext.Current.CancellationToken);
        var rowAfter = summaryAfter.Single(c => c.Id == competitionId);
        rowAfter.Should().BeEquivalentTo(rowBefore);

        // The drawn field survives replay because GetCompetitionHandler re-folds it from
        // the event log.
        var after = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        after.IsSuccess.Should().BeTrue();
        after.Value.Should().BeEquivalentTo(before.Value);
    }
}

[Trait("Category", "Storage")]
public sealed class PostgresDrawPhaseEventStoreTests(PostgresFixture fixture) : DrawPhaseEventStoreTests<PostgresFixture>(fixture);

public sealed class SqliteDrawPhaseEventStoreTests(SqliteFixture fixture) : DrawPhaseEventStoreTests<SqliteFixture>(fixture);
