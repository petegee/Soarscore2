// Tie-break outcome handlers, recording before and after finalisation.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Tests.Common;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Application.Tests.Commands.Competitions;

public class RecordTieBreakOutcomeHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = new(2026, 9, 7, 10, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// I14: Recording an outcome before the tie exists (scores not yet tied)
    /// is accepted; the outcome becomes effective when the tie later forms.
    /// </summary>
    [Fact]
    public async Task Recording_before_tie_exists_is_accepted()
    {
        var (store, competitionId, competitors) = await SeedDrawnFourPilotCompetitionAsync();

        // FIRST: Record outcome BEFORE scores create the tie
        var command = new RecordTieBreakOutcome(
            competitionId,
            0,
            new UndefinedRequiresRuling(),
            [
                new TieBreakOutcomePlacing(competitors[0], 1),
                new TieBreakOutcomePlacing(competitors[1], 2),
            ],
            "Pre-emptive ruling",
            "the contest director");

        var handler = new RecordTieBreakOutcomeHandler(store, new Common.Competitions.FakeClock(Now), TestActor.CurrentUser);
        var recordResult = await handler.HandleAsync(command, TestContext.Current.CancellationToken);

        recordResult.IsSuccess.Should().BeTrue($"{recordResult.Code}: {recordResult.Message}");

        // Verify the outcome was recorded
        var loaded = await CompetitionLoader.LoadAsync(store, competitionId, TestContext.Current.CancellationToken);
        loaded.IsSuccess.Should().BeTrue();

        var loadedCompetition = loaded.Value.Competition;
        loadedCompetition.TieBreakOutcomes.Should().ContainSingle();

        // The outcome is recorded and will apply when the tie forms
        // (The engine resolves this at query time via RankingEngine)
    }

    /// <summary>
    /// I15: Recording an outcome after FinaliseCompetition is accepted;
    /// the competition can be re-finalised to capture the new places.
    /// </summary>
    [Fact]
    public async Task Recording_after_finalisation_is_accepted()
    {
        // Build F5L-like competition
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

        // Register 4 competitors
        var competition = Competition.Create(created);
        var competitors = ImmutableArray.CreateBuilder<CompetitorId>();
        foreach (var _ in Enumerable.Range(0, 4))
        {
            var personId = PersonId.New();
            var regResult = competition.RegisterCompetitor(CompetitorId.New(), personId, Now);
            regResult.IsSuccess.Should().BeTrue();
            var regEvent = regResult.Value;
            await store.AppendAsync(competitionId.Value, ExpectedVersion.Any, TestActor.Value, [regEvent], TestContext.Current.CancellationToken);
            competitors.Add(regEvent.Competitor.Id);
            competition = competition.Apply(regEvent);
        }

        // Draw
        var groupId = GroupId.New();
        var taskCode = classDefinition.Phases[0].Tasks[0].Code;
        var taskRound = new TaskRound { Ordinal = 1, State = TaskRoundState.Drawn, TaskRef = taskCode, Groups = [new Group { Id = groupId, Ordinal = 1, CompetitorRefs = competitors.ToImmutable() }] };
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
            BoundValue = MeasuredValue.Of(4m),
            By = "CD",
            At = Now,
            PhaseOrdinal = 0,
            RoundOrdinal = null,
        };
        var paramBound = new ParameterBound(paramBinding);
        await store.AppendAsync(competitionId.Value, ExpectedVersion.Any, TestActor.Value, [paramBound], TestContext.Current.CancellationToken);

        // Capture scores: first two tied at top
        var entryQuery = new Common.Entries.FakeEntryQuery();

        foreach (var i in Enumerable.Range(0, 4))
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
            if (i <= 1)
            {
                flightTime = 300m;
            }
            else if (i == 2)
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

        // Close task round
        var taskRoundCompleted = new TaskRoundCompleted(0, 1, 1, Now);
        await store.AppendAsync(competitionId.Value, ExpectedVersion.Any, TestActor.Value, [taskRoundCompleted], TestContext.Current.CancellationToken);

        // A refused append surfaces as the store's code and leaves the competition un-finalised.
        var refusedFinalise = await new FinaliseCompetitionHandler(
            new AppendFailingEventStore(store), entryQuery, new Common.Competitions.FakeClock(Now), TestActor.CurrentUser)
            .HandleAsync(new FinaliseCompetition(competitionId, "CD Jane"), TestContext.Current.CancellationToken);
        (refusedFinalise.IsFailure, refusedFinalise.Code).Should().Be((true, AppendFailingEventStore.DefaultCode));

        // FINALISE - first time (with shared places)
        var finalise1 = new FinaliseCompetition(competitionId, "CD Jane");
        var finaliseHandler1 = new FinaliseCompetitionHandler(store, entryQuery, new Common.Competitions.FakeClock(Now), TestActor.CurrentUser);
        var finaliseResult1 = await finaliseHandler1.HandleAsync(finalise1, TestContext.Current.CancellationToken);

        finaliseResult1.IsSuccess.Should().BeTrue($"{finaliseResult1.Code}: {finaliseResult1.Message}");

        // Verify finalisation captured shared places
        var loaded1 = await CompetitionLoader.LoadAsync(store, competitionId, TestContext.Current.CancellationToken);
        loaded1.Value.Competition.Finalisations.Should().ContainSingle();
        var firstFinalisation = loaded1.Value.Competition.Finalisations.Single();
        var tiedResults = firstFinalisation.DeclaredResults.Where(r => competitors[0].Equals(r.CompetitorRef) || competitors[1].Equals(r.CompetitorRef)).ToList();
        tiedResults.Should().HaveCount(2);
        tiedResults.TrueForAll(r => r.Placing == 1).Should().BeTrue("First finalisation should have shared place 1");
        firstFinalisation.DeclaredResults.Should().OnlyContain(r => !r.Promoted);

        // NOW: Record outcome AFTER finalisation
        var command = new RecordTieBreakOutcome(
            competitionId,
            0,
            new UndefinedRequiresRuling(),
            [
                new TieBreakOutcomePlacing(competitors[0], 1),
                new TieBreakOutcomePlacing(competitors[1], 2),
            ],
            "Post-finalisation ruling",
            "the contest director");

        var handler = new RecordTieBreakOutcomeHandler(store, new Common.Competitions.FakeClock(Later), TestActor.CurrentUser);
        var recordResult = await handler.HandleAsync(command, TestContext.Current.CancellationToken);

        recordResult.IsSuccess.Should().BeTrue($"{recordResult.Code}: {recordResult.Message}");

        // RE-FINALISE
        var finalise2 = new FinaliseCompetition(competitionId, "CD Jane");
        var finaliseHandler2 = new FinaliseCompetitionHandler(store, entryQuery, new Common.Competitions.FakeClock(Later), TestActor.CurrentUser);
        var finaliseResult2 = await finaliseHandler2.HandleAsync(finalise2, TestContext.Current.CancellationToken);

        finaliseResult2.IsSuccess.Should().BeTrue($"{finaliseResult2.Code}: {finaliseResult2.Message}");

        // Verify re-finalisation captured resolved places
        var loaded2 = await CompetitionLoader.LoadAsync(store, competitionId, TestContext.Current.CancellationToken);
        loaded2.Value.Competition.Finalisations.Should().HaveCount(2);
        var secondFinalisation = loaded2.Value.Competition.Finalisations.Last();
        var resolvedResults = secondFinalisation.DeclaredResults.Where(r => competitors[0].Equals(r.CompetitorRef) || competitors[1].Equals(r.CompetitorRef)).ToList();
        resolvedResults.Should().HaveCount(2);
        resolvedResults.Single(r => competitors[0].Equals(r.CompetitorRef)).Placing.Should().Be(1);
        resolvedResults.Single(r => competitors[1].Equals(r.CompetitorRef)).Placing.Should().Be(2);
    }

    [Fact]
    public async Task Recording_an_outcome_surfaces_a_refused_append()
    {
        var (store, competitionId, competitors) = await SeedDrawnFourPilotCompetitionAsync();
        var handler = new RecordTieBreakOutcomeHandler(new AppendFailingEventStore(store), new Common.Competitions.FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new RecordTieBreakOutcome(
                competitionId, 0, new UndefinedRequiresRuling(),
                [new TieBreakOutcomePlacing(competitors[0], 1), new TieBreakOutcomePlacing(competitors[1], 2)],
                "Ruling", "the contest director"),
            TestContext.Current.CancellationToken);

        (result.IsFailure, result.Code).Should().Be((true, AppendFailingEventStore.DefaultCode));
    }

    /// <summary>An accepted one-group draw of four registered pilots with groupSize bound; no scores.</summary>
    private static async Task<(Common.Competitions.FakeEventStore Store, CompetitionId CompetitionId, ImmutableArray<CompetitorId> Competitors)>
        SeedDrawnFourPilotCompetitionAsync()
    {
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

        // Register 4 competitors using Competition aggregate
        var competition = Competition.Create(created);
        var competitors = ImmutableArray.CreateBuilder<CompetitorId>();
        foreach (var _ in Enumerable.Range(0, 4))
        {
            var personId = PersonId.New();
            var regResult = competition.RegisterCompetitor(CompetitorId.New(), personId, Now);
            regResult.IsSuccess.Should().BeTrue();
            var regEvent = regResult.Value;
            await store.AppendAsync(competitionId.Value, ExpectedVersion.Any, TestActor.Value, [regEvent], TestContext.Current.CancellationToken);
            competitors.Add(regEvent.Competitor.Id);
            competition = competition.Apply(regEvent);
        }

        // Draw one phase, one round, one group with all 4
        var groupId = GroupId.New();
        var taskCode = classDefinition.Phases[0].Tasks[0].Code;
        var taskRound = new TaskRound { Ordinal = 1, State = TaskRoundState.Drawn, TaskRef = taskCode, Groups = [new Group { Id = groupId, Ordinal = 1, CompetitorRefs = competitors.ToImmutable() }] };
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
            BoundValue = MeasuredValue.Of(4m),
            By = "CD",
            At = Now,
            PhaseOrdinal = 0,
            RoundOrdinal = null,
        };
        var paramBound = new ParameterBound(paramBinding);
        await store.AppendAsync(competitionId.Value, ExpectedVersion.Any, TestActor.Value, [paramBound], TestContext.Current.CancellationToken);

        return (store, competitionId, competitors.ToImmutable());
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
