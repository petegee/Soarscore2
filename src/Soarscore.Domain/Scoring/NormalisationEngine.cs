// NormalisationEngine.
//
// Normalises task results within a group, applies post-normalisation score
// terms (ScoreNormalised), rounds, floors the result at zero, and checks
// minValidResults for group annulment. If the task has no Normalisation, raw
// scores pass through unchanged. Each row's incoming raw score is captured
// into GroupResult.PreNormalisationScores before the overwrite, and the
// per-flight ScoreNormalised contributions are carried into
// GroupResult.NormalisedTermScores.

using System.Collections.Immutable;
using Soarscore.Domain.Competitions;

namespace Soarscore.Domain.Scoring;

/// <summary>
/// Normalises a group's task results.
/// </summary>
public static partial class NormalisationEngine
{
    /// <summary>
    /// Normalise a group's task results. If the task has no Normalisation,
    /// raw scores pass through unchanged. NoResult entries are excluded
    /// from winner finding. Populates <see cref="GroupResult.PreNormalisationScores"/>
    /// with each row's incoming raw score and
    /// <see cref="GroupResult.NormalisedTermScores"/> with the per-flight
    /// ScoreNormalised contributions the engine folded in.
    /// </summary>
    /// <param name="groupRef">Which group (informational — not used in computation).</param>
    /// <param name="taskResults">CompetitorRef → TaskResult.</param>
    /// <param name="task">The resolved task definition.</param>
    /// <param name="declaredInstruments">
    /// The competition's declared set (tape-points-landing-seeds.md WI-3) for
    /// ScoreNormalised terms (WI-4): NZ-M ALES lands its landing bonus AFTER
    /// normalising, so the post-normalisation stage composes a reading through
    /// the same evaluation the raw stage used — same function, same refusal,
    /// no second implementation. Default (empty) is the competition that
    /// declared nothing.
    /// </param>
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

        // Capture each row's incoming raw score from the incoming taskResults —
        // never from post-modification copies — so every overwrite below leaves
        // the original value in the map.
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
    /// The declared unit per metric, for WI-1's unit-match check wherever a
    /// post-normalisation term is re-evaluated (tape-points-landing-seeds.md WI-4).
    /// </summary>
    private static Dictionary<string, string?> UnitsOf(ResolvedTask task)
    {
        var units = new Dictionary<string, string?>(task.Metrics.Length, StringComparer.Ordinal);
        foreach (var metric in task.Metrics)
            units[metric.Name] = metric.Unit;
        return units;
    }

}
