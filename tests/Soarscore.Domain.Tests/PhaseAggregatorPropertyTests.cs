using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Properties of PhaseAggregator's drop-worst logic. These drop policies have no
/// gates; the gate is covered by Drop_policy_with_unmet_gate_is_skipped.</summary>
public class PhaseAggregatorPropertyTests
{
    private static readonly Gen<decimal> ScoreValue =
        Gen.Int[-10_000, 10_000].Select(i => i / 100m);

    // -------------------------------------------------------------- ByRound

    [Fact]
    public void ByRound_drop_partitions_conserves_and_drops_the_worst()
    {
        (from roundCount in Gen.Int[2, 6]
         from dropCount in Gen.Int[1, roundCount - 1]
         from scores in ScoreValue.Array[roundCount]
         select (roundCount, dropCount, scores))
        .Sample(t =>
        {
            var rounds = Enumerable.Range(1, t.roundCount)
                .Select(r => new RoundData(r,
                    [new TaskRoundData(1, "A", TaskRoundState.Complete)]))
                .ToImmutableArray();

            var allScores = Enumerable.Range(1, t.roundCount)
                .Select(r => new TaskRoundScore("A", r, 1, t.scores[r - 1]))
                .ToDictionary(s => $"R{s.RoundOrdinal}", s => s);

            var phase = MakePhase(new DropPolicy
            {
                Dimension = DropDimension.ByRound,
                DropCount = t.dropCount,
            });

            var result = PhaseAggregator.Aggregate("Comp", phase, rounds, allScores);

            if (!TryPartition(result.AllScores, result.DroppedScores, out var kept))
                return false;

            if (kept.Sum(s => s.Score) != result.Aggregate)
                return false;

            var droppedScores = result.DroppedScores.Select(s => s.Score).ToList();
            var keptScores = kept.Select(s => s.Score).ToList();

            return droppedScores.Count == 0 || keptScores.Count == 0
                || droppedScores.Max() <= keptScores.Min();
        });
    }

    // --------------------------------------------------------------- ByTask

    [Fact]
    public void ByTask_drop_partitions_conserves_and_drops_the_worst_per_task_code()
    {
        var taskCodes = new[] { "A", "B" };

        (from roundsPerTask in Gen.Int[2, 6]
         from dropCount in Gen.Int[1, roundsPerTask - 1]
         from scoresA in ScoreValue.Array[roundsPerTask]
         from scoresB in ScoreValue.Array[roundsPerTask]
         select (roundsPerTask, dropCount, scoresA, scoresB))
        .Sample(t =>
        {
            var rounds = Enumerable.Range(1, t.roundsPerTask)
                .Select(r => new RoundData(r, [new TaskRoundData(1, "A", TaskRoundState.Complete), new TaskRoundData(2, "B", TaskRoundState.Complete)]))
                .ToImmutableArray();

            var allScores = new Dictionary<string, TaskRoundScore>();
            foreach (var r in Enumerable.Range(1, t.roundsPerTask - 1 + 1))
            {
                allScores[$"A{r}"] = new TaskRoundScore("A", r, 1, t.scoresA[r - 1]);
                allScores[$"B{r}"] = new TaskRoundScore("B", r, 2, t.scoresB[r - 1]);
            }

            var phase = MakePhase(new DropPolicy
            {
                Dimension = DropDimension.ByTask,
                DropCount = t.dropCount,
            });

            var result = PhaseAggregator.Aggregate("Comp", phase, rounds, allScores);

            if (!TryPartition(result.AllScores, result.DroppedScores, out var kept))
                return false;

            if (kept.Sum(s => s.Score) != result.Aggregate)
                return false;

            foreach (var code in taskCodes)
            {
                var droppedForTask = result.DroppedScores.Where(s => s.TaskCode == code).Select(s => s.Score).ToList();
                var keptForTask = kept.Where(s => s.TaskCode == code).Select(s => s.Score).ToList();

                if (droppedForTask.Count > 0 && keptForTask.Count > 0
                    && droppedForTask.Max() > keptForTask.Min())
                {
                    return false;
                }
            }

            return true;
        });
    }

    // ---------------------------------------------------- bounds

    /// <summary>The aggregate lies between the best (n - dropCount) sum and the full sum, for non-negative
    /// scores only: dropping a negative worst score can legitimately raise the total.</summary>
    private static readonly Gen<decimal> NonNegativeScoreValue = Gen.Int[0, 10_000].Select(i => i / 100m);

    [Fact]
    public void Aggregate_never_exceeds_the_full_sum_and_never_falls_below_the_best_n_minus_drops_ByRound()
    {
        (from roundCount in Gen.Int[2, 6]
         from dropCount in Gen.Int[1, roundCount - 1]
         from scores in NonNegativeScoreValue.Array[roundCount]
         select (roundCount, dropCount, scores))
        .Sample(t =>
        {
            var rounds = Enumerable.Range(1, t.roundCount)
                .Select(r => new RoundData(r,
                    [new TaskRoundData(1, "A", TaskRoundState.Complete)]))
                .ToImmutableArray();

            var allScores = Enumerable.Range(1, t.roundCount)
                .Select(r => new TaskRoundScore("A", r, 1, t.scores[r - 1]))
                .ToDictionary(s => $"R{s.RoundOrdinal}", s => s);

            var phase = MakePhase(new DropPolicy
            {
                Dimension = DropDimension.ByRound,
                DropCount = t.dropCount,
            });

            var result = PhaseAggregator.Aggregate("Comp", phase, rounds, allScores);

            var fullSum = t.scores.Sum();
            var bestNMinusDrops = t.scores.OrderDescending().Take(t.roundCount - t.dropCount).Sum();

            result.Aggregate.Should().BeLessThanOrEqualTo(fullSum);
            result.Aggregate.Should().BeGreaterThanOrEqualTo(bestNMinusDrops);
        });
    }

    [Fact]
    public void Aggregate_never_exceeds_the_full_sum_and_never_falls_below_the_best_n_minus_drops_ByTask()
    {
        (from roundsPerTask in Gen.Int[2, 6]
         from dropCount in Gen.Int[1, roundsPerTask - 1]
         from scoresA in NonNegativeScoreValue.Array[roundsPerTask]
         from scoresB in NonNegativeScoreValue.Array[roundsPerTask]
         select (roundsPerTask, dropCount, scoresA, scoresB))
        .Sample(t =>
        {
            var rounds = Enumerable.Range(1, t.roundsPerTask)
                .Select(r => new RoundData(r, [new TaskRoundData(1, "A", TaskRoundState.Complete), new TaskRoundData(2, "B", TaskRoundState.Complete)]))
                .ToImmutableArray();

            var allScores = new Dictionary<string, TaskRoundScore>();
            foreach (var r in Enumerable.Range(1, t.roundsPerTask - 1 + 1))
            {
                allScores[$"A{r}"] = new TaskRoundScore("A", r, 1, t.scoresA[r - 1]);
                allScores[$"B{r}"] = new TaskRoundScore("B", r, 2, t.scoresB[r - 1]);
            }

            var phase = MakePhase(new DropPolicy
            {
                Dimension = DropDimension.ByTask,
                DropCount = t.dropCount,
            });

            var result = PhaseAggregator.Aggregate("Comp", phase, rounds, allScores);

            var fullSum = t.scoresA.Sum() + t.scoresB.Sum();
            var bestNMinusDrops =
                t.scoresA.OrderDescending().Take(t.roundsPerTask - t.dropCount).Sum()
                + t.scoresB.OrderDescending().Take(t.roundsPerTask - t.dropCount).Sum();

            result.Aggregate.Should().BeLessThanOrEqualTo(fullSum);
            result.Aggregate.Should().BeGreaterThanOrEqualTo(bestNMinusDrops);
        });
    }

    // ------------------------------------------------ arbitrary bounds
    // The same bounds over 2-20 rounds and 1-5 tasks per round, with non-negative scores.

    [Fact]
    public void PhaseAggregator_drop_worst_conservation_bounds_hold_for_arbitrary_round_counts()
    {
        (from roundCount in Gen.Int[2, 20]
         from dropCount in Gen.Int[1, roundCount - 1]
         from scores in NonNegativeScoreValue.Array[roundCount]
         select (roundCount, dropCount, scores))
        .Sample(t =>
        {
            var rounds = Enumerable.Range(1, t.roundCount)
                .Select(r => new RoundData(r,
                    [new TaskRoundData(1, "A", TaskRoundState.Complete)]))
                .ToImmutableArray();

            var allScores = Enumerable.Range(1, t.roundCount)
                .Select(r => new TaskRoundScore("A", r, 1, t.scores[r - 1]))
                .ToDictionary(s => $"R{s.RoundOrdinal}", s => s);

            var phase = MakePhase(new DropPolicy
            {
                Dimension = DropDimension.ByRound,
                DropCount = t.dropCount,
            });

            var result = PhaseAggregator.Aggregate("Comp", phase, rounds, allScores);

            var fullSum = t.scores.Sum();
            var bestNMinusDrops = t.scores.OrderDescending().Take(t.roundCount - t.dropCount).Sum();

            result.Aggregate.Should().BeLessThanOrEqualTo(fullSum);
            result.Aggregate.Should().BeGreaterThanOrEqualTo(bestNMinusDrops);
        });
    }

    [Fact]
    public void PhaseAggregator_drop_worst_conservation_bounds_hold_for_arbitrary_tasks_per_round()
    {
        (from roundsPerTask in Gen.Int[2, 20]
         from taskCount in Gen.Int[1, 5]
         from dropCount in Gen.Int[1, roundsPerTask - 1]
         from scores in NonNegativeScoreValue.Array[roundsPerTask * taskCount]
         select (roundsPerTask, taskCount, dropCount, scores))
        .Sample(t =>
        {
            // Task codes A..E, drawn in the phase's declared order; task round
            // ordinals 1..taskCount, one per task per round.
            var taskCodes = Enumerable.Range(0, t.taskCount)
                .Select(i => ((char)('A' + i)).ToString())
                .ToArray();

            var rounds = Enumerable.Range(1, t.roundsPerTask)
                .Select(r => new RoundData(r,
                    [.. taskCodes.Select((code, i) => new TaskRoundData(i + 1, code, TaskRoundState.Complete))]))
                .ToImmutableArray();

            var allScores = new Dictionary<string, TaskRoundScore>();
            foreach (var (code, taskIndex) in taskCodes.Select((code, i) => (code, i)))
            {
                foreach (var r in Enumerable.Range(1, t.roundsPerTask - 1 + 1))
                {
                    allScores[$"{code}{r}"] = new TaskRoundScore(
                        code, r, taskIndex + 1,
                        t.scores[taskIndex * t.roundsPerTask + r - 1]);
                }
            }

            var phase = MakePhase(new DropPolicy
            {
                Dimension = DropDimension.ByTask,
                DropCount = t.dropCount,
            });

            var result = PhaseAggregator.Aggregate("Comp", phase, rounds, allScores);

            var fullSum = t.scores.Sum();
            var bestNMinusDrops = taskCodes.Sum(code =>
                result.AllScores.Where(s => s.TaskCode == code)
                    .Select(s => s.Score)
                    .OrderDescending()
                    .Take(t.roundsPerTask - t.dropCount)
                    .Sum());

            result.Aggregate.Should().BeLessThanOrEqualTo(fullSum);
            result.Aggregate.Should().BeGreaterThanOrEqualTo(bestNMinusDrops);
        });
    }

    // ----------------------------------------------------------------- gate

    [Fact]
    public void Drop_policy_with_unmet_rounds_gate_is_skipped()
    {
        (from roundCount in Gen.Int[2, 6]
         from dropCount in Gen.Int[1, roundCount - 1]
         from scores in ScoreValue.Array[roundCount]
         from requiredRounds in Gen.Int[roundCount + 1, roundCount + 10]
         select (roundCount, dropCount, scores, requiredRounds))
        .Sample(t =>
        {
            var rounds = Enumerable.Range(1, t.roundCount)
                .Select(r => new RoundData(r,
                    [new TaskRoundData(1, "A", TaskRoundState.Complete)]))
                .ToImmutableArray();

            var allScores = Enumerable.Range(1, t.roundCount)
                .Select(r => new TaskRoundScore("A", r, 1, t.scores[r - 1]))
                .ToDictionary(s => $"R{s.RoundOrdinal}", s => s);

            var phase = MakePhase(new DropPolicy
            {
                Dimension = DropDimension.ByRound,
                DropCount = t.dropCount,
                ApplyWhenRoundsCompletedAtLeast = t.requiredRounds,
            });

            var result = PhaseAggregator.Aggregate("Comp", phase, rounds, allScores);

            // requiredRounds > roundCount (all rounds complete) → gate never
            // holds → the policy is skipped entirely, nothing dropped.
            return result.DroppedScores.IsEmpty && result.Aggregate == t.scores.Sum();
        });
    }

    // ------------------------------------------------------------- helpers

    /// <summary>
    /// True if every dropped score is present in all (as a multiset), with
    /// the remaining ("kept") scores returned.
    /// </summary>
    private static bool TryPartition(
        ImmutableArray<TaskRoundScore> all,
        ImmutableArray<TaskRoundScore> dropped,
        out List<TaskRoundScore> kept)
    {
        kept = [.. all];
        foreach (var d in dropped)
        {
            if (!kept.Remove(d))
                return false;
        }
        return true;
    }

    private static PhaseDefinition MakePhase(DropPolicy policy) => new()
    {
        Ordinal = 1,
        Type = PhaseType.Preliminary,
        Validity = new ValidityRule { MinRounds = 1 },
        Drops = [policy],
        Tasks = [],
    };
}
