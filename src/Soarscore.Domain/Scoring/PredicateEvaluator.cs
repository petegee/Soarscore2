// PredicateEvaluator — kanban/completed/scoring-service-plan.md WI-3 (shared).
//
// Evaluates Predicates (Comparison / AllOf / IsRecorded) against a set of
// resolved measurements. Used by FlightInterpreter (flightValidWhen, score-term
// conditionals) and FlightSelector (validWhen).

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

/// <summary>
/// Evaluates a Predicate against a dictionary of metric name → MeasuredValue.
/// Pure function — same predicate + same measurements → same result.
/// </summary>
public static class PredicateEvaluator
{
    /// <summary>
    /// Evaluate a Predicate against a set of resolved measurements.
    /// </summary>
    public static bool Evaluate(
        Predicate predicate,
        IReadOnlyDictionary<string, MeasuredValue> measurements)
    {
        ArgumentNullException.ThrowIfNull(measurements);

        return predicate switch
        {
            Comparison c => EvaluateComparison(c, measurements),
            AllOf a => a.Children.All(child => Evaluate(child, measurements)),
            // kanban/completed/add-recorded-predicate.md WI-1: presence by metric
            // name — either input form fulfils it (metric-absence-semantics.md owner
            // decision 9). The plain lookup IS the pre-insertion evaluation: adoption
            // check 24 refuses whenNotRecorded on any metric an IsRecorded references,
            // so the assumption loop in FlightMetricResolution can never insert a value
            // for one of these metrics — the dictionary here contains such a metric iff
            // the digest-resolved measurements did, including FlightSelector's
            // re-evaluation on clamped copies.
            IsRecorded r => measurements.ContainsKey(r.MetricRef),
            _ => throw new ArgumentException($"Unknown Predicate subtype: {predicate.GetType().Name}", nameof(predicate)),
        };
    }

    // --------------------------------------------------------- private

    private static bool EvaluateComparison(
        Comparison comp,
        IReadOnlyDictionary<string, MeasuredValue> measurements)
    {
        if (!measurements.TryGetValue(comp.LeftMetricRef, out var left))
        {
            throw new ArgumentException(
                $"Predicate references metric '{comp.LeftMetricRef}' which is not in the measurements dictionary.", nameof(measurements));
        }

        MeasuredValue right;
        if (comp.RightMetricRef is not null)
        {
            if (!measurements.TryGetValue(comp.RightMetricRef, out var r))
            {
                throw new ArgumentException(
                    $"Predicate references metric '{comp.RightMetricRef}' which is not in the measurements dictionary.", nameof(measurements));
            }

            right = r;
        }
        else if (comp.RightValue is not null)
        {
            right = comp.RightValue;
        }
        else
        {
            throw new ArgumentException(
                $"Comparison on metric '{comp.LeftMetricRef}' has neither RightMetricRef nor RightValue.", nameof(comp));
        }

        // Both sides must be the same kind
        if (left.Kind != right.Kind)
        {
            throw new ArgumentException(
                $"Comparison between {left.Kind} (left: '{comp.LeftMetricRef}') and {right.Kind} (right) is not supported.", nameof(measurements));
        }

        return left.Kind switch
        {
            MeasuredKind.Number => CompareNumbers(
                left.Number ?? throw new ArgumentException($"Metric '{comp.LeftMetricRef}' has no Number value.", nameof(measurements)),
                right.Number ?? throw new ArgumentException("Right side of comparison has no Number value.", nameof(measurements)),
                comp.Op),

            MeasuredKind.Flag => CompareFlags(
                left.Flag ?? throw new ArgumentException($"Metric '{comp.LeftMetricRef}' has no Flag value.", nameof(measurements)),
                right.Flag ?? throw new ArgumentException("Right side of comparison has no Flag value.", nameof(measurements)),
                comp.Op),

            _ => throw new ArgumentException($"Unknown MeasuredKind: {left.Kind}", nameof(measurements)),
        };
    }

    private static bool CompareNumbers(decimal left, decimal right, Comparator op) => op switch
    {
        Comparator.LessThan => left < right,
        Comparator.LessOrEqual => left <= right,
        Comparator.GreaterThan => left > right,
        Comparator.GreaterOrEqual => left >= right,
        Comparator.EqualTo => left == right,
        _ => throw new ArgumentException($"Unknown Comparator: {op}", nameof(op)),
    };

    private static bool CompareFlags(bool left, bool right, Comparator op)
    {
        // Only EqualTo is meaningful for flags. The adoption check prevents other
        // operators on flags from reaching production, but we guard at runtime.
        if (op != Comparator.EqualTo)
        {
            throw new ArgumentException(
                $"Comparator {op} is not supported for Flag metrics. Only EqualTo is valid for flags.", nameof(op));
        }

        return left == right;
    }
}
