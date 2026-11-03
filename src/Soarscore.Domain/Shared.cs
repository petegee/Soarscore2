// Shared-kernel value types — docs/aggregate-roots.md,
// docs/soaring-domain-class-diagram.md §1.
//
// Everything that identifies one aggregate root (PersonId, CompetitionId,
// EntryId) or one of its own entities (CompetitorId, GroupId — both inside
// Competition) now lives beside that aggregate's own type, not here — see
// People/Person.cs, Competitions/Competition.cs, Entries/Entry.cs. What's
// left is Penalty/PenaltyScope: a value shape embedded, unchanged, by TWO
// aggregates (Competition, scoped to TaskRound/Competition, and Entry, scoped
// to Flight/Entry — aggregate-roots.md §3/§4), so it belongs to neither one
// exclusively. LADR-0003 "Domain primitives" still governs the id shape
// wherever an id is minted: `readonly record struct XId(Guid)`,
// `Guid.CreateVersion7()`.

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain;

/// <summary>
/// Marker implemented by the five event-union bases (PersonEvent,
/// CompetitionEvent, EntryEvent, ClassDefinitionEvent, PilotGroupEvent) so that
/// <c>IEventStore</c> (Soarscore.Application, WI-3) has a typed signature
/// instead of <see cref="object"/>. No members: it exists only to close the
/// port's generic surface over "one of our event types", and touches none of
/// the `[JsonPolymorphic]`/`$kind` machinery those five bases already carry.
/// </summary>
[SuppressMessage("Design", "CA1040:Avoid empty interfaces",
    Justification = "Deliberate compile-time marker (WI-3): constrains IEventStore<TEvent> to our five event-union bases. A generic type constraint requires an interface or class — the attribute alternative CA1040 suggests is structurally unavailable here.")]
public interface IDomainEvent;

/// <summary>
/// A recorded infraction, not a derived deduction (high-level-architecture.md,
/// "Penalties are recorded infractions only"). The same shape is held on
/// Competition, scoped to TaskRound/Competition, and on Entry, scoped to
/// Flight/Entry (aggregate-roots.md §3/§4) — PenaltyScope's four values say
/// which pairing a given instance uses, not which aggregate it lives in.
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
    /// The effect and amount of a discretionary penalty: an infraction the
    /// class does not declare, sized by the Contest Director (C.19.1). Null on
    /// every declared penalty. Set together with <see cref="Reason"/>.
    /// </summary>
    public PenaltyEffectSpec? Discretionary { get; init; }

    /// <summary>
    /// The recorder's own words for a discretionary penalty. Required when
    /// <see cref="Discretionary"/> is set, forbidden otherwise.
    /// </summary>
    public string? Reason { get; init; }

    /// <summary>
    /// The flight attempt (launch sequence number) this penalty was observed on.
    /// Required when <see cref="Scope"/> is <see cref="PenaltyScope.Flight"/>.
    /// Forbidden for all other scopes. This makes the implementation match the
    /// glossary: "attached to ... a particular flight" (soaring-domain-glossary.md).
    /// </summary>
    public int? FlightSequence { get; init; }

    /// <summary>
    /// Who recorded the infraction, when the client supplies it — optional,
    /// never required (clients are not forced to collect it; recorded, never
    /// enforced on anyone's role). Mirrors <see cref="Entries.Annulment.By"/> /
    /// <see cref="Entries.Amendment.By"/> precedent.
    /// </summary>
    public string? By { get; init; }

    /// <summary>
    /// The competitor the penalty is against — meaningful only at
    /// TaskRound/Competition scope (the Entry aggregate's own penalties are
    /// already scoped to the Entry that holds them). Enforced by the decide
    /// functions: <c>RecordPenalty</c> on Competition requires it, on Entry
    /// forbids it.
    /// </summary>
    public CompetitorId? CompetitorRef { get; init; }

    /// <summary>
    /// The reporting coordinate the rules ask to list the deduction against
    /// (F3B.1.7.b: "listed on the score sheet of the round in which the
    /// penalisation was applied"). Recorded when supplied, validated for
    /// existence, and read by nothing yet — no score-sheet report exists.
    /// </summary>
    public TaskRoundCoordinate? TaskRound { get; init; }
}

public enum PenaltyScope { Flight, Entry, TaskRound, Competition }

/// <summary>
/// A CD's recorded answer to the question the class rulebook leaves silent
/// (<see cref="ReflightSelection.UndefinedRequiresRuling"/>): which of this
/// competitor's two attempts for one task-round counts. Selection is
/// Resolution-shaped only — Replacement or BetterOf; NotPermitted asserts the
/// rulebook forbids and UndefinedRequiresRuling asserts it is silent, and
/// neither is a decision. Recorded, never derived (NFR-4): valid with no
/// entries yet captured. Kin to <see cref="ParameterBinding"/>, not to an
/// Entry Annulment — it fills what the class left open, chosen at competition
/// time (reflight-scoring-rulings.md).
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
/// The CD's recorded resolution of one tie group whose ladder halted on an
/// operational or UndefinedRequiresRuling rung (operational-tie-break-resolution
/// story D1/D3). Kin to ReflightRuling: recorded, never derived; consumed by
/// the ranking engine where it matches a halted group, inert where it does
/// not (D4).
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
/// The same ordinal triple <see cref="Entries.EntryOpened"/> already carries,
/// addressing a task-round without a reference into the Competition aggregate.
/// A value object, not a domain concept (soaring-domain-glossary.md names
/// nothing for it); PhaseOrdinal is 0-based at draw time, RoundOrdinal and
/// TaskRoundOrdinal 1-based, matching <see cref="Entries.Entry"/>'s own fields.
/// </summary>
public sealed record TaskRoundCoordinate(int PhaseOrdinal, int RoundOrdinal, int TaskRoundOrdinal);
