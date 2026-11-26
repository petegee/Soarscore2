// The Competition Class structure — docs/soaring-domain-class-diagram.md §2.
//
// The rulebook: an ordered list of phase definitions, each owning its own tasks
// and aggregation; the class owns only what is genuinely true of the whole
// event. ADR-0002 §1 makes the canonical JSON of a ClassDefinition the
// definition — the wire format, the stored artefact, and what a Competition
// copies into AdoptedRules.
//
// The model holds only expanded instances: a table several tasks share is
// copied into each, never referenced by name.

using System.Collections.Immutable;

namespace Soarscore.Domain.PublishedClassDefinition;

public sealed record Parameter
{
    public required string Name { get; init; }

    public MeasuredKind Kind { get; init; } = MeasuredKind.Number;

    /// <summary>
    /// Very short display label for competition-setup UI (a few words, e.g.
    /// "Fly-off size"). Optional, free text, never interpreted by scoring
    /// or validation — omitted from canonical JSON when null. Falls back
    /// to <see cref="Name"/> when absent; <see cref="Description"/> carries
    /// the longer help text.
    /// </summary>
    public string? Label { get; init; }

    /// <summary>
    /// Human-readable help shown at competition setup when the CD is asked to
    /// bind this parameter. Optional, free text, never interpreted by scoring
    /// or validation — omitted from canonical JSON when null.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// Nullable — a Flag parameter has no unit. Where a ParameterRef consumes a
    /// parameter in a slot that has its own unit the two must agree, checked at
    /// adoption (check 7).
    /// </summary>
    public string? Unit { get; init; }

    /// <summary>
    /// Unset means no default: a value the rules leave
    /// ENTIRELY open, so the CD chooses at setup and the choice enters the event
    /// log. Reading a definition for these finds every rulebook silence.
    /// </summary>
    public MeasuredValue? DefaultValue { get; init; }

    /// <summary>The permitted bindings, where the rules state them.</summary>
    public ImmutableArray<MeasuredValue> AllowedValues { get; init; } = [];

    public ParameterBindingPoint BoundAt { get; init; } = ParameterBindingPoint.CompetitionSetup;
}

/// <summary>
/// Two roles, one event: the entitled competitor takes the re-flight; everyone
/// else in the group takes the better of two. The class states the default; a
/// Task overrides it where its rules differ.
/// </summary>
public sealed record ReflightRule
{
    public required ReflightSelection EntitledScores { get; init; }

    public required ReflightSelection OthersScore { get; init; }

    /// <summary>
    /// Nullable, and absent is NOT "unstated". Where the rulebook is silent the
    /// class declares a no-default Parameter and this holds a ParameterRef.
    /// Absent means the field is INAPPLICABLE because no new group is ever formed
    /// (NZ Classes N and P permit no re-flight; F3F.1.5 re-flies one pilot into the running order). Zero is never
    /// correct — it would assert that a group of none is an acceptable minimum.
    /// </summary>
    public NumberOrParam? MinNewGroupSize { get; init; }
}

/// <summary>
/// There is no appliedAt: the pipeline stage is a property of the EFFECT within
/// the stages where the recorded penalty's SCOPE makes it visible. Flight/Entry-
/// scoped records act entirely at the task-round stage — Zero* zero the raw
/// score and DeductPoints deducts pre-normalisation; TaskRound/Competition-
/// scoped records act on the final aggregate (DeductPoints/Disqualify).
/// Decision D1: kanban/completed/entry-scoped-deduct-points-penalties-inert.md#wi-1.
/// </summary>
public sealed record PenaltyEffectSpec(PenaltyEffect Effect, decimal? Points = null);

public sealed record PenaltyDefinition
{
    public required string InfractionType { get; init; }

    /// <summary>
    /// A LIST, because exclusion is PAIRWISE and not an equivalence class.
    /// May be empty. Within one flight attempt at most one penalty from a group
    /// applies, the largest ACCRUED CONTRIBUTION winning; suppression is computed
    /// in one pass from the recorded infractions.
    /// </summary>
    public ImmutableArray<string> ExclusionGroups { get; init; } = [];

    /// <summary>PerOccurrence multiplies the deduction by the recorded occurrences.</summary>
    public PenaltyAccrual Accrual { get; init; } = PenaltyAccrual.OncePerAttempt;

    /// <summary>1..*: one infraction may act twice at two points in the pipeline.</summary>
    public required ImmutableArray<PenaltyEffectSpec> Effects { get; init; }

    /// <summary>
    /// <para>OPTIONAL: the scopes a record of this infraction may carry. Null (absent)
    /// means any scope the write side allows — every definition that omits it is
    /// unchanged. Populated, the write side (RecordPenalty on both aggregates)
    /// refuses any scope not listed with recordPenalty.scopeNotAllowed; the
    /// adoption pipeline rejects an empty list (check 20) because it could never
    /// be recorded. Read generically, never branched per class (NFR-1).
    /// kanban/completed/permitted-scopes-on-penalty-definitions.md#wi-1.</para>
    /// <para>ImmutableArray rather than PenaltyScope[] (CA1819: properties should not
    /// return arrays). The canonical JSON form is unchanged: null is omitted
    /// (WhenWritingNull), a populated value is written as a JSON array of scope
    /// names in the same order.</para>
    /// </summary>
    public ImmutableArray<PenaltyScope>? PermittedScopes { get; init; }

    /// <summary>
    /// <para>OPTIONAL: the ceiling on this definition's accrued deduction, bound
    /// PER FLIGHT ATTEMPT (owner decision 2026-10-28 — D1 of
    /// kanban/completed/rem_f3f-penalty-cap-exceeds-1000.md; F3F.1.10 "only
    /// 1000 points will be deducted"). Null (absent) = uncapped — every
    /// definition that omits it is unchanged, and a null is omitted from the
    /// canonical JSON (WhenWritingNull) so seed content hashes are unchanged.
    /// Populated, the engine clamps this definition's per-FlightSequence accrued
    /// TotalDeduction to it BEFORE exclusion-group comparison, so a group
    /// compares capped contributions. Read generically, never branched per
    /// class (NFR-1). Adoption rejects a non-positive value (check 26 — the
    /// check-20 precedent).</para>
    /// </summary>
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

/// <summary>
/// Both gates are nullable and CONJUNCTIVE: a drop applies only when every
/// populated gate holds. A phase holds an ORDERED list and the first whose
/// gates all hold applies; adoption rejects a list whose gates are not strictly
/// descending.
/// </summary>
public sealed record DropPolicy
{
    public required DropDimension Dimension { get; init; }

    public required int DropCount { get; init; }

    public int? ApplyWhenRoundsCompletedAtLeast { get; init; }

    public int? ApplyWhenResultsAtLeast { get; init; }

    /// <summary>
    /// Tie-break among equally-bad drop candidates. Default Latest matches
    /// GliderScore (value ASC then RoundNo DESC) — literal-record-f3k-sample-comp.md
    /// WI-4b, owner decision 2026-09-08 (Pete): GS-parity semantics for the
    /// drop rule generally, not per-fixture.
    /// </summary>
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

/// <summary>
/// topN and topPercent are a two-way choice and exactly one is populated, per
/// kind. Splitting this into two subtypes was considered and declined: one scalar
/// on each side against three shared attributes.
/// </summary>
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

    /// <summary>
    /// <para>The rulebook-stated floor at zero for the task's raw score — true only
    /// where the class's own rules state it (each seed cites its clause in a
    /// comment: "cite what you encode"). Absent (null) means NO floor: the
    /// raw score passes through as scored, negatives included
    /// (deferred-decisions D4, 2026-08-28) — this datum is the
    /// rulebook-stated route, never an engine policy
    /// (kanban/completed/minimum-score-floor.md).</para>
    /// <para>Grain: the TASK-ROUND score — floored once at the end of the raw stage
    /// after raw penalties, not per flight (owner decision 2026-09-27; the
    /// corpus's floor clauses all floor the accumulated score — FAI F5J
    /// 5.5.11.12 f sits above the group-score sentences l/m, FAI F5K
    /// 5.5.10.15 floors the raw task result, NZ.7.8(c)(iv)'s trailing
    /// sentence reads the same way). The floor acts AFTER raw penalties, so
    /// "any penalty points applied in the round will remain effective"
    /// (5.5.11.12 f) — a penalty that pushed the score to the floor is
    /// embodied in the recorded 0, not cancelled. Additive (NFR-2); omitted
    /// by the canonical JSON when absent.</para>
    /// </summary>
    public bool? FloorAtZero { get; init; }

    /// <summary>Overrides the class default for this task only.</summary>
    public ReflightRule? Reflight { get; init; }

    /// <summary>
    /// 1..*. The raw terms build the value normalisation consumes, which is what
    /// all seven FAI classes want — F5J and F5L deliberately normalise their
    /// landing bonus along with the flight time.
    /// </summary>
    public required ImmutableArray<ScoreTerm> Score { get; init; }

    /// <summary>
    /// 0..*, added AFTER normalising and NOT scaled by it. NZ.3.12.1 e:
    /// "landing points will be added to the normalized flight score". The two
    /// orders give different scores and, in a close group, a different ORDER.
    /// The list a term sits in names the stage it lands at; there is no applyAt.
    /// </summary>
    public ImmutableArray<ScoreTerm> ScoreNormalised { get; init; } = [];
}

/// <summary>
/// A flyoff changes working times, caps, available tasks and penalty carry-over.
/// Those rules live here, not on the class. There is no `mandatory` flag:
/// mandatoriness is conditional on the EVENT LEVEL, which nothing in the model
/// represents.
/// </summary>
public sealed record PhaseDefinition
{
    public required int Ordinal { get; init; }

    public required PhaseType Type { get; init; }

    public RoundComposition Rounds { get; init; } = new();

    public required ValidityRule Validity { get; init; }

    /// <summary>Ordered, first match wins; MAY BE EMPTY, and empty means no discard.</summary>
    public ImmutableArray<DropPolicy> Drops { get; init; } = [];

    /// <summary>
    /// The phase's tie-break ladder, after the core-owned rung 1 (Score DESC).
    /// MAY BE EMPTY, and the empty default is a statement: a phase that states
    /// no tie-breaks keeps the class-agnostic display ladder — the PreDropScore
    /// countback at rung 2, established practice settled by
    /// kanban/completed/ranking-secondary-rawscore-key.md. A STATED list is the
    /// complete tie-break ladder after Score and SUPERSEDES the display rung 2
    /// rather than appending to it: comparators narrow the tie group in order;
    /// the first operational or <see cref="UndefinedRequiresRuling"/> rung
    /// reached with the group still tied halts evaluation — the group shares
    /// places, the requirement surfaces to contest flow, and rungs after the
    /// halt stay dormant (F3F.1.13's bestDroppedScore fallback is stated for
    /// exactly that future; the engine never evaluates past the halt). A
    /// comparator ladder fully exhausted with the tie intact also leaves places
    /// shared. Under append, F3B's stated additionalFullRound could never fire
    /// — the PreDropScore countback would separate every Score tie first,
    /// deciding by a mechanism F3B.2.8 does not state. Per-phase, not
    /// class-level, because the corpus's directives attach to phase rankings and
    /// genuinely differ within one class (F3J's preliminary is silent while its
    /// fly-off states qualifying position) — same grain and reasoning as
    /// <see cref="Drops"/>. kanban/completed/tie-break-policy-in-class-definition.md
    /// D1/D3.
    /// </summary>
    public ImmutableArray<TieBreakDirective> TieBreaks { get; init; } = [];

    /// <summary>Appears only on a phase after the first.</summary>
    public PromotionRule? Promotion { get; init; }

    public required ImmutableArray<TaskDefinition> Tasks { get; init; }
}

/// <summary>
/// The rulebook itself — a value object, not the aggregate root. The
/// aggregate root is <see cref="PublishedClassDefinition"/>, which wraps one
/// of these with its content-hash identity, publish/retire history and
/// events; this type carries none of that, deliberately (Shared.cs / WI-0
/// finding: "there is no ClassDefinitionId to mint"). No versioning semantics
/// either way (ADR-0002 §5): the Competition's copy in AdoptedRules is the
/// only thing that matters, and `version` is a free-text human label that
/// nothing resolves.
/// </summary>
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

    /// <summary>
    /// <para>The rulebook-stated floor at zero for the class total — true only
    /// where the class's own rules state it (each seed cites its clause in a
    /// comment: "cite what you encode"). Absent (null) means NO floor: the
    /// total passes through as scored, negatives included
    /// (deferred-decisions D4 identity default preserved in principle for
    /// unseeded definitions) — this datum is the rulebook-stated route,
    /// never an engine policy
    /// (kanban/completed/competition-total-floor-and-fai-floor-audit.md).</para>
    /// <para>FAI F5J 5.5.11.12 n verbatim (preliminary-rounds total, negative → 0):
    /// "Penalties shall be listed on the score sheet of the round in which
    /// the infringement(s) occurred. All penalties are cumulative and will be
    /// deducted from the competitor's total score at the end of the
    /// preliminary rounds. Penalties earned in the preliminary rounds are not
    /// carried forward into the fly-off rounds. In case the total score after
    /// deduction of the penalties is negative, a zero (0) score will be
    /// recorded. The same total score will be used for individuals and team
    /// classifications." docs/rules/00-general-rules.md sec 6 states the same
    /// common rule as digest synthesis ("A score that would go negative is
    /// recorded as zero (penalties still stand)" — not verbatim CIAM text).
    /// Owner decision 2026-09-30 applies it corpus-wide: class-level instead
    /// of phase-level, this rule in general for all classes, no new field,
    /// and the fly-off covered by the same datum (cells can't print negative;
    /// totals floor uniformly).</para>
    /// <para>Grain: the CLASS TOTAL after aggregate penalties — on both the
    /// post-drop total and the pre-drop total. Additive (NFR-2); omitted by
    /// the canonical JSON when absent.</para>
    /// </summary>
    public bool? FloorTotalAtZero { get; init; }

    /// <summary>1..*, ordered.</summary>
    public required ImmutableArray<PhaseDefinition> Phases { get; init; }
}
