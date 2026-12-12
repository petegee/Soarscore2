// The handler's team half: the declaration freezes the full team classification, compared
// against an independent re-derivation.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Tests.Common.CompetitionClasses;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;
using FakeClock = Soarscore.Application.Tests.Common.Competitions.FakeClock;
using FakeEntryQuery = Soarscore.Application.Tests.Common.Entries.FakeEntryQuery;
using FakeEventStore = Soarscore.Application.Tests.Common.Competitions.FakeEventStore;

namespace Soarscore.Application.Tests.Commands.Competitions;

public class FinaliseCompetitionTeamCaptureTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 2, 9, 0, 0, TimeSpan.Zero);

    private const int PhaseOrdinal = 0;
    private const int RoundOrdinal = 1;
    private const int TaskRoundOrdinal = 1;

    private static AdoptedRules AdoptedRulesFor()
    {
        var definition = ClassDefinitionFixtures.Minimal();
        return new AdoptedRules
        {
            Definition = definition,
            SourceClassId = "content-hash-synthetic",
            SourceVersion = definition.Version,
            AdoptedAt = Now,
        };
    }

    /// <summary>A scored, finalisable one-team competition: everyone joins the team, classification is
    /// enabled as asked, each flies once and the single task-round is closed.</summary>
    private static (
        FakeEventStore Store,
        FakeEntryQuery EntryQuery,
        CompetitionId CompetitionId,
        ScoringTeamId TeamId,
        ImmutableArray<CompetitorId> Competitors)
        SeedFinalisableTeamCompetition(decimal[] flightTimes, bool[] contributes, bool classificationEnabled)
    {
        flightTimes.Length.Should().Be(contributes.Length);

        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var competitionId = CompetitionId.New();
        var created = new CompetitionCreated(
            competitionId, "Teams Finalise Comp 2026", "Auckland",
            new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13), "1", AdoptedRulesFor(), Now);

        var competition = Competition.Create(created);
        var competitionEvents = new List<IDomainEvent> { created };

        var teamId = ScoringTeamId.New();
        var defined = competition.DefineScoringTeam(teamId, "Hawks", Now);
        defined.IsSuccess.Should().BeTrue();
        competitionEvents.Add(defined.Value);
        competition = competition.Apply(defined.Value);

        var competitors = ImmutableArray.CreateBuilder<CompetitorId>(flightTimes.Length);
        foreach (var i in Enumerable.Range(0, flightTimes.Length))
        {
            var competitorId = CompetitorId.New();
            var registered = competition.RegisterCompetitor(competitorId, PersonId.New(), Now);
            registered.IsSuccess.Should().BeTrue();
            competitionEvents.Add(registered.Value);
            competition = competition.Apply(registered.Value);

            var assigned = competition.AssignScoringTeamMembership(competitorId, teamId, contributes[i], Now);
            assigned.IsSuccess.Should().BeTrue();
            competitionEvents.Add(assigned.Value);
            competition = competition.Apply(assigned.Value);

            competitors.Add(competitorId);
        }

        if (classificationEnabled)
        {
            var configured = Competition.ConfigureTeamClassification(enabled: true, by: "CD", Now);
            configured.IsSuccess.Should().BeTrue();
            competitionEvents.Add(configured.Value);
            competition = competition.Apply(configured.Value);
        }

        // task.Group is null (whole-field, one group), so DrawPhase needs no
        // parameter binding — see Competition.DrawPhase's minPerGroup default.
        var drawn = competition.DrawPhase(1, [], Now);
        drawn.IsSuccess.Should().BeTrue();
        competitionEvents.Add(drawn.Value);
        competition = competition.Apply(drawn.Value);

        // Entries open only against an accepted draw (D4).
        var accepted = competition.AcceptDraw(Now);
        accepted.IsSuccess.Should().BeTrue();
        competitionEvents.Add(accepted.Value);
        competition = competition.Apply(accepted.Value);

        var group = competition.Phases[PhaseOrdinal].Rounds[0].TaskRounds[0].Groups.Single();
        var taskDefinition = competition.AdoptedRules.Definition.Phases[0].Tasks[0];

        foreach (var i in Enumerable.Range(0, flightTimes.Length))
        {
            // Indexed by the competitors array, not draw order, which fixes who flew which time.
            var opened = competition.OpenEntry(
                EntryId.New(), PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal,
                group.Id, competitors[i], ReflightRole.Original, Now);
            opened.IsSuccess.Should().BeTrue();

            var entry = Entry.Create(opened.Value);

            var flightOpened = entry.OpenFlight(1, null, Now);
            flightOpened.IsSuccess.Should().BeTrue();
            var entryEvents = new List<IDomainEvent> { opened.Value, flightOpened.Value };
            entry = entry.Apply(flightOpened.Value);

            var captured = entry.CaptureMeasurement(
                1, "flightTime", MeasuredValue.Of(flightTimes[i]), Now, taskDefinition.Metrics);
            captured.IsSuccess.Should().BeTrue();
            entryEvents.Add(captured.Value);
            entry = entry.Apply(captured.Value);

            store.AppendAsync(entry.Id.Value, ExpectedVersion.NoStream, TestActor.Value, entryEvents, TestContext.Current.CancellationToken).GetAwaiter().GetResult().IsSuccess.Should().BeTrue();

            entryQuery.Seed(new EntrySummary(
                entry.Id, competitionId, PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal,
                group.Id, competitors[i], ReflightRole.Original));
        }

        // The CD's assertion that the scores are in — finalisation's validity
        // gate (Minimal's MinRounds 1) needs the round fully flown.
        var completed = competition.CompleteTaskRound(PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal, Now);
        completed.IsSuccess.Should().BeTrue();
        competitionEvents.Add(completed.Value);

        store.AppendAsync(competitionId.Value, ExpectedVersion.NoStream, TestActor.Value, competitionEvents, TestContext.Current.CancellationToken).GetAwaiter().GetResult().IsSuccess.Should().BeTrue();

        return (store, entryQuery, competitionId, teamId, competitors.MoveToImmutable());
    }

    [Fact]
    public async Task Finalising_a_scored_team_competition_declares_exactly_what_the_engine_derived()
    {
        // Three contributors and one ineligible: total, place, contributors and tie-break evidence freeze.
        var (store, entryQuery, competitionId, teamId, competitors) =
            SeedFinalisableTeamCompetition([600m, 500m, 400m, 300m], [true, true, true, false], classificationEnabled: true);

        var handler = new FinaliseCompetitionHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);
        var result = await handler.HandleAsync(
            new FinaliseCompetition(competitionId, "CD Jane"), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");

        var finalised = store.Streams[competitionId.Value][^1].Should().BeOfType<Finalised>().Subject;
        var finalisation = finalised.Finalisation;

        finalisation.DeclaredTeamResults.Should().HaveCount(1);
        var declared = finalisation.DeclaredTeamResults[0];
        declared.TeamRef.Should().Be(teamId);
        declared.Name.Should().Be("Hawks");
        declared.Total.Should().Be(1500m);
        declared.Placing.Should().Be(1);
        declared.PlacingSum.Should().Be(6);
        declared.BestIndividualPlacing.Should().Be(1);
        declared.Contributors.Select(c => (c.CompetitorRef, c.Score, c.Placing)).Should().Equal(
            (competitors[0], 600m, 1), (competitors[1], 500m, 2), (competitors[2], 400m, 3));

        // Independent re-derivation: the same Competition and Entries straight through the engine.
        var loaded = await CompetitionLoader.LoadAsync(store, competitionId, TestContext.Current.CancellationToken);
        loaded.IsSuccess.Should().BeTrue();
        var entries = await EntryCollector.CollectAsync(store, entryQuery, competitionId, TestContext.Current.CancellationToken);
        entries.IsSuccess.Should().BeTrue();
        var scored = ScoringService.ScoreCompetition(loaded.Value.Competition, entries.Value);
        scored.IsSuccess.Should().BeTrue();
        var classified = TeamClassificationEngine.Classify(
            scored.Value,
            loaded.Value.Competition.ScoringTeams,
            loaded.Value.Competition.ScoringTeamMemberships,
            loaded.Value.Competition.TeamClassification);
        classified.IsSuccess.Should().BeTrue();

        var rederived = classified.Value.Standings.Should().ContainSingle().Subject;
        rederived.TeamRef.Should().Be(declared.TeamRef);
        rederived.Total.Should().Be(declared.Total);
        rederived.Placing.Should().Be(declared.Placing);
        rederived.PlacingSum.Should().Be(declared.PlacingSum);
        rederived.BestIndividualPlacing.Should().Be(declared.BestIndividualPlacing);
        rederived.Contributors.Select(c => (c.CompetitorRef, c.Score, c.Placing)).Should().Equal(
            declared.Contributors.Select(c => (c.CompetitorRef, c.Score, c.Placing)));
    }

    [Fact]
    public async Task Finalising_a_competition_whose_classification_is_never_configured_declares_no_team_results()
    {
        // Teams with the classification never switched on finalise with no team results: not an error.
        var (store, entryQuery, competitionId, _, _) =
            SeedFinalisableTeamCompetition([600m, 500m, 400m, 300m], [true, true, true, false], classificationEnabled: false);

        var handler = new FinaliseCompetitionHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);
        var result = await handler.HandleAsync(
            new FinaliseCompetition(competitionId, "CD Jane"), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");

        var finalised = store.Streams[competitionId.Value][^1].Should().BeOfType<Finalised>().Subject;
        finalised.Finalisation.DeclaredTeamResults.Should().BeEmpty();

        // The individual half is untouched by any of this.
        finalised.Finalisation.DeclaredResults.Should().HaveCount(4);
    }
}
