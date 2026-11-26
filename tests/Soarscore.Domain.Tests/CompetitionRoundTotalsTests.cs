using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>
/// The running-total projection on <see cref="CompetitionResult.RoundTotals"/>:
/// a competitor's cumulative figure through each drawn round ends on their final
/// total, and equals the prefix sum of their round scores for a class with no
/// drops and no penalties. A small synthetic class (raw sum, whole-field group)
/// isolates the projection from any class's rules.
/// </summary>
public class CompetitionRoundTotalsTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 12, 9, 0, 0, TimeSpan.Zero);

    private const string Metric = "time";

    private static readonly ImmutableArray<MetricDefinition> MetricDefs =
        [new() { Name = Metric, Kind = MeasuredKind.Number }];

    private static readonly ImmutableArray<ScoreTerm> ScoreTerms =
        [new RateTerm { MetricRef = Metric, Rate = 1 }];

    private static TaskDefinition MakeTask() => new()
    {
        Code = "T",
        Name = "Running total task",
        Metrics = MetricDefs,
        Flights = new LastFlight(),
        Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
        Score = ScoreTerms,
    };

    private static ClassDefinition MakeClassDefinition(TaskDefinition task) => new()
    {
        Name = "Synthetic running total",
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
                Tasks = [task],
            },
        ],
    };

    /// <summary>A distinct captured time per (competitor, round), so each round scores differently.</summary>
    private static decimal TimeValue(int competitorIndex, int roundOrdinal) =>
        (competitorIndex + 1) * 100m + roundOrdinal;

    private static (Competition Competition, Dictionary<EntryId, Entry> Entries, List<CompetitorId> Competitors)
        Build(int fieldSize, int rounds)
    {
        var task = MakeTask();
        var classDefinition = MakeClassDefinition(task);

        var adoptedRules = new AdoptedRules
        {
            Definition = classDefinition,
            SourceClassId = "content-hash-synthetic",
            SourceVersion = classDefinition.Version,
            AdoptedAt = Now,
        };
        var created = new CompetitionCreated(
            CompetitionId.New(), "Running Total Test", "Nowhere",
            new DateOnly(2026, 11, 12), new DateOnly(2026, 11, 12),
            "1.0.0", adoptedRules, Now);

        var competition = Competition.Create(created);
        var competitors = new List<CompetitorId>();

        foreach (var _ in Enumerable.Range(0, fieldSize))
        {
            var id = CompetitorId.New();
            var registered = competition.RegisterCompetitor(id, PersonId.New(), Now);
            registered.IsSuccess.Should().BeTrue();
            competition = competition.Apply(registered.Value);
            competitors.Add(id);
        }

        // task.Group is null (whole-field, one group), so DrawPhase needs no
        // parameter binding — see Competition.DrawPhase's minPerGroup default.
        var drawn = competition.DrawPhase(rounds, [], Now);
        drawn.IsSuccess.Should().BeTrue();
        competition = competition.Apply(drawn.Value);
        competition = competition.Apply(new DrawAccepted(0, Now));

        var entries = new Dictionary<EntryId, Entry>();

        foreach (var round in competition.Phases[0].Rounds)
        {
            var taskRound = round.TaskRounds[0];
            foreach (var group in taskRound.Groups)
            {
                foreach (var competitorRef in group.CompetitorRefs)
                {
                    var opened = competition.OpenEntry(
                        EntryId.New(), 0, round.Ordinal, taskRound.Ordinal, group.Id, competitorRef, ReflightRole.Original, Now);
                    opened.IsSuccess.Should().BeTrue();

                    var entry = Entry.Create(opened.Value).Apply(new FlightOpened(1, Now));
                    var captured = entry.CaptureMeasurement(
                        1, Metric, MeasuredValue.Of(TimeValue(competitors.IndexOf(competitorRef), round.Ordinal)), Now, MetricDefs);
                    captured.IsSuccess.Should().BeTrue();
                    entry = entry.Apply(captured.Value);

                    entries[entry.Id] = entry;
                }
            }
        }

        return (competition, entries, competitors);
    }

    [Fact]
    public void The_last_rounds_running_total_is_the_final_score()
    {
        var (competition, entries, competitors) = Build(fieldSize: 4, rounds: 3);

        var result = ScoringService.ScoreCompetition(competition, entries);
        result.IsSuccess.Should().BeTrue();

        foreach (var competitor in competitors)
        {
            var key = competitor.ToString();
            var totals = result.Value.RoundTotals[key];

            totals.Should().NotBeEmpty();
            totals[^1].Score.Should().Be(result.Value.Scores[key].Score);
        }
    }

    [Fact]
    public void Running_totals_are_the_prefix_sum_of_round_scores()
    {
        var (competition, entries, competitors) = Build(fieldSize: 3, rounds: 3);

        var result = ScoringService.ScoreCompetition(competition, entries);
        result.IsSuccess.Should().BeTrue();

        foreach (var index in Enumerable.Range(0, competitors.Count))
        {
            var totals = result.Value.RoundTotals[competitors[index].ToString()]
                .OrderBy(total => total.RoundOrdinal)
                .ToList();

            totals.Should().HaveCount(3);

            var running = 0m;
            foreach (var round in Enumerable.Range(1, totals.Count - 1 + 1))
            {
                running += TimeValue(index, round);
                totals[round - 1].RoundOrdinal.Should().Be(round);
                totals[round - 1].Score.Should().Be(running);
            }
        }
    }
}
