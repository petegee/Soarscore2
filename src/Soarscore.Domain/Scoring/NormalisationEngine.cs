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
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

/// <summary>
/// Normalises a group's task results.
/// </summary>
public static class NormalisationEngine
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

        // 2. Check group annulment (Issue #5).
        var isAnnulled = task.Group is { MinValidResults: { } minValidResults } && validCount < minValidResults;

        // 3. No normalisation? Raw scores pass through.
        if (task.Normalise is null)
        {
            var passThrough = taskResults.ToImmutableDictionary(
                kv => kv.Key,
                kv => kv.Value);

            // Pass-through is the identity, so the pre-normalisation values
            // are the same numbers as the final results
            // (kanban/completed/pre-normalisation-score-view-field.md#WI-1).
            var preScores = taskResults.ToImmutableDictionary(
                kv => kv.Key,
                kv => kv.Value.RawScore);

            // No terms are evaluated in the pass-through branch, so every row
            // carries an empty per-flight carrier.
            var noTermScores = taskResults.ToImmutableDictionary(
                kv => kv.Key,
                _ => ImmutableArray<ImmutableArray<TermContribution>>.Empty);

            return new GroupResult(
                Results: passThrough,
                WinnerRef: null,
                ValidCount: validCount,
                PreNormalisationScores: preScores,
                NormalisedTermScores: noTermScores,
                IsAnnulled: isAnnulled
            );
        }

        // 4. Has normalisation — compute normalised scores.
        var norm = task.Normalise;

        // Find winner among valid entries.
        string? winnerRef = null;
        var winnerRaw = 0m;

        if (validEntries.Count > 0)
        {
            if (norm.Direction == NormalisationDirection.HigherIsBetter)
            {
                var best = validEntries.MaxBy(kv => kv.Value.RawScore);
                winnerRef = best.Key;
                winnerRaw = best.Value.RawScore;
            }
            else // LowerIsBetter
            {
                var best = validEntries.MinBy(kv => kv.Value.RawScore);
                winnerRef = best.Key;
                winnerRaw = best.Value.RawScore;
            }
        }

        // Capture each row's incoming raw score from the incoming
        // taskResults — never from post-modification copies — so every
        // overwrite below (zero-guard continues, LowerIsBetter backstop,
        // the normalised rewrite) leaves the original value in the map
        // (kanban/completed/pre-normalisation-score-view-field.md#WI-1).
        var preNormalisationScores = taskResults.ToImmutableDictionary(
            kv => kv.Key,
            kv => kv.Value.RawScore);

        // 5. Compute normalised scores and add ScoreNormalised terms.
        var resultBuilder = ImmutableDictionary.CreateBuilder<string, TaskResult>();
        var normalisedTermBuilder =
            ImmutableDictionary.CreateBuilder<string, ImmutableArray<ImmutableArray<TermContribution>>>();

        foreach (var (competitorRef, taskResult) in taskResults)
        {
            if (taskResult.State != TaskResultState.Valid || winnerRaw == 0m)
            {
                // NoResult or no valid winner → score 0.
                resultBuilder[competitorRef] = taskResult with { RawScore = 0m };
                normalisedTermBuilder[competitorRef] = [];
                continue;
            }

            var raw = taskResult.RawScore;

            // A LowerIsBetter raw score of exactly zero has no finite
            // normalised value — the division below is undefined, not just
            // large. Not reachable today for a non-negative metric: a zero
            // would already be the smallest value among validEntries and so
            // would already have won the MinBy above, tripping the
            // `winnerRaw == 0m` branch first (and, for courseTime, a
            // captured zero is excluded even earlier — see
            // SeedF3F.cs/SeedF3B.cs's ValidWhen). Kept as a backstop for any
            // future LowerIsBetter metric whose raw score can go negative,
            // where a real (negative) winner could coexist with another
            // competitor sitting at exactly zero.
            if (norm.Direction == NormalisationDirection.LowerIsBetter && raw == 0m)
            {
                resultBuilder[competitorRef] = taskResult with { RawScore = 0m };
                normalisedTermBuilder[competitorRef] = [];
                continue;
            }

            decimal normalised;

            if (norm.Direction == NormalisationDirection.HigherIsBetter)
            {
                normalised = norm.WinnerScore * raw / winnerRaw;
            }
            else
            {
                normalised = norm.WinnerScore * winnerRaw / raw;
            }

            // 6. Round normalised if set.
            if (norm.Round is not null)
                normalised = RoundingSupport.ApplyRounding(normalised, norm.Round);

            // 7. Add normalised terms (evaluated per selected flight).
            ImmutableArray<ImmutableArray<TermContribution>> perFlightTerms = [];
            if (!task.ScoreNormalised.IsDefaultOrEmpty
                && taskResult.Selection is not null)
            {
                var metricUnits = UnitsOf(task);
                var flights = ImmutableArray.CreateBuilder<ImmutableArray<TermContribution>>(
                    taskResult.Selection.Flights.Length);
                foreach (var flight in taskResult.Selection.Flights)
                {
                    var contributions = ImmutableArray.CreateBuilder<TermContribution>(
                        task.ScoreNormalised.Length);
                    foreach (var term in task.ScoreNormalised)
                    {
                        var contrib = FlightInterpreter.EvaluateTerm(
                            term, flight.Metrics,
                            flight.Result.Measurements.Instruments, declaredInstruments, metricUnits);
                        normalised += contrib.Points;
                        contributions.Add(contrib);
                    }
                    flights.Add(contributions.MoveToImmutable());
                }
                perFlightTerms = flights.MoveToImmutable();
            }
            normalisedTermBuilder[competitorRef] = perFlightTerms;

            // 8. Round again after adding normalised terms (if Round is set).
            if (norm.Round is not null)
                normalised = RoundingSupport.ApplyRounding(normalised, norm.Round);

            // 9. Lower clamp — F5J 5.5.11.12 f ("where the score is negative, a
            // zero score will be recorded"), implemented at the normalised grain
            // per GS's floors (Scoring_MOD.vb:310 option-1, :367 option-2 sum);
            // nz-fixture-replay-scenarios.md D2/N1,
            // kanban/completed/normalisation-lower-clamp.md D1-D3. `<=` so a
            // rounded decimal -0.0 cannot escape.
            if (normalised <= 0m)
                normalised = 0m;

            resultBuilder[competitorRef] = taskResult with { RawScore = normalised };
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
