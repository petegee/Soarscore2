using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>A phase with two tasks per round: its back-to-back warnings name the boundary by round
/// and task-round, and a catalogue choice of several tasks per round is refused.</summary>
public class MultiTaskDrawBoundaryTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 9, 9, 0, 0, TimeSpan.Zero);

    private static ClassDefinition TwoTasksPerRound(CompositionKind kind)
    {
        var metrics = ImmutableArray.Create(new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number });
        TaskDefinition Task(string code) => new()
        {
            Code = code,
            Name = $"Task {code}",
            Metrics = metrics,
            Flights = new LastFlight(),
            Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
            Group = new GroupConstraint { MinPerGroup = 6, MinEnforcement = MinEnforcement.Should },
            Normalise = new Normalisation { Direction = NormalisationDirection.HigherIsBetter, WinnerScore = 1000 },
            Score = [new RateTerm { MetricRef = "flightTime", Rate = 1 }],
        };

        return new ClassDefinition
        {
            Name = "Synthetic two-task",
            Version = "1.0",
            Reflight = new ReflightRule { EntitledScores = ReflightSelection.Replacement, OthersScore = ReflightSelection.BetterOf },
            Phases =
            [
                new PhaseDefinition
                {
                    Ordinal = 1,
                    Type = PhaseType.Preliminary,
                    Validity = new ValidityRule { MinRounds = 1 },
                    Rounds = new RoundComposition { Kind = kind, TasksPerRound = 2 },
                    Tasks = [Task("T1"), Task("T2")],
                },
            ],
        };
    }

    private static Competition FivePilotsAdopting(ClassDefinition definition)
    {
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Two-task Comp", "Nowhere", new DateOnly(2026, 10, 9), new DateOnly(2026, 10, 10), "1.0.0",
            new AdoptedRules { Definition = definition, SourceClassId = "content-hash-synthetic", SourceVersion = definition.Version, AdoptedAt = Now },
            Now));
        foreach (var _ in Enumerable.Range(0, 5))
        {
            competition = competition.Apply(competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), Now).Value);
        }

        return competition;
    }

    [Fact]
    public void Unavoidable_back_to_backs_in_a_two_task_phase_name_each_boundary_by_round_and_task_round()
    {
        var competition = FivePilotsAdopting(TwoTasksPerRound(CompositionKind.FixedSequence));

        var result = competition.DrawPhase(2, [], Now);

        result.IsSuccess.Should().BeTrue(result.Code);
        result.Value.Warnings!
            .Where(w => w.Code == "drawPhase.backToBackUnavoidable")
            .Select(w => w.Message[..w.Message.IndexOf(':', StringComparison.Ordinal)])
            .Should().Equal(
                "Round 1, task-round 1 ('T1') → Round 1, task-round 2 ('T2')",
                "Round 1, task-round 2 ('T2') → Round 2, task-round 1 ('T1')",
                "Round 2, task-round 1 ('T1') → Round 2, task-round 2 ('T2')");
    }

    [Fact]
    public void Choosing_several_tasks_per_round_from_a_catalogue_is_refused_with_its_code()
    {
        var competition = FivePilotsAdopting(TwoTasksPerRound(CompositionKind.ChooseFromCatalogue));

        var result = competition.DrawPhase(1, ["T1", "T2"], Now);

        result.Code.Should().Be("drawPhase.unsupportedRoundComposition");
    }
}
