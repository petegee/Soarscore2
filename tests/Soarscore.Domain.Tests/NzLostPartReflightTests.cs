using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>
/// NZ.3.7(a)(ii): a flight is annulled if the model loses any part during launch
/// or flight. A pilot with a granted re-flight holds two entries in one
/// task-round; where the record is made decides how far it reaches. Covers the
/// NZ classes that leave a re-flight to a Contest Director's ruling.
/// </summary>
public class NzLostPartReflightTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);

    private const string LostPart = "lostPart";

    private static readonly Dictionary<string, decimal> Bindings = new()
    {
        ["roundDuration"] = 900m,
        ["contestTime"] = 10800m,
        ["groupSize"] = 2m,
        ["minRounds"] = 1m,
        ["minNewGroup"] = 2m,
    };

    private enum Record
    {
        Nothing,
        OnTheReflightEntry,
        ForTheTaskRound,
    }

    private static ClassDefinition DefinitionOf(string variant) => variant switch
    {
        "M" => SeedNzMAles200.Definition,
        "M NDC" => SeedNzMNdc.Definition,
        "H" => SeedNzHThermal2M.Definition,
        "X5J" => SeedX5J.Definition,
        _ => throw new ArgumentOutOfRangeException(nameof(variant), variant, null),
    };

    [Theory]
    [InlineData("M")]
    [InlineData("M NDC")]
    [InlineData("H")]
    [InlineData("X5J")]
    public void A_lost_part_on_a_reflight_entry_zeroes_that_entry_and_for_the_task_round_zeroes_both(string variant)
    {
        var definition = DefinitionOf(variant);

        var originalAlone = ScoreOfReflownPilot(definition, withReflight: false, Record.Nothing);
        var betterReflight = ScoreOfReflownPilot(definition, withReflight: true, Record.Nothing);
        var onTheEntry = ScoreOfReflownPilot(definition, withReflight: true, Record.OnTheReflightEntry);
        var forTheTaskRound = ScoreOfReflownPilot(definition, withReflight: true, Record.ForTheTaskRound);

        originalAlone.Should().BePositive();
        betterReflight.Should().BeGreaterThan(originalAlone, "the re-flight is the better flight while it stands");
        onTheEntry.Should().Be(originalAlone, "only the re-flight is annulled, so the original stands");
        forTheTaskRound.Should().Be(0m, "both of the pilot's entries in the task-round are annulled");
    }

    // One round, one group of two. The first pilot flies an original and, when
    // asked, a better re-flight; the Contest Director rules better-of-the-two.
    private static decimal ScoreOfReflownPilot(ClassDefinition definition, bool withReflight, Record record)
    {
        var (competition, pilots) = Drawn(definition);
        var task = definition.Phases[0].Tasks[0];
        var group = competition.Phases[0].Rounds[0].TaskRounds[0].Groups[0].Id;
        var taskRound = new TaskRoundCoordinate(0, 1, 1);

        var entries = new List<Entry>
        {
            Flown(competition, task, group, pilots[0], ReflightRole.Original, seconds: 150m, metres: 8m),
            Flown(competition, task, group, pilots[1], ReflightRole.Original, seconds: 170m, metres: 5m),
        };

        if (withReflight)
        {
            var reflight = Flown(competition, task, group, pilots[0], ReflightRole.Entitled, seconds: 180m, metres: 0.5m);
            if (record == Record.OnTheReflightEntry)
            {
                var onEntry = reflight.RecordPenalty(
                    new Penalty { InfractionType = LostPart, Scope = PenaltyScope.Entry }, definition.Penalties);
                onEntry.IsSuccess.Should().BeTrue($"{onEntry.Code}: {onEntry.Message}");
                reflight = reflight.Apply(onEntry.Value);
            }

            entries.Add(reflight);

            var ruled = competition.RecordReflightRuling(new ReflightRuling
            {
                TaskRound = taskRound,
                CompetitorRef = pilots[0],
                Selection = ReflightSelection.BetterOf,
                Reason = "Re-flight granted",
                By = "the contest director",
                At = Now,
            });
            ruled.IsSuccess.Should().BeTrue($"{ruled.Code}: {ruled.Message}");
            competition = competition.Apply(ruled.Value);
        }

        if (record == Record.ForTheTaskRound)
        {
            var forTaskRound = competition.RecordPenalty(new Penalty
            {
                InfractionType = LostPart,
                Scope = PenaltyScope.TaskRound,
                CompetitorRef = pilots[0],
                TaskRound = taskRound,
                By = "the contest director",
            });
            forTaskRound.IsSuccess.Should().BeTrue($"{forTaskRound.Code}: {forTaskRound.Message}");
            competition = competition.Apply(forTaskRound.Value);
        }

        var scored = ScoringService.ScoreCompetition(competition, entries.ToDictionary(e => e.Id));
        scored.IsSuccess.Should().BeTrue($"{scored.Code}: {scored.Message}");
        return scored.Value.Scores[pilots[0].ToString()].Score;
    }

    private static (Competition Competition, ImmutableArray<CompetitorId> Pilots) Drawn(ClassDefinition definition)
    {
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Lost Part Re-flight Comp", "Nowhere",
            new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 6), "1.0.0",
            new AdoptedRules
            {
                Definition = definition,
                SourceClassId = "content-hash-lost-part",
                SourceVersion = definition.Version,
                AdoptedAt = Now,
            },
            Now));

        ImmutableArray<CompetitorId> pilots = [CompetitorId.New(), CompetitorId.New()];
        foreach (var pilot in pilots)
        {
            competition = competition.Apply(competition.RegisterCompetitor(pilot, PersonId.New(), Now).Value);
        }

        foreach (var name in definition.Parameters.Where(p => p.DefaultValue is null).Select(p => p.Name))
        {
            var bound = competition.BindParameter(name, MeasuredValue.Of(Bindings[name]), "cd", Now);
            bound.IsSuccess.Should().BeTrue($"{bound.Code}: {bound.Message}");
            competition = competition.Apply(bound.Value);
        }

        var phase = definition.Phases[0];
        var taskCode = phase.Rounds.Kind == CompositionKind.ChooseFromCatalogue ? phase.Tasks[0].Code : null;
        var drawn = competition.PrescribeDraw(
            [new PrescribedRound(taskCode, [new PrescribedGroup(pilots)])], "cd", Now);
        drawn.IsSuccess.Should().BeTrue($"{drawn.Code}: {drawn.Message}");

        return (competition.Apply(drawn.Value).Apply(new DrawAccepted(0, Now)), pilots);
    }

    private static Entry Flown(
        Competition competition, TaskDefinition task, GroupId group, CompetitorId pilot, ReflightRole role,
        decimal seconds, decimal metres)
    {
        var opened = competition.OpenEntry(EntryId.New(), 0, 1, 1, group, pilot, role, Now);
        opened.IsSuccess.Should().BeTrue($"{opened.Code}: {opened.Message}");
        var entry = Entry.Create(opened.Value).Apply(new FlightOpened(1, Now));

        var timeMetric = task.Metrics.Any(m => m.Name == "glideTime") ? "glideTime" : "flightTime";
        foreach (var (name, value) in new[] { (timeMetric, seconds), ("landingDistance", metres) })
        {
            var captured = entry.CaptureMeasurement(1, name, MeasuredValue.Of(value), Now, task.Metrics);
            captured.IsSuccess.Should().BeTrue($"{name}: {captured.Code}: {captured.Message}");
            entry = entry.Apply(captured.Value);
        }

        return entry;
    }
}
