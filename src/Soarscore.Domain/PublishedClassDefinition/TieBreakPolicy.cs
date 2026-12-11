// Tie-break rungs, as a closed hierarchy rather than a sort-key list: comparators narrow a tie,
// while directives such as "fly more" halt evaluation, share the places and surface the requirement.

using System.Text.Json.Serialization;

namespace Soarscore.Domain.PublishedClassDefinition;

/// <summary>
/// One rung of a phase's tie-break ladder, after the core-owned rung 1 (score, descending);
/// see <see cref="PhaseDefinition.TieBreaks"/> for the ladder semantics.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$kind")]
[JsonDerivedType(typeof(BestDroppedScore), "bestDroppedScore")]
[JsonDerivedType(typeof(QualifyingPosition), "qualifyingPosition")]
[JsonDerivedType(typeof(AdditionalFullRound), "additionalFullRound")]
[JsonDerivedType(typeof(TieBreakFlyoff), "tiebreakFlyoff")]
[JsonDerivedType(typeof(ClassificationRounds), "classificationRounds")]
[JsonDerivedType(typeof(EqualPlaces), "equalPlaces")]
[JsonDerivedType(typeof(UndefinedRequiresRuling), "undefinedRequiresRuling")]
public abstract record TieBreakDirective
{
    private protected TieBreakDirective() { }
}

/// <summary>
/// The single best dropped round score wins, not the sum of drops (F3K.10.2 / 5.5.10.17: "the best
/// dropped score defines the ranking"). Aggregate penalties are not applied to it.
/// </summary>
public sealed record BestDroppedScore : TieBreakDirective;

/// <summary>
/// The better placing in the earlier phase <see cref="SourcePhaseOrdinal"/> wins (F3J.11.4 /
/// 5.5.11.13 h: position in the qualifying rounds); adoption requires a strictly lower ordinal.
/// </summary>
public sealed record QualifyingPosition : TieBreakDirective
{
    public required int SourcePhaseOrdinal { get; init; }
}

/// <summary>The tied competitors fly one additional full round of all the class's tasks (F3B.2.8).</summary>
public sealed record AdditionalFullRound : TieBreakDirective;

/// <summary>
/// A separate fly-off for the tied competitors, on one task the CD defines (F3K.10.2 / 5.5.10.17);
/// distinct from the class's regular fly-off phase.
/// </summary>
public sealed record TieBreakFlyoff : TieBreakDirective;

/// <summary>
/// More rounds of the class's task are flown until the ties break (F3F.1.13). Its "five best scores"
/// scoping is not modelled: it only guides how the contest is run.
/// </summary>
public sealed record ClassificationRounds : TieBreakDirective;

/// <summary>
/// Ties are never broken: the group shares the place and nothing is pending (NZ rules state no
/// tie-break, ruled as equal places). Never mixed with other rungs.
/// </summary>
public sealed record EqualPlaces : TieBreakDirective;

/// <summary>
/// The rulebook is silent (F5L 5.5.12.12, C.15.6.1): places are shared, a CD ruling is required and
/// no countback applies. Never mixed with stated rungs.
/// </summary>
public sealed record UndefinedRequiresRuling : TieBreakDirective;
