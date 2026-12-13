// Applies declared absence semantics: an assumed value, else Pending; absence behind IsRecorded is false
// (5.5.11.7 e: cancelled, still FLOWN); a referenced metric the task does not declare throws.

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

public static class FlightMetricResolution
{
    /// <summary>The one closed intrinsic flight fact — always present, never declared.</summary>
    private const string FlightSequenceIntrinsic = "flight.sequence";

    /// <summary>
    /// The metric refs the task reads, from every predicate and score term.
    /// </summary>
    public static IReadOnlySet<string> ReferencedMetrics(
        ImmutableArray<ScoreTerm> score,
        ImmutableArray<ScoreTerm> scoreNormalised,
        Predicate? validWhen,
        Predicate? flightValidWhen)
    {
        var refs = new HashSet<string>(StringComparer.Ordinal);

        foreach (var term in score)
            CollectTermRefs(term, refs);
        foreach (var term in scoreNormalised)
            CollectTermRefs(term, refs);

        if (validWhen is not null)
            CollectPredicateRefs(validWhen, refs);
        if (flightValidWhen is not null)
            CollectPredicateRefs(flightValidWhen, refs);

        return refs;
    }

    public static IReadOnlySet<string> ReferencedMetrics(ResolvedTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        return ReferencedMetrics(task.Score, task.ScoreNormalised, task.ValidWhen, task.FlightValidWhen);
    }

    public static IReadOnlySet<string> ReferencedMetrics(TaskDefinition task)
    {
        ArgumentNullException.ThrowIfNull(task);
        return ReferencedMetrics(task.Score, task.ScoreNormalised, task.ValidWhen, task.FlightValidWhen);
    }

    /// <summary>
    /// The metric names referenced by any IsRecorded predicate: the recordedness gates.
    /// </summary>
    public static IReadOnlySet<string> IsRecordedReferencedMetrics(
        ImmutableArray<ScoreTerm> score,
        ImmutableArray<ScoreTerm> scoreNormalised,
        Predicate? validWhen,
        Predicate? flightValidWhen)
    {
        var refs = new HashSet<string>(StringComparer.Ordinal);

        foreach (var term in score)
            CollectIsRecordedTermRefs(term, refs);
        foreach (var term in scoreNormalised)
            CollectIsRecordedTermRefs(term, refs);

        if (validWhen is not null)
            CollectIsRecordedRefs(validWhen, refs);
        if (flightValidWhen is not null)
            CollectIsRecordedRefs(flightValidWhen, refs);

        return refs;
    }

    public static IReadOnlySet<string> IsRecordedReferencedMetrics(ResolvedTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        return IsRecordedReferencedMetrics(task.Score, task.ScoreNormalised, task.ValidWhen, task.FlightValidWhen);
    }

    public static IReadOnlySet<string> IsRecordedReferencedMetrics(TaskDefinition task)
    {
        ArgumentNullException.ThrowIfNull(task);
        return IsRecordedReferencedMetrics(task.Score, task.ScoreNormalised, task.ValidWhen, task.FlightValidWhen);
    }

    /// <summary>
    /// Resolve, apply absence semantics and interpret every flight of an Entry in sequence order, so no
    /// consumer sees a declared but uncaptured metric as a throw.
    /// </summary>
    public static ImmutableArray<InterpretedFlight> InterpretAllFlights(
        Entry entry,
        ResolvedTask task,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(task);

        var referenced = ReferencedMetrics(task);
        var isRecordedReferenced = IsRecordedReferencedMetrics(task);
        var declaredByName = new Dictionary<string, MetricDefinition>(task.Metrics.Length, StringComparer.Ordinal);
        foreach (var metric in task.Metrics)
            declaredByName[metric.Name] = metric;

        var builder = ImmutableArray.CreateBuilder<InterpretedFlight>(entry.Flights.Length);

        foreach (var flight in entry.Flights)
            builder.Add(ResolveAndInterpret(task, flight, referenced, isRecordedReferenced, declaredByName, declaredInstruments));

        return builder.ToImmutable();
    }

    /// <summary>
    /// One flight: resolve, insert assumed values, then interpret or pend on the first awaited metric
    /// in the task's declared order.
    /// </summary>
    private static InterpretedFlight ResolveAndInterpret(
        ResolvedTask task,
        Flight flight,
        IReadOnlySet<string> referenced,
        IReadOnlySet<string> isRecordedReferenced,
        Dictionary<string, MetricDefinition> declaredByName,
        ImmutableArray<DeclaredInstrument> declaredInstruments)
    {
        var resolved = MeasurementDigest.Resolve(flight);
        var metrics = new Dictionary<string, MeasuredValue>(resolved.Metrics);

        // Assumed values: absence is the only trigger, so a recorded value always wins. Adoption refuses
        // whenNotRecorded on any metric an IsRecorded predicate references.
        foreach (var metric in task.Metrics)
        {
            if (metric.WhenNotRecorded is { } assumed)
                metrics.TryAdd(metric.Name, assumed);
        }

        // An absent referenced metric the task does not declare is a definition fault, never a capture
        // gap, so it fails loudly ahead of any pending candidate.
        var undeclared = referenced.FirstOrDefault(metricRef =>
            !declaredByName.ContainsKey(metricRef)
            && metricRef != FlightSequenceIntrinsic
            && !metrics.ContainsKey(metricRef));
        if (undeclared is not null)
        {
            throw new ArgumentException(
                $"Metric '{undeclared}' is referenced by task '{task.Code}' but is not declared on it.", nameof(task));
        }

        // The first awaited metric in declared order. IsRecorded-referenced metrics are skipped:
        // their absence is the gate's false, so a flight missing only those zeroes instead of pending.
        var awaited = task.Metrics.FirstOrDefault(metric =>
            referenced.Contains(metric.Name)
            && !isRecordedReferenced.Contains(metric.Name)
            && !metrics.ContainsKey(metric.Name))?.Name;

        if (awaited is null)
            return FlightInterpreter.Interpret(task, flight.Sequence, metrics, resolved.Instruments, declaredInstruments);

        // Pending, never an error: no score, but measurements as resolved so reporting sees them.
        // A reading or a distance fulfils the input; presence is by metric name.
        return new InterpretedFlight(
            Result: new FlightResult(
                State: FlightResultState.Pending,
                Measurements: new ResolvedMeasurements(metrics, resolved.Instruments),
                Awaited: new PendingFlightDiagnostic(flight.Sequence, awaited)
            ),
            Score: 0m,
            TermContributions: new Dictionary<int, TermContribution>()
        );
    }

    // --------------------------------------------------------- structural walk

    [SuppressMessage("Major Code Smell", "S1871:Two branches in a conditional structure should not have exactly the same implementation",
        Justification = "The term types share no base declaring MetricRef, so identical arms cannot be merged")]
    private static void CollectTermRefs(ScoreTerm term, ISet<string> refs)
    {
        switch (term)
        {
            case RateTerm t:
                refs.Add(t.MetricRef);
                break;
            case LookupTerm t:
                refs.Add(t.MetricRef);
                break;
            case PiecewiseTerm t:
                refs.Add(t.MetricRef);
                break;
            case ConditionalTerm t:
                CollectPredicateRefs(t.When, refs);
                CollectTermRefs(t.Then, refs);
                if (t.Else is not null)
                    CollectTermRefs(t.Else, refs);
                break;
        }
    }

    private static void CollectPredicateRefs(Predicate predicate, ISet<string> refs)
    {
        switch (predicate)
        {
            case Comparison c:
                refs.Add(c.LeftMetricRef);
                if (c.RightMetricRef is { } right)
                    refs.Add(right);
                break;
            case AllOf allOf:
                foreach (var child in allOf.Children)
                    CollectPredicateRefs(child, refs);
                break;
            case IsRecorded r:
                refs.Add(r.MetricRef);
                break;
        }
    }

    private static void CollectIsRecordedTermRefs(ScoreTerm term, ISet<string> refs)
    {
        switch (term)
        {
            case ConditionalTerm t:
                CollectIsRecordedRefs(t.When, refs);
                CollectIsRecordedTermRefs(t.Then, refs);
                if (t.Else is not null)
                    CollectIsRecordedTermRefs(t.Else, refs);
                break;
        }
    }

    private static void CollectIsRecordedRefs(Predicate predicate, ISet<string> refs)
    {
        switch (predicate)
        {
            case AllOf allOf:
                foreach (var child in allOf.Children)
                    CollectIsRecordedRefs(child, refs);
                break;
            case IsRecorded r:
                refs.Add(r.MetricRef);
                break;
        }
    }
}
