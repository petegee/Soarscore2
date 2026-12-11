// Event contracts for the Competition aggregate. Payloads reuse Domain's immutable value
// objects directly rather than redefining their shapes.

using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Competitions;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$kind")]
[JsonDerivedType(typeof(CompetitionCreated), "competitionCreated")]
[JsonDerivedType(typeof(CompetitorRegistered), "competitorRegistered")]
[JsonDerivedType(typeof(CompetitorWithdrawn), "competitorWithdrawn")]
[JsonDerivedType(typeof(PhaseDrawn), "phaseDrawn")]
[JsonDerivedType(typeof(ReflightGroupAppended), "reflightGroupAppended")]
[JsonDerivedType(typeof(TaskRoundCompleted), "taskRoundCompleted")]
[JsonDerivedType(typeof(TaskRoundAnnulled), "taskRoundAnnulled")]
[JsonDerivedType(typeof(TaskRoundReopened), "taskRoundReopened")]
[JsonDerivedType(typeof(DrawAccepted), "drawAccepted")]
[JsonDerivedType(typeof(DrawRejected), "drawRejected")]
[JsonDerivedType(typeof(RulesAmended), "rulesAmended")]
[JsonDerivedType(typeof(ParameterBound), "parameterBound")]
[JsonDerivedType(typeof(InstrumentsDeclared), "instrumentsDeclared")]
[JsonDerivedType(typeof(InstrumentDeclarationCorrected), "instrumentDeclarationCorrected")]
[JsonDerivedType(typeof(Finalised), "finalised")]
[JsonDerivedType(typeof(PenaltyRecorded), "penaltyRecorded")]
[JsonDerivedType(typeof(ReflightRulingRecorded), "reflightRulingRecorded")]
[JsonDerivedType(typeof(TieBreakOutcomeRecorded), "tieBreakOutcomeRecorded")]
[JsonDerivedType(typeof(GroupSpotsAssigned), "groupSpotsAdded")]
[JsonDerivedType(typeof(ScoringTeamDefined), "scoringTeamDefined")]
[JsonDerivedType(typeof(ScoringTeamMembershipAssigned), "scoringTeamMembershipAssigned")]
[JsonDerivedType(typeof(ScoringTeamMembershipCleared), "scoringTeamMembershipCleared")]
[JsonDerivedType(typeof(ProtectionGroupDefined), "protectionGroupDefined")]
[JsonDerivedType(typeof(ProtectionGroupMemberAdded), "protectionGroupMemberAdded")]
[JsonDerivedType(typeof(ProtectionGroupMemberRemoved), "protectionGroupMemberRemoved")]
[JsonDerivedType(typeof(TeamClassificationConfigured), "teamClassificationConfigured")]
[JsonDerivedType(typeof(CapturePolicyConfigured), "capturePolicyConfigured")]
[JsonDerivedType(typeof(BackToBackPolicyConfigured), "backToBackPolicyConfigured")]
public abstract record CompetitionEvent : IDomainEvent
{
    private protected CompetitionEvent() { }
}

/// <summary>Folds to a Competition with an empty field and no phases; the command handler
/// must not leave that state exposed.</summary>
public sealed record CompetitionCreated(
    CompetitionId Id,
    string Name,
    string Location,
    DateOnly StartDate,
    DateOnly EndDate,
    string EvaluatorVersion,
    AdoptedRules AdoptedRules,
    DateTimeOffset At,
    PersonId? OrganiserRef = null) : CompetitionEvent;

/// <summary>One person's registration into the field.</summary>
public sealed record CompetitorRegistered(
    Competitor Competitor,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>Leaves the draw intact — the competitor's entries simply never occur.</summary>
public sealed record CompetitorWithdrawn(
    CompetitorId CompetitorRef,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>An audit-only advisory recorded beside an outcome, also carried by
/// <see cref="Soarscore.Domain.Result{T}.Advisories"/>. <see cref="Subjects"/> lets clients word it.</summary>
public sealed record Advisory(
    string Code,
    string Message,
    IReadOnlyList<AdvisorySubject>? Subjects = null);

/// <summary>What an advisory is about: <see cref="Kind"/> is a closed token
/// (<c>"competitor"</c>). Absent unless about a specific entity.</summary>
public sealed record AdvisorySubject(string Kind, Guid Id);

/// <summary>One phase's whole schedule, drawn atomically. PrescribedBy is audit-only; Warnings is
/// nullable because System.Text.Json throws on a default ImmutableArray.</summary>
public sealed record PhaseDrawn(
    int PhaseOrdinal,
    PhaseType Type,
    Draw Draw,
    ImmutableArray<Round> Rounds,
    DateTimeOffset At,
    string? PrescribedBy = null,
    IReadOnlyList<Advisory>? Warnings = null) : CompetitionEvent;

/// <summary>A reflight group appended to a task-round. <paramref name="Reason"/> records the
/// entitlement basis (collision, hindrance, timing failure — F5J 5.5.11.6 b); audit-only.</summary>
public sealed record ReflightGroupAppended(
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    Group Group,
    string Reason,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>The CD asserting the scores are in; never inferred. Reversible by
/// <see cref="TaskRoundReopened"/>, so a late score is never locked out.</summary>
public sealed record TaskRoundCompleted(
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>
/// <paramref name="Reason"/> is carried for audit only — TaskRound itself has
/// no Reason field, this is not folded into the aggregate's shape.
/// </summary>
public sealed record TaskRoundAnnulled(
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    string Reason,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>Returns a task-round to Drawn so a late score is accepted.
/// <paramref name="Reason"/> is audit-only, not folded.</summary>
public sealed record TaskRoundReopened(
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    string Reason,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>The CD standing behind the draw: the field and setup parameters freeze, and
/// entries can open.</summary>
public sealed record DrawAccepted(int PhaseOrdinal, DateTimeOffset At) : CompetitionEvent;

/// <summary>The CD sending the draw back: the phase leaves the fold so a replacement can be
/// drawn. Reason is audit-only; the log keeps rejected draws.</summary>
public sealed record DrawRejected(int PhaseOrdinal, string Reason, DateTimeOffset At) : CompetitionEvent;

/// <summary>Appends a corrected definition, applied retroactively across the whole competition.</summary>
public sealed record RulesAmended(RulesAmendment Amendment) : CompetitionEvent;

/// <summary>Records one choice the class left open, when it was made and by whom.</summary>
public sealed record ParameterBound(ParameterBinding Binding) : CompetitionEvent;

/// <summary>The declared instruments in use, possibly empty. Replaced whole by
/// <see cref="InstrumentDeclarationCorrected"/>; the log keeps every declaration.</summary>
public sealed record InstrumentsDeclared(InstrumentDeclaration Declaration) : CompetitionEvent;

/// <summary>A corrected declaration replacing the set whole, retroactive by re-derivation.</summary>
public sealed record InstrumentDeclarationCorrected(InstrumentDeclarationCorrection Correction) : CompetitionEvent;

/// <summary>
/// Covers both phase- and competition-scope finalisation — Finalisation.Scope
/// already discriminates, so no need for two event types.
/// </summary>
public sealed record Finalised(Finalisation Finalisation) : CompetitionEvent;

/// <summary>TaskRound/Competition scope only — Flight/Entry-scoped penalties live on the Entry aggregate.</summary>
public sealed record PenaltyRecorded(Penalty Penalty) : CompetitionEvent;

/// <summary>The CD settling which score counts where the rulebook is silent (F3B Task C, F5L,
/// NZ.3.12.5 l). Rulings accumulate; the last logged wins.</summary>
public sealed record ReflightRulingRecorded(ReflightRuling Ruling) : CompetitionEvent;

/// <summary>The CD's resolution of a tie the ladder could not settle. Outcomes accumulate;
/// the last logged wins.</summary>
public sealed record TieBreakOutcomeRecorded(TieBreakOutcome Outcome) : CompetitionEvent;

/// <summary>The complete field-spot mapping for one group, replacing any earlier one;
/// the decide function validates it against live membership.</summary>
public sealed record GroupSpotsAssigned(
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    GroupId GroupRef,
    ImmutableArray<GroupSpot> Spots,
    DateTimeOffset At) : CompetitionEvent;

// The two team memberships are independent, hence separate event kinds.
/// <summary>One scoring team defined. No draw gate: the draw never sees scoring teams.</summary>
public sealed record ScoringTeamDefined(
    ScoringTeam Team,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>A membership with contribution eligibility, replacing the competitor's record;
/// only the same team can be re-assigned.</summary>
public sealed record ScoringTeamMembershipAssigned(
    ScoringTeamMembership Membership,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>Removes every scoring-team membership record for the competitor.</summary>
public sealed record ScoringTeamMembershipCleared(
    CompetitorId CompetitorRef,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>One protection group defined for this competition.</summary>
public sealed record ProtectionGroupDefined(
    ProtectionGroup Group,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>
/// One competitor added to one protection group — decide prevents duplicates,
/// so the fold adds unconditionally.
/// </summary>
public sealed record ProtectionGroupMemberAdded(
    ProtectionGroupMembership Membership,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>Filters the matching (competitor, group) membership pair.</summary>
public sealed record ProtectionGroupMemberRemoved(
    CompetitorId CompetitorRef,
    ProtectionGroupId GroupRef,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>
/// The classification policy, replaced whole — last-wins, the log is the
/// audit trail (ParameterBindings precedent).
/// </summary>
public sealed record TeamClassificationConfigured(
    TeamClassificationConfiguration Configuration,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>Replaced whole, last wins, at any time: it changes who may enter, never what
/// has been entered.</summary>
public sealed record CapturePolicyConfigured(
    CapturePolicy Policy,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>Replaced whole, last wins. Shapes the next generated draw only; prescribed
/// draws are unaffected.</summary>
public sealed record BackToBackPolicyConfigured(
    bool AllowBackToBacks,
    DateTimeOffset At) : CompetitionEvent;
