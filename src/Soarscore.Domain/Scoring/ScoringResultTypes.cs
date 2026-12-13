// Value objects of the scoring pipeline. A ResolvedTask has every parameter ref resolved,
// so stages never see an unresolved one.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

// --------------------------------------------------------------- measurements

/// <summary>
/// Holds the effective measurements for one flight, with amendments resolved.
/// This is what all pipeline stages read — they never see raw Amendment lists.
/// </summary>
public sealed record ResolvedMeasurements(
    IReadOnlyDictionary<string, MeasuredValue> Metrics,
    // Metric name to the instrument it was read on; an absent metric is a distance in the declared
    // unit. Null when no measurement on the flight names one.
    IReadOnlyDictionary<string, string>? Instruments = null
);

// --------------------------------------------------------------- flight interpretation

/// <summary>
/// Per-term contribution: metric consumed (always the uncapped raw value, so
/// a per-task cap can sum them) and points contributed.
/// </summary>
public sealed record TermContribution(
    // The metric value this term read: a constant reads none and reports 0,
    // while a conditional reports its taken branch's.
    decimal MetricConsumed,
    decimal Points            // the points this term contributed
);

/// <summary>
/// Pending: the flight awaits a metric no assumption covers. It contributes nothing, like NoResult,
/// but reports "awaiting capture".
/// </summary>
public enum FlightResultState { Valid, NoResult, Pending }

/// <summary>
/// The flight sequence and declared metric a pending flight is waiting on.
/// </summary>
public sealed record PendingFlightDiagnostic(
    int FlightSequence,
    string AwaitedMetric
);

/// <summary>
/// One flight's effective measurements, with amendments resolved. A Pending
/// flight additionally carries <see cref="Awaited"/>.
/// </summary>
public sealed record FlightResult(
    FlightResultState State,
    ResolvedMeasurements Measurements,
    // Set only when State is Pending: the metric this flight awaits.
    PendingFlightDiagnostic? Awaited = null
);

/// <summary>
/// One flight, evaluated through flightValidWhen and raw score terms.
/// </summary>
public sealed record InterpretedFlight(
    FlightResult Result,
    decimal Score,
    // Per-term contributions: term list index → (raw metric consumed, points contributed).
    // FlightSelector needs this for CapScope.PerTask rate terms.
    IReadOnlyDictionary<int, TermContribution> TermContributions
)
{
    /// <summary>Pass-through so callers need not know Result holds Measurements holds Metrics.</summary>
    public IReadOnlyDictionary<string, MeasuredValue> Metrics => Result.Measurements.Metrics;
}

// --------------------------------------------------------------- flight selection

/// <summary>
/// Which flights were selected and what target each was assigned.
/// </summary>
public sealed record SelectedFlights(
    ImmutableArray<InterpretedFlight> Flights,
    // Maps flight sequence → assigned target value (null if no target for that flight).
    IReadOnlyDictionary<int, decimal?> TargetAssignments
);

public enum TaskResultState { Valid, NoResult }

/// <summary>One Entry's result for one task.</summary>
public sealed record TaskResult(
    TaskResultState State,
    // Selection is null when NoResult; RawScore is summed + clamped + rounded.
    SelectedFlights? Selection,
    decimal RawScore,
    // Flag only, from raw-stage Disqualify on Flight/Entry records: no arithmetic change.
    // OR-accumulated into the final score; flagged competitors get no placing.
    bool Disqualified = false,
    // Pending flights' diagnostics, kept even on a NoResult entry. `default` behaves as empty only via
    // IsDefaultOrEmpty (IsEmpty throws on it), and `[]` cannot be a parameter default.
    ImmutableArray<PendingFlightDiagnostic> AwaitingCapture = default
);

/// <summary>
/// A plausibility flag on one entry's readout row; the score is never altered.
/// </summary>
public sealed record ScoreWarning(string Code, string Message);

/// <summary>One group's worth of task results, after normalisation.</summary>
public sealed record GroupResult(
    // CompetitorRef → TaskResult. Includes NoResult entries.
    ImmutableDictionary<string, TaskResult> Results,
    // The competitor with the best normalised score, or null if no valid results.
    string? WinnerRef,
    // Count of Valid (non-NoResult) results in this group.
    int ValidCount,
    // Each row's RawScore as it entered Normalise, with the same keys as Results.
    // Single writer: <see cref="NormalisationEngine.Normalise"/>.
    ImmutableDictionary<string, decimal> PreNormalisationScores,
    // Per result key, selected flight and ScoreNormalised position; rows not evaluated carry none.
    // Not a sum: the total is re-rounded and floored at zero afterwards.
    ImmutableDictionary<string, ImmutableArray<ImmutableArray<TermContribution>>> NormalisedTermScores,
    // True when ValidCount < MinValidResults — the group is annulled (Issue #5).
    // The orchestrator reads this flag to annul the TaskRound on the Competition aggregate.
    bool IsAnnulled = false
)
{
    /// <summary>
    /// Plausibility warnings per result key (the keys of <see cref="Results"/>); an empty array is a
    /// clean row, and the map is never null.
    /// </summary>
    public ImmutableDictionary<string, ImmutableArray<ScoreWarning>> Warnings { get; init; } =
        [];
}

// --------------------------------------------------------------- phase aggregation

/// <summary>One competitor's task-round score for one task in one round.</summary>
public sealed record TaskRoundScore(
    string TaskCode,
    int RoundOrdinal,
    int TaskOrdinal,
    decimal Score,
    bool Undroppable = false
);

/// <summary>One competitor's scores across a phase, after drops.</summary>
public sealed record PhaseScores(
    string CompetitorRef,
    decimal Aggregate,
    ImmutableArray<TaskRoundScore> AllScores,     // before drops
    ImmutableArray<TaskRoundScore> DroppedScores  // which scores were dropped
)
{
    /// <summary>The phase's pre-drop total: post-drop aggregate plus the dropped cells.</summary>
    public decimal PreDropAggregate => Aggregate + DroppedScores.Sum(s => s.Score);

    /// <summary>
    /// The largest single dropped score, not the sum, with no penalty adjustment (F3K.10.2: "the best
    /// dropped score"); 0 when nothing was dropped.
    /// </summary>
    public decimal BestDroppedAggregate => DroppedScores.Length == 0 ? 0 : DroppedScores.Max(s => s.Score);
}

// --------------------------------------------------------------- penalties

/// <summary>Penalties applied to one competitor at the aggregate stage.</summary>
public sealed record PenaltyApplication(
    decimal Deduction,
    bool Disqualified
);

/// <summary>
/// The task-round stage's outcome: the possibly zeroed or deducted result, plus the Disqualify
/// flag, which changes no score.
/// </summary>
public sealed record RawPenaltyApplication(
    TaskResult Result,
    bool Disqualified
);

/// <summary>A recorded penalty against an Entry or Competition.</summary>
public sealed record RecordedPenalty(
    string InfractionType,
    int? FlightSequence,
    int OccurrenceCount
);

// --------------------------------------------------------------- ranking

/// <summary>A competitor's final score before ranking.</summary>
public sealed record FinalCompetitorScore(
    string CompetitorRef,
    decimal Score,
    // Pre-drop total less the same aggregate deduction as <see cref="Score"/>; breaks Score ties only
    // when no tie-break list is stated. Not the per-flight RawScore.
    decimal PreDropScore,
    // The largest dropped score across phases, never the sum, for a stated tie-break list;
    // the display ladder never reads it.
    decimal BestDroppedScore,
    bool Disqualified
);

/// <summary>
/// A tie group whose next rung needs contest flow or a CD ruling to act; its places are already
/// shared, and this says why.
/// </summary>
public sealed record PendingTieBreak(
    ImmutableArray<string> CompetitorRefs,
    TieBreakDirective Directive);

/// <summary>
/// A competitor's cumulative total through one drawn round of a phase; the last equals the final.
/// </summary>
public sealed record RoundTotal(
    int PhaseOrdinal,
    int RoundOrdinal,
    decimal Score
);

/// <summary>The final competition result.</summary>
public sealed record CompetitionResult(
    ImmutableDictionary<string, FinalCompetitorScore> Scores,
    ImmutableDictionary<string, int> Placings
)
{
    /// <summary>
    /// Running totals per competitor ref, ordered by phase then round; empty for results assembled
    /// without a competition walk.
    /// </summary>
    public ImmutableDictionary<string, ImmutableArray<RoundTotal>> RoundTotals { get; init; } =
        ImmutableDictionary<string, ImmutableArray<RoundTotal>>.Empty;

    /// <summary>
    /// One per tie group whose next rung is operational or UndefinedRequiresRuling; a read-side
    /// annotation, never a write gate. A group resolved by a recorded outcome does not appear.
    /// </summary>
    public ImmutableArray<PendingTieBreak> PendingTieBreaks { get; init; } = [];
}

// --------------------------------------------------------------- resolved task

/// <summary>
/// A TaskDefinition with all NumberOrParam/FlagOrParam resolved to concrete values.
/// Pipeline stages consume this — they never see unresolved parameter refs.
/// </summary>
public sealed record ResolvedTask(
    string Code,
    string Name,
    ImmutableArray<MetricDefinition> Metrics,
    FlightSelection Flights,
    ResolvedTiming Timing,
    ResolvedGroupConstraint? Group,
    Normalisation? Normalise,
    Predicate? ValidWhen,
    Predicate? FlightValidWhen,
    Rounding? RawScore,
    ReflightRule? Reflight,
    ImmutableArray<ScoreTerm> Score,
    ImmutableArray<ScoreTerm> ScoreNormalised,
    // Carried as-is — nothing to resolve (TaskDefinition.FloorAtZero's doc).
    bool? FloorAtZero = null
);

public sealed record ResolvedTiming(
    WorkingTimeKind Kind,
    decimal? WorkingTime,
    decimal? PreparationTime,
    int? MaxLaunches
);

public sealed record ResolvedGroupConstraint(
    decimal MinPerGroup,
    int? MinValidResults,
    // An absent MinEnforcement defaults to Shall, a hard refusal; a ParameterRef minimum
    // inherits the constraint's hardness.
    MinEnforcement MinEnforcement = MinEnforcement.Shall
);
