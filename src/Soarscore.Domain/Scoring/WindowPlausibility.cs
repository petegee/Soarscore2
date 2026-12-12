// Warn-through checks: with a Fixed window W and n > 1 flights, the uncapped flight-time sum is
// compared with W and W - n. Scores are never touched; one warning at most, window first.

using System.Globalization;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

/// <summary>
/// The two warn-through plausibility checks on one entry's scored selection.
/// </summary>
public static class WindowPlausibility
{
    /// <summary>Flight-time sum reaches the working time (checked first).</summary>
    public const string WindowSumExceeded = "score.windowSumExceeded";

    /// <summary>Flight-time sum exceeds the working time minus flight count.</summary>
    public const string TurnaroundCapExceeded = "score.turnaroundCapExceeded";

    /// <summary>
    /// The one applicable warning for an entry's result, or null when clean or not applicable.
    /// </summary>
    public static ScoreWarning? Check(
        ResolvedTask resolvedTask,
        TaskResult taskResult,
        string competitorRef,
        string groupName,
        string taskCode)
    {
        ArgumentNullException.ThrowIfNull(resolvedTask);
        ArgumentNullException.ThrowIfNull(taskResult);

        // Not Valid (or NoResult) → skip. Selection null (or empty) → skip.
        if (taskResult.State != TaskResultState.Valid)
            return null;
        if (taskResult.Selection is null || taskResult.Selection.Flights.IsDefaultOrEmpty)
            return null;

        var n = taskResult.Selection.Flights.Length;
        if (n <= 1)
            return null;

        // UntilAllFlightsComplete (working time is not a class datum) → skip.
        // WorkingTime null → skip.
        if (resolvedTask.Timing.Kind != WorkingTimeKind.Fixed)
            return null;
        if (resolvedTask.Timing.WorkingTime is null)
            return null;
        var w = resolvedTask.Timing.WorkingTime.Value;

        // Term indices whose (conditionally unwrapped) metric ref is the duration metric.
        // None → skip (Poker-shaped tasks score nominated targetTime, not flown time).
        var flightTimeIndices = resolvedTask.Score
            .Index()
            .Where(term => IsDuration(resolvedTask, term.Item))
            .Select(term => term.Index)
            .ToList();
        if (flightTimeIndices.Count == 0)
            return null;

        // Per-launch windows: skip when the task's own scoring allows more than one shared window holds.
        if (IsPerLaunchWindow(resolvedTask, w))
            return null;

        // The uncapped raw sum (MetricConsumed is never clamped); a missing
        // index contributes 0, never throws.
        var flightTimeSum = 0m;
        foreach (var flight in taskResult.Selection.Flights)
        {
            foreach (var i in flightTimeIndices)
            {
                if (flight.TermContributions.TryGetValue(i, out var contrib))
                    flightTimeSum += contrib.MetricConsumed;
            }
        }

        // Window first, then turn-around. Filling W exactly with several flights leaves no turn-around
        // time, which is impossible; exactly at the turn-around cap is clean.
        if (flightTimeSum > w || flightTimeSum == w)
        {
            return new ScoreWarning(
                WindowSumExceeded,
                string.Create(CultureInfo.InvariantCulture, $"Entry {competitorRef} in group {groupName}: flight-time sum {flightTimeSum}s reaches the {w}s working time (task {taskCode})"));
        }

        var cap = w - n;
        if (flightTimeSum > cap)
        {
            return new ScoreWarning(
                TurnaroundCapExceeded,
                string.Create(CultureInfo.InvariantCulture, $"Entry {competitorRef} in group {groupName}: flight-time sum {flightTimeSum}s exceeds the turn-around cap {cap}s (working time {w}s minus {n} flights, task {taskCode})"));
        }

        return null;
    }

    /// <summary>
    /// True when the task's scoring ceiling (target sum, else per-flight cap times flight count) exceeds
    /// the window, so the flights cannot share one; false when unbounded.
    /// </summary>
    private static bool IsPerLaunchWindow(ResolvedTask resolvedTask, decimal w)
    {
        var nMax = resolvedTask.Flights switch
        {
            BestNFlights bn => bn.Count,
            LastNFlights ln => ln.Count,
            ExactlyNInOrder en => en.Count,
            LadderFlights lf => lf.Count,
            AllFlights => resolvedTask.Timing.MaxLaunches,
            LastFlight => 1,
            SingleFlight => 1,
            _ => null,
        };
        if (nMax is null)
            return false;

        var ceiling = CeilingOf(resolvedTask, nMax.Value);
        return ceiling.HasValue && w < ceiling.Value;
    }

    private static decimal? CeilingOf(ResolvedTask resolvedTask, int nMax)
    {
        if (resolvedTask.Flights is BestNFlights bn
            && !bn.TargetValues.IsDefaultOrEmpty && bn.TargetValues.Length > 0)
        {
            return SumOf(bn.TargetValues);
        }

        if (resolvedTask.Flights is ExactlyNInOrder en
            && !en.TargetValues.IsDefaultOrEmpty && en.TargetValues.Length > 0)
        {
            return SumOf(en.TargetValues);
        }

        if (resolvedTask.Flights is LadderFlights lf)
            return (lf.Count * lf.StartTarget) + (lf.Step * lf.Count * (lf.Count - 1) / 2m);

        var perFlight = 0m;
        var anyFlightTimeTerm = false;
        foreach (var term in resolvedTask.Score)
        {
            if (!IsDuration(resolvedTask, term))
                continue;
            anyFlightTimeTerm = true;
            var cap = TryGetPerFlightCap(term);
            if (cap is null)
                return null;
            perFlight += cap.Value;
        }

        if (!anyFlightTimeTerm)
            return null;
        return perFlight * nMax;
    }

    private static bool IsDuration(ResolvedTask resolvedTask, ScoreTerm term) =>
        ScoreTermRefs.GetTermMetricRef(term) is { } name
        && resolvedTask.Metrics.Any(m => m.Duration == true && string.Equals(m.Name, name, StringComparison.Ordinal));

    private static decimal SumOf(System.Collections.Immutable.ImmutableArray<decimal> values)
    {
        var sum = 0m;
        foreach (var v in values)
            sum += v;
        return sum;
    }

    /// <summary>
    /// The PerFlight literal cap on a rate term, unwrapping conditionals; null when there is none.
    /// </summary>
    private static decimal? TryGetPerFlightCap(ScoreTerm term) => term switch
    {
        RateTerm rt => rt.CapScope == CapScope.PerFlight && rt.Cap is NumberOrParam.Literal l
            ? l.Value
            : null,
        ConditionalTerm ct => TryGetPerFlightCap(ct.Then)
            ?? (ct.Else is not null ? TryGetPerFlightCap(ct.Else) : null),
        _ => null,
    };
}
