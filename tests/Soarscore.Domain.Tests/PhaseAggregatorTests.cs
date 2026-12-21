using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Black-box tests for PhaseAggregator: ByRound and ByTask drops, gates,
/// mixed task codes, empty drops and drop ordering.</summary>
public class PhaseAggregatorTests
{
    // ------------------------------------------------------ No drops

    [Fact]
    public void No_drops_all_rounds_summed()
    {
        var phase = MakePhase(drops: []);
        var rounds = MakeRounds(5, taskCode: "A");
        var allScores = MakeScores(rounds, FiveAscendingScores);

        var result = PhaseAggregator.Aggregate("C1", phase, rounds, allScores);

        result.Aggregate.Should().Be(1500m);
        result.DroppedScores.Should().BeEmpty();
        result.AllScores.Length.Should().Be(5);
    }

    // ------------------------------------------------------ ByRound drop

    [Fact]
    public void ByRound_drop_when_gates_hold()
    {
        var phase = MakePhase(drops: [ByRoundDrop(count: 1, completedAtLeast: 4)]);
        var rounds = MakeRounds(5, taskCode: "A");
        var allScores = MakeScores(rounds, FiveAscendingScores);

        var result = PhaseAggregator.Aggregate("C1", phase, rounds, allScores);

        // Drop lowest round: 100 → remaining: 200+300+400+500 = 1400
        result.Aggregate.Should().Be(1400m);
        result.DroppedScores.Should().ContainSingle();
    }

    [Fact]
    public void ByRound_drop_gate_fails_no_drop()
    {
        var phase = MakePhase(drops: [ByRoundDrop(count: 1, completedAtLeast: 6)]);
        var rounds = MakeRounds(3, taskCode: "A");
        var allScores = MakeScores(rounds, ThreeAscendingScores);

        var result = PhaseAggregator.Aggregate("C1", phase, rounds, allScores);

        // Gate fails: 3 rounds < 6 → no drop. Sum = 600
        result.Aggregate.Should().Be(600m);
        result.DroppedScores.Should().BeEmpty();
    }

    [Fact]
    public void A_round_with_no_recorded_score_counts_as_zero_and_can_be_the_dropped_round()
    {
        var phase = MakePhase(drops: [ByRoundDrop(count: 1, completedAtLeast: 4)]);
        var rounds = MakeRounds(5, taskCode: "A");
        var allScores = MakeScores([.. rounds.Skip(1)], [200m, 300m, 400m, 500m]);

        var result = PhaseAggregator.Aggregate("C1", phase, rounds, allScores);

        result.AllScores.Select(s => s.Score).Should().Equal(0m, 200m, 300m, 400m, 500m);
        result.DroppedScores.Should().ContainSingle().Which.RoundOrdinal.Should().Be(1);
        result.Aggregate.Should().Be(1400m);
    }

    // ------------------------------------------------------ Two-tier drops (F3F)

    [Fact]
    public void Two_tier_drops_first_matching_wins()
    {
        // F3F: ByRound 2 when ≥ 15, ByRound 1 when ≥ 4
        var phase = MakePhase(drops: [
            ByRoundDrop(count: 2, completedAtLeast: 15),
            ByRoundDrop(count: 1, completedAtLeast: 4),
        ]);

        // 15 rounds → first policy matches
        var rounds15 = MakeRounds(15, taskCode: "A");
        var scores15 = Enumerable.Range(1, 15).Select(i => (decimal)(i * 100)).ToArray();
        var allScores15 = MakeScores(rounds15, scores15);

        var result15 = PhaseAggregator.Aggregate("C1", phase, rounds15, allScores15);

        // Sum all = 12000, drop 2 lowest = 100+200=300 → 11700
        result15.Aggregate.Should().Be(11700m);
        result15.DroppedScores.Length.Should().Be(2);

        // 5 rounds → second policy matches (first gate fails)
        var rounds5 = MakeRounds(5, taskCode: "A");
        var scores5 = new[] { 100m, 200m, 300m, 400m, 500m };
        var allScores5 = MakeScores(rounds5, scores5);

        var result5 = PhaseAggregator.Aggregate("C1", phase, rounds5, allScores5);

        // Sum = 1500, drop 1 lowest = 100 → 1400
        result5.Aggregate.Should().Be(1400m);
        result5.DroppedScores.Should().ContainSingle();
    }

    // ------------------------------------------------------ ByTask drop

    [Fact]
    public void ByTask_drop_per_task_code()
    {
        var phase = MakePhase(drops: [ByTaskDrop(count: 1, completedAtLeast: 0, resultsAtLeast: 3)]);
        // Round 1: Task A, Round 2: Task B, Round 3: Task A, Round 4: Task B, Round 5: Task A, Round 6: Task B
        var rounds = new[]
        {
            MakeRound(1, [new TaskRoundData(1, "A", TaskRoundState.Complete)]),
            MakeRound(2, [new TaskRoundData(1, "B", TaskRoundState.Complete)]),
            MakeRound(3, [new TaskRoundData(1, "A", TaskRoundState.Complete)]),
            MakeRound(4, [new TaskRoundData(1, "B", TaskRoundState.Complete)]),
            MakeRound(5, [new TaskRoundData(1, "A", TaskRoundState.Complete)]),
            MakeRound(6, [new TaskRoundData(1, "B", TaskRoundState.Complete)]),
        }.ToImmutableArray();

        // Task A scores: 800, 700, 600. Task B scores: 900, 850, 750.
        var allScores = new Dictionary<string, TaskRoundScore>
        {
            ["r1"] = new("A", 1, 1, 800m),
            ["r2"] = new("B", 2, 1, 900m),
            ["r3"] = new("A", 3, 1, 700m),
            ["r4"] = new("B", 4, 1, 850m),
            ["r5"] = new("A", 5, 1, 600m),
            ["r6"] = new("B", 6, 1, 750m),
        };

        var result = PhaseAggregator.Aggregate("C1", phase, rounds, allScores);

        // Drop lowest A (600) and lowest B (750). Remaining: 800+700+900+850 = 3250
        result.Aggregate.Should().Be(3250m);
        result.DroppedScores.Length.Should().Be(2);
    }

    // ------------------------------------------------------ Empty drops

    [Fact]
    public void Empty_drops_no_discard()
    {
        var phase = MakePhase(drops: []);
        var rounds = MakeRounds(5, taskCode: "A");
        var allScores = MakeScores(rounds, FiveAscendingScores);

        var result = PhaseAggregator.Aggregate("C1", phase, rounds, allScores);

        result.Aggregate.Should().Be(1500m);
        result.DroppedScores.Should().BeEmpty();
    }

    // ------------------------------------------------------ Annulled task-rounds

    [Fact]
    public void Annulled_task_rounds_contribute_zero()
    {
        var phase = MakePhase(drops: []);
        var rounds = new[]
        {
            MakeRound(1, [new TaskRoundData(1, "A", TaskRoundState.Complete)]),
            MakeRound(2, [new TaskRoundData(1, "A", TaskRoundState.Annulled)]),
            MakeRound(3, [new TaskRoundData(1, "A", TaskRoundState.Complete)]),
        }.ToImmutableArray();

        var allScores = new Dictionary<string, TaskRoundScore>
        {
            ["r1"] = new("A", 1, 1, 500m),
            ["r2"] = new("A", 2, 1, 300m),  // annulled → contributes 0
            ["r3"] = new("A", 3, 1, 400m),
        };

        var result = PhaseAggregator.Aggregate("C1", phase, rounds, allScores);

        result.Aggregate.Should().Be(900m); // 500 + 0 + 400
    }

    // ------------------------------------------------------ Drop tie-break

    [Fact]
    public void ByTask_tied_candidates_latest_round_dropped_by_default()
    {
        var phase = MakePhase(drops: [ByTaskDrop(count: 1, completedAtLeast: 0, resultsAtLeast: 0)]);
        var rounds = MakeRounds(5, taskCode: "A");
        var allScores = MakeScores(rounds, TaskTieScores);

        var result = PhaseAggregator.Aggregate("C1", phase, rounds, allScores);

        result.DroppedScores.Should().ContainSingle();
        result.DroppedScores[0].RoundOrdinal.Should().Be(5);
        result.Aggregate.Should().Be(900m);
    }

    [Fact]
    public void ByTask_tied_candidates_earliest_round_dropped_when_configured()
    {
        var phase = MakePhase(drops: [ByTaskDrop(count: 1, completedAtLeast: 0, resultsAtLeast: 0,
            tieBreak: DropTieBreak.Earliest)]);
        var rounds = MakeRounds(5, taskCode: "A");
        var allScores = MakeScores(rounds, TaskTieScores);

        var result = PhaseAggregator.Aggregate("C1", phase, rounds, allScores);

        result.DroppedScores.Should().ContainSingle();
        result.DroppedScores[0].RoundOrdinal.Should().Be(4);
        result.Aggregate.Should().Be(900m);
    }

    [Fact]
    public void ByTask_non_tied_candidates_drop_by_value_regardless_of_tie_break()
    {
        var scores = new[] { 500m, 100m, 400m, 300m, 200m };

        var latest = PhaseAggregator.Aggregate("C1",
            MakePhase(drops: [ByTaskDrop(count: 1, completedAtLeast: 0, resultsAtLeast: 0)]),
            MakeRounds(5, taskCode: "A"), MakeScores(MakeRounds(5, taskCode: "A"), scores));
        var earliest = PhaseAggregator.Aggregate("C1",
            MakePhase(drops: [ByTaskDrop(count: 1, completedAtLeast: 0, resultsAtLeast: 0,
                tieBreak: DropTieBreak.Earliest)]),
            MakeRounds(5, taskCode: "A"), MakeScores(MakeRounds(5, taskCode: "A"), scores));

        latest.DroppedScores[0].RoundOrdinal.Should().Be(2);
        earliest.DroppedScores[0].RoundOrdinal.Should().Be(2);
        latest.Aggregate.Should().Be(1400m);
        earliest.Aggregate.Should().Be(1400m);
    }

    [Fact]
    public void ByRound_tied_candidates_latest_round_dropped_by_default()
    {
        var phase = MakePhase(drops: [ByRoundDrop(count: 1, completedAtLeast: 0)]);
        var rounds = MakeRounds(4, taskCode: "A");
        var allScores = MakeScores(rounds, RoundTieScores);

        var result = PhaseAggregator.Aggregate("C1", phase, rounds, allScores);

        result.DroppedScores.Should().ContainSingle();
        result.DroppedScores[0].RoundOrdinal.Should().Be(4);
        result.Aggregate.Should().Be(300m);
    }

    [Fact]
    public void ByRound_tied_candidates_earliest_round_dropped_when_configured()
    {
        var phase = MakePhase(drops: [ByRoundDrop(count: 1, completedAtLeast: 0,
            tieBreak: DropTieBreak.Earliest)]);
        var rounds = MakeRounds(4, taskCode: "A");
        var allScores = MakeScores(rounds, RoundTieScores);

        var result = PhaseAggregator.Aggregate("C1", phase, rounds, allScores);

        result.DroppedScores.Should().ContainSingle();
        result.DroppedScores[0].RoundOrdinal.Should().Be(3);
        result.Aggregate.Should().Be(300m);
    }

    [Fact]
    public void ByRound_non_tied_candidates_drop_by_value_regardless_of_tie_break()
    {
        var scores = new[] { 300m, 100m, 200m, 400m };

        var latest = PhaseAggregator.Aggregate("C1",
            MakePhase(drops: [ByRoundDrop(count: 1, completedAtLeast: 0)]),
            MakeRounds(4, taskCode: "A"), MakeScores(MakeRounds(4, taskCode: "A"), scores));
        var earliest = PhaseAggregator.Aggregate("C1",
            MakePhase(drops: [ByRoundDrop(count: 1, completedAtLeast: 0,
                tieBreak: DropTieBreak.Earliest)]),
            MakeRounds(4, taskCode: "A"), MakeScores(MakeRounds(4, taskCode: "A"), scores));

        latest.DroppedScores[0].RoundOrdinal.Should().Be(2);
        earliest.DroppedScores[0].RoundOrdinal.Should().Be(2);
        latest.Aggregate.Should().Be(900m);
        earliest.Aggregate.Should().Be(900m);
    }

    // ------------------------------------------------------ Multi-task rounds

    [Fact]
    public void Multi_task_one_of_three_complete_does_not_advance_round_gate()
    {
        // ByRound drop gated on 2 completed rounds. Each round has only task A
        // complete out of three declared task-rounds, so neither round is complete.
        var phase = MakePhase(drops: [ByRoundDrop(count: 1, completedAtLeast: 2)], tasksPerRound: 3);
        var rounds = new[]
        {
            MakeRound(1, [new TaskRoundData(1, "A", TaskRoundState.Complete)]),
            MakeRound(2, [new TaskRoundData(1, "A", TaskRoundState.Complete)]),
        }.ToImmutableArray();
        var allScores = new Dictionary<string, TaskRoundScore>
        {
            ["r1a"] = new("A", 1, 1, 100m),
            ["r2a"] = new("A", 2, 1, 200m),
        };

        var result = PhaseAggregator.Aggregate("C1", phase, rounds, allScores);

        result.Aggregate.Should().Be(300m);
        result.DroppedScores.Should().BeEmpty();
    }

    [Fact]
    public void Multi_task_three_of_three_complete_advances_round_gate()
    {
        var phase = MakePhase(drops: [ByRoundDrop(count: 1, completedAtLeast: 2)], tasksPerRound: 3);
        var rounds = new[]
        {
            MakeRound(1, [
                new TaskRoundData(1, "A", TaskRoundState.Complete),
                new TaskRoundData(2, "B", TaskRoundState.Complete),
                new TaskRoundData(3, "C", TaskRoundState.Complete)]),
            MakeRound(2, [
                new TaskRoundData(1, "A", TaskRoundState.Complete),
                new TaskRoundData(2, "B", TaskRoundState.Complete),
                new TaskRoundData(3, "C", TaskRoundState.Complete)]),
        }.ToImmutableArray();
        var allScores = new Dictionary<string, TaskRoundScore>
        {
            ["r1a"] = new("A", 1, 1, 100m),
            ["r1b"] = new("B", 1, 2, 100m),
            ["r1c"] = new("C", 1, 3, 100m),
            ["r2a"] = new("A", 2, 1, 200m),
            ["r2b"] = new("B", 2, 2, 200m),
            ["r2c"] = new("C", 2, 3, 200m),
        };

        var result = PhaseAggregator.Aggregate("C1", phase, rounds, allScores);

        // Round 1 (total 300) dropped as the lowest complete round; round 2 kept.
        result.Aggregate.Should().Be(600m);
        result.DroppedScores.Length.Should().Be(3);
        result.DroppedScores.Should().OnlyContain(s => s.RoundOrdinal == 1);
    }

    [Fact]
    public void Multi_task_annulled_task_round_is_a_droppable_zero_cell()
    {
        // Task B in round 2 is annulled: its stored score contributes 0 and, as the
        // lowest cell for B, is the one ByTask drops.
        var phase = MakePhase(drops: [ByTaskDrop(count: 1, completedAtLeast: null, resultsAtLeast: 3)], tasksPerRound: 3);
        var rounds = new[]
        {
            MakeRound(1, [
                new TaskRoundData(1, "A", TaskRoundState.Complete),
                new TaskRoundData(2, "B", TaskRoundState.Complete),
                new TaskRoundData(3, "C", TaskRoundState.Complete)]),
            MakeRound(2, [
                new TaskRoundData(1, "A", TaskRoundState.Complete),
                new TaskRoundData(2, "B", TaskRoundState.Annulled),
                new TaskRoundData(3, "C", TaskRoundState.Complete)]),
            MakeRound(3, [
                new TaskRoundData(1, "A", TaskRoundState.Complete),
                new TaskRoundData(2, "B", TaskRoundState.Complete),
                new TaskRoundData(3, "C", TaskRoundState.Complete)]),
        }.ToImmutableArray();
        var allScores = new Dictionary<string, TaskRoundScore>
        {
            ["r1a"] = new("A", 1, 1, 100m),
            ["r1b"] = new("B", 1, 2, 900m),
            ["r1c"] = new("C", 1, 3, 400m),
            ["r2a"] = new("A", 2, 1, 200m),
            ["r2b"] = new("B", 2, 2, 999m),
            ["r2c"] = new("C", 2, 3, 400m),
            ["r3a"] = new("A", 3, 1, 300m),
            ["r3b"] = new("B", 3, 2, 800m),
            ["r3c"] = new("C", 3, 3, 400m),
        };

        var result = PhaseAggregator.Aggregate("C1", phase, rounds, allScores);

        result.DroppedScores.Length.Should().Be(3);
        result.DroppedScores.Should().Contain(s => s.TaskCode == "B" && s.RoundOrdinal == 2 && s.Score == 0m);
        // A: 100 dropped → 500. B: 0 dropped → 900 + 800 = 1700. C: 400 dropped (latest tie) → 800.
        result.Aggregate.Should().Be(3000m);
    }

    [Fact]
    public void Multi_task_annulled_task_round_does_not_advance_round_gate()
    {
        // Round 2 has task B annulled among complete task-rounds, so only rounds 1
        // and 3 are complete. Gate needs 3 completed rounds: no drop.
        var phase = MakePhase(drops: [ByRoundDrop(count: 1, completedAtLeast: 3)], tasksPerRound: 2);
        var rounds = new[]
        {
            MakeRound(1, [
                new TaskRoundData(1, "A", TaskRoundState.Complete),
                new TaskRoundData(2, "B", TaskRoundState.Complete)]),
            MakeRound(2, [
                new TaskRoundData(1, "A", TaskRoundState.Complete),
                new TaskRoundData(2, "B", TaskRoundState.Annulled)]),
            MakeRound(3, [
                new TaskRoundData(1, "A", TaskRoundState.Complete),
                new TaskRoundData(2, "B", TaskRoundState.Complete)]),
        }.ToImmutableArray();
        var allScores = new Dictionary<string, TaskRoundScore>
        {
            ["r1a"] = new("A", 1, 1, 100m),
            ["r1b"] = new("B", 1, 2, 100m),
            ["r2a"] = new("A", 2, 1, 300m),
            ["r2b"] = new("B", 2, 2, 999m), // annulled → contributes 0
            ["r3a"] = new("A", 3, 1, 400m),
            ["r3b"] = new("B", 3, 2, 400m),
        };

        var result = PhaseAggregator.Aggregate("C1", phase, rounds, allScores);

        result.DroppedScores.Should().BeEmpty();
        result.Aggregate.Should().Be(1300m); // 200 + 300 + 800, round 1 not dropped
    }

    [Fact]
    public void Multi_task_entry_absent_task_round_is_omitted_and_not_counted_for_results_gate()
    {
        // Round 3 has no task-round A, so task A's two cells are below ApplyWhenResultsAtLeast = 3
        // and do not drop; task B's three do.
        var phase = MakePhase(drops: [ByTaskDrop(count: 1, completedAtLeast: null, resultsAtLeast: 3)], tasksPerRound: 2);
        var rounds = new[]
        {
            MakeRound(1, [
                new TaskRoundData(1, "A", TaskRoundState.Complete),
                new TaskRoundData(2, "B", TaskRoundState.Complete)]),
            MakeRound(2, [
                new TaskRoundData(1, "A", TaskRoundState.Complete),
                new TaskRoundData(2, "B", TaskRoundState.Complete)]),
            MakeRound(3, [
                new TaskRoundData(2, "B", TaskRoundState.Complete)]),
        }.ToImmutableArray();
        var allScores = new Dictionary<string, TaskRoundScore>
        {
            ["r1a"] = new("A", 1, 1, 100m),
            ["r1b"] = new("B", 1, 2, 500m),
            ["r2a"] = new("A", 2, 1, 200m),
            ["r2b"] = new("B", 2, 2, 600m),
            ["r3b"] = new("B", 3, 2, 700m),
        };

        var result = PhaseAggregator.Aggregate("C1", phase, rounds, allScores);

        result.DroppedScores.Should().ContainSingle();
        result.DroppedScores[0].TaskCode.Should().Be("B");
        result.DroppedScores[0].RoundOrdinal.Should().Be(1);
        result.Aggregate.Should().Be(1600m); // A: 300. B: 600 + 700.
    }

    // ------------------------------------------------------ helper data

    private static readonly decimal[] FiveAscendingScores = [100m, 200m, 300m, 400m, 500m];
    private static readonly decimal[] ThreeAscendingScores = [100m, 200m, 300m];
    private static readonly decimal[] TaskTieScores = [100m, 300m, 500m, 0m, 0m];
    private static readonly decimal[] RoundTieScores = [100m, 200m, 0m, 0m];

    // ------------------------------------------------------ helpers

    private static PhaseDefinition MakePhase(ImmutableArray<DropPolicy> drops, int tasksPerRound = 1) => new()
    {
        Ordinal = 1,
        Type = PhaseType.Preliminary,
        Rounds = new RoundComposition
        {
            Kind = CompositionKind.ChooseFromCatalogue,
            TasksPerRound = tasksPerRound,
        },
        Validity = new ValidityRule { MinRounds = 1 },
        Drops = drops,
        Tasks = [],
    };

    private static DropPolicy ByRoundDrop(int count, int? completedAtLeast,
        DropTieBreak tieBreak = DropTieBreak.Latest) => new()
        {
            Dimension = DropDimension.ByRound,
            DropCount = count,
            ApplyWhenRoundsCompletedAtLeast = completedAtLeast,
            TieBreak = tieBreak,
        };

    private static DropPolicy ByTaskDrop(int count, int? completedAtLeast, int? resultsAtLeast,
        DropTieBreak tieBreak = DropTieBreak.Latest) => new()
        {
            Dimension = DropDimension.ByTask,
            DropCount = count,
            ApplyWhenRoundsCompletedAtLeast = completedAtLeast,
            ApplyWhenResultsAtLeast = resultsAtLeast,
            TieBreak = tieBreak,
        };

    private static ImmutableArray<RoundData> MakeRounds(int count, string taskCode)
    {
        return [.. Enumerable.Range(1, count).Select(i =>
            MakeRound(i, [new TaskRoundData(1, taskCode, TaskRoundState.Complete)])
        )];
    }

    private static RoundData MakeRound(int ordinal, ImmutableArray<TaskRoundData> taskRounds) => new(ordinal, taskRounds);

    private static Dictionary<string, TaskRoundScore> MakeScores(
        ImmutableArray<RoundData> rounds, decimal[] scores)
    {
        var dict = new Dictionary<string, TaskRoundScore>();
        foreach (var (round, score) in rounds.Zip(scores))
        {
            var r = round.TaskRounds[0];
            dict[$"r{round.RoundOrdinal}"] = new TaskRoundScore(r.TaskCode, round.RoundOrdinal, r.TaskOrdinal, score);
        }
        return dict;
    }
}
