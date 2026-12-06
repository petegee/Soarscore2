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
/// <para>WI-5 invariant 7 (kanban/completed/scoring-steel-thread-plan.md): every DRAWABLE
/// seed class scores end to end, without throwing, and every competitor with
/// at least one Entry receives a placing. This is the test that would catch a
/// class-specific assumption leaking into the pipeline (AGENTS.md's core
/// architectural law).</para>
/// <para>"Drawable" is every corpus class the draw accepts (kanban/completed/
/// multi-task-round-draws, WI-0..WI-1): single-task ChooseFromCatalogue
/// phases (F3K, F5K) with a per-round task selection, and FixedSequence
/// phases whose Tasks.Length == Rounds.TasksPerRound with an empty selection
/// (F3B's three task-rounds per round, flown in definition order). The set is
/// DERIVED from each class's own Rounds — not a hard-coded file list — so a
/// corpus change is picked up automatically; the same "scan, don't hard-code"
/// discipline BindParameterPropertyTests property 5 and
/// CatalogueDrawPropertyTests property 6 already apply. That is every one of the
/// corpus classes.</para>
/// <para>Drives the Domain decide functions directly — Soarscore.Domain.Tests
/// cannot reference Soarscore.Application, so there is no handler/dispatcher
/// to call — mirroring OpenEntryDecideTests's and BindParameterPropertyTests's
/// style in this project, and DrawPhasePropertyTests's in
/// Soarscore.Application.Tests: Competition.Create -> RegisterCompetitor
/// (repeated) -> [BindParameter where a class needs it] -> DrawPhase ->
/// OpenEntry per drawn competitor -> Entry.Create/OpenFlight/CaptureMeasurement
/// per flight, folding each aggregate by hand. No event store, no handlers.</para>
/// </summary>
public class ScoringCorpusPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 9, 9, 0, 0, TimeSpan.Zero);

    // At or above every literal MinPerGroup in the drawable set (F3F's 10 is
    // the highest). Rounds is an upper bound, not a requirement: a class whose
    // MaxRounds is lower (Aggregate's 1 is the lowest) is drawn at its own
    // ceiling, via Math.Min in ScoreEndToEnd.
    private const int FieldSize = 10;
    private const int Rounds = 2;

    /// <summary>
    /// FileName -> the parameter bindings that class's first phase/tasks need
    /// resolved before it can be drawn/opened. Only F5L, NZ-M-ALES200, F5K,
    /// NZ-F5K-NDC and NZ Class Q parameterise Group.MinPerGroup
    /// (BindParameterPropertyTests' property 5 discovers the same five); only NZ-N-ALES123 and NZ-P-Radian
    /// parameterise a Fixed task's WorkingTime with no declared default
    /// (OpenEntryDecideTests.OpenEntry_against_an_unbound_undefaulted_parameterised_WorkingTime_fails_with_a_stable_code
    /// is the same NZ-N shape). F3K needs nothing — its MinPerGroup is the
    /// literal 5 (F3K.9.1). Every other class in the set resolves its phase-0
    /// tasks from literals alone.
    /// </summary>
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
        // Derived, not a hard-coded file list. The rule mirrors
        // Competition.ResolveSchedule's refusals: a ChooseFromCatalogue phase is
        // drawable only single-task (catalogue choice is per-round by
        // construction); a FixedSequence phase is drawable when it declares one
        // task per task-round (Tasks.Length == Rounds.TasksPerRound, so
        // single-task classes and F3B's three-task rounds both qualify).
        var drawable = Corpus.All.Where(c => IsDrawable(c.Definition.Phases[0])).ToImmutableArray();

        // Guards the premise: every corpus class. A corpus change that alters
        // this set should fail here loudly, rather than silently under- or
        // over-testing.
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
            // Every task-round of the round, not just the first: a multi-task
            // round (F3B: A, B, C) flies each task with its own metric set, and
            // a single-task round has exactly one task-round, so the loop is
            // the same shape for both.
            foreach (var taskRound in round.TaskRounds)
            {
                // Resolved per task-round, not once from Tasks[0]: a
                // ChooseFromCatalogue phase (F3K, F5K) can put a different task
                // on every round, and each task-round's captured metrics must
                // match the task actually assigned to it (TaskRound.TaskRef).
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

                        // Capture SOMETHING for every declared metric — not
                        // realistic flight physics, just presence with the right
                        // Kind, which is what keeps FlightInterpreter /
                        // PredicateEvaluator from throwing on a missing key. See
                        // TaskDefinition.Metrics and this class's Score /
                        // ValidWhen for what a real capture would need to name.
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
