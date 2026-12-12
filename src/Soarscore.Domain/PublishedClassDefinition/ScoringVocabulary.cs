// Closed scoring vocabulary: no subtype names a discipline concept (a landing table is a LookupTerm over a distance metric).
// The `$kind` discriminator is hand-written: one that shadows a real property emits both keys and fails only on read back.

using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Soarscore.Domain.PublishedClassDefinition;

// --------------------------------------------------------------- measurements

/// <summary>A number or a flag; the rules require plain observations as well as quantities.</summary>
public sealed record MeasuredValue
{
    public required MeasuredKind Kind { get; init; }

    public decimal? Number { get; init; }

    public bool? Flag { get; init; }

    public static MeasuredValue Of(decimal n) => new() { Kind = MeasuredKind.Number, Number = n };

    public static MeasuredValue Of(bool f) => new() { Kind = MeasuredKind.Flag, Flag = f };
}

public sealed record Rounding(RoundingMode Mode, decimal Precision);

public sealed record MetricDefinition
{
    public required string Name { get; init; }

    public required MeasuredKind Kind { get; init; }

    public string? Unit { get; init; }

    /// <summary>A value the pilot nominates BEFORE releasing — a Poker target.</summary>
    public bool DeclaredBeforeLaunch { get; init; }

    /// <summary>Capture precision, 0..1: a Flag metric has nothing to round.</summary>
    public Rounding? Precision { get; init; }

    /// <summary>
    /// The value the metric resolves to when the flight records none and no amendment overrides it; a recorded value wins.
    /// Null means no assumption: an uncaptured declared metric yields a Pending flight result, never an error.
    /// </summary>
    public MeasuredValue? WhenNotRecorded { get; init; }

    /// <summary>
    /// Marks the one seconds-valued Number metric that is the flight's duration.
    /// Optional and additive; omitted from the canonical JSON when absent, so existing hashes are unchanged.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Duration { get; init; }
}

// ------------------------------------------------------------ flight selection

/// <summary>
/// `single` is exactly one attempt per round (unlike `last`, the final flight of many); `ladder` has a target that rises
/// only when reached. `last` and `all` carry no operand.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$kind")]
[JsonDerivedType(typeof(LastFlight), "last")]
[JsonDerivedType(typeof(SingleFlight), "single")]
[JsonDerivedType(typeof(AllFlights), "all")]
[JsonDerivedType(typeof(LastNFlights), "lastN")]
[JsonDerivedType(typeof(BestNFlights), "bestN")]
[JsonDerivedType(typeof(ExactlyNInOrder), "exactlyN")]
[JsonDerivedType(typeof(LadderFlights), "ladder")]
public abstract record FlightSelection
{
    private protected FlightSelection() { }
}

public sealed record LastFlight : FlightSelection;

/// <summary>
/// One attempt per round (F5J 5.5.11.5 b "only one attempt at each flight", F3F.1.5, NZ.3.6(a), F3K.11.12 one launch).
/// Capture enforces one launch, so it differs from <see cref="LastFlight"/> only in which rule the class states.
/// </summary>
public sealed record SingleFlight : FlightSelection;

public sealed record AllFlights : FlightSelection;

public sealed record LastNFlights(int Count) : FlightSelection;

public sealed record BestNFlights : FlightSelection
{
    public required int Count { get; init; }

    /// <summary>
    /// Null ranks by SCORE (F3K.11.5, Poker: an achieved target credits the target). Set, it ranks by that metric's raw value:
    /// F3K.11.8 assigns targets to the four longest flights, so ranking those by score would be circular.
    /// </summary>
    public string? RankByMetric { get; init; }

    public TargetAssignment Targets { get; init; } = TargetAssignment.None;

    /// <summary>
    /// In the units of the metric the score term consumes, not points; each flight's metric is clamped to its target.
    /// Under AnyOrder the longest scoring flight takes the largest target; index pairing would give 333 where F3K.11.8 states 569.
    /// </summary>
    public ImmutableArray<decimal> TargetValues { get; init; } = [];
}

public sealed record ExactlyNInOrder : FlightSelection
{
    public required int Count { get; init; }

    /// <summary>
    /// Can only ever be InOrder, since the subtype's name is that statement — a
    /// redundant field, kept because the wire format carries it.
    /// </summary>
    public TargetAssignment Targets { get; init; } = TargetAssignment.InOrder;

    public ImmutableArray<decimal> TargetValues { get; init; } = [];
}

/// <summary>
/// Flights are read in capture order against a target from <see cref="StartTarget"/> that rises by <see cref="Step"/> only
/// when reached: a reaching flight is selected and scores the target, a miss is not; selection stops after Count flights.
/// </summary>
public sealed record LadderFlights : FlightSelection
{
    public required decimal StartTarget { get; init; }

    public required decimal Step { get; init; }

    public required int Count { get; init; }
}

// ------------------------------------------------------------------ predicates

/// <summary>
/// Three subtypes make "exactly one of leaf comparison, recordedness, allOf" unrepresentable rather than checked.
/// There is no anyOf: every multi-condition site is a conjunction.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$kind")]
[JsonDerivedType(typeof(Comparison), "comparison")]
[JsonDerivedType(typeof(AllOf), "allOf")]
[JsonDerivedType(typeof(IsRecorded), "isRecorded")]
public abstract record Predicate
{
    private protected Predicate() { }
}

public sealed record Comparison : Predicate
{
    public required string LeftMetricRef { get; init; }

    public required Comparator Op { get; init; }

    /// <summary>Exactly one of RightMetricRef / RightValue is populated.</summary>
    public string? RightMetricRef { get; init; }

    public MeasuredValue? RightValue { get; init; }
}

public sealed record AllOf : Predicate
{
    /// <summary>2..* — a one-element conjunction is a wrapper around its own child.</summary>
    public required ImmutableArray<Predicate> Children { get; init; }
}

/// <summary>
/// True iff the flight's measurements carry the named metric (5.5.11.7 e "the AMRT does not record any Start Height data").
/// Legal only inside flightValidWhen.
/// </summary>
public sealed record IsRecorded : Predicate
{
    public required string MetricRef { get; init; }
}

// ---------------------------------------------------------------- score terms

/// <summary>
/// Bands are CUMULATIVE over (metric − PiecewiseTerm.origin): 1 pt/s to 600 s then −1 pt/s scores 599 at 601 s.
/// From/To null are unbounded below/above; both accept a ParameterRef.
/// </summary>
public sealed record Band(NumberOrParam? From, NumberOrParam? To, decimal RatePerUnit);

/// <summary>UpTo null is unbounded; legal only on the last row.</summary>
public sealed record LookupRow(decimal? UpTo, decimal Points);

/// <summary>
/// Five kinds with disjoint payloads. The base is attribute-free: the stage a term lands at belongs to the list holding it,
/// so a nested then/else branch can vary it independently of its parent.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$kind")]
[JsonDerivedType(typeof(RateTerm), "rate")]
[JsonDerivedType(typeof(LookupTerm), "lookup")]
[JsonDerivedType(typeof(PiecewiseTerm), "piecewise")]
[JsonDerivedType(typeof(ConstantTerm), "constant")]
[JsonDerivedType(typeof(ConditionalTerm), "conditional")]
public abstract record ScoreTerm
{
    private protected ScoreTerm() { }
}

public sealed record RateTerm : ScoreTerm
{
    public required string MetricRef { get; init; }

    public required decimal Rate { get; init; }

    /// <summary>Clamps the METRIC consumed, not the points produced.</summary>
    public NumberOrParam? Cap { get; init; }

    /// <summary>PerTask clamps this term's contributions summed across the selected flights (F4a).</summary>
    public CapScope CapScope { get; init; } = CapScope.PerFlight;
}

public sealed record LookupTerm : ScoreTerm
{
    public required string MetricRef { get; init; }

    /// <summary>1..*, ascending, at most one unbounded row and it is last.</summary>
    public required ImmutableArray<LookupRow> Rows { get; init; }
}

public sealed record PiecewiseTerm : ScoreTerm
{
    public required string MetricRef { get; init; }

    /// <summary>Null means 0. Bands are evaluated over (metric − origin).</summary>
    public NumberOrParam? Origin { get; init; }

    /// <summary>1..*, cumulative, ordered; adjacent bands must meet.</summary>
    public required ImmutableArray<Band> Bands { get; init; }
}

public sealed record ConstantTerm : ScoreTerm
{
    /// <summary>Signed: a negative constant is a flat derived deduction (F3J's −30 overfly).</summary>
    public required decimal Value { get; init; }
}

public sealed record ConditionalTerm : ScoreTerm
{
    public required Predicate When { get; init; }

    public required ScoreTerm Then { get; init; }

    /// <summary>Absent contributes 0 to the sum. Three F5K terms need a real one.</summary>
    public ScoreTerm? Else { get; init; }
}

// --------------------------------------------------------------- task operands

public sealed record TaskTiming
{
    public required WorkingTimeKind Kind { get; init; }

    /// <summary>
    /// Populated iff Kind is Fixed; under UntilAllFlightsComplete the round ends when the last flight does. Seconds.
    /// </summary>
    public NumberOrParam? WorkingTime { get; init; }

    /// <summary>Seconds.</summary>
    public NumberOrParam? PreparationTime { get; init; }

    /// <summary>Unset means the task limits launches not at all — half the corpus.</summary>
    public NumberOrParam? MaxLaunches { get; init; }
}

/// <summary>
/// Optional: absent says the class does not group-score at all, where a parameterised minPerGroup leaves only the size open.
/// `minPerGroup 1` would be a fabricated rule and would tell the draw a group of one is acceptable.
/// </summary>
public sealed record GroupConstraint
{
    public required NumberOrParam MinPerGroup { get; init; }

    /// <summary>Unset means no group is annulled for want of valid results.</summary>
    public int? MinValidResults { get; init; }

    /// <summary>
    /// The rulebook modal verb behind <see cref="MinPerGroup"/>; null is Shall (hard refusal), Should warns (F5J 5.5.11.8.1 a "should").
    /// Held on the constraint, not the parameter: a ParameterRef minimum inherits the class's hardness when resolved.
    /// </summary>
    public MinEnforcement? MinEnforcement { get; init; }
}

/// <summary>
/// Optional: absent means the task does not normalise and rounds aggregate raw points.
/// No normalisation leaves scores unchanged, so absence is the only truthful encoding.
/// </summary>
public sealed record Normalisation
{
    public required NormalisationDirection Direction { get; init; }

    public required int WinnerScore { get; init; }

    /// <summary>0..1: F3B, F5J and F5L state no normalised precision.</summary>
    public Rounding? Round { get; init; }
}
