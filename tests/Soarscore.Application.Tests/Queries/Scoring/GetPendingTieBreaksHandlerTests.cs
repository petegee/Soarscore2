// kanban/completed/rem_tie-break-outcome-test-coverage-gaps.md WI-3 (I18).
// Application handler test for GetPendingTieBreaks — verifies SharedPlace ≠ 1.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Application.Tests.Common.Competitions;
using Soarscore.Application.Tests.Common.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Application.Tests.Queries.Scoring;

public class GetPendingTieBreaksHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 7, 9, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// I18: GetPendingTieBreaks returns the correct SharedPlace for ties at
    /// any place (not only place 1). This test constructs a competition where
    /// an outsider is ahead and two competitors are tied at place 2.
    /// </summary>
    [Fact]
    public async Task SharedPlace_not_one_tie_at_place_2()
    {
        // Build a competition with 5 competitors, one round (F5L: ruling on any tie)
        var competitionId = CompetitionId.New();
        var classDefinition = MakeF5LLikeClassDefinition();

        var adoptedRules = new AdoptedRules
        {
            Definition = classDefinition,
            SourceClassId = "content-hash-f5l",
            SourceVersion = classDefinition.Version,
            AdoptedAt = Now,
        };

        var created = new CompetitionCreated(
            competitionId, "Tie-Break Test", "Nowhere",
            new DateOnly(2026, 9, 7), new DateOnly(2026, 9, 8),
            "1.0.0", adoptedRules, Now);

        var store = new Common.Competitions.FakeEventStore();
        await store.AppendAsync(competitionId.Value, ExpectedVersion.NoStream, TestActor.Value, [created], TestContext.Current.CancellationToken);

        // Register 5 competitors using Competition aggregate
        var competition = Competition.Create(created);
        var competitors = ImmutableArray.CreateBuilder<CompetitorId>();
        for (var i = 0; i < 5; i++)
        {
            var personId = PersonId.New();
            var regResult = competition.RegisterCompetitor(CompetitorId.New(), personId, Now);
            regResult.IsSuccess.Should().BeTrue();
            var regEvent = regResult.Value;
            await store.AppendAsync(competitionId.Value, ExpectedVersion.Any, TestActor.Value, [regEvent], TestContext.Current.CancellationToken);
            competitors.Add(regEvent.Competitor.Id);
            competition = competition.Apply(regEvent);
        }

        // Draw one phase, one round, one group with all 5 (F5L groupSize = field)
        var groupId = GroupId.New();
        var taskCode = classDefinition.Phases[0].Tasks[0].Code;
        var taskRound = new TaskRound { Ordinal = 1, State = Domain.Competitions.TaskRoundState.Drawn, TaskRef = taskCode, Groups = [new Group { Id = groupId, Ordinal = 1, CompetitorRefs = competitors.ToImmutable() }] };
        var round = new Round { Ordinal = 1, TaskRounds = [taskRound] };
        var draw = new Draw { CreatedAt = Now, Status = "drawn" };
        var phaseDrawn = new PhaseDrawn(0, PhaseType.Preliminary, draw, [round], Now);

        await store.AppendAsync(competitionId.Value, ExpectedVersion.Any, TestActor.Value, [phaseDrawn], TestContext.Current.CancellationToken);

        var drawAccepted = new DrawAccepted(0, Now);
        await store.AppendAsync(competitionId.Value, ExpectedVersion.Any, TestActor.Value, [drawAccepted], TestContext.Current.CancellationToken);

        // Bind groupSize parameter
        var paramBinding = new ParameterBinding
        {
            ParameterName = "groupSize",
            BoundValue = MeasuredValue.Of(5m),
            By = "CD",
            At = Now,
            PhaseOrdinal = 0,
            RoundOrdinal = null
        };
        var paramBound = new ParameterBound(paramBinding);
        await store.AppendAsync(competitionId.Value, ExpectedVersion.Any, TestActor.Value, [paramBound], TestContext.Current.CancellationToken);

        // Capture scores: competitor 0 ahead (310), competitors 1&2 tied (300), 3&4 below
        var entryQuery = new Common.Entries.FakeEntryQuery();

        for (var i = 0; i < 5; i++)
        {
            var entryId = EntryId.New();
            var openEntry = new EntryOpened(
                entryId,
                competitionId,
                0, 1, 1,
                groupId, competitors[i],
                ReflightRole.Original,
                Now);
            await store.AppendAsync(entryId.Value, ExpectedVersion.NoStream, TestActor.Value, [openEntry], TestContext.Current.CancellationToken);

            var openFlight = new FlightOpened(1, Now);
            await store.AppendAsync(entryId.Value, ExpectedVersion.Any, TestActor.Value, [openFlight], TestContext.Current.CancellationToken);

            decimal flightTime;
            if (i == 0)
            {
                flightTime = 310m;
            }
            else if (i <= 2)
            {
                flightTime = 300m;
            }
            else if (i == 3)
            {
                flightTime = 270m;
            }
            else
            {
                flightTime = 240m;
            }

            var measurement1 = new Measurement { Metric = "flightTime", Value = MeasuredValue.Of(flightTime), CapturedAt = Now };
            var captured1 = new MeasurementCaptured(1, measurement1);
            await store.AppendAsync(entryId.Value, ExpectedVersion.Any, TestActor.Value, [captured1], TestContext.Current.CancellationToken);

            var measurement2 = new Measurement { Metric = "landingDistance", Value = MeasuredValue.Of(100m), CapturedAt = Now };
            var captured2 = new MeasurementCaptured(1, measurement2);
            await store.AppendAsync(entryId.Value, ExpectedVersion.Any, TestActor.Value, [captured2], TestContext.Current.CancellationToken);

            entryQuery.Seed(new EntrySummary(
                entryId, competitionId, 0, 1, 1,
                groupId, competitors[i], ReflightRole.Original));
        }

        // Create handler and execute
        var handler = new GetPendingTieBreaksHandler(store, entryQuery);

        var result = await handler.HandleAsync(new GetPendingTieBreaks(competitionId), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");
        result.Value.Ties.Should().ContainSingle();

        var tie = result.Value.Ties.Single();
        tie.PhaseOrdinal.Should().Be(0);
        tie.CompetitorRefs.Should().BeEquivalentTo(new[] { competitors[1], competitors[2] });
        tie.SharedPlace.Should().Be(2); // The tie is at place 2, not place 1
        tie.Directive.Should().BeOfType<UndefinedRequiresRuling>();
    }

    private static ClassDefinition MakeF5LLikeClassDefinition() => new()
    {
        Name = "F5L-like",
        Version = "1.0",
        Reflight = new ReflightRule
        {
            EntitledScores = ReflightSelection.BetterOf,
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
                        Code = "D",
                        Name = "Task D",
                        Metrics =
                        [
                            new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" },
                            new MetricDefinition { Name = "landingDistance", Kind = MeasuredKind.Number, Unit = "m" },
                        ],
                        Flights = new LastFlight(),
                        Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
                        Score = [new RateTerm { MetricRef = "flightTime", Rate = 1 }],
                    },
                ],
                TieBreaks =
                [
                    new UndefinedRequiresRuling(),
                ],
            },
        ],
    };
}
