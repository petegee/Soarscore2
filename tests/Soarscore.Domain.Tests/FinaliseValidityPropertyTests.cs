// Finalise succeeds iff rounds whose task-rounds are all Complete reach MinRounds and their
// distinct tasks meet MinTasks; annulled rounds count for neither. Synthetic class.

using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Domain.Tests;

public class FinaliseValidityPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 18, 9, 0, 0, TimeSpan.Zero);

    private enum RoundOutcome { Drawn, Complete, Annulled }

    private static readonly Gen<(
        int rounds,
        string[] taskRefs,
        RoundOutcome[] outcomes,
        int minRounds,
        int? minTasks)> Scenario =
        from rounds in Gen.Int[1, 5]
        from taskRefs in Gen.OneOf("A", "B").Array[rounds]
        from outcomes in Gen.OneOf(RoundOutcome.Drawn, RoundOutcome.Complete, RoundOutcome.Annulled).Array[rounds]
        from minRounds in Gen.Int[1, 5]
        from minTasks in Gen.OneOf<int?>(null, 1, 2)
        select (rounds, taskRefs, outcomes, minRounds, minTasks);

    [Fact]
    public void Finalise_succeeds_exactly_when_fully_flown_rounds_meet_MinRounds_and_their_distinct_tasks_meet_MinTasks()
    {
        Scenario.Sample(t =>
        {
            var competition = BuildDrawnCompetition(t.rounds, [.. t.taskRefs], t.minRounds, t.minTasks);

            foreach (var i in Enumerable.Range(0, t.rounds))
            {
                var roundOrdinal = i + 1;
                competition = t.outcomes[i] switch
                {
                    RoundOutcome.Complete => competition.Apply(new TaskRoundCompleted(0, roundOrdinal, 1, Now)),
                    RoundOutcome.Annulled => competition.Apply(new TaskRoundAnnulled(0, roundOrdinal, 1, "test", Now)),
                    _ => competition,
                };
            }

            // The oracle: Complete rounds and the distinct tasks across them; annulled rounds count for neither.
            var flownIndices = Enumerable.Range(0, t.rounds)
                .Where(i => t.outcomes[i] == RoundOutcome.Complete)
                .ToImmutableArray();
            var flownCount = flownIndices.Length;
            var distinctTasks = flownIndices.Select(i => t.taskRefs[i]).Distinct().Count();

            var enoughRounds = flownCount >= t.minRounds;
            var enoughTasks = t.minTasks is not { } minTasks || distinctTasks >= minTasks;

            var result = competition.Finalise([SampleDeclaredResult()], [], "CD", Now);

            result.IsSuccess.Should().Be(enoughRounds && enoughTasks);

            if (!enoughRounds)
            {
                result.Code.Should().Be("finalise.notEnoughRounds");
            }
            else if (!enoughTasks)
            {
                result.Code.Should().Be("finalise.notEnoughTasks");
            }
        });
    }

    /// <summary>Annulment subtracts a round: all Complete finalises, but one
    /// annulled must not when MinRounds is the full count.</summary>
    [Fact]
    public void Annulling_any_one_of_a_just_sufficient_set_of_completed_rounds_always_breaks_the_gate()
    {
        (from rounds in Gen.Int[1, 5]
         from annulled in Gen.Int[1, rounds]
         select (rounds, annulled))
        .Sample(t =>
        {
            // MinRounds equals the round count, with tasks cycling A/B so MinTasks never masks it.
            var taskRefs = Enumerable.Range(0, t.rounds).Select(i => i % 2 == 0 ? "A" : "B").ToImmutableArray();
            var drawn = BuildDrawnCompetition(t.rounds, taskRefs, minRounds: t.rounds, minTasks: null);

            var allComplete = Enumerable.Range(1, t.rounds)
                .Aggregate(drawn, (c, r) => c.Apply(new TaskRoundCompleted(0, r, 1, Now)));

            allComplete.Finalise([SampleDeclaredResult()], [], "CD", Now).IsSuccess.Should().BeTrue();

            var oneAnnulled = allComplete.Apply(new TaskRoundAnnulled(0, t.annulled, 1, "test", Now));

            var result = oneAnnulled.Finalise([SampleDeclaredResult()], [], "CD", Now);
            result.IsFailure.Should().BeTrue();
            result.Code.Should().Be("finalise.notEnoughRounds");
        });
    }

    // ------------------------------------------------------------- helpers

    internal static DeclaredResult SampleDeclaredResult() => new()
    {
        CompetitorRef = CompetitorId.New(),
        Aggregate = 1000m,
        Placing = 1,
        Promoted = false,
    };

    internal static TaskDefinition MakeTask(string code) => new()
    {
        Code = code,
        Name = $"Task {code}",
        Metrics = [new MetricDefinition { Name = "alpha", Kind = MeasuredKind.Number }],
        Flights = new LastFlight(),
        Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
        Score = [new RateTerm { MetricRef = "alpha", Rate = 1 }],
    };

    internal static ClassDefinition MakeClassDefinition(NumberOrParam minRounds, int? minTasks, ImmutableArray<Parameter> parameters = default) => new()
    {
        Name = "Synthetic",
        Parameters = parameters.IsDefault ? [] : parameters,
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
                Rounds = new RoundComposition { Kind = CompositionKind.ChooseFromCatalogue, TasksPerRound = 1 },
                Validity = new ValidityRule { MinRounds = minRounds, MinTasks = minTasks },
                Tasks = [MakeTask("A"), MakeTask("B")],
            },
        ],
    };

    internal static Competition BuildDrawnCompetition(
        int rounds, ImmutableArray<string> taskRefs, int minRounds, int? minTasks)
    {
        var competition = BuildUndrawnCompetition(minRounds, minTasks);
        var drawn = competition.DrawPhase(rounds, taskRefs, Now);
        drawn.IsSuccess.Should().BeTrue();

        return competition.Apply(drawn.Value);
    }

    internal static Competition BuildUndrawnCompetition(
        NumberOrParam minRounds, int? minTasks, ImmutableArray<Parameter> parameters = default)
    {
        var classDefinition = MakeClassDefinition(minRounds, minTasks, parameters);
        var adoptedRules = new AdoptedRules
        {
            Definition = classDefinition,
            SourceClassId = "content-hash-synthetic",
            SourceVersion = classDefinition.Version,
            AdoptedAt = Now,
        };

        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Validity Property Comp", "Nowhere",
            new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15),
            "1.0.0", adoptedRules, Now));

        // Two competitors, one whole-field group per round: the task declares
        // no GroupConstraint, so DrawPhase needs no parameter binding.
        foreach (var _ in Enumerable.Range(0, 2))
        {
            competition = competition.Apply(competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), Now).Value);
        }

        return competition;
    }
}
