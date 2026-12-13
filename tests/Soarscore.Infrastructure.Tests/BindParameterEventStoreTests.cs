// BindParameter against real stores (PostgreSQL and SQLite; only Postgres is tagged Storage).
// The draw test uses NZ Class M ALES 200 unmodified: its minPerGroup has no default.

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

public abstract class BindParameterEventStoreTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    // F3J: literal MinPerGroup and one FixedSequence task per phase, for tests needing only
    // ParameterBound round-tripping; flyoffMinRounds has no default.
    private static readonly ClassDefinition F3JDefinition = Corpus.All.Single(c => c.FileName == "50-f3j").Definition;

    // The payoff test's class — see the file-header comment for why NZ-M
    // ALES 200's real definition needs no isolation fixture, unlike F5K's.
    private static readonly ClassDefinition NzMAles200Definition = Corpus.All.Single(c => c.FileName == "80-nz-m-ales200").Definition;

    // F3K is the only corpus class with PerRound-bound parameters.
    private static readonly ClassDefinition F3KDefinition = Corpus.All.Single(c => c.FileName == "10-f3k").Definition;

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
    public async Task BindParameter_survives_an_append_read_round_trip_through_the_real_store()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F3JDefinition, "Bind Round Trip");

        var bindHandler = new BindParameterHandler(fixture.EventStore, fixture.EntryQuery, TimeProvider.System, TestActor.CurrentUser);
        var bound = await bindHandler.HandleAsync(
            new BindParameter(competitionId, "flyoffMinRounds", MeasuredValue.Of(3m), "CD Jane"),
            TestContext.Current.CancellationToken);
        bound.IsSuccess.Should().BeTrue();

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();

        fetched.Value.Competition.ParameterBindings.Should().ContainSingle();
        var binding = fetched.Value.Competition.ParameterBindings.Single();
        binding.ParameterName.Should().Be("flyoffMinRounds");
        binding.BoundValue.Should().Be(MeasuredValue.Of(3m));
        binding.By.Should().Be("CD Jane");
    }

    [Fact]
    public async Task Two_bindings_of_one_parameter_both_persist_in_order()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F3JDefinition, "Bind Twice");

        var bindHandler = new BindParameterHandler(fixture.EventStore, fixture.EntryQuery, TimeProvider.System, TestActor.CurrentUser);
        var first = await bindHandler.HandleAsync(
            new BindParameter(competitionId, "flyoffMinRounds", MeasuredValue.Of(3m), "CD Jane"),
            TestContext.Current.CancellationToken);
        first.IsSuccess.Should().BeTrue();

        var second = await bindHandler.HandleAsync(
            new BindParameter(competitionId, "flyoffMinRounds", MeasuredValue.Of(5m), "CD Jane"),
            TestContext.Current.CancellationToken);
        second.IsSuccess.Should().BeTrue();

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();

        // Re-binding before the draw appends; last-write-wins applies at resolution, so both remain.
        fetched.Value.Competition.ParameterBindings.Should().HaveCount(2);
        fetched.Value.Competition.ParameterBindings.Select(b => b.BoundValue)
            .Should().Equal(MeasuredValue.Of(3m), MeasuredValue.Of(5m));
    }

    [Fact]
    public async Task BindParameter_unblocks_DrawPhase_for_NZ_Class_M_ALES_200_and_the_draw_produces_groups_of_the_bound_size()
    {
        var competitionId = await CreateCompetitionAsync(fixture, NzMAles200Definition, "NZ M Payoff");

        var competitorIds = new List<CompetitorId>();
        foreach (var i in Enumerable.Range(0, 12))
        {
            competitorIds.Add(await RegisterCompetitorAsync(fixture, competitionId, $"pilot-nzm-{i}@example.com"));
        }

        var drawHandler = new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);

        // Before this thread this would have failed the same way for good —
        // nothing in the system could clear drawPhase.parameterUnbound.
        var blocked = await drawHandler.HandleAsync(new DrawPhase(competitionId, 2), TestContext.Current.CancellationToken);
        blocked.IsFailure.Should().BeTrue();
        blocked.Code.Should().Be("drawPhase.parameterUnbound");

        var bindHandler = new BindParameterHandler(fixture.EventStore, fixture.EntryQuery, TimeProvider.System, TestActor.CurrentUser);
        var bound = await bindHandler.HandleAsync(
            new BindParameter(competitionId, "groupSize", MeasuredValue.Of(6m), "CD Jane"),
            TestContext.Current.CancellationToken);
        bound.IsSuccess.Should().BeTrue();

        // The payoff: real F5K/F5L/NZ-M definition, real store, real draw —
        // must now succeed, with groups of the bound size.
        var drawn = await drawHandler.HandleAsync(new DrawPhase(competitionId, 2), TestContext.Current.CancellationToken);
        drawn.IsSuccess.Should().BeTrue();

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();

        var phase = fetched.Value.Competition.Phases.Single();
        phase.Rounds.Should().HaveCount(2);

        foreach (var round in phase.Rounds)
        {
            var taskRound = round.TaskRounds.Single();
            taskRound.Groups.Should().HaveCount(2);
            taskRound.Groups.Should().OnlyContain(g => g.CompetitorRefs.Length == 6);

            var placed = taskRound.Groups.SelectMany(g => g.CompetitorRefs).ToList();
            placed.Should().HaveCount(12);
            placed.Should().OnlyHaveUniqueItems();
            placed.Should().BeEquivalentTo(competitorIds);
        }
    }

    [Fact]
    public async Task A_round_scoped_ParameterBound_survives_an_append_read_round_trip_through_the_real_store()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F3KDefinition, "Round Scope Round Trip");

        foreach (var i in Enumerable.Range(0, 10))
        {
            await RegisterCompetitorAsync(fixture, competitionId, $"pilot-round-scope-{i}@example.com");
        }

        // F3K.11.1: round 1's task (A) references workingTime.A.
        var drawHandler = new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var drawn = await drawHandler.HandleAsync(
            new DrawPhase(competitionId, 5, ["A", "B", "C", "D", "E"]), TestContext.Current.CancellationToken);
        drawn.IsSuccess.Should().BeTrue();

        var bindHandler = new BindParameterHandler(fixture.EventStore, fixture.EntryQuery, TimeProvider.System, TestActor.CurrentUser);
        var bound = await bindHandler.HandleAsync(
            new BindParameter(competitionId, "workingTime.A", MeasuredValue.Of(420m), "CD Jane", PhaseOrdinal: 0, RoundOrdinal: 1),
            TestContext.Current.CancellationToken);
        bound.IsSuccess.Should().BeTrue();

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();

        var binding = fetched.Value.Competition.ParameterBindings.Single(b => b.ParameterName == "workingTime.A");
        binding.PhaseOrdinal.Should().Be(0);
        binding.RoundOrdinal.Should().Be(1);
    }

    [Fact]
    public async Task Competitions_read_model_dropped_and_fully_replayed_with_bindings_and_draw_present_lands_identical()
    {
        var competitionId = await CreateCompetitionAsync(fixture, NzMAles200Definition, "Replay With Binding");

        foreach (var i in Enumerable.Range(0, 10))
        {
            await RegisterCompetitorAsync(fixture, competitionId, $"pilot-replay-bind-{i}@example.com");
        }

        var bindHandler = new BindParameterHandler(fixture.EventStore, fixture.EntryQuery, TimeProvider.System, TestActor.CurrentUser);
        var bound = await bindHandler.HandleAsync(
            new BindParameter(competitionId, "groupSize", MeasuredValue.Of(5m), "CD Jane"),
            TestContext.Current.CancellationToken);
        bound.IsSuccess.Should().BeTrue();

        var drawHandler = new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var drawn = await drawHandler.HandleAsync(new DrawPhase(competitionId, 2), TestContext.Current.CancellationToken);
        drawn.IsSuccess.Should().BeTrue();

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var before = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        before.IsSuccess.Should().BeTrue();
        before.Value.Competition.ParameterBindings.Should().ContainSingle();
        before.Value.Competition.Phases.Single().Rounds.Should().HaveCount(2);

        // ParameterBound and PhaseDrawn must fold through the Inline projection's pass-through
        // arm, leaving the summary unchanged across a drop and rebuild.
        var summaryBefore = await fixture.CompetitionsQuery.SearchAsync(null, null, TestContext.Current.CancellationToken);
        var rowBefore = summaryBefore.Single(c => c.Id == competitionId);

        // Drop the read model's data only — the event log, and therefore
        // GetCompetition's fold, is untouched (LADR-0001 §4.10).
        await fixture.DropDocumentsAsync<CompetitionSummary>(TestContext.Current.CancellationToken);

        var afterDrop = await fixture.CompetitionsQuery.SearchAsync(null, null, TestContext.Current.CancellationToken);
        afterDrop.Should().NotContain(c => c.Id == competitionId);

        // Replay the whole log through the same Inline projection, never the async daemon.
        await fixture.RebuildProjectionAsync("CompetitionSummaryProjection", TestContext.Current.CancellationToken);

        var summaryAfter = await fixture.CompetitionsQuery.SearchAsync(null, null, TestContext.Current.CancellationToken);
        var rowAfter = summaryAfter.Single(c => c.Id == competitionId);
        rowAfter.Should().BeEquivalentTo(rowBefore);

        // Bindings and draw survive replay because they live in the event log, re-folded
        // by GetCompetitionHandler.
        var after = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        after.IsSuccess.Should().BeTrue();
        after.Value.Should().BeEquivalentTo(before.Value);
    }
}

[Trait("Category", "Storage")]
public sealed class PostgresBindParameterEventStoreTests(PostgresFixture fixture) : BindParameterEventStoreTests<PostgresFixture>(fixture);

public sealed class SqliteBindParameterEventStoreTests(SqliteFixture fixture) : BindParameterEventStoreTests<SqliteFixture>(fixture);
