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

/// <summary>Every drawable seed class (set derived from Corpus.All) scores end to end through the Domain
/// decides, and every competitor with an Entry gets a placing: guards against class-specific assumptions.</summary>
public class ScoringCorpusPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 9, 9, 0, 0, TimeSpan.Zero);

    // At or above every literal MinPerGroup (F3F's 10 is highest); rounds are capped at the
    // class's MaxRounds in ScoreEndToEnd.
    private const int FieldSize = 10;
    private const int Rounds = 2;

    /// <summary>Class file name to the parameters it needs bound before drawing or opening
    /// (parameterised MinPerGroup or WorkingTime); other classes resolve from literals, F3K's 5 (F3K.9.1) included.</summary>
    private static readonly ImmutableDictionary<string, ImmutableArray<(string Name, MeasuredValue Value)>> RequiredBindings =
        new Dictionary<string, ImmutableArray<(string, MeasuredValue)>>
        {
            ["60-f5l"] = [("groupSize", MeasuredValue.Of(FieldSize))],
            ["80-nz-m-ales200"] = [("groupSize", MeasuredValue.Of(FieldSize))],
            ["83-nz-n-ales123"] = [("roundDuration", MeasuredValue.Of(360m))],
            ["85-nz-p-radian"] = [("roundDuration", MeasuredValue.Of(420m))],
            ["40-f5k"] = [("minPerGroup", MeasuredValue.Of(5m))],
            ["85d-nz-f5k-ndc"] = [("minPerGroup", MeasuredValue.Of(5m))],
            ["85f-nz-q-f5k"] = [("minPerGroup", MeasuredValue.Of(5m))],
            ["89-nz-r-ndc"] = [("roundDuration", MeasuredValue.Of(600m))],
        }.ToImmutableDictionary();

    [Fact]
    public void Every_drawable_corpus_class_scores_without_throwing_and_every_flown_competitor_is_placed()
    {
        // Derived from each class: ChooseFromCatalogue phases are drawable only single-task,
        // FixedSequence ones when Tasks.Length == Rounds.TasksPerRound.
        var drawable = Corpus.All.Where(c => IsDrawable(c.Definition.Phases[0])).ToImmutableArray();

        // Guards the premise: a corpus change to this set should fail loudly.
        drawable.Length.Should().Be(23);

        foreach (var seedClass in drawable)
        {
            ScoreEndToEnd(seedClass);
        }
    }

    private static bool IsDrawable(PhaseDefinition phase) =>
        phase.Rounds.Kind == CompositionKind.FixedSequence
            ? phase.Tasks.Length == phase.Rounds.TasksPerRound
            : phase.Rounds.TasksPerRound == 1;

    private static void ScoreEndToEnd(SeedClass seedClass)
    {
        var definition = seedClass.Definition;

        var adoptedRules = new AdoptedRules
        {
            Definition = definition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = definition.Version,
            AdoptedAt = Now,
        };
        var created = new CompetitionCreated(
            CompetitionId.New(), $"Corpus Scoring Test — {seedClass.FileName}", "Nowhere",
            new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15),
            "1.0.0", adoptedRules, Now);

        var competition = Competition.Create(created);

        foreach (var _ in Enumerable.Range(0, FieldSize))
        {
            var registered = competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), Now);
            registered.IsSuccess.Should().BeTrue(seedClass.FileName);
            competition = competition.Apply(registered.Value);
        }

        if (RequiredBindings.TryGetValue(seedClass.FileName, out var bindings))
        {
            foreach (var (name, value) in bindings)
            {
                var bound = competition.BindParameter(name, value, "cd", Now);
                bound.IsSuccess.Should().BeTrue($"{seedClass.FileName}/{name}: {bound.Code}");
                competition = competition.Apply(bound.Value);
            }
        }

        var phaseDefinition = definition.Phases[0];
        var rounds = Math.Min(Rounds, phaseDefinition.Rounds.MaxRounds ?? Rounds);
        var taskRefs = phaseDefinition.Rounds.Kind == CompositionKind.ChooseFromCatalogue
            ? [.. phaseDefinition.Tasks.Take(rounds).Select(t => t.Code)]
            : ImmutableArray<string>.Empty;

        var drawn = competition.DrawPhase(rounds, taskRefs, Now);
        drawn.IsSuccess.Should().BeTrue($"{seedClass.FileName}: {drawn.Code}");
        competition = competition.Apply(drawn.Value);
        // Entries open only against an accepted draw (D4) — arrangement here.
        competition = competition.Apply(new DrawAccepted(0, Now));

        var entries = new Dictionary<EntryId, Entry>();
        var flownCompetitors = new HashSet<CompetitorId>();

        foreach (var round in competition.Phases[0].Rounds)
        {
            // Every task-round of the round: a multi-task round (F3B) flies each task with its own metrics.
            foreach (var taskRound in round.TaskRounds)
            {
                // Per task-round, since a ChooseFromCatalogue phase can put a different task on every round.
                var task = phaseDefinition.Tasks.First(t => t.Code == taskRound.TaskRef);

                foreach (var group in taskRound.Groups)
                {
                    foreach (var competitorRef in group.CompetitorRefs)
                    {
                        var opened = competition.OpenEntry(
                            EntryId.New(), 0, round.Ordinal, taskRound.Ordinal, group.Id, competitorRef, ReflightRole.Original, Now);
                        opened.IsSuccess.Should().BeTrue($"{seedClass.FileName}: {opened.Code}");

                        var entry = Entry.Create(opened.Value);

                        var flightOpened = entry.OpenFlight(1, maxLaunches: null, at: Now);
                        flightOpened.IsSuccess.Should().BeTrue($"{seedClass.FileName}: {flightOpened.Code}");
                        entry = entry.Apply(flightOpened.Value);

                        // Capture something of the right Kind for every declared metric, so FlightInterpreter and
                        // PredicateEvaluator do not throw on a missing key.
                        foreach (var metric in task.Metrics)
                        {
                            var value = metric.Kind == MeasuredKind.Number
                                ? MeasuredValue.Of(100m)
                                : MeasuredValue.Of(true);

                            var captured = entry.CaptureMeasurement(1, metric.Name, value, Now, task.Metrics);
                            captured.IsSuccess.Should().BeTrue($"{seedClass.FileName}/{metric.Name}: {captured.Code}");
                            entry = entry.Apply(captured.Value);
                        }

                        entries[entry.Id] = entry;
                        flownCompetitors.Add(competitorRef);
                    }
                }
            }
        }

        var result = ScoringService.ScoreCompetition(competition, entries);

        result.IsSuccess.Should().BeTrue($"{seedClass.FileName}: {result.Code}");

        foreach (var competitorRef in flownCompetitors)
        {
            result.Value.Placings.Should().ContainKey(
                competitorRef.ToString(),
                $"{seedClass.FileName}: competitor {competitorRef} flew but received no placing");
        }
    }
}
