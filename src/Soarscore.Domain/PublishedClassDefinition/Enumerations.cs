// The closed enumerations. Where a subtype already states a fact (score terms, selections,
// score stages) no enum repeats it.

namespace Soarscore.Domain.PublishedClassDefinition;

public enum MeasuredKind { Number, Flag }

public enum ParameterBindingPoint { CompetitionSetup, BeforeFlying, PerRound }

public enum PhaseType { Preliminary, Flyoff }

public enum CompositionKind { FixedSequence, ChooseFromCatalogue }

public enum DropDimension { ByRound, ByTask }

public enum PromotionKind { TopN, TopPercent }

public enum FinalRankingKind { SinglePhase, LastPhaseReplaces, SplitByPromotion }

/// <summary>NotPermitted definitely grants no re-flight (NZ.3.13.1 h, NZ.3.15.1 h);
/// UndefinedRequiresRuling means the rulebook is silent and the CD must decide.</summary>
public enum ReflightSelection { Replacement, BetterOf, NotPermitted, UndefinedRequiresRuling }

public enum PenaltyEffect { DeductPoints, ZeroFlight, ZeroRound, ZeroTask, Disqualify }

public enum PenaltyAccrual { OncePerAttempt, PerOccurrence }

public enum TargetAssignment { None, AnyOrder, InOrder }

public enum CapScope { PerFlight, PerTask }

public enum Comparator { LessThan, LessOrEqual, GreaterThan, GreaterOrEqual, EqualTo }

public enum WorkingTimeKind { Fixed, UntilAllFlightsComplete }

public enum NormalisationDirection { HigherIsBetter, LowerIsBetter }

public enum RoundingMode { Truncate, HalfUp, Ceiling }

/// <summary>The rulebook's modal verb for a <see cref="GroupConstraint"/> minimum: Shall
/// refuses, Should warns through. Stated per class beside the number.</summary>
public enum MinEnforcement { Shall, Should }
