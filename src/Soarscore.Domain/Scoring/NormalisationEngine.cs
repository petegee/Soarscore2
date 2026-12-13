// Normalises results within a group, applies post-normalisation terms, rounds, floors at zero and
// annuls a group below minValidResults. With no Normalisation, raw scores pass through.

using System.Collections.Immutable;
using Soarscore.Domain.Competitions;

namespace Soarscore.Domain.Scoring;

/// <summary>
/// Normalises a group's task results.
/// </summary>
public static partial class NormalisationEngine
{
    /// <summary>
    /// Normalise one group's task results; NoResult entries are excluded from winner finding.
    /// Post-normalisation terms compose readings as the raw stage does (NZ-M ALES lands its bonus after).
    /// </summary>
    public static GroupResult Normalise(
        string groupRef,
        ImmutableDictionary<string, TaskResult> taskResults,
        ResolvedTask task,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default)
    {
        ArgumentNullException.ThrowIfNull(taskResults);
        ArgumentNullException.ThrowIfNull(task);

        // 1. Count valid results.
        var validEntries = taskResults
            .Where(kv => kv.Value.State == TaskResultState.Valid)
            .ToList();

        var validCount = validEntries.Count;

        // 2. Check group annulment.
        var isAnnulled = task.Group is { MinValidResults: { } minValidResults } && validCount < minValidResults;

        // 3. No normalisation? Raw scores pass through.
        if (task.Normalise is null)
        {
            return PassThrough(taskResults, validCount, isAnnulled);
        }

        // 4. Has normalisation — compute normalised scores.
        var norm = task.Normalise;
        var (winnerRef, winnerRaw) = FindWinner(validEntries, norm.Direction);

        // Taken from the incoming results, so the overwrites below leave the original raw scores intact.
        var preNormalisationScores = taskResults.ToImmutableDictionary(
            kv => kv.Key,
            kv => kv.Value.RawScore);

        // 5. Compute normalised scores and add ScoreNormalised terms.
        var resultBuilder = ImmutableDictionary.CreateBuilder<string, TaskResult>();
        var normalisedTermBuilder =
            ImmutableDictionary.CreateBuilder<string, ImmutableArray<ImmutableArray<TermContribution>>>();

        foreach (var (competitorRef, taskResult) in taskResults)
        {
            NormaliseEntry(
                competitorRef, taskResult, norm, winnerRaw, task, declaredInstruments,
                resultBuilder, normalisedTermBuilder);
        }

        return new GroupResult(
            Results: resultBuilder.ToImmutable(),
            WinnerRef: winnerRef,
            ValidCount: validCount,
            PreNormalisationScores: preNormalisationScores,
            NormalisedTermScores: normalisedTermBuilder.ToImmutable(),
            IsAnnulled: isAnnulled
        );
    }

    /// <summary>
    /// Declared unit per metric, for the unit-match check when a post-normalisation term composes.
    /// </summary>
    private static Dictionary<string, string?> UnitsOf(ResolvedTask task)
    {
        var units = new Dictionary<string, string?>(task.Metrics.Length, StringComparer.Ordinal);
        foreach (var metric in task.Metrics)
            units[metric.Name] = metric.Unit;
        return units;
    }

}
