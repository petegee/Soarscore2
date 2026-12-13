// The two scoring queries end to end against a real store, using F5J. Captures
// zero every non-time term (5.5.11.7 e, 5.5.11.12 m), so raw score == flightTime.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public abstract class ScoringEventStoreTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    private static readonly ClassDefinition F5JDefinition = Corpus.All.Single(c => c.FileName == "30-f5j").Definition;

    // ---------------------------------------------------------------- setup

    private static async Task<CompetitionId> CreateCompetitionAsync(IStoreFixture fixture, string name)
    {
        var publishHandler = new PublishClassDefinitionHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var published = await publishHandler.HandleAsync(new PublishClassDefinition(F5JDefinition), TestContext.Current.CancellationToken);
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

    /// <summary>An entry cannot open against an unaccepted draw, so accept right after drawing.</summary>
    private static async Task AcceptDrawAsync(IStoreFixture fixture, CompetitionId competitionId)
    {
        var accepted = await new AcceptDrawHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser)
            .HandleAsync(new AcceptDraw(competitionId), TestContext.Current.CancellationToken);
        accepted.IsSuccess.Should().BeTrue($"{accepted.Code}: {accepted.Message}");
    }

    /// <summary>
    /// Opens an Entry and its flight and captures every metric; all but flightTime
    /// contribute zero, so raw score == flightTime.
    /// </summary>
    private static async Task OpenAndCaptureFlightAsync(
        IStoreFixture fixture,
        CompetitionId competitionId,
        int phaseOrdinal,
        int roundOrdinal,
        int taskRoundOrdinal,
        GroupId groupRef,
        CompetitorId competitorRef,
        decimal flightTime,
        ReflightRole role = ReflightRole.Original)
    {
        var openEntryHandler = new OpenEntryHandler(fixture.EventStore, fixture.EntryQuery, TimeProvider.System, TestActor.CurrentUser);
        var opened = await openEntryHandler.HandleAsync(
            new OpenEntry(competitionId, phaseOrdinal, roundOrdinal, taskRoundOrdinal, groupRef, competitorRef, role),
            TestContext.Current.CancellationToken);
        opened.IsSuccess.Should().BeTrue($"{opened.Code}: {opened.Message}");
        var entryId = opened.Value;

        var openFlightHandler = new OpenFlightHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var openedFlight = await openFlightHandler.HandleAsync(new OpenFlight(entryId), TestContext.Current.CancellationToken);
        openedFlight.IsSuccess.Should().BeTrue();

        var captureHandler = new CaptureMeasurementHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);

        async Task CaptureAsync(string metric, MeasuredValue value)
        {
            var captured = await captureHandler.HandleAsync(
                new CaptureMeasurement(entryId, 1, metric, value), TestContext.Current.CancellationToken);
            captured.IsSuccess.Should().BeTrue($"{captured.Code}: {captured.Message}");
        }

        await CaptureAsync("flightTime", MeasuredValue.Of(flightTime));
        await CaptureAsync("startHeight", MeasuredValue.Of(0m));
        await CaptureAsync("overflySeconds", MeasuredValue.Of(0m));
        await CaptureAsync("touchedByCompetitor", MeasuredValue.Of(false));
        await CaptureAsync("landingDistance", MeasuredValue.Of(100m)); // beyond the last row -> Rest(0)
    }

    // ---- 1. A real normalised group score for a task-round actually flown --

    [Fact]
    public async Task ScoreTaskRoundHandler_returns_a_real_normalised_group_score_with_one_winner()
    {
        var competitionId = await CreateCompetitionAsync(fixture, "Group Score");

        var competitorIds = new List<CompetitorId>();
        foreach (var i in Enumerable.Range(0, 6))
        {
            competitorIds.Add(await RegisterCompetitorAsync(fixture, competitionId, $"pilot-group-{i}@example.com"));
        }

        var drawHandler = new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var drawn = await drawHandler.HandleAsync(new DrawPhase(competitionId, 1), TestContext.Current.CancellationToken);
        drawn.IsSuccess.Should().BeTrue();
        await AcceptDrawAsync(fixture, competitionId);

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();

        var group1 = fetched.Value.Competition.Phases.Single().Rounds.Single().TaskRounds.Single().Groups.Single(g => g.Ordinal == 1);
        group1.CompetitorRefs.Should().HaveCount(6);
        group1.CompetitorRefs.Should().BeEquivalentTo(competitorIds);

        // Distinct flight times give one winner. All stay below the 599 cap, so the
        // normalised formula 1000 * raw / winnerRaw is exact.
        var flightTimeByCompetitor = competitorIds
            .Select((c, i) => (c, flightTime: 300m + i * 50m)) // 300, 350, 400, 450, 500, 550
            .ToDictionary(x => x.c, x => x.flightTime);

        foreach (var (competitorRef, flightTime) in flightTimeByCompetitor)
        {
            await OpenAndCaptureFlightAsync(fixture, competitionId, 0, 1, 1, group1.Id, competitorRef, flightTime);
        }

        var scoreHandler = new ScoreTaskRoundHandler(fixture.EventStore, fixture.EntryQuery);
        var scored = await scoreHandler.HandleAsync(
            new ScoreTaskRound(competitionId, 0, 1, 1, null), TestContext.Current.CancellationToken);
        scored.IsSuccess.Should().BeTrue($"{scored.Code}: {scored.Message}");

        scored.Value.Should().ContainSingle();
        var view = scored.Value[0];
        view.GroupRef.Should().Be(group1.Id);
        view.ValidCount.Should().Be(6);
        view.IsAnnulled.Should().BeFalse();

        var winner = flightTimeByCompetitor.MaxBy(kv => kv.Value);
        view.WinnerRef.Should().Be(winner.Key);

        view.Results.Should().HaveCount(6);
        foreach (var result in view.Results)
        {
            result.State.Should().Be(TaskResultState.Valid);
            var flightTime = flightTimeByCompetitor[result.CompetitorRef];
            var expectedNormalised = 1000m * flightTime / winner.Value;
            result.RawScore.Should().Be(expectedNormalised);
        }

        // The winner's own normalised score is exactly the class's normalisation
        // target (5.5.11.12 m, WinnerScore 1000) — SeedF5J.cs's own comment.
        view.Results.Single(r => r.CompetitorRef == winner.Key).RawScore.Should().Be(1000m);
    }

    [Fact]
    public async Task ScoreTaskRoundHandler_returns_an_entitled_reflight_as_a_second_row_for_the_same_group()
    {
        // A group holding an Original and an Entitled entry from one competitor returns
        // two rows with their own Role; collapsing them is the aggregate's job.
        var competitionId = await CreateCompetitionAsync(fixture, "Reflight Group View");

        var competitorIds = new List<CompetitorId>();
        foreach (var i in Enumerable.Range(0, 6))
        {
            competitorIds.Add(await RegisterCompetitorAsync(fixture, competitionId, $"pilot-reflight-{i}@example.com"));
        }

        var drawHandler = new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var drawn = await drawHandler.HandleAsync(new DrawPhase(competitionId, 1), TestContext.Current.CancellationToken);
        drawn.IsSuccess.Should().BeTrue();
        await AcceptDrawAsync(fixture, competitionId);

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();
        var group = fetched.Value.Competition.Phases.Single().Rounds.Single().TaskRounds.Single().Groups.Single();

        // competitorIds[0] re-flies: an Original (500) and a worse Entitled (450) in the
        // same group. Everyone else flies once (350 to 550).
        var entitled = competitorIds[0];
        await OpenAndCaptureFlightAsync(fixture, competitionId, 0, 1, 1, group.Id, entitled, 500m);
        await OpenAndCaptureFlightAsync(fixture, competitionId, 0, 1, 1, group.Id, entitled, 450m, ReflightRole.Entitled);
        var others = competitorIds.Skip(1).ToList();
        foreach (var (i, competitorRef) in others.Select((c, i) => (i, c)))
        {
            // All strictly below the entitled competitor's 500, so the Original
            // 500 row is the unambiguous top of the group and thus the winner.
            await OpenAndCaptureFlightAsync(fixture, competitionId, 0, 1, 1, group.Id, competitorRef, 300m + i * 40m);
        }

        var scoreHandler = new ScoreTaskRoundHandler(fixture.EventStore, fixture.EntryQuery);
        var scored = await scoreHandler.HandleAsync(
            new ScoreTaskRound(competitionId, 0, 1, 1, null), TestContext.Current.CancellationToken);
        scored.IsSuccess.Should().BeTrue($"{scored.Code}: {scored.Message}");

        scored.Value.Should().ContainSingle();
        var view = scored.Value[0];

        // Seven rows: six competitors, one of whom appears twice.
        view.Results.Should().HaveCount(7);
        view.Results.Where(r => r.CompetitorRef == entitled && r.Role == ReflightRole.Original).Should().ContainSingle();
        view.Results.Where(r => r.CompetitorRef == entitled && r.Role == ReflightRole.Entitled).Should().ContainSingle();

        // The group's top raw score is the re-flyer's Original, so that row wins.
        view.WinnerRef.Should().Be(entitled);
        var originalRow = view.Results.Single(r => r.CompetitorRef == entitled && r.Role == ReflightRole.Original);
        var entitledRow = view.Results.Single(r => r.CompetitorRef == entitled && r.Role == ReflightRole.Entitled);
        entitledRow.RawScore.Should().BeLessThan(originalRow.RawScore);
    }

    // ---- 2. A real ranked leaderboard, fanning out across 2 rounds x 2 groups

    [Fact]
    public async Task ScoreCompetitionHandler_returns_a_ranked_leaderboard_fanning_out_across_multiple_groups_and_rounds()
    {
        var competitionId = await CreateCompetitionAsync(fixture, "Leaderboard Fan-out");

        // 12 competitors, MinPerGroup 6 -> 2 groups per round (PhaseDraw.BuildGroups:
        // groupCount = max(1, field.Length / minPerGroup) = 2).
        var competitorIds = new List<CompetitorId>();
        foreach (var i in Enumerable.Range(0, 12))
        {
            competitorIds.Add(await RegisterCompetitorAsync(fixture, competitionId, $"pilot-leaderboard-{i}@example.com"));
        }

        // Skill (== flightTime) is distinct and increasing, so each group's winner is
        // deterministic however the draw shuffles.
        var skillByCompetitor = competitorIds
            .Select((c, i) => (c, skill: 300m + i * 20m)) // 300, 320, ..., 520
            .ToDictionary(x => x.c, x => x.skill);

        var drawHandler = new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var drawn = await drawHandler.HandleAsync(new DrawPhase(competitionId, 2), TestContext.Current.CancellationToken);
        drawn.IsSuccess.Should().BeTrue();
        await AcceptDrawAsync(fixture, competitionId);

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();

        var rounds = fetched.Value.Competition.Phases.Single().Rounds;
        rounds.Should().HaveCount(2);

        // Expected totals use the real draw's group membership and the normalisation
        // formula WinnerScore * raw / winnerRaw (F5J has no rounding).
        var expectedTotal = competitorIds.ToDictionary(c => c, _ => 0m);

        foreach (var round in rounds)
        {
            var taskRound = round.TaskRounds.Single();
            taskRound.Groups.Should().HaveCount(2);

            foreach (var group in taskRound.Groups)
            {
                group.CompetitorRefs.Should().HaveCount(6);
                var winnerSkill = group.CompetitorRefs.Max(c => skillByCompetitor[c]);

                foreach (var competitorRef in group.CompetitorRefs)
                {
                    var skill = skillByCompetitor[competitorRef];
                    await OpenAndCaptureFlightAsync(
                        fixture, competitionId, 0, round.Ordinal, taskRound.Ordinal, group.Id, competitorRef, skill);

                    expectedTotal[competitorRef] += 1000m * skill / winnerSkill;
                }
            }
        }

        // F5J drops nothing until 5 rounds are completed, so 2 rounds are a plain sum.
        var scoreHandler = new ScoreCompetitionHandler(fixture.EventStore, fixture.EntryQuery);
        var scored = await scoreHandler.HandleAsync(new ScoreCompetition(competitionId), TestContext.Current.CancellationToken);
        scored.IsSuccess.Should().BeTrue($"{scored.Code}: {scored.Message}");

        scored.Value.Scores.Should().HaveCount(12);

        foreach (var score in scored.Value.Scores)
        {
            score.Disqualified.Should().BeFalse();
            score.Score.Should().Be(expectedTotal[score.CompetitorRef]);
        }

        var expectedPlacings = ComputeExpectedPlacings(expectedTotal);
        foreach (var score in scored.Value.Scores)
        {
            score.Placing.Should().Be(expectedPlacings[score.CompetitorRef]);
        }

        // The single highest-skill competitor wins every group they are drawn
        // into across both rounds, so they place first outright.
        var topCompetitor = competitorIds.MaxBy(c => skillByCompetitor[c]);
        scored.Value.Scores.Single(s => s.CompetitorRef == topCompetitor).Placing.Should().Be(1);
    }

    /// <summary>Mirrors RankingEngine.Rank's tie-group placement (descending score, equal scores share a placing).</summary>
    private static Dictionary<CompetitorId, int> ComputeExpectedPlacings(Dictionary<CompetitorId, decimal> totals)
    {
        var ranked = totals.OrderByDescending(kv => kv.Value).ToList();
        var placings = new Dictionary<CompetitorId, int>();
        var place = 1;
        var i = 0;

        while (i < ranked.Count)
        {
            var score = ranked[i].Value;
            var j = i + 1;
            while (j < ranked.Count && ranked[j].Value == score)
                j++;

            foreach (var k in Enumerable.Range(i, j - i))
                placings[ranked[k].Key] = place;

            place += j - i;
            i = j;
        }

        return placings;
    }
}

[Trait("Category", "Storage")]
public sealed class PostgresScoringEventStoreTests(PostgresFixture fixture) : ScoringEventStoreTests<PostgresFixture>(fixture);

public sealed class SqliteScoringEventStoreTests(SqliteFixture fixture) : ScoringEventStoreTests<SqliteFixture>(fixture);
