// Application handler test for GetCompetitionProgress: the handler maps the
// scoring walk's per-round running totals, and a competitor's last round equals
// their final score (here the raw prefix sum, since the synthetic class neither
// normalises nor drops).

using AwesomeAssertions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Application.Tests.Queries.Scoring;

public class GetCompetitionProgressHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 12, 9, 0, 0, TimeSpan.Zero);

    /// <summary>A distinct flight time per (competitor, round), so every round scores differently.</summary>
    private static decimal FlightTime(int competitorIndex, int roundOrdinal) =>
        (competitorIndex + 1) * 100m + roundOrdinal;

    [Fact]
    public async Task Reports_the_running_total_per_round_ending_on_the_final_score()
    {
        var competitionId = CompetitionId.New();
        var classDefinition = MakeClassDefinition();

        var adoptedRules = new AdoptedRules
        {
            Definition = classDefinition,
            SourceClassId = "content-hash-synthetic",
            SourceVersion = classDefinition.Version,
            AdoptedAt = Now,
        };

        var created = new CompetitionCreated(
            competitionId, "Progress Test", "Nowhere",
            new DateOnly(2026, 11, 12), new DateOnly(2026, 11, 12),
            "1.0.0", adoptedRules, Now);

        var store = new Common.Competitions.FakeEventStore();
        await store.AppendAsync(competitionId.Value, ExpectedVersion.NoStream, TestActor.Value, [created], TestContext.Current.CancellationToken);

        var competition = Competition.Create(created);
        var competitors = new List<CompetitorId>();
        foreach (var _ in Enumerable.Range(0, 3))
        {
            var regResult = competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), Now);
            regResult.IsSuccess.Should().BeTrue();
            await store.AppendAsync(competitionId.Value, ExpectedVersion.Any, TestActor.Value, [regResult.Value], TestContext.Current.CancellationToken);
            competitors.Add(regResult.Value.Competitor.Id);
            competition = competition.Apply(regResult.Value);
        }

        // Three rounds, one whole-field group each (the task declares no group
        // constraint), built by hand as the tie-break handler test does.
        var taskCode = classDefinition.Phases[0].Tasks[0].Code;
        var rounds = new List<Round>();
        foreach (var ordinal in Enumerable.Range(1, 3))
        {
            rounds.Add(new Round
            {
                Ordinal = ordinal,
                TaskRounds =
                [
                    new TaskRound
                    {
                        Ordinal = 1,
                        State = TaskRoundState.Drawn,
                        TaskRef = taskCode,
                        Groups = [new Group { Id = GroupId.New(), Ordinal = 1, CompetitorRefs = [.. competitors] }],
                    },
                ],
            });
        }

        await store.AppendAsync(
            competitionId.Value, ExpectedVersion.Any, TestActor.Value,
            [new PhaseDrawn(0, PhaseType.Preliminary, new Draw { CreatedAt = Now, Status = "drawn" }, [.. rounds], Now)],
            TestContext.Current.CancellationToken);
        await store.AppendAsync(competitionId.Value, ExpectedVersion.Any, TestActor.Value, [new DrawAccepted(0, Now)], TestContext.Current.CancellationToken);

        var entryQuery = new Common.Entries.FakeEntryQuery();

        foreach (var round in rounds)
        {
            var groupId = round.TaskRounds[0].Groups[0].Id;
            foreach (var i in Enumerable.Range(0, competitors.Count))
            {
                var entryId = EntryId.New();
                await store.AppendAsync(
                    entryId.Value, ExpectedVersion.NoStream, TestActor.Value,
                    [new EntryOpened(entryId, competitionId, 0, round.Ordinal, 1, groupId, competitors[i], ReflightRole.Original, Now)],
                    TestContext.Current.CancellationToken);
                await store.AppendAsync(entryId.Value, ExpectedVersion.Any, TestActor.Value, [new FlightOpened(1, Now)], TestContext.Current.CancellationToken);
                await store.AppendAsync(
                    entryId.Value, ExpectedVersion.Any, TestActor.Value,
                    [new MeasurementCaptured(1, new Measurement { Metric = "flightTime", Value = MeasuredValue.Of(FlightTime(i, round.Ordinal)), CapturedAt = Now })],
                    TestContext.Current.CancellationToken);

                entryQuery.Seed(new EntrySummary(entryId, competitionId, 0, round.Ordinal, 1, groupId, competitors[i], ReflightRole.Original));
            }
        }

        var handler = new GetCompetitionProgressHandler(store, entryQuery);
        var result = await handler.HandleAsync(new GetCompetitionProgress(competitionId), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");
        result.Value.Competitors.Should().HaveCount(3);

        foreach (var i in Enumerable.Range(0, competitors.Count))
        {
            var competitor = competitors[i];
            var progress = result.Value.Competitors.Single(c => c.CompetitorRef == competitor);
            var totals = progress.Rounds.OrderBy(total => total.RoundOrdinal).ToList();
            totals.Should().HaveCount(3);

            var running = 0m;
            foreach (var round in Enumerable.Range(1, 3))
            {
                running += FlightTime(i, round);
                totals[round - 1].RoundOrdinal.Should().Be(round);
                totals[round - 1].Score.Should().Be(running);
            }
        }
    }

    private static ClassDefinition MakeClassDefinition() => new()
    {
        Name = "Synthetic progress",
        Version = "1.0",
        Reflight = new ReflightRule
        {
            EntitledScores = ReflightSelection.Replacement,
            OthersScore = ReflightSelection.BetterOf,
        },
        Phases =
        [
            new PhaseDefinition
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                Validity = new ValidityRule { MinRounds = 1 },
                Tasks =
                [
                    new TaskDefinition
                    {
                        Code = "T",
                        Name = "Progress task",
                        Metrics = [new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number }],
                        Flights = new LastFlight(),
                        Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
                        Score = [new RateTerm { MetricRef = "flightTime", Rate = 1 }],
                    },
                ],
            },
        ],
    };
}
