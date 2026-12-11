// The rulebook as data: ordered phases owning their tasks and aggregation. Its canonical JSON
// is the definition; shared tables are copied into each task, never referenced by name.

using System.Collections.Immutable;

namespace Soarscore.Domain.PublishedClassDefinition;

public sealed record Parameter
{
    public required string Name { get; init; }

    public MeasuredKind Kind { get; init; } = MeasuredKind.Number;

    /// <summary>Optional short label for setup screens, never interpreted by scoring;
    /// <see cref="Name"/> is the fallback.</summary>
    public string? Label { get; init; }

    /// <summary>Optional help shown when the CD binds this parameter; never interpreted.</summary>
    public string? Description { get; init; }

    /// <summary>Null for a Flag parameter. Must agree with the unit of any slot consuming the
    /// parameter, checked at adoption.</summary>
    public string? Unit { get; init; }

    /// <summary>Unset means the rules leave the value entirely open, so the CD chooses and the
    /// choice is logged.</summary>
    public MeasuredValue? DefaultValue { get; init; }

    /// <summary>The permitted bindings, where the rules state them.</summary>
    public ImmutableArray<MeasuredValue> AllowedValues { get; init; } = [];

    public ParameterBindingPoint BoundAt { get; init; } = ParameterBindingPoint.CompetitionSetup;
}

/// <summary>The entitled competitor takes the re-flight; others take the better of two.
/// A Task may override the class default.</summary>
public sealed record ReflightRule
{
    public required ReflightSelection EntitledScores { get; init; }

    public required ReflightSelection OthersScore { get; init; }

    /// <summary>Null means no new group is ever formed (NZ N and P; F3F.1.5), not "unstated":
    /// where rules are silent, use a no-default Parameter. Zero is never correct.</summary>
    public NumberOrParam? MinNewGroupSize { get; init; }
}

/// <summary>The scope decides the stage: Flight/Entry penalties act on the task-round raw score,
/// TaskRound/Competition ones on the final aggregate.</summary>
public sealed record PenaltyEffectSpec(PenaltyEffect Effect, decimal? Points = null);

public sealed record PenaltyDefinition
{
    public required string InfractionType { get; init; }

    /// <summary>Pairwise exclusion, not equivalence classes: per flight attempt at most one penalty
    /// of a group applies, the largest accrued contribution winning.</summary>
    public ImmutableArray<string> ExclusionGroups { get; init; } = [];

    /// <summary>PerOccurrence multiplies the deduction by the recorded occurrences.</summary>
    public PenaltyAccrual Accrual { get; init; } = PenaltyAccrual.OncePerAttempt;

    /// <summary>1..*: one infraction may act twice at two points in the pipeline.</summary>
    public required ImmutableArray<PenaltyEffectSpec> Effects { get; init; }

    /// <summary>Scopes a record of this infraction may carry; null means any. An empty list is
    /// rejected at adoption, as it could never be recorded.</summary>
    public ImmutableArray<PenaltyScope>? PermittedScopes { get; init; }

    /// <summary>Cap on this definition's deduction per flight attempt (F3F.1.10), applied before
    /// exclusion groups compare; null is uncapped.</summary>
    public decimal? MaxDeduction { get; init; }
}

public sealed record RoundComposition
{
    public CompositionKind Kind { get; init; } = CompositionKind.FixedSequence;

    public int TasksPerRound { get; init; } = 1;

    public bool RequireDistinctTaskPerRound { get; init; }

    /// <summary>
    /// Nullable; unset means the rules state no ceiling. It bounds what may be
    /// SCHEDULED, which is why it is not on ValidityRule.
    /// </summary>
    public int? MaxRounds { get; init; }
}

/// <summary>
/// How equally-bad (tied) drop candidates break. Latest drops the LAST of the
/// tied rounds; Earliest the FIRST.
/// </summary>
public enum DropTieBreak { Latest, Earliest }

/// <summary>Both gates are conjunctive. A phase applies the first policy whose gates all hold;
/// adoption requires strictly descending gates.</summary>
public sealed record DropPolicy
{
    public required DropDimension Dimension { get; init; }

    public required int DropCount { get; init; }

    public int? ApplyWhenRoundsCompletedAtLeast { get; init; }

    public int? ApplyWhenResultsAtLeast { get; init; }

    /// <summary>Tie-break among equal drop candidates. Latest matches GliderScore (value ascending,
    /// then round descending).</summary>
    public DropTieBreak TieBreak { get; init; } = DropTieBreak.Latest;

    /// <summary>
    /// Penalty codes whose zero-flight result is never dropped. Null (absent) means
    /// every score is droppable; omitted from the canonical JSON when null.
    /// </summary>
    public ImmutableArray<string>? UndroppableInfractions { get; init; }
}

public sealed record ValidityRule
{
    public required NumberOrParam MinRounds { get; init; }

    /// <summary>
    /// A discrete whole-number count, unlike <see cref="MinRounds"/> — not one
    /// of the thirteen ParameterRef-permitted slots (ParameterReference.cs).
    /// </summary>
    public int? MinTasks { get; init; }
}

/// <summary>Exactly one of topN and topPercent is populated, per kind.</summary>
public sealed record PromotionRule
{
    public required PromotionKind Kind { get; init; }

    public NumberOrParam? TopN { get; init; }

    public decimal? TopPercent { get; init; }

    public NumberOrParam? MinGroupSize { get; init; }

    /// <summary>Unset means unlimited.</summary>
    public NumberOrParam? MaxGroupSize { get; init; }

    public FlagOrParam? CarryPenalties { get; init; }
}

public sealed record TaskDefinition
{
    public required string Code { get; init; }

    public required string Name { get; init; }

    public required ImmutableArray<MetricDefinition> Metrics { get; init; }

    public required FlightSelection Flights { get; init; }

    public required TaskTiming Timing { get; init; }

    public GroupConstraint? Group { get; init; }

    public Normalisation? Normalise { get; init; }

    /// <summary>Decides whether the TASK has a result at all — NoResult, not zero.</summary>
    public Predicate? ValidWhen { get; init; }

    /// <summary>Zeroes ONE FLIGHT while leaving it selected.</summary>
    public Predicate? FlightValidWhen { get; init; }

    /// <summary>Rounding of the raw score, before normalising (F4b). Only F5K sets it.</summary>
    public Rounding? RawScore { get; init; }

    /// <summary>Floors the task-round score at zero only where the rules say so (5.5.11.12 f, 5.5.10.15,
    /// NZ.7.8(c)(iv)). Applied once, after raw penalties, which therefore remain effective.</summary>
    public bool? FloorAtZero { get; init; }

    /// <summary>Overrides the class default for this task only.</summary>
    public ReflightRule? Reflight { get; init; }

    /// <summary>The raw terms normalisation consumes; F5J and F5L deliberately normalise the
    /// landing bonus with the flight time.</summary>
    public required ImmutableArray<ScoreTerm> Score { get; init; }

    /// <summary>Added after normalising and not scaled by it. NZ.3.12.1 e: "landing points will be
    /// added to the normalized flight score"; the order can change places.</summary>
    public ImmutableArray<ScoreTerm> ScoreNormalised { get; init; } = [];
}

/// <summary>Flyoff differences live here, not on the class. No mandatory flag: that depends on
/// event level, which the model does not represent.</summary>
public sealed record PhaseDefinition
{
    public required int Ordinal { get; init; }

    public required PhaseType Type { get; init; }

    public RoundComposition Rounds { get; init; } = new();

    public required ValidityRule Validity { get; init; }

    /// <summary>Ordered, first match wins; MAY BE EMPTY, and empty means no discard.</summary>
    public ImmutableArray<DropPolicy> Drops { get; init; } = [];

    /// <summary>Ladder after Score; empty keeps the PreDropScore countback, a stated list replaces it, so
    /// F3B.2.8's extra round can fire. An unresolved rung halts it and shares places (F3F.1.13).</summary>
    public ImmutableArray<TieBreakDirective> TieBreaks { get; init; } = [];

    /// <summary>Appears only on a phase after the first.</summary>
    public PromotionRule? Promotion { get; init; }

    public required ImmutableArray<TaskDefinition> Tasks { get; init; }
}

/// <summary>The rulebook as a value object, wrapped by <see cref="PublishedClassDefinition"/>.
/// <c>version</c> is a free-text label nothing resolves.</summary>
public sealed partial record ClassDefinition
{
    public required string Name { get; init; }

    /// <summary>Empty for a national class — six definitions leave it blank.</summary>
    public string? FaiDesignation { get; init; }

    /// <summary>Provenance only. Nothing may resolve it (ADR-0002 §5).</summary>
    public required string Version { get; init; }

    /// <summary>
    /// Unset means SinglePhase, and is available only to a one-phase class — the
    /// phase list forces the value. Two adoption checks, one each way (11, 12).
    /// </summary>
    public FinalRankingKind? FinalRanking { get; init; }

    public ImmutableArray<Parameter> Parameters { get; init; } = [];

    public required ReflightRule Reflight { get; init; }

    public ImmutableArray<PenaltyDefinition> Penalties { get; init; } = [];

    /// <summary>Floors the class total, before and after drops, at zero after aggregate penalties;
    /// null passes negatives through. F5J 5.5.11.12 n: a negative total is recorded as zero.</summary>
    public bool? FloorTotalAtZero { get; init; }

    /// <summary>1..*, ordered.</summary>
    public required ImmutableArray<PhaseDefinition> Phases { get; init; }
}
