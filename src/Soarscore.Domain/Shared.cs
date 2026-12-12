// Value shapes embedded unchanged by two aggregates (Competition and Entry), so owned by neither.
// Ids are `readonly record struct XId(Guid)` minted with `Guid.CreateVersion7()`.

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain;

/// <summary>
/// Marker on the event-union bases, so that <c>IEventStore</c> has a typed signature instead of
/// <see cref="object"/>.
/// </summary>
[SuppressMessage("Design", "CA1040:Avoid empty interfaces",
    Justification = "Deliberate compile-time marker (WI-3): constrains IEventStore<TEvent> to our five event-union bases. A generic type constraint requires an interface or class — the attribute alternative CA1040 suggests is structurally unavailable here.")]
public interface IDomainEvent;

/// <summary>
/// A recorded infraction, never a derived deduction. <see cref="PenaltyScope"/> says whether it
/// is a Competition's (TaskRound/Competition) or an Entry's (Flight/Entry).
/// </summary>
public sealed record Penalty
{
    /// <summary>
    /// The class-declared infraction. Null only on a discretionary penalty,
    /// which is not declared by the class (<see cref="Discretionary"/>).
    /// </summary>
    public string? InfractionType { get; init; }

    public required PenaltyScope Scope { get; init; }

    /// <summary>
    /// Effect and amount of a discretionary penalty the Contest Director sizes (C.19.1); null on a
    /// declared penalty, and set together with <see cref="Reason"/>.
    /// </summary>
    public PenaltyEffectSpec? Discretionary { get; init; }

    /// <summary>
    /// The recorder's own words for a discretionary penalty. Required when
    /// <see cref="Discretionary"/> is set, forbidden otherwise.
    /// </summary>
    public string? Reason { get; init; }

    /// <summary>
    /// The launch it was observed on: required at Flight scope, forbidden at Entry scope, optional on a
    /// declared TaskRound or Competition penalty (with <see cref="TaskRound"/>).
    /// </summary>
    public int? FlightSequence { get; init; }

    /// <summary>
    /// Who recorded it, when the client supplies it; never required and never enforced against a role.
    /// </summary>
    public string? By { get; init; }

    /// <summary>
    /// The competitor penalised: required on a Competition's penalty and forbidden on an Entry's,
    /// which is already scoped to one.
    /// </summary>
    public CompetitorId? CompetitorRef { get; init; }

    /// <summary>
    /// The task-round of the infraction; required on a declared TaskRound or Competition penalty that
    /// deducts or zeroes, since a zero acts on it.
    /// </summary>
    public TaskRoundCoordinate? TaskRound { get; init; }
}

public enum PenaltyScope { Flight, Entry, TaskRound, Competition }

/// <summary>
/// A CD's ruling, where the rulebook is silent, on which attempt counts: Replacement or BetterOf only.
/// Recorded, never derived, and valid before any entry is captured.
/// </summary>
public sealed record ReflightRuling
{
    public required TaskRoundCoordinate TaskRound { get; init; }

    public required CompetitorId CompetitorRef { get; init; }

    public required ReflightSelection Selection { get; init; }

    /// <summary>The recorded basis for the ruling — a substantive record, not an audit breadcrumb.</summary>
    public required string Reason { get; init; }

    /// <summary>Who ruled, when the client supplies it — optional, never required. Penalty.By precedent.</summary>
    public string? By { get; init; }

    public required DateTimeOffset At { get; init; }
}

/// <summary>
/// The CD's recorded resolution of a halted tie group; inert where it matches none.
/// </summary>
public sealed record TieBreakOutcome
{
    /// <summary>0-based positional index into the class's phase list — the PhaseDrawn / TaskRoundCoordinate convention. Always 0 today.</summary>
    public required int PhaseOrdinal { get; init; }

    public required TieBreakDirective Directive { get; init; }

    /// <summary>The group's resolved ordering: every member exactly once, dense skip-ahead from 1, equal places for recorded ties (D1).</summary>
    public required ImmutableArray<TieBreakOutcomePlacing> Placings { get; init; }

    /// <summary>What was flown (task, scoresheet) or the ruling's basis — substantive, ReflightRuling.Reason precedent.</summary>
    public required string Reason { get; init; }

    /// <summary>Who recorded it, when the client supplies it — optional. Penalty.By precedent.</summary>
    public string? By { get; init; }

    public required DateTimeOffset At { get; init; }
}

public sealed record TieBreakOutcomePlacing(CompetitorId CompetitorRef, int PlaceInGroup);

/// <summary>
/// Addresses a task-round without referencing the Competition aggregate. PhaseOrdinal is 0-based;
/// RoundOrdinal and TaskRoundOrdinal are 1-based.
/// </summary>
public sealed record TaskRoundCoordinate(int PhaseOrdinal, int RoundOrdinal, int TaskRoundOrdinal);
