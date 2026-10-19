// Event contracts for the Competition aggregate — docs/aggregate-roots.md §3.
//
// The setup and shape of one event: its field, its rulebook copy, and its
// phase/round/task-round/group schedule. Created up front (CompetitionCreated
// + PhaseDrawn) and only lightly mutated afterwards — register or withdraw a
// competitor, accept or reject the draw, append a reflight group, assign a
// group's field spots, complete / annul / reopen a task-round, amend the
// rules, bind a parameter, declare or correct the instruments in use,
// finalise, record a penalty, record a reflight ruling, record a tie-break
// outcome, define scoring teams
// and protection groups with their memberships, configure team
// classification and, since authentication-and-authorisation.md WI-4, the
// capture policy, plus the back-to-back flying policy. Twenty-eight events
// total, mirroring aggregate-roots.md §3's
// mutation list one-for-one plus teams-mvp.md's seven plus
// tape-points-landing-seeds.md WI-3's declaration pair.
//
// Event payloads reuse Domain's own value-object records (AdoptedRules,
// RulesAmendment, ParameterBinding, Finalisation, Competitor, Group, Round,
// Penalty, ReflightRuling) directly rather than redefining their shapes —
// those types are already immutable value objects with no Marten dependency,
// so wrapping them again here would just be duplication (LADR-0001 §4).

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

/// <summary>
/// The creation event: field, rounds and adopted rulebook are set up
/// separately (CompetitorRegistered, PhaseDrawn), so this event alone folds to
/// a Competition with an empty field and no phases yet — a transient state a
/// command handler, not this fold, is responsible for not leaving exposed.
/// </summary>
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

/// <summary>One person's registration into the field (aggregate-roots.md §3's field-freeze note).</summary>
public sealed record CompetitorRegistered(
    Competitor Competitor,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>Leaves the draw intact — the competitor's entries simply never occur.</summary>
public sealed record CompetitorWithdrawn(
    CompetitorId CompetitorRef,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>
/// One audit-only advisory recorded alongside an outcome — originally the
/// SHOULD-level minimum breach a draw was prescribed (or generated) through
/// rather than refused for (kanban/in-progress
/// /should-level-minima-warn-dont-refuse.md WI-2), now the generic carrier for
/// <see cref="Soarscore.Domain.Result{T}.Advisories"/> as well
/// (kanban/completed/ui_protect-scoring-team.md WI-1). Exactly like
/// <see cref="PhaseDrawn.PrescribedBy"/>: the decide computes one entry, the
/// fold retains them where the outcome is persisted, and the log keeps the
/// trace. <see cref="Code"/> names the gate or skipped work; <see cref="Message"/>
/// is human-readable fallback text. <see cref="Subjects"/> optionally carries
/// the machine-readable identity the advisory is about, so a client can render
/// its own wording without parsing the message.
/// </summary>
public sealed record Advisory(
    string Code,
    string Message,
    IReadOnlyList<AdvisorySubject>? Subjects = null);

/// <summary>
/// Optional machine-readable identity an advisory is about. <see cref="Kind"/>
/// is a closed vocabulary token (<c>"competitor"</c>); <see cref="Id"/> is the
/// referenced entity's id. Null/absent on every advisory that is not about a
/// specific entity, which keeps existing payloads byte-identical.
/// </summary>
public sealed record AdvisorySubject(string Kind, Guid Id);

/// <summary>
/// The whole round/task-round/group schedule for one phase, drawn atomically
/// and appended — "created up front", per aggregate-roots.md §3.
/// </summary>
/// <param name="PrescribedBy">Set when the schedule was prescribed explicitly (imported realised draw) rather than generated by the pairing algorithm; audit-only, never branched on.</param>
/// <param name="Warnings">SHOULD-level minimum breaches prescribed through with a recorded warning (WI-2 above); null (absent) on every shall-hard path and every pre-WI-2 payload. Nullable, the <see cref="PhaseDrawn.PrescribedBy"/> precedent: System.Text.Json cannot serialise a default ImmutableArray, so an ImmutableArray-with-default here would throw on every draw that carries no warning — null omits the property entirely (WhenWritingNull) and the fold normalises it to empty.</param>
public sealed record PhaseDrawn(
    int PhaseOrdinal,
    PhaseType Type,
    Draw Draw,
    ImmutableArray<Round> Rounds,
    DateTimeOffset At,
    string? PrescribedBy = null,
    IReadOnlyList<Advisory>? Warnings = null) : CompetitionEvent;

/// <summary>
/// A reflight group appended to an existing task-round.
/// <paramref name="Reason"/> records the entitlement basis (collision,
/// hindrance, timing failure — F5J 5.5.11.6 b); audit-only, exactly like
/// TaskRoundAnnulled's.
/// </summary>
public sealed record ReflightGroupAppended(
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    Group Group,
    string Reason,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>
/// The CD asserting that this task-round's scores are in and settled — never a
/// side effect of anything, and never inferred from the field
/// (kanban/completed/task-round-lifecycle.md, "The governing principle").
/// Reversible by <see cref="TaskRoundReopened"/>, which is what lets it close
/// score capture without ever locking a late score out for good.
/// </summary>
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

/// <summary>
/// Returns a Complete or Annulled task-round to Drawn, so a score that arrives
/// late is accepted rather than refused — NFR-4, and the reason completion is
/// allowed to close capture at all. <paramref name="Reason"/> is carried for
/// audit only, not folded: TaskRoundAnnulled's precedent, so a reopening is an
/// auditable act rather than a silent write.
/// </summary>
public sealed record TaskRoundReopened(
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    string Reason,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>
/// The CD standing behind the drawn schedule — glossary: "once accepted, the
/// competition can begin". Moves the named phase's Draw.Status to "accepted";
/// the field freeze (D6) and CompetitionSetup parameter freeze (D7) key off
/// this state, and Entry opening gates on it (D4).
/// </summary>
public sealed record DrawAccepted(int PhaseOrdinal, DateTimeOffset At) : CompetitionEvent;

/// <summary>
/// The CD sending the draw back — a rejected phase is removed from the fold
/// (Phases holds only live phases, decision D2), which is what lets the draw
/// decide functions (DrawPhase, PrescribeDraw) address the replacement draw
/// correctly without any edit. Reason is carried for audit only —
/// TaskRoundAnnulled's precedent; the log keeps every rejected draw even though
/// the fold forgets them.
/// </summary>
public sealed record DrawRejected(int PhaseOrdinal, string Reason, DateTimeOffset At) : CompetitionEvent;

/// <summary>Appends a corrected definition, applied retroactively across the whole competition.</summary>
public sealed record RulesAmended(RulesAmendment Amendment) : CompetitionEvent;

/// <summary>Records one choice the class left open, when it was made and by whom.</summary>
public sealed record ParameterBound(ParameterBinding Binding) : CompetitionEvent;

/// <summary>
/// The competition's declared set of instruments in use — possibly empty —
/// each binding a reading scale to a named metric
/// (kanban/completed/tape-points-landing-seeds.md WI-3, owner decision 3).
/// Replaced whole by <see cref="InstrumentDeclarationCorrected"/>; the log
/// keeps every declaration.
/// </summary>
public sealed record InstrumentsDeclared(InstrumentDeclaration Declaration) : CompetitionEvent;

/// <summary>
/// A corrected declaration, replacing the set whole and applying
/// retroactively by re-derivation — the RulesAmendment shape, retaining
/// reason, author and time.
/// </summary>
public sealed record InstrumentDeclarationCorrected(InstrumentDeclarationCorrection Correction) : CompetitionEvent;

/// <summary>
/// Covers both phase- and competition-scope finalisation — Finalisation.Scope
/// already discriminates, so no need for two event types.
/// </summary>
public sealed record Finalised(Finalisation Finalisation) : CompetitionEvent;

/// <summary>TaskRound/Competition scope only — Flight/Entry-scoped penalties live on the Entry aggregate.</summary>
public sealed record PenaltyRecorded(Penalty Penalty) : CompetitionEvent;

/// <summary>
/// The CD settling which score counts where the class rulebook is silent
/// (<see cref="ReflightSelection.UndefinedRequiresRuling"/> — F3B Task C, F5L,
/// NZ.3.12.5 l; reflight-scoring-rulings.md). Superseding rulings accumulate —
/// the log keeps every decision, and last-logged wins at lookup time (RR3).
/// </summary>
public sealed record ReflightRulingRecorded(ReflightRuling Ruling) : CompetitionEvent;

/// <summary>
/// The CD's recorded resolution of one tie group whose ladder halted on an
/// operational or UndefinedRequiresRuling rung (operational-tie-break-resolution
/// story D1/D3). Superseding outcomes accumulate — the log keeps every
/// decision, and last-logged wins at lookup time (D4), the ReflightRulingRecorded
/// precedent.
/// </summary>
public sealed record TieBreakOutcomeRecorded(TieBreakOutcome Outcome) : CompetitionEvent;

/// <summary>
/// The CD (or a consuming setup UI) assigning one group's field spots for a
/// task-round. Whole-replacement semantics: the payload is the complete
/// mapping and replaces whatever was there (decision D3 — re-assignment is
/// ordinary field operations; the audit trail is the stream). Assigned to
/// the group by Id; spots are venue-interpreted labels (D1), validated
/// against the group's live membership by the decide function.
/// </summary>
public sealed record GroupSpotsAssigned(
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    GroupId GroupRef,
    ImmutableArray<GroupSpot> Spots,
    DateTimeOffset At) : CompetitionEvent;

// Team events — teams-mvp.md WI-3. Scoring-team commands and protection-group
// commands are deliberately separate event kinds: the two memberships are
// independent (one scoring team per competitor, many protection groups), and
// the draw never sees scoring teams.

/// <summary>
/// One scoring team defined for this competition. No draw gate ever — the
/// draw never sees scoring teams (owner decision 6).
/// </summary>
public sealed record ScoringTeamDefined(
    ScoringTeam Team,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>
/// A competitor's scoring-team membership, with its contribution eligibility.
/// Whole-replacement fold semantics for the named competitor: the decide
/// function guarantees a different-team assignment is refused, so the only
/// re-assignment is the eligibility correction on the SAME team.
/// </summary>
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

/// <summary>
/// Per-competition capture policy configured — authentication-and-authorisation.md
/// WI-4 (D10). Replaced whole — last-wins, the log is the audit trail (the
/// TeamClassificationConfigured precedent). Reconfiguration is allowed at any
/// time, including mid-contest: it changes *who may enter*, never *what has
/// been entered*.
/// </summary>
public sealed record CapturePolicyConfigured(
    CapturePolicy Policy,
    DateTimeOffset At) : CompetitionEvent;

/// <summary>
/// Per-competition back-to-back flying policy — whether the generated draw
/// must keep pilots out of the last group of one round and the first group
/// of the next. Replaced whole — last-wins, the log is the audit trail (the
/// TeamClassificationConfigured precedent). Reconfiguration is allowed at any
/// time before the draw; it shapes the next generated draw, never a draw
/// already made. Prescribed draws are unaffected: an imported schedule is
/// reproduced verbatim.
/// </summary>
public sealed record BackToBackPolicyConfigured(
    bool AllowBackToBacks,
    DateTimeOffset At) : CompetitionEvent;
