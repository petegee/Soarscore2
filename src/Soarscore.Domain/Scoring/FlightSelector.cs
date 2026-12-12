// Selects flights, clamps to targets, checks validWhen, assembles the raw score, applies PerTask caps and rounds.
// AnyOrder: the largest target goes to the highest-ranked flight that scores.

using System.Collections.Immutable;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

/// <summary>
/// Selects flights from an Entry, applies target clamping, checks validWhen,
/// assembles the raw score, applies PerTask caps, and rounds.
/// </summary>
public static class FlightSelector
{
    /// <summary>
    /// Selects, scores and rounds an Entry's flights (a null entry is annulled); NoResult if validWhen fails or none exist.
    /// Interpreted flights arrive in sequence order; declaredInstruments let a clamped re-score compose as interpretation did.
    /// </summary>
    public static TaskResult SelectAndScore(
        Entry? entry,
        ResolvedTask task,
        ImmutableArray<InterpretedFlight> interpretedFlights,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default)
    {
        ArgumentNullException.ThrowIfNull(task);

        // 0. Annulled → no result, regardless of what was captured.
        if (entry?.Annulment is not null)
            return new TaskResult(TaskResultState.NoResult, null, 0m);

        // 1. No flights → NoResult.
        if (interpretedFlights.IsDefaultOrEmpty)
            return new TaskResult(TaskResultState.NoResult, null, 0m);

        // 1b. Pending flights are not selectable: selection, validWhen, targets and caps use complete flights only.
        //     With none complete, NoResult carries the diagnostics so reporting can tell "awaiting capture" from no result.
        var pending = interpretedFlights
            .Where(f => f.Result.State == FlightResultState.Pending)
            .ToImmutableArray();

        var awaiting = pending
            .Select(f => f.Result.Awaited)
            .OfType<PendingFlightDiagnostic>()
            .ToImmutableArray();

        var complete = pending.IsEmpty
            ? interpretedFlights
            : [.. interpretedFlights.Where(f => f.Result.State != FlightResultState.Pending)];

        if (complete.IsDefaultOrEmpty)
            return new TaskResult(TaskResultState.NoResult, null, 0m, AwaitingCapture: awaiting);

        // 2. Select flights based on FlightSelection kind.
        var selected = SelectFlights(complete, task);

        // A ladder over complete flights that never reached its start target is a Valid zero
        // (aggregate penalties still apply); every other kind with nothing selected has no result.
        if (selected.IsEmpty && task.Flights is not LadderFlights)
            return new TaskResult(TaskResultState.NoResult, null, 0m, AwaitingCapture: awaiting);

        // 3. If targets are assigned, clamp and re-score (before validWhen check).
        var withTargets = ApplyTargets(selected, task.Flights, task.Score, task.FlightValidWhen, declaredInstruments, UnitsOf(task));

        // 4. Evaluate validWhen against countable flights: a flight zeroed by flightValidWhen stays selected
        //    but is skipped by the task gate, which passes vacuously if all are zeroed. F3B-C/F3F set no flight gate.
        if (task.ValidWhen is not null)
        {
            var allPass = true;
            foreach (var flight in withTargets)
            {
                if (IsZeroedByFlightGate(task.FlightValidWhen, flight))
                    continue;

                if (!PredicateEvaluator.Evaluate(task.ValidWhen,
                        flight.Metrics))
                {
                    allPass = false;
                    break;
                }
            }

            if (!allPass)
                return new TaskResult(TaskResultState.NoResult, null, 0m);
        }

        // 5. Assemble raw score: sum selected flight scores.
        var rawScore = withTargets.Sum(f => f.Score);

        // 6. Apply CapScope.PerTask caps (Issue #1).
        rawScore = ApplyPerTaskCaps(rawScore, withTargets, task.Score);

        // 7. Apply raw rounding if set.
        if (task.RawScore is not null)
            rawScore = RoundingSupport.ApplyRounding(rawScore, task.RawScore);

        // 8. Return — the awaited-capture diagnostics ride along so read
        //    models surface pending flights without re-deriving them.
        var targetAssignments = BuildTargetAssignments();
        return new TaskResult(
            State: TaskResultState.Valid,
            Selection: new SelectedFlights(withTargets, targetAssignments),
            RawScore: rawScore,
            AwaitingCapture: awaiting
        );
    }

    // ---------------------------------------------------- flight selection

    private static ImmutableArray<InterpretedFlight> SelectFlights(
        ImmutableArray<InterpretedFlight> flights,
        ResolvedTask task)
    {
        var selection = task.Flights;
        return selection switch
        {
            LastFlight => SelectLast(flights),
            SingleFlight => SelectSingle(flights),
            AllFlights => flights,
            LastNFlights ln => SelectLastN(flights, ln.Count),
            BestNFlights bn => SelectBestN(flights, bn),
            ExactlyNInOrder en => SelectExactlyN(flights, en),
            LadderFlights lf => SelectLadder(flights, lf, task),
            _ => throw new ArgumentException($"Unknown FlightSelection subtype: {selection.GetType().Name}", nameof(task)),
        };
    }

    private static ImmutableArray<InterpretedFlight> SelectLast(
        ImmutableArray<InterpretedFlight> flights)
    {
        // The flight with the highest sequence number is last.
        // We assume flights are ordered by sequence.
        return [flights[^1]];
    }

    private static ImmutableArray<InterpretedFlight> SelectSingle(
        ImmutableArray<InterpretedFlight> flights)
    {
        // Capture limits launches to one, so well-formed data selects that flight either way;
        // a surplus legacy flight keeps the last, exactly as LastFlight would.
        return [flights[^1]];
    }

    private static ImmutableArray<InterpretedFlight> SelectLastN(
        ImmutableArray<InterpretedFlight> flights, int count)
    {
        var take = Math.Min(count, flights.Length);
        return [.. flights.Skip(flights.Length - take).Take(take)];
    }

    private static ImmutableArray<InterpretedFlight> SelectBestN(
        ImmutableArray<InterpretedFlight> flights, BestNFlights spec)
    {
        var take = Math.Min(spec.Count, flights.Length);

        IEnumerable<InterpretedFlight> ranked;
        if (spec.RankByMetric is not null)
        {
            ranked = flights.OrderByDescending(f =>
            {
                var m = f.Metrics;
                return m.TryGetValue(spec.RankByMetric, out var v) && v.Number.HasValue
                    ? v.Number.Value
                    : 0m;
            });
        }
        else
        {
            ranked = flights.OrderByDescending(f => f.Score);
        }

        return [.. ranked.Take(take)];
    }

    private static ImmutableArray<InterpretedFlight> SelectExactlyN(
        ImmutableArray<InterpretedFlight> flights, ExactlyNInOrder spec)
    {
        var take = Math.Min(spec.Count, flights.Length);
        return [.. flights.Take(take)];
    }

    private static ImmutableArray<InterpretedFlight> SelectLadder(
        ImmutableArray<InterpretedFlight> flights, LadderFlights spec, ResolvedTask task)
    {
        var metric = FindPrimaryMetric(task.Score);
        if (metric is null)
            return [];

        var selected = ImmutableArray.CreateBuilder<InterpretedFlight>();
        var target = spec.StartTarget;
        foreach (var flight in flights)
        {
            if (selected.Count >= spec.Count)
                break;

            if (IsZeroedByFlightGate(task.FlightValidWhen, flight))
                continue;

            if (flight.Metrics.TryGetValue(metric, out var value)
                && value.Kind == MeasuredKind.Number
                && value.Number is { } number
                && number >= target)
            {
                selected.Add(flight);
                target += spec.Step;
            }
        }

        return selected.ToImmutable();
    }

    // ---------------------------------------------------- target assignment

    private static ImmutableArray<InterpretedFlight> ApplyTargets(
        ImmutableArray<InterpretedFlight> selected,
        FlightSelection selection,
        ImmutableArray<ScoreTerm> scoreTerms,
        Predicate? flightValidWhen,
        ImmutableArray<DeclaredInstrument> declaredInstruments,
        IReadOnlyDictionary<string, string?> metricUnits)
    {
        if (selection is BestNFlights bn && bn.Targets != TargetAssignment.None && bn.TargetValues.Length > 0)
        {
            // For BestNFlights, flights are already ranked descending.
            // Target pairing depends on assignment mode.
            var targetMetric = bn.RankByMetric
                ?? FindPrimaryMetric(scoreTerms);

            if (targetMetric is null)
                return selected;  // no metric to target

            return
            [
                .. selected.Zip(
                    bn.Targets == TargetAssignment.AnyOrder ? AnyOrderTargets(selected, bn) : bn.TargetValues.Select(t => (decimal?)t),
                    (flight, target) => target is { } value
                        ? ClampAndRecompute(flight, targetMetric, value, scoreTerms, flightValidWhen, declaredInstruments, metricUnits)
                        : flight),
            ];
        }

        if (selection is ExactlyNInOrder en && en.TargetValues.Length > 0)
        {
            var targetMetric = FindPrimaryMetric(scoreTerms);
            if (targetMetric is null)
                return selected;

            return
            [
                .. selected.Take(en.TargetValues.Length).Select((flight, i) =>
                    ClampAndRecompute(flight, targetMetric, en.TargetValues[i], scoreTerms, flightValidWhen, declaredInstruments, metricUnits)),
            ];
        }

        if (selection is LadderFlights lf)
        {
            var targetMetric = FindPrimaryMetric(scoreTerms);
            if (targetMetric is null)
                return selected;

            return
            [
                .. selected.Select((flight, i) =>
                    ClampAndRecompute(flight, targetMetric, lf.StartTarget + (i * lf.Step), scoreTerms, flightValidWhen, declaredInstruments, metricUnits)),
            ];
        }

        return selected;
    }

    // A flight whose interpreted score is exactly 0 takes no target (null): the
    // k-th flight that scores takes the k-th target from the top.
    private static IEnumerable<decimal?> AnyOrderTargets(ImmutableArray<InterpretedFlight> selected, BestNFlights bn) =>
        selected.Take(bn.TargetValues.Length).Select((flight, rank) => flight.Score == 0m
            ? null
            : (decimal?)bn.TargetValues[bn.TargetValues.Length - 1 - selected.Take(rank).Count(f => f.Score != 0m)]);

    /// <summary>
    /// Find the primary metric for target clamping — the first metric-based term
    /// in the score list.
    /// </summary>
    private static string? FindPrimaryMetric(ImmutableArray<ScoreTerm> terms)
    {
        foreach (var term in terms)
        {
            var metric = GetTermMetricRef(term);
            if (metric is not null)
                return metric;
        }
        return null;
    }

    private static string? GetTermMetricRef(ScoreTerm term) => ScoreTermRefs.GetTermMetricRef(term);

    /// <summary>The declared unit per metric, for the unit-match check wherever a re-score re-evaluates terms.</summary>
    private static Dictionary<string, string?> UnitsOf(ResolvedTask task)
    {
        var units = new Dictionary<string, string?>(task.Metrics.Length, StringComparer.Ordinal);
        foreach (var metric in task.Metrics)
            units[metric.Name] = metric.Unit;
        return units;
    }

    /// <summary>
    /// True when the flight failed the task's flightValidWhen gate: the interpreter zeroed it (score 0, still selected,
    /// 5.5.10.12 flight penalty b). Reads the original metrics, since clamping rewrites scores, never metrics.
    /// </summary>
    private static bool IsZeroedByFlightGate(
        Predicate? flightValidWhen, InterpretedFlight flight) =>
        flightValidWhen is not null
        && !PredicateEvaluator.Evaluate(flightValidWhen, flight.Metrics);

    /// <summary>
    /// Create a copy of the flight's measurements with the target metric clamped,
    /// then re-score all terms.
    /// </summary>
    private static InterpretedFlight ClampAndRecompute(
        InterpretedFlight flight,
        string targetMetric,
        decimal target,
        ImmutableArray<ScoreTerm> scoreTerms,
        Predicate? flightValidWhen,
        ImmutableArray<DeclaredInstrument> declaredInstruments,
        IReadOnlyDictionary<string, string?> metricUnits)
    {
        // A clamped re-score must not un-zero a flight the flight gate zeroed:
        // its 0 stands whatever the clamped metrics would score.
        if (IsZeroedByFlightGate(flightValidWhen, flight))
            return flight;

        var metrics = flight.Metrics;

        if (!metrics.TryGetValue(targetMetric, out var originalValue)
            || originalValue.Kind != MeasuredKind.Number
            || originalValue.Number is null)
        {
            return flight;  // metric not present — nothing to clamp
        }

        var clamped = Math.Min(originalValue.Number.Value, target);

        // If the clamp doesn't change anything, skip recomputation.
        if (clamped >= originalValue.Number.Value)
            return flight;

        // Create a modified metrics dictionary with the clamped value.
        var clampedMetrics = new Dictionary<string, MeasuredValue>(metrics)
        {
            [targetMetric] = MeasuredValue.Of(clamped),
        };

        // Re-score through the same composed evaluation the interpretation used: the clamp replaces one
        // metric's number, never its instrument.
        var contributions = scoreTerms.Index().ToDictionary(
            term => term.Index,
            term => FlightInterpreter.EvaluateTerm(
                term.Item, clampedMetrics,
                flight.Result.Measurements.Instruments, declaredInstruments, metricUnits));
        var newScore = contributions.Values.Sum(contribution => contribution.Points);

        return flight with
        {
            Score = newScore,
            TermContributions = contributions,
        };
    }

    // ------------------------------------------ CapScope.PerTask (Issue #1)

    private static decimal ApplyPerTaskCaps(
        decimal rawScore,
        ImmutableArray<InterpretedFlight> selected,
        ImmutableArray<ScoreTerm> scoreTerms)
    {
        var reduction = scoreTerms.Index().Sum(term => ComputePerTaskReduction(term.Index, term.Item, selected));

        return rawScore - reduction;
    }

    private static decimal ComputePerTaskReduction(
        int termIndex,
        ScoreTerm term,
        ImmutableArray<InterpretedFlight> selected)
    {
        return term switch
        {
            RateTerm rt when rt.CapScope == CapScope.PerTask
                          && rt.Cap is NumberOrParam.Literal capLit =>
                ComputeRatePerTaskReduction(termIndex, rt.Rate, capLit.Value, selected),

            ConditionalTerm ct =>
                ComputePerTaskReduction(termIndex, ct.Then, selected)
                + (ct.Else is not null
                    ? ComputePerTaskReduction(termIndex, ct.Else, selected)
                    : 0m),

            _ => 0m,
        };
    }

    private static decimal ComputeRatePerTaskReduction(
        int termIndex,
        decimal rate,
        decimal cap,
        ImmutableArray<InterpretedFlight> selected)
    {
        // Sum MetricConsumed for this term index across all selected flights.
        var totalConsumed = 0m;
        foreach (var flight in selected)
        {
            if (flight.TermContributions.TryGetValue(termIndex, out var contrib))
                totalConsumed += contrib.MetricConsumed;
        }

        if (totalConsumed > cap)
        {
            return (totalConsumed - cap) * rate;
        }

        return 0m;
    }

    // --------------------------------------------------------- helpers

    private static Dictionary<int, decimal?> BuildTargetAssignments()
    {
        // Target assignments are recorded on the flights through their clamped measurements,
        // so they can be inferred from the original and clamped values.
        return [];
    }
}
