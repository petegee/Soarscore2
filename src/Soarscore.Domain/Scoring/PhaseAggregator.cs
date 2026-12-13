// Aggregates task-round results into round then phase scores. Drop policies apply in listed order,
// and the first matching one wins.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

/// <summary>
/// Round-level data passed by the orchestrator.
/// </summary>
public sealed record RoundData(
    int RoundOrdinal,
    ImmutableArray<TaskRoundData> TaskRounds
);

/// <summary>
/// One task-round within a round.
/// </summary>
public sealed record TaskRoundData(
    int TaskOrdinal,
    string TaskCode,
    TaskRoundState State
);

public enum TaskRoundState { Complete, Annulled }

/// <summary>
/// Aggregates task-round scores into phase scores, applying drop policies.
/// </summary>
public static class PhaseAggregator
{
    /// <summary>
    /// Aggregate one competitor's task-round results across a phase, applying drops.
    /// </summary>
    public static PhaseScores Aggregate(
        string competitorRef,
        PhaseDefinition phase,
        ImmutableArray<RoundData> rounds,
        IReadOnlyDictionary<string, TaskRoundScore> allScores)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(allScores);

        // 1. Build ordered list of task-round scores, matching by round/task-ordinal.
        var scores = new List<TaskRoundScore>();

        foreach (var round in rounds)
        {
            foreach (var taskRound in round.TaskRounds)
            {
                // Build a lookup key. We'll match by iterating allScores for ones
                // belonging to this competitor + round + task.
                var matching = allScores.Values
                    .FirstOrDefault(s => s.RoundOrdinal == round.RoundOrdinal
                                      && s.TaskOrdinal == taskRound.TaskOrdinal
                                      && s.TaskCode == taskRound.TaskCode);

                if (matching is not null)
                {
                    var contribution = taskRound.State == TaskRoundState.Annulled
                        ? 0m
                        : matching.Score;

                    scores.Add(matching with { Score = contribution });
                }
                else
                {
                    // No score recorded — treat as 0.
                    scores.Add(new TaskRoundScore(
                        taskRound.TaskCode,
                        round.RoundOrdinal,
                        taskRound.TaskOrdinal,
                        Score: 0m
                    ));
                }
            }
        }

        // A round is complete only when every declared task-round is (F3B.2.8 "complete rounds"). The
        // declared count matters because task-rounds without an entry are absent from RoundData.
        var declaredTaskRounds = Math.Max(1, phase.Rounds.TasksPerRound);
        var completedRounds = rounds.Count(r =>
            r.TaskRounds.Length == declaredTaskRounds
            && r.TaskRounds.All(tr => tr.State == TaskRoundState.Complete));

        // 3. Apply drops — first matching policy wins.
        var allScoresSnap = scores.ToImmutableArray();
        var droppedScores = ImmutableArray<TaskRoundScore>.Empty;
        decimal aggregate;

        if (phase.Drops.IsDefaultOrEmpty)
        {
            aggregate = scores.Sum(s => s.Score);
        }
        else
        {
            (aggregate, droppedScores) = ApplyDrops(
                scores, phase.Drops, completedRounds);
        }

        return new PhaseScores(
            CompetitorRef: competitorRef,
            Aggregate: aggregate,
            AllScores: allScoresSnap,
            DroppedScores: droppedScores
        );
    }

    // --------------------------------------------------------- private

    private static (decimal aggregate, ImmutableArray<TaskRoundScore> dropped)
        ApplyDrops(
            List<TaskRoundScore> scores,
            ImmutableArray<DropPolicy> drops,
            int completedRounds)
    {
        // Evaluate drops in order. First policy whose gates all hold wins.
        foreach (var policy in drops)
        {
            // Check rounds gate
            var roundsOk = !policy.ApplyWhenRoundsCompletedAtLeast.HasValue
                         || completedRounds >= policy.ApplyWhenRoundsCompletedAtLeast.Value;

            if (!roundsOk)
                continue;

            // Check results gate
            if (policy.Dimension == DropDimension.ByRound)
            {
                // For ByRound: score each round, count how many have results.
                var resultsCount = scores
                    .GroupBy(s => s.RoundOrdinal)
                    .Count(g => g.Sum(s => s.Score) != 0 || g.Any());  // rounds with any score

                var resultsOk = !policy.ApplyWhenResultsAtLeast.HasValue
                              || resultsCount >= policy.ApplyWhenResultsAtLeast.Value;

                if (!resultsOk)
                    continue;

                // Both gates hold → apply ByRound drop.
                return ApplyByRoundDrop(scores, policy.DropCount, policy.TieBreak);
            }
            else // ByTask
            {
                // The results gate is checked per task code, because the drop applies per task code.
                if (policy.ApplyWhenResultsAtLeast.HasValue)
                {
                    return ApplyByTaskDrop(scores, policy.DropCount,
                        policy.ApplyWhenResultsAtLeast.Value, policy.TieBreak);
                }
                else
                {
                    return ApplyByTaskDrop(scores, policy.DropCount,
                        minResults: 0, policy.TieBreak);
                }
            }
        }

        // No policy matched — no drops.
        var total = scores.Sum(s => s.Score);
        return (total, ImmutableArray<TaskRoundScore>.Empty);
    }

    private static (decimal aggregate, ImmutableArray<TaskRoundScore> dropped)
        ApplyByRoundDrop(List<TaskRoundScore> scores, int dropCount, DropTieBreak tieBreak)
    {
        // Drop the lowest N round totals; equal totals break per the policy's tie-break.
        var roundTotals = scores
            .GroupBy(s => s.RoundOrdinal)
            .Where(g => !g.Any(s => s.Undroppable))
            .Select(g => (Round: g.Key, Total: g.Sum(s => s.Score)))
            .OrderBy(x => x.Total)
            .ThenBy(x => tieBreak == DropTieBreak.Latest ? -x.Round : x.Round)
            .ToList();

        var droppedRounds = roundTotals.Take(dropCount)
            .Select(x => x.Round)
            .ToHashSet();

        var dropped = scores
            .Where(s => droppedRounds.Contains(s.RoundOrdinal))
            .ToImmutableArray();

        var remaining = scores
            .Where(s => !droppedRounds.Contains(s.RoundOrdinal))
            .Sum(s => s.Score);

        return (remaining, dropped);
    }

    private static (decimal aggregate, ImmutableArray<TaskRoundScore> dropped)
        ApplyByTaskDrop(
            List<TaskRoundScore> scores,
            int dropCount,
            int minResults,
            DropTieBreak tieBreak)
    {
        // Group scores by task code.
        var byTask = scores.GroupBy(s => s.TaskCode).ToList();

        var droppedList = ImmutableArray.CreateBuilder<TaskRoundScore>();
        var remaining = 0m;

        foreach (var group in byTask)
        {
            // Value ascending, then latest round first for Latest, as GliderScore does.
            var taskScores = group
                .OrderBy(s => s.Score)
                .ThenBy(s => tieBreak == DropTieBreak.Latest ? -s.RoundOrdinal : s.RoundOrdinal)
                .ToList();

            // Only drop if this task code meets the results gate.
            if (taskScores.Count >= minResults)
            {
                var toDrop = taskScores.Where(s => !s.Undroppable).Take(dropCount).ToList();
                droppedList.AddRange(toDrop);

                remaining += taskScores.Except(toDrop).Sum(s => s.Score);
            }
            else
            {
                // Gate fails — no drop for this task code.
                remaining += taskScores.Sum(s => s.Score);
            }
        }

        return (remaining, droppedList.ToImmutable());
    }
}
