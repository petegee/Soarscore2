using System.Collections.Immutable;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

public static partial class NormalisationEngine
{
    // Raw scores pass through unchanged: no terms are evaluated, so every row
    // carries an empty per-flight carrier, and the pre-normalisation values are
    // the same numbers as the final results.
    private static GroupResult PassThrough(
        ImmutableDictionary<string, TaskResult> taskResults, int validCount, bool isAnnulled)
    {
        var passThrough = taskResults.ToImmutableDictionary(
            kv => kv.Key,
            kv => kv.Value);

        var preScores = taskResults.ToImmutableDictionary(
            kv => kv.Key,
            kv => kv.Value.RawScore);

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

    // The winner is the valid entry with the best raw score in the direction the
    // task normalises; with no valid entry there is no winner and no score is
    // scaled.
    private static (string? WinnerRef, decimal WinnerRaw) FindWinner(
        List<KeyValuePair<string, TaskResult>> validEntries, NormalisationDirection direction)
    {
        if (validEntries.Count == 0)
        {
            return (null, 0m);
        }

        var best = direction == NormalisationDirection.HigherIsBetter
            ? validEntries.MaxBy(kv => kv.Value.RawScore)
            : validEntries.MinBy(kv => kv.Value.RawScore);
        return (best!.Key, best.Value.RawScore);
    }

    // Normalise one entry's raw score, add its ScoreNormalised terms, and store
    // the row's normalised score and per-flight term contributions.
    private static void NormaliseEntry(
        string competitorRef,
        TaskResult taskResult,
        Normalisation norm,
        decimal winnerRaw,
        ResolvedTask task,
        ImmutableArray<DeclaredInstrument> declaredInstruments,
        ImmutableDictionary<string, TaskResult>.Builder resultBuilder,
        ImmutableDictionary<string, ImmutableArray<ImmutableArray<TermContribution>>>.Builder normalisedTermBuilder)
    {
        if (taskResult.State != TaskResultState.Valid || winnerRaw == 0m)
        {
            // NoResult or no valid winner → score 0.
            resultBuilder[competitorRef] = taskResult with { RawScore = 0m };
            normalisedTermBuilder[competitorRef] = [];
            return;
        }

        var raw = taskResult.RawScore;

        // A LowerIsBetter raw score of exactly zero has no finite normalised
        // value — the division below is undefined. Not reachable today for a
        // non-negative metric (a zero would already be the smallest value and so
        // win, tripping the winnerRaw == 0m branch first); kept as a backstop for
        // any future LowerIsBetter metric whose raw score can go negative, where
        // a real (negative) winner could coexist with a competitor at exactly
        // zero.
        if (norm.Direction == NormalisationDirection.LowerIsBetter && raw == 0m)
        {
            resultBuilder[competitorRef] = taskResult with { RawScore = 0m };
            normalisedTermBuilder[competitorRef] = [];
            return;
        }

        var normalised = norm.Direction == NormalisationDirection.HigherIsBetter
            ? norm.WinnerScore * raw / winnerRaw
            : norm.WinnerScore * winnerRaw / raw;

        // 6. Round normalised if set.
        if (norm.Round is not null)
        {
            normalised = RoundingSupport.ApplyRounding(normalised, norm.Round);
        }

        // 7. Add normalised terms (evaluated per selected flight).
        var (perFlightTerms, updatedScore) = EvaluateNormalisedTerms(
            taskResult, task, normalised, declaredInstruments);
        normalised = updatedScore;
        normalisedTermBuilder[competitorRef] = perFlightTerms;

        // 8. Round again after adding normalised terms (if Round is set).
        if (norm.Round is not null)
        {
            normalised = RoundingSupport.ApplyRounding(normalised, norm.Round);
        }

        // 9. Lower clamp — F5J 5.5.11.12 f: where the score is negative, a zero
        // score is recorded. `<=` so a rounded decimal -0.0 cannot escape.
        if (normalised <= 0m)
        {
            normalised = 0m;
        }

        resultBuilder[competitorRef] = taskResult with { RawScore = normalised };
    }

    // Evaluate the task's ScoreNormalised terms per selected flight, adding their
    // points to the running normalised score and returning the per-flight
    // contributions alongside it.
    private static (ImmutableArray<ImmutableArray<TermContribution>> Terms, decimal Score) EvaluateNormalisedTerms(
        TaskResult taskResult,
        ResolvedTask task,
        decimal normalised,
        ImmutableArray<DeclaredInstrument> declaredInstruments)
    {
        if (task.ScoreNormalised.IsDefaultOrEmpty || taskResult.Selection is null)
        {
            return ([], normalised);
        }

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

        return (flights.MoveToImmutable(), normalised);
    }
}
