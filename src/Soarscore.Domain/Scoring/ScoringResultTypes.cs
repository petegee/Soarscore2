// Scoring result types — kanban/completed/scoring-service-plan.md WI-1.
//
// Pure data, no behaviour. All types are sealed records. These are the value
// objects produced and consumed by the scoring pipeline stages (WI-3..WI-9).
//
// ResolvedTask is a snapshot of TaskDefinition with all NumberOrParam/FlagOrParam
// resolved to concrete values. Pipeline stages consume this — they never see
// unresolved parameter refs. It lives here, not in CompetitionClasses, because
// it is produced by ParameterResolver (a scoring concern) and consumed
// exclusively by the scoring pipeline (Issue #7).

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
    // The effective instrument per metric (tape-points-landing-seeds.md WI-4):
    // metric name → the declared instrument the observation was read on.
    // A metric absent here names no instrument — a distance in the metric's
    // declared unit (owner decision 3's base case). Null when no measurement
    // on the flight names one, so all-distance flights compare exactly as
    // before. Carried alongside the value so scoring composes a reading
    // without ever mistaking it for a distance, and so reporting sees what
    // was observed and on what scale (owner decision 4).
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
/// Pending is kanban/completed/metric-absence-semantics.md WI-1 (additive —
/// NFR-2): the flight awaits a declared metric no assumption covers. It is
/// arithmetically identical to NoResult (contributes nothing — FlightSelector
/// never selects it), but carries a distinct identity so reporting and
/// data-quality views can say "awaiting capture" rather than mistake it for a
/// genuine no-result.
/// </summary>
public enum FlightResultState { Valid, NoResult, Pending }

/// <summary>
/// The awaited-metric diagnostic for one pending flight — names the flight
/// sequence and the declared metric whose capture the result is waiting for
/// (kanban/completed/metric-absence-semantics.md WI-1). Carried on the
/// FlightResult via <see cref="FlightResult.Awaited"/> and aggregated onto the
/// TaskResult via <see cref="TaskResult.AwaitingCapture"/>.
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
    // Set only when State is Pending: the metric this flight awaits
    // (kanban/completed/metric-absence-semantics.md WI-1).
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
    // Flag-only Disqualify marker, set only by the raw-stage engine path
    // (PenaltyEngine.ApplyRawPenalties) for Disqualify effects on
    // Flight/Entry-scoped records — no arithmetic change: state stays Valid
    // and RawScore untouched (aggregate-stage Disqualify does not zero, so
    // entry-scoped does not either), and OR-accumulated through the
    // ScoreCompetition walk into
    // <see cref="FinalCompetitorScore.Disqualified"/>
    // (kanban/completed/aggregated-scoped-zero-effects-and-entry-scoped-disqualify-no-op.md#wi-2,
    // D-B2). RankingEngine excludes flagged competitors from placings.
    bool Disqualified = false,
    // The pending flights' awaited-metric diagnostics: carried on the task
    // result so read models can surface "awaiting capture" without re-deriving
    // it. NoResult and Valid TaskResults may both carry it — an entry whose
    // every flight is pending yields NoResult arithmetically but keeps the
    // diagnostics, so reporting distinguishes "awaiting capture" from a
    // genuine no-result. `default` behaves as empty only through
    // IsDefaultOrEmpty — IsEmpty throws on it on this runtime — and `[]` is
    // not a compile-time parameter default.
    ImmutableArray<PendingFlightDiagnostic> AwaitingCapture = default
);

// --------------------------------------------------------------- normalisation

/// <summary>
/// A warn-through plausibility flag on one entry's readout row
/// (kanban/completed/turn-around-window-score-validation.md WI-1): the score is
/// never altered, the row is only annotated. NdcScore renders Code + Message
/// verbatim. The draw path's <c>Advisory</c> is the precedent shape.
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
    // Per-result-key pre-normalisation score: the <see cref="TaskResult.RawScore"/>
    // this row held when it entered Normalise, preserved through the overwrite.
    // Keys are exactly <see cref="Results"/>' keys. Single writer:
    // <see cref="NormalisationEngine.Normalise"/>
    // (kanban/completed/pre-normalisation-score-view-field.md#WI-1).
    ImmutableDictionary<string, decimal> PreNormalisationScores,
    // Per-result-key, per selected flight in <see cref="SelectedFlights.Flights"/>
    // order, per <see cref="ResolvedTask.ScoreNormalised"/> position: the
    // contributions the engine folded into the row's normalised total. Keys are
    // exactly <see cref="Results"/>' keys; a row the engine did not evaluate
    // carries none. Not a sum: the total is re-rounded and floored at zero
    // after these are added. Single writer: <see cref="NormalisationEngine.Normalise"/>.
    ImmutableDictionary<string, ImmutableArray<ImmutableArray<TermContribution>>> NormalisedTermScores,
    // True when ValidCount < MinValidResults — the group is annulled (Issue #5).
    // The orchestrator reads this flag to annul the TaskRound on the Competition aggregate.
    bool IsAnnulled = false
)
{
    /// <summary>
    /// Per-result-key plausibility warnings from
    /// <see cref="WindowPlausibility.Check"/> (kanban/backlog/
    /// turn-around-window-score-validation.md WI-1). Keys are exactly
    /// <see cref="Results"/>' keys; an empty array is a clean row. Never null —
    /// the empty map is the default, so pre-story construction sites keep
    /// compiling unchanged.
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
    /// The best (max) dropped cell, normalised scale, or 0 when nothing was
    /// dropped — the <see cref="Soarscore.Domain.PublishedClassDefinition.BestDroppedScore"/>
    /// comparator's per-phase figure. The max dropped CELL, not the sum (D4):
    /// F3K.10.2's "the best dropped score" is explicit, and with plural drops
    /// max(a,b) need not order like a+b — which is exactly where this key
    /// diverges from <see cref="PreDropAggregate"/> (the SUM of dropped cells).
    /// A round-level figure: aggregate penalties deduct once from the final
    /// score, so NO penalty adjustment here — the prior art subtracts from
    /// total-scale keys only. kanban/completed/tie-break-policy-in-class-definition.md
    /// D4.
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
/// The task-round stage's outcome: the (possibly zeroed or deducted)
/// TaskResult plus the Disqualify flag accrued from the same records
/// (kanban/completed/aggregated-scoped-zero-effects-and-entry-scoped-disqualify-no-op.md#wi-2,
/// D-B1). Every declared effect acts at the stage that owns the record —
/// Zero* → NoResult, DeductPoints → subtract, Disqualify → the flag here,
/// carried out of the walk to final assembly. Flag-only (D-B2): no score
/// change, OR-accumulated into <see cref="FinalCompetitorScore.Disqualified"/>.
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
    // Ranking's secondary ladder key: the pre-drop total, less the same
    // aggregate-penalty deduction as <see cref="Score"/>. Score ties break on
    // this before places are shared
    // (kanban/completed/ranking-secondary-rawscore-key.md). Not the per-flight,
    // pre-normalisation RawScore — do not conflate the two. The UNSTATED-policy
    // fallback rung: superseded whenever the ranking phase states a
    // <see cref="PublishedClassDefinition.TieBreakDirective"/> list.
    decimal PreDropScore,
    // The STATED-policy comparator figure: the max dropped cell across the
    // competitor's phase scores (D4). Never the sum of dropped cells — that is
    // <see cref="PreDropScore"/> minus <see cref="Score"/>; see
    // <see cref="PhaseScores.BestDroppedAggregate"/> for the per-phase figure
    // and why there is no penalty adjustment. Read only when the ranking phase
    // states a tie-break policy; the absent-policy display ladder never reads
    // it (zero fixture impact).
    decimal BestDroppedScore,
    bool Disqualified
);

/// <summary>
/// One tie group whose next unevaluated rung is operational or
/// <see cref="Soarscore.Domain.PublishedClassDefinition.UndefinedRequiresRuling"/> — the class
/// policy requires contest flow to act (fly the round / fly-off / classification
/// rounds) or the CD to rule, and the engine has not resolved anything (D5).
/// The group's places are already shared; this is the read-side annotation that
/// says why.
/// </summary>
public sealed record PendingTieBreak(
    ImmutableArray<string> CompetitorRefs,
    TieBreakDirective Directive);

/// <summary>
/// One competitor's cumulative total through one drawn round of a phase — the
/// running total a results view shows after that round. The highest drawn
/// round's figure equals the competitor's final total.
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
    /// Per-competitor cumulative totals through each drawn round, keyed by the
    /// competitor ref and ordered by phase then round. Populated by the
    /// competition walk; empty for results assembled without a walk (a
    /// ranking-only caller).
    /// </summary>
    public ImmutableDictionary<string, ImmutableArray<RoundTotal>> RoundTotals { get; init; } =
        ImmutableDictionary<string, ImmutableArray<RoundTotal>>.Empty;

    /// <summary>
    /// One per tie group whose next unevaluated rung is operational or
    /// UndefinedRequiresRuling (D5) — empty for the display ladder, for
    /// comparator-only ladders, and for EqualPlaces ladders (the stated
    /// settlement: the shared place IS the outcome, nothing is awaited).
    /// A read-side annotation, never a write gate (NFR-4): shared places
    /// are assigned exactly as today while the tie stands. Surfaced to
    /// contest flow by the dedicated pending-tie-breaks query and resolved
    /// by recorded outcomes the ranking engine consumes (D4) — a resolved
    /// group no longer appears here.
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
    // Total, never absent: the authored <c>GroupConstraint.MinEnforcement</c>
    // with absent defaulting to <c>Shall</c> (today's hard refusal) —
    // kanban/completed/should-level-minima-warn-dont-refuse.md WI-1. A
    // ParameterRef minimum inherits the constraint's hardness; the bound
    // number carries no verb of its own.
    MinEnforcement MinEnforcement = MinEnforcement.Shall
);
