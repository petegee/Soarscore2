// The Competition aggregate — docs/aggregate-roots.md §3, cross-checked
// against docs/soaring-domain-class-diagram.md §1.
//
// The setup and shape of one event: its field, its rulebook copy, and its
// phase/round/task-round/group schedule. Created up front and only lightly
// mutated afterwards (register or withdraw a competitor, append a re-flight
// group, annul a task-round). It holds no live flight data — Entry
// (a separate aggregate, built elsewhere) references Group and Competitor by
// id from outside, which is what keeps high-concurrency scorer writes off
// this root.

using System.Collections.Immutable;
using System.Globalization;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;

namespace Soarscore.Domain.Competitions;

/// <summary>
/// <see cref="IParsable{TSelf}"/> so ASP.NET's Minimal API parameter binding
/// (<c>[AsParameters]</c> query records, e.g. GetCompetition) can bind this
/// straight from a query-string value — no Api-layer converter needed.
/// Mirrors People/Person.cs's PersonId.
/// </summary>
public readonly record struct CompetitionId(Guid Value) : IParsable<CompetitionId>
{
    public static CompetitionId New() => new(Guid.CreateVersion7());

    public static CompetitionId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse(string? s, IFormatProvider? provider, out CompetitionId result)
    {
        if (Guid.TryParse(s, provider, out var value))
        {
            result = new CompetitionId(value);
            return true;
        }

        result = default;
        return false;
    }

    public override string ToString() => Value.ToString();
}

/// <summary>
/// An entity inside this aggregate; referenced by id from the Entry aggregate.
/// <see cref="IParsable{TSelf}"/> so ASP.NET's Minimal API parameter binding
/// (<c>[AsParameters]</c> query records, e.g. FindEntries) can bind this
/// straight from a query-string value — mirrors CompetitionId above.
/// </summary>
public readonly record struct CompetitorId(Guid Value) : IParsable<CompetitorId>
{
    public static CompetitorId New() => new(Guid.CreateVersion7());

    public static CompetitorId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse(string? s, IFormatProvider? provider, out CompetitorId result)
    {
        if (Guid.TryParse(s, provider, out var value))
        {
            result = new CompetitorId(value);
            return true;
        }

        result = default;
        return false;
    }

    public override string ToString() => Value.ToString();
}

/// <summary>
/// An entity inside this aggregate; referenced by id from the Entry aggregate.
/// Group membership is not stored on the Group itself — it is the set of
/// Entries whose GroupRef points at it (aggregate-roots.md §3).
/// <see cref="IParsable{TSelf}"/> so ASP.NET's Minimal API parameter binding
/// (<c>[AsParameters]</c> query records, e.g. FindEntries) can bind this
/// straight from a query-string value — mirrors CompetitionId above.
/// </summary>
public readonly record struct GroupId(Guid Value) : IParsable<GroupId>
{
    public static GroupId New() => new(Guid.CreateVersion7());

    public static GroupId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse(string? s, IFormatProvider? provider, out GroupId result)
    {
        if (Guid.TryParse(s, provider, out var value))
        {
            result = new GroupId(value);
            return true;
        }

        result = default;
        return false;
    }

    public override string ToString() => Value.ToString();
}

public enum FinalisationScope { Phase, Competition }

public enum TaskRoundState { Drawn, InProgress, Complete, Annulled }

/// <summary>
/// A complete copy of the class definition, taken at creation, with the
/// source class and version it came from and the evaluator version that
/// interprets it. This is what scoring reads — never the library
/// CompetitionClass — so editing or retiring a library class cannot disturb
/// a running or finished event (soaring-domain-class-diagram.md, "The
/// Competition owns its rulebook").
/// </summary>
public sealed record AdoptedRules
{
    public required ClassDefinition Definition { get; init; }

    /// <summary>
    /// The content hash identifying the library ClassDefinition this was
    /// copied from (ADR-0002 §5) — a plain string, not a typed id, because
    /// ClassDefinition has no minted identity to reference.
    /// </summary>
    public required string SourceClassId { get; init; }

    public required string SourceVersion { get; init; }

    public required DateTimeOffset AdoptedAt { get; init; }
}

/// <summary>
/// Appends a corrected definition and applies to the whole competition
/// retroactively — because results are derived, that costs nothing but a
/// re-query (aggregate-roots.md §3).
/// </summary>
public sealed record RulesAmendment
{
    public required ClassDefinition Definition { get; init; }

    public required string Reason { get; init; }

    public required string By { get; init; }

    public required DateTimeOffset At { get; init; }
}

/// <summary>
/// Records one choice the class left open, when it was made and by whom.
/// Bindings are events rather than configuration precisely because
/// re-scoring must reproduce the decisions as they were actually taken
/// (aggregate-roots.md §3).
/// </summary>
public sealed record ParameterBinding
{
    public required string ParameterName { get; init; }

    public required MeasuredValue BoundValue { get; init; }

    public required string By { get; init; }

    public required DateTimeOffset At { get; init; }

    /// <summary>
    /// Both-or-neither with <see cref="RoundOrdinal"/>. Null means this binding is
    /// unscoped — it applies wherever no round-scoped binding of the same
    /// parameter wins (kanban/completed/catalogue-choice-draws-plan.md Appendix A's
    /// resolution order). 0-based, matching <see cref="Phase.Ordinal"/>.
    /// </summary>
    public int? PhaseOrdinal { get; init; }

    /// <summary>
    /// Both-or-neither with <see cref="PhaseOrdinal"/>. 1-based, matching
    /// <see cref="Round.Ordinal"/> — NOT <see cref="TaskRound.Ordinal"/>, which
    /// indexes the (currently always single) task within the round.
    /// </summary>
    public int? RoundOrdinal { get; init; }
}

/// <summary>
/// One instrument in use, binding a reading scale to the named metric it was
/// read against — kanban/completed/tape-points-landing-seeds.md WI-3 (owner
/// decision 3). A competition declares a SET of these (possibly empty);
/// each measurement names one of them or none. The scale is a snapshot, the
/// way AdoptedRules snapshots the class definition: an audit of a reading
/// never depends on the competition's current declaration.
/// </summary>
public sealed record DeclaredInstrument
{
    /// <summary>Which instrument — the name a measurement cites, unique within the declaration.</summary>
    public required string Instrument { get; init; }

    /// <summary>The adopted task's metric the tape was read against, e.g. "landingDistance".</summary>
    public required string Metric { get; init; }

    /// <summary>The scale that side reads in, bands in the metric's declared unit.</summary>
    public required ReadingScale Scale { get; init; }
}

/// <summary>
/// The competition's declared set of instruments — the initial declaration,
/// carried by <see cref="InstrumentsDeclared"/>. A correction is a
/// <see cref="InstrumentDeclarationCorrection"/> instead (the capture/amendment
/// split: a first value is declared, every change after is a correction with
/// its reason). Empty is valid and is the default: a competition that declares
/// nothing records distances only, exactly as before.
/// </summary>
public sealed record InstrumentDeclaration
{
    public ImmutableArray<DeclaredInstrument> Instruments { get; init; } = [];

    public required string By { get; init; }

    public required DateTimeOffset At { get; init; }
}

/// <summary>
/// A corrected declaration, replacing the set whole — the RulesAmendment
/// shape ("because results are derived, that costs nothing but a re-query"):
/// retroactive by re-derivation, retaining reason, author and time.
/// </summary>
public sealed record InstrumentDeclarationCorrection
{
    public ImmutableArray<DeclaredInstrument> Instruments { get; init; } = [];

    public required string Reason { get; init; }

    public required string By { get; init; }

    public required DateTimeOffset At { get; init; }
}

/// <summary>
/// Freezes results for a phase (naming who was promoted) or the whole
/// competition. Reopening after an error appends a further revision and
/// keeps the earlier one — nothing is overwritten.
/// </summary>
public sealed record Finalisation
{
    public required FinalisationScope Scope { get; init; }

    public required int Revision { get; init; }

    public required string By { get; init; }

    public required DateTimeOffset At { get; init; }

    /// <summary>1..*.</summary>
    public required ImmutableArray<DeclaredResult> DeclaredResults { get; init; }

    /// <summary>
    /// The team classification as the CD declared it at finalisation — teams-mvp.md
    /// owner decision 4: the full declaration (total, place, counting contributors,
    /// placing sum, best individual placing), never a re-derivation. Default empty;
    /// only competition-scope finalisation carries team results — phase-scope
    /// finalisations (who was promoted) never do in the MVP, and the only decide
    /// producing a <see cref="Finalisation"/> today sets this solely from the
    /// handler-derived parameter. Corrections after finalisation are later events,
    /// not edits here: the divergence between this frozen declaration and the
    /// re-derived standings is read, never reconciled away (the TaskRoundReopened
    /// stance for individual results).
    /// </summary>
    public ImmutableArray<DeclaredTeamResult> DeclaredTeamResults { get; init; } = [];
}

/// <summary>
/// Answers "what was declared", never "what is the score" — raw measurements
/// plus the adopted rules remain the sole source of truth, so a declared
/// result can always be re-derived and compared against what was published.
/// </summary>
public sealed record DeclaredResult
{
    public required CompetitorId CompetitorRef { get; init; }

    public required decimal Aggregate { get; init; }

    public required int Placing { get; init; }

    public required bool Promoted { get; init; }
}

/// <summary>
/// One team's declared result at competition finalisation (teams-mvp.md WI-7) —
/// the frozen half of the declared-vs-derived read (WI-6's
/// <c>ScoreTeamStandings</c> carries both). Field names deliberately mirror
/// <see cref="TeamStanding"/> one-for-one, so the handler's mapping is a
/// literal projection and a consumer can diff the two sections structurally;
/// <see cref="TeamStanding.Members"/> is the one deliberate drop — the
/// declaration records what was counted, not every member's contribution
/// state. Like <see cref="DeclaredResult"/>, this answers "what was declared"
/// and never recomputes.
/// </summary>
public sealed record DeclaredTeamResult
{
    public required ScoringTeamId TeamRef { get; init; }

    public required string Name { get; init; }

    /// <summary>Sum of contributor scores; 0 when the team declared no contributors.</summary>
    public required decimal Total { get; init; }

    /// <summary>The shared-place placing the classification assigned at finalisation.</summary>
    public required int Placing { get; init; }

    /// <summary>The counting members, best first — the tie-break evidence.</summary>
    public required ImmutableArray<DeclaredTeamContributor> Contributors { get; init; }

    /// <summary>Sum of contributor placings — the first tie-break rung; 0 when there are no contributors.</summary>
    public required int PlacingSum { get; init; }

    /// <summary>The best (lowest) contributor placing — the second tie-break rung; null when there are no contributors.</summary>
    public required int? BestIndividualPlacing { get; init; }
}

/// <summary>One counting member of a declared team result — the individual aggregate and competition placing it contributed.</summary>
public sealed record DeclaredTeamContributor
{
    public required CompetitorId CompetitorRef { get; init; }

    public required decimal Score { get; init; }

    public required int Placing { get; init; }
}

/// <summary>
/// One person's registration into this event. Lives inside the Competition
/// aggregate (rather than being pushed out like Entry) because the draw's
/// fairness invariant needs the field as one consistent set, and
/// registration writes are low-volume — the contention argument that pushes
/// Entry out does not apply here. References the system-wide Person by id
/// only (aggregate-roots.md's Law of Demeter / aggregate boundary rule).
/// </summary>
public sealed record Competitor
{
    public required CompetitorId Id { get; init; }

    public required PersonId PersonRef { get; init; }

    public required int CompetitorNumber { get; init; }

    public required DateTimeOffset RegisteredAt { get; init; }

    /// <summary>Null while still fielded. Withdrawing leaves the draw intact — see aggregate-roots.md §3's field-freeze note.</summary>
    public DateTimeOffset? WithdrawnAt { get; init; }
}

/// <summary>How a group came to exist: at the draw, or appended as a reflight group.</summary>
public enum GroupKind { Draw, Reflight }

/// <summary>
/// <see cref="CompetitorRefs"/> is the *drawn* allocation — who this draw put
/// in the group, fixed at draw time (aggregate-roots.md §3 callout). It is
/// not "who flew": after reflights, fillers and annulments, who a scoring
/// pass actually counts for the group remains an Entry-derived query (Entries
/// whose GroupRef points here), not duplicated on this list.
/// </summary>
public sealed record Group
{
    public required GroupId Id { get; init; }

    public required int Ordinal { get; init; }

    // Defaults to Draw so a payload without a kind still reads; Apply(ReflightGroupAppended) stamps Reflight.
    public GroupKind Kind { get; init; } = GroupKind.Draw;

    /// <summary>2..* — the drawn allocation. See the type doc comment.</summary>
    // Group is never compared by value (no test, set or dictionary key relies on it);
    // ImmutableArray equality is by array reference, which is fine for that use.
    // ReSharper disable once TypeWithSuspiciousEqualityIsUsedInRecord.Global
    public required ImmutableArray<CompetitorId> CompetitorRefs { get; init; }

    /// <summary>
    /// Explicit field-spot assignments (<see cref="GroupSpot"/>). Empty means
    /// *unassigned* — a fact, never a gap (the TaskRoundRecording philosophy:
    /// presence proves, absence never disproves); there is no per-competition
    /// default and no auto-generated identity mapping, because the domain
    /// never infers a spot from sequence position (decision D2,
    /// kanban/completed/lane-assignment.md). Assignments are explicit data,
    /// replaced whole by each <see cref="GroupSpotsAssigned"/>, and a
    /// withdrawal after assignment leaves the entry recorded, reading as
    /// vacant on the read side (D4).
    /// </summary>
    // ReSharper disable once TypeWithSuspiciousEqualityIsUsedInRecord.Global
    public ImmutableArray<GroupSpot> Spots { get; init; } = [];
}

/// <summary>
/// One competitor's designated physical field position within a group for a
/// task-round — a lane, launch spot, landing spot or winch line as the venue
/// arranges them. The label's meaning is the venue's; Soarscore stores only
/// the explicit mapping (rules refs: F5J 5.5.11.7 d/f, NZ.2.4.6, re-flight
/// priority 1 "additional launch spots" — scoring consequences of a
/// designated spot, enforced by consuming systems). Never implied by
/// sequence position — teams-feature-options.md design principle 10.
/// </summary>
public sealed record GroupSpot(CompetitorId CompetitorRef, int Spot);

/// <summary>
/// References the class's TaskDefinition by its Code, not by a typed id —
/// TaskDefinition (nested inside AdoptedRules.Definition) has no synthetic
/// id of its own, only a Code, so Code is the only stable handle to reference.
/// </summary>
public sealed record TaskRound
{
    public required int Ordinal { get; init; }

    public required TaskRoundState State { get; init; }

    public required string TaskRef { get; init; }

    /// <summary>1..*.</summary>
    public required ImmutableArray<Group> Groups { get; init; }
}

public sealed record Round
{
    public required int Ordinal { get; init; }

    /// <summary>1..*.</summary>
    public required ImmutableArray<TaskRound> TaskRounds { get; init; }

    /// <summary>
    /// Derived, not stored: nothing left to fly here, because every TaskRound is
    /// Complete or Annulled — so partial annulment is handled by filtering rather
    /// than by mutating a completion flag (soaring-domain-class-diagram.md,
    /// "Round completion is derived"). An annulled task-round is a resolution,
    /// not a block. Answers "may the competition move on", *not* "did this round
    /// produce a result" — see <see cref="IsFullyFlown"/>.
    /// </summary>
    public bool IsCompleteOrAnnulled => TaskRounds.All(tr => tr.State is TaskRoundState.Complete or TaskRoundState.Annulled);

    /// <summary>
    /// Derived, not stored: every TaskRound was flown to a result, with none
    /// annulled. The stricter of the pair, and the one a validity rule counts —
    /// an annulled round resolved the competition's progress but produced no
    /// result, so it cannot make a contest valid.
    /// </summary>
    public bool IsFullyFlown => TaskRounds.All(tr => tr.State is TaskRoundState.Complete);
}

/// <summary>
/// The diagram types Status as a bare string rather than a lifecycle enum —
/// kept that way deliberately. Vocabulary in folded state is
/// <c>"drawn" | "accepted"</c>: a rejected draw's phase is REMOVED from Phases
/// entirely (Phases holds only live phases — decision D2,
/// kanban/completed/draw-acceptance-redraw.md), so no "rejected" value ever
/// appears here.
/// </summary>
public sealed record Draw
{
    public required DateTimeOffset CreatedAt { get; init; }

    public required string Status { get; init; }
}

public sealed record Phase
{
    public required PhaseType Type { get; init; }

    public required int Ordinal { get; init; }

    public required Draw Draw { get; init; }

    /// <summary>1..*.</summary>
    public required ImmutableArray<Round> Rounds { get; init; }

    /// <summary>
    /// Audit-only SHOULD-minimum warnings recorded at draw time
    /// (kanban/completed/should-level-minima-warn-dont-refuse.md WI-2) —
    /// retained from <see cref="PhaseDrawn.Warnings"/>, so the existing
    /// <c>GET /competition</c> query surfaces them with no new endpoint.
    /// Empty on every shall-hard path and every pre-WI-2 draw.
    /// </summary>
    public ImmutableArray<Advisory> Warnings { get; init; } = [];
}

/// <summary>
/// Input to <see cref="Competition.PrescribeDraw"/>: one group's membership,
/// listed in flying order (SeqNo for an imported realised draw) and stored
/// exactly as given.
/// </summary>
public sealed record PrescribedGroup(IReadOnlyList<CompetitorId> Competitors);

/// <summary>
/// Input to <see cref="Competition.PrescribeDraw"/> for one task-round of a
/// multi-task round (<c>TasksPerRound &gt; 1</c>): its groups, whose
/// ordinals are assigned by position. The task is never supplied — it is the
/// phase definition's task at this position, in definition order.
/// </summary>
public sealed record PrescribedTaskRound(IReadOnlyList<PrescribedGroup> Groups);

/// <summary>
/// Input to <see cref="Competition.PrescribeDraw"/>: one round's task choice —
/// null only where the phase is FixedSequence and takes no choice — and its
/// groups, whose ordinals are assigned by position, never supplied. A
/// multi-task phase (<c>TasksPerRound &gt; 1</c>) supplies <c>TaskRounds</c>
/// instead, one per task-round in definition order, and leaves
/// <c>Groups</c> empty; a single-task phase never supplies it.
/// </summary>
public sealed record PrescribedRound(string? TaskRef, IReadOnlyList<PrescribedGroup> Groups, IReadOnlyList<PrescribedTaskRound>? TaskRounds = null);

/// <summary>
/// The aggregate root. Identity per LADR-0003 (`readonly record struct XId(Guid)`)
/// even though the abbreviated §3 diagram omits it, the same abbreviation
/// pattern ClassDefinition's diagram uses elsewhere — Person's diagram shows
/// `+id id` explicitly, confirming every aggregate root carries one.
/// </summary>
public sealed record Competition
{
    public required CompetitionId Id { get; init; }

    public required string Name { get; init; }

    public required string Location { get; init; }

    public required DateOnly StartDate { get; init; }

    public required DateOnly EndDate { get; init; }

    public required string EvaluatorVersion { get; init; }

    /// <summary>
    /// The creating organiser's person id, or null for competitions created
    /// before the field existed (or by the system seeder, which is nobody's
    /// identity link). Filter-only: no auth branches on it.
    /// </summary>
    public PersonId? OrganiserRef { get; init; }

    /// <summary>0..* — the field. See aggregate-roots.md §3's field-freeze note.</summary>
    public ImmutableArray<Competitor> Competitors { get; init; } = [];

    /// <summary>1..*.</summary>
    public required ImmutableArray<Phase> Phases { get; init; }

    public required AdoptedRules AdoptedRules { get; init; }

    public ImmutableArray<RulesAmendment> RulesAmendments { get; init; } = [];

    public ImmutableArray<ParameterBinding> ParameterBindings { get; init; } = [];

    /// <summary>
    /// The set of instruments in use, or null when the competition declared
    /// none — which behaves as the empty set: every measurement names no
    /// instrument and takes the distance path. Replaced whole by each
    /// <see cref="InstrumentsDeclared"/> / <see cref="InstrumentDeclarationCorrected"/>;
    /// the log keeps every declaration, so a corrected declaration is visible
    /// as a difference (owner decision 4).
    /// </summary>
    public InstrumentDeclaration? DeclaredInstruments { get; init; }

    public ImmutableArray<Finalisation> Finalisations { get; init; } = [];

    /// <summary>TaskRound / Competition scope only — Flight / Entry scoped penalties live on the Entry aggregate.</summary>
    public ImmutableArray<Penalty> Penalties { get; init; } = [];

    /// <summary>
    /// The CD's recorded answers to the class rulebook's silences
    /// (<see cref="ReflightSelection.UndefinedRequiresRuling"/>) — accumulate,
    /// never replace: a superseding ruling is a new entry, and last-logged wins
    /// at lookup time (RR3), exactly as ParameterBindings accumulates.
    /// </summary>
    public ImmutableArray<ReflightRuling> Rulings { get; init; } = [];

    /// <summary>
    /// The CD's recorded tie-break resolutions — accumulate, never replace: a
    /// superseding outcome is a new entry, and last-logged wins at lookup time
    /// (operational-tie-break-resolution story D4), exactly as Rulings
    /// accumulates.
    /// </summary>
    public ImmutableArray<TieBreakOutcome> TieBreakOutcomes { get; init; } = [];

    // Team state — teams-mvp.md WI-3. All inside the Competition aggregate:
    // scoring teams and protection groups are competition-scoped, and the
    // classification policy is competition-level configuration (owner
    // decision 7). At most one ScoringTeamMembership per competitor; any
    // number of ProtectionGroupMemberships per competitor.
    public ImmutableArray<ScoringTeam> ScoringTeams { get; init; } = [];

    public ImmutableArray<ProtectionGroup> ProtectionGroups { get; init; } = [];

    public ImmutableArray<ScoringTeamMembership> ScoringTeamMemberships { get; init; } = [];

    public ImmutableArray<ProtectionGroupMembership> ProtectionGroupMemberships { get; init; } = [];

    /// <summary>Null until first configured; replaced whole by each TeamClassificationConfigured.</summary>
    public TeamClassificationConfiguration? TeamClassification { get; init; }

    /// <summary>
    /// Null until first configured; replaced whole by each
    /// <see cref="CapturePolicyConfigured"/> — last-wins, the log is the audit
    /// trail (TeamClassification's precedent). Null — never configured —
    /// evaluates as OrganisersOnly, the safe default (D10); the default is the
    /// evaluation's decision, not a value stored here.
    /// </summary>
    public CapturePolicy? CapturePolicy { get; init; }

    /// <summary>
    /// Whether the generated draw may place a pilot in the last group of one
    /// round and the first group of the next (back-to-back flying). False
    /// until configured otherwise — the safe default is to prevent
    /// back-to-backs; an organiser sets it true to allow them. Read by
    /// <see cref="DrawPhase"/> and handed to the draw engine; a draw already
    /// made is never reshaped by a later reconfiguration.
    /// </summary>
    public bool AllowBackToBacks { get; init; }

    /// <summary>The creation event. Every stream begins with exactly one of these.</summary>
    public static Competition Create(CompetitionCreated @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return new()
        {
            Id = @event.Id,
            Name = @event.Name,
            Location = @event.Location,
            StartDate = @event.StartDate,
            EndDate = @event.EndDate,
            EvaluatorVersion = @event.EvaluatorVersion,
            OrganiserRef = @event.OrganiserRef,
            Competitors = [],
            Phases = [],
            AdoptedRules = @event.AdoptedRules,
            RulesAmendments = [],
            ParameterBindings = [],
            Finalisations = [],
            Penalties = [],
            Rulings = [],
            TieBreakOutcomes = [],
            ScoringTeams = [],
            ProtectionGroups = [],
            ScoringTeamMemberships = [],
            ProtectionGroupMemberships = [],
            TeamClassification = null,
            CapturePolicy = null,
            AllowBackToBacks = false,
        };
    }

    // One overload per non-creation event — both the domain's own fold-by-type
    // API *and*, unchanged from today's Infrastructure shim, exactly what
    // Marten's conventional-method discovery on SingleStreamProjection<TDoc,TId>
    // matches on.
    public Competition Apply(CompetitorRegistered @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { Competitors = Competitors.Add(@event.Competitor) };
    }

    public Competition Apply(CompetitorWithdrawn @event)
    {
        var competitors = Competitors
            .Select(c => c.Id == @event.CompetitorRef ? c with { WithdrawnAt = @event.At } : c)
            .ToImmutableArray();

        return this with { Competitors = competitors };
    }

    public Competition Apply(PhaseDrawn @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        var phase = new Phase
        {
            Type = @event.Type,
            Ordinal = @event.PhaseOrdinal,
            Draw = @event.Draw,
            Rounds = @event.Rounds,
            // A payload persisted before WI-2 carries no property and reads
            // as null — normalised to empty here, never stored as null.
            Warnings = @event.Warnings is null ? [] : [.. @event.Warnings],
        };

        return this with { Phases = Phases.Add(phase) };
    }

    public Competition Apply(ReflightGroupAppended @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return ReplaceTaskRound(
            @event.PhaseOrdinal,
            @event.RoundOrdinal,
            @event.TaskRoundOrdinal,
            taskRound => taskRound with { Groups = taskRound.Groups.Add(@event.Group with { Kind = GroupKind.Reflight }) });
    }

    public Competition Apply(TaskRoundCompleted @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return ReplaceTaskRound(
            @event.PhaseOrdinal,
            @event.RoundOrdinal,
            @event.TaskRoundOrdinal,
            taskRound => taskRound with { State = TaskRoundState.Complete });
    }

    public Competition Apply(TaskRoundAnnulled @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return ReplaceTaskRound(
            @event.PhaseOrdinal,
            @event.RoundOrdinal,
            @event.TaskRoundOrdinal,
            taskRound => taskRound with { State = TaskRoundState.Annulled });
    }

    public Competition Apply(TaskRoundReopened @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return ReplaceTaskRound(
            @event.PhaseOrdinal,
            @event.RoundOrdinal,
            @event.TaskRoundOrdinal,
            taskRound => taskRound with { State = TaskRoundState.Drawn });
    }

    public Competition Apply(DrawAccepted @event)
    {
        var phases = Phases
            .Select(phase => phase.Ordinal == @event.PhaseOrdinal
                ? phase with { Draw = phase.Draw with { Status = "accepted" } }
                : phase)
            .ToImmutableArray();

        return this with { Phases = phases };
    }

    // Removal, not a status write: Phases holds only live phases (decision D2,
    // kanban/completed/draw-acceptance-redraw.md), which is what lets the
    // draw decide functions (DrawPhase, PrescribeDraw) address the replacement
    // draw correctly with no edit and what reopens registration and unscoped
    // parameter binds automatically. Reason is audit-only — TaskRoundAnnulled's
    // precedent; the log keeps every rejected draw even though this fold
    // forgets them.
    public Competition Apply(DrawRejected @event) =>
        this with { Phases = [.. Phases.Where(p => p.Ordinal != @event.PhaseOrdinal)] };

    public Competition Apply(RulesAmended @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { RulesAmendments = RulesAmendments.Add(@event.Amendment) };
    }

    public Competition Apply(ParameterBound @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { ParameterBindings = ParameterBindings.Add(@event.Binding) };
    }

    // Whole-replacement semantics: the payload is the complete set and
    // replaces whatever was there (TeamClassificationConfigured's precedent —
    // the log is the audit trail). A correction is therefore visible as the
    // difference between two declarations, never as an edit.
    public Competition Apply(InstrumentsDeclared @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { DeclaredInstruments = @event.Declaration };
    }

    public Competition Apply(InstrumentDeclarationCorrected @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with
        {
            DeclaredInstruments = new InstrumentDeclaration
            {
                Instruments = @event.Correction.Instruments,
                By = @event.Correction.By,
                At = @event.Correction.At,
            },
        };
    }

    public Competition Apply(Finalised @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { Finalisations = Finalisations.Add(@event.Finalisation) };
    }

    public Competition Apply(PenaltyRecorded @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { Penalties = Penalties.Add(@event.Penalty) };
    }

    // Accumulate, never replace: the log keeps every ruling (RR3's fold half).
    public Competition Apply(ReflightRulingRecorded @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { Rulings = Rulings.Add(@event.Ruling) };
    }

    // Accumulate, never replace: the log keeps every outcome (D4's fold half —
    // last-wins happens at lookup, never here).
    public Competition Apply(TieBreakOutcomeRecorded @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { TieBreakOutcomes = TieBreakOutcomes.Add(@event.Outcome) };
    }

    // Whole-replacement semantics: the payload is the complete mapping and
    // replaces whatever was there (decision D3,
    // kanban/completed/lane-assignment.md) — a group not named by the event
    // is untouched, and a rejection of the draw discards the whole phase with
    // every assignment on it.
    public Competition Apply(GroupSpotsAssigned @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return ReplaceTaskRound(
            @event.PhaseOrdinal, @event.RoundOrdinal, @event.TaskRoundOrdinal,
            taskRound => taskRound with
            {
                Groups = [.. taskRound.Groups.Select(g => g.Id == @event.GroupRef ? g with { Spots = @event.Spots } : g)],
            });
    }

    // Team folds — teams-mvp.md WI-3. ScoringTeamMembershipAssigned REPLACES
    // any existing record for that competitor (at most one scoring-team
    // membership per competitor; the decide function guarantees it names the
    // same team); ScoringTeamMembershipCleared removes all records for the
    // competitor; ProtectionGroupMemberAdded adds unconditionally (the decide
    // function prevents duplicates); ProtectionGroupMemberRemoved filters the
    // matching pair; TeamClassificationConfigured replaces last-wins — the log
    // is the audit trail, the ParameterBindings precedent.

    public Competition Apply(ScoringTeamDefined @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { ScoringTeams = ScoringTeams.Add(@event.Team) };
    }

    public Competition Apply(ScoringTeamMembershipAssigned @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with
        {
            ScoringTeamMemberships = ScoringTeamMemberships
                .RemoveAll(m => m.CompetitorRef == @event.Membership.CompetitorRef)
                .Add(@event.Membership),
        };
    }

    public Competition Apply(ScoringTeamMembershipCleared @event) =>
        this with
        {
            ScoringTeamMemberships = ScoringTeamMemberships
                .RemoveAll(m => m.CompetitorRef == @event.CompetitorRef),
        };

    public Competition Apply(ProtectionGroupDefined @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { ProtectionGroups = ProtectionGroups.Add(@event.Group) };
    }

    public Competition Apply(ProtectionGroupMemberAdded @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { ProtectionGroupMemberships = ProtectionGroupMemberships.Add(@event.Membership) };
    }

    public Competition Apply(ProtectionGroupMemberRemoved @event) =>
        this with
        {
            ProtectionGroupMemberships = ProtectionGroupMemberships
                .RemoveAll(m => m.CompetitorRef == @event.CompetitorRef && m.GroupRef == @event.GroupRef),
        };

    public Competition Apply(TeamClassificationConfigured @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { TeamClassification = @event.Configuration };
    }

    // Capture policy — authentication-and-authorisation.md WI-4. Latest-wins
    // whole replacement (the TeamClassificationConfigured precedent above):
    // reconfiguration is allowed at any time, including mid-contest (D10),
    // and the log keeps every configuration.
    public Competition Apply(CapturePolicyConfigured @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { CapturePolicy = @event.Policy };
    }

    // Back-to-back policy — latest-wins whole replacement (the
    // TeamClassificationConfigured precedent above): reconfiguration is
    // allowed at any time before the draw, and the log keeps every
    // configuration.
    public Competition Apply(BackToBackPolicyConfigured @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { AllowBackToBacks = @event.AllowBackToBacks };
    }

    /// <summary>
    /// Shared navigation for ReflightGroupAppended, TaskRoundCompleted,
    /// TaskRoundAnnulled and TaskRoundReopened: find the Phase/Round/TaskRound
    /// by ordinal — never by
    /// array index — rebuild the three containing arrays with the mutated
    /// TaskRound in place, and leave everything else untouched.
    /// </summary>
    private Competition ReplaceTaskRound(
        int phaseOrdinal,
        int roundOrdinal,
        int taskRoundOrdinal,
        Func<TaskRound, TaskRound> mutate)
    {
        var phases = Phases
            .Select(phase =>
            {
                if (phase.Ordinal != phaseOrdinal)
                {
                    return phase;
                }

                var rounds = phase.Rounds
                    .Select(round =>
                    {
                        if (round.Ordinal != roundOrdinal)
                        {
                            return round;
                        }

                        var taskRounds = round.TaskRounds
                            .Select(taskRound => taskRound.Ordinal == taskRoundOrdinal ? mutate(taskRound) : taskRound)
                            .ToImmutableArray();

                        return round with { TaskRounds = taskRounds };
                    })
                    .ToImmutableArray();

                return phase with { Rounds = rounds };
            })
            .ToImmutableArray();

        return this with { Phases = phases };
    }

    /// <summary>
    /// Generic replay entry point, folding a closed <see cref="CompetitionEvent"/>
    /// union rather than requiring callers to hold the concrete event type. Not
    /// what Marten calls (Marten calls the typed overloads above via its own
    /// conventional-method discovery); this is for generic replay code and tests.
    /// </summary>
    public static Competition Apply(Competition? current, CompetitionEvent @event) =>
        @event switch
        {
            CompetitionCreated created => Create(created),
            CompetitorRegistered e => Require(current, e).Apply(e),
            CompetitorWithdrawn e => Require(current, e).Apply(e),
            PhaseDrawn e => Require(current, e).Apply(e),
            ReflightGroupAppended e => Require(current, e).Apply(e),
            TaskRoundCompleted e => Require(current, e).Apply(e),
            TaskRoundAnnulled e => Require(current, e).Apply(e),
            TaskRoundReopened e => Require(current, e).Apply(e),
            DrawAccepted e => Require(current, e).Apply(e),
            DrawRejected e => Require(current, e).Apply(e),
            RulesAmended e => Require(current, e).Apply(e),
            ParameterBound e => Require(current, e).Apply(e),
            InstrumentsDeclared e => Require(current, e).Apply(e),
            InstrumentDeclarationCorrected e => Require(current, e).Apply(e),
            Finalised e => Require(current, e).Apply(e),
            PenaltyRecorded e => Require(current, e).Apply(e),
            ReflightRulingRecorded e => Require(current, e).Apply(e),
            TieBreakOutcomeRecorded e => Require(current, e).Apply(e),
            GroupSpotsAssigned e => Require(current, e).Apply(e),
            ScoringTeamDefined e => Require(current, e).Apply(e),
            ScoringTeamMembershipAssigned e => Require(current, e).Apply(e),
            ScoringTeamMembershipCleared e => Require(current, e).Apply(e),
            ProtectionGroupDefined e => Require(current, e).Apply(e),
            ProtectionGroupMemberAdded e => Require(current, e).Apply(e),
            ProtectionGroupMemberRemoved e => Require(current, e).Apply(e),
            TeamClassificationConfigured e => Require(current, e).Apply(e),
            CapturePolicyConfigured e => Require(current, e).Apply(e),
            BackToBackPolicyConfigured e => Require(current, e).Apply(e),
            _ => throw new ArgumentException($"Unknown CompetitionEvent subtype: {@event.GetType().Name}", nameof(@event)),
        };

    private static Competition Require(Competition? current, CompetitionEvent @event) =>
        current ?? throw new ArgumentException($"{@event.GetType().Name} folded with no current projection — a Competition must begin with CompetitionCreated.", nameof(@event));

    // Decide functions — WI-2 (kanban/completed/create-competition-steel-thread-plan.md).
    // Named Decide, not Create, because Create is already taken by the fold
    // above. Unlike Person.Register, this does not mint its own id: WI-3's
    // handler needs the id before calling Decide, in order to also construct
    // AdoptedRules from a cross-aggregate read. AdoptedRules is deliberately
    // not (re-)validated here — by the time this runs, the caller has already
    // resolved it from an already-validated, immutable PublishedClassDefinition
    // stream (LADR-0002 §5). A decide function takes already-resolved value
    // objects as input, the same way Person.Register takes an
    // already-constructed ContactDetails rather than reaching out to check
    // anything about it itself.
    public static Result<CompetitionCreated> Decide(
        CompetitionId id,
        string name,
        string location,
        DateOnly startDate,
        DateOnly endDate,
        string evaluatorVersion,
        AdoptedRules adoptedRules,
        DateTimeOffset at,
        PersonId? organiserRef = null)
    {
        var defect = ValidateName(name) ?? ValidateLocation(location) ?? ValidateDates(startDate, endDate);
        return defect is not null
            ? Result<CompetitionCreated>.Failure(defect.Code, defect.Message)
            : Result<CompetitionCreated>.Success(
                new CompetitionCreated(id, name, location, startDate, endDate, evaluatorVersion, adoptedRules, at, organiserRef));
    }

    private static Defect? ValidateName(string name) =>
        string.IsNullOrWhiteSpace(name)
            ? new Defect("competition.name.blank", "$.name", "Name must not be blank.")
            : null;

    private static Defect? ValidateLocation(string location) =>
        string.IsNullOrWhiteSpace(location)
            ? new Defect("competition.location.blank", "$.location", "Location must not be blank.")
            : null;

    private static Defect? ValidateDates(DateOnly startDate, DateOnly endDate) =>
        startDate > endDate
            ? new Defect("competition.dates.invalid", "$.startDate", "Start date must not be after end date.")
            : null;

    // Instance decide functions — WI-1 (kanban/completed/register-competitor-steel-thread-plan.md).
    // Instance, unlike Decide above: deciding whether a registration or
    // withdrawal is valid needs the current field, and the aggregate is what
    // already holds it. CompetitorId is minted by the caller (handler), not
    // here — same reason Decide above does not mint CompetitionId: a decide
    // function stays deterministic on already-resolved inputs, which is what
    // lets WI-2's property tests compare an expected event against an actual
    // one.

    public Result<CompetitorRegistered> RegisterCompetitor(CompetitorId id, PersonId personRef, DateTimeOffset at)
    {
        var defect = ValidateNotAlreadyRegistered(personRef) ?? ValidateFieldNotFrozen();
        if (defect is not null)
        {
            return Result<CompetitorRegistered>.Failure(defect.Code, defect.Message);
        }

        // max+1, not Count+1: they agree today only because withdrawal never
        // removes a record. Numbers are never reused — a withdrawn
        // competitor's number stays retired, already written on score sheets.
        var competitor = new Competitor
        {
            Id = id,
            PersonRef = personRef,
            CompetitorNumber = Competitors.Select(c => c.CompetitorNumber).DefaultIfEmpty(0).Max() + 1,
            RegisteredAt = at,
            WithdrawnAt = null,
        };

        return Result<CompetitorRegistered>.Success(new CompetitorRegistered(competitor, at));
    }

    public Result<CompetitorWithdrawn> WithdrawCompetitor(CompetitorId competitorRef, DateTimeOffset at)
    {
        // Deliberately no field-freeze check: aggregate-roots.md:330-333 closes
        // *registration* at the draw, not withdrawal — "a withdrawal is
        // recorded but leaves the draw intact." Registration closes at the
        // draw; withdrawal never closes. This looks like an asymmetric
        // oversight; it is the rule.
        var defect = ValidateCompetitorExists(competitorRef) ?? ValidateNotAlreadyWithdrawn(competitorRef);
        return defect is not null
            ? Result<CompetitorWithdrawn>.Failure(defect.Code, defect.Message)
            : Result<CompetitorWithdrawn>.Success(new CompetitorWithdrawn(competitorRef, at));
    }

    // Draw-lifecycle instance decide functions — WI-2
    // (kanban/completed/draw-acceptance-redraw.md). Defect-chain style, like
    // RegisterCompetitor/WithdrawCompetitor above: no later check needs an
    // earlier check's value beyond the live phase they all share. Both act on
    // THE LIVE PHASE — the single element of Phases (the story's P1 proves
    // there is at most one) — and the emitted event carries that phase's
    // Ordinal.
    //
    // Accept requires status "drawn" (D4/D6/D7 all key off acceptance:
    // entries open, the field freezes and CompetitionSetup parameters freeze
    // only once the CD has stood behind the draw). Reject deliberately has no
    // alreadyAccepted code: rejecting an accepted draw nobody has flown
    // against is the ordinary correction path, and D2's phase removal is what
    // reopens registration and unscoped binds — only entries block it (D5).
    //
    // Reason is validated here rather than in the handler because it is a
    // substantive CD ruling record, not an audit breadcrumb — AnnulTaskRound's
    // recorded reasoning (story decision F2). phaseHasEntries is an
    // already-resolved fact supplied by the handler from IEntryQuery, with NO
    // default: unlike BindParameter.roundHasEntries, a wrong default here
    // would silently orphan entries.
    public Result<DrawAccepted> AcceptDraw(DateTimeOffset at)
    {
        var phase = LivePhase();

        var defect = DrawnPhaseFound(phase, "acceptDraw")
            ?? (phase!.Draw.Status == "accepted"
                ? new Defect("acceptDraw.alreadyAccepted", "$.competitionId", "This draw has already been accepted.")
                : null);

        return defect is not null
            ? Result<DrawAccepted>.Failure(defect.Code, defect.Message)
            : Result<DrawAccepted>.Success(new DrawAccepted(phase!.Ordinal, at));
    }

    public Result<DrawRejected> RejectDraw(bool phaseHasEntries, string reason, DateTimeOffset at)
    {
        var phase = LivePhase();

        var defect = DrawnPhaseFound(phase, "rejectDraw")
            ?? ReasonGiven(reason, "rejectDraw")
            ?? (phaseHasEntries
                ? new Defect(
                    "rejectDraw.entriesExist", "$.competitionId",
                    "Entries already exist against this phase's draw; rejecting it would orphan them.")
                : null);

        return defect is not null
            ? Result<DrawRejected>.Failure(defect.Code, defect.Message)
            : Result<DrawRejected>.Success(new DrawRejected(phase!.Ordinal, reason, at));
    }

    // Instance decide function — WI-1 (kanban/completed/bind-parameter-steel-thread-plan.md),
    // round scope added by kanban/completed/per-round-parameter-bindings-plan.md.
    // Defect-chain style, like RegisterCompetitor/WithdrawCompetitor above —
    // unlike DrawPhase below, no later check needs a value computed by an
    // earlier one, so each validator re-resolves the named Parameter itself
    // rather than threading it through. Re-binding before the draw is
    // deliberately allowed and not deduped here: last-write-wins is resolved
    // at the draw's call site (Competition.cs, DrawPhase), not here.
    //
    // roundHasEntries is an already-resolved fact the handler supplies from
    // IEntryQuery — the aggregate boundary holds exactly as it does for
    // AdoptedRules: Competition still holds no live flight data, it is simply
    // told one bool about it (kanban/completed/task-round-lifecycle.md WI-9).
    // Defaulted so unscoped binds, which cannot be round-frozen anyway, take
    // no extra query.
    public Result<ParameterBound> BindParameter(
        string parameterName, MeasuredValue value, string by, DateTimeOffset at,
        int? phaseOrdinal = null, int? roundOrdinal = null, bool roundHasEntries = false)
    {
        ArgumentNullException.ThrowIfNull(value);

        var defect = ValidateParameterDeclared(parameterName)
            ?? ValidateParameterKind(parameterName, value)
            ?? ValidateParameterValueAllowed(parameterName, value)
            ?? ValidateParameterNotFrozen(parameterName)
            ?? ValidateRoundScope(parameterName, phaseOrdinal, roundOrdinal, roundHasEntries);

        if (defect is not null)
        {
            return Result<ParameterBound>.Failure(defect.Code, defect.Message);
        }

        return Result<ParameterBound>.Success(
            new ParameterBound(new ParameterBinding
            {
                ParameterName = parameterName,
                BoundValue = value,
                By = by,
                At = at,
                PhaseOrdinal = phaseOrdinal,
                RoundOrdinal = roundOrdinal,
            }));
    }

    // Instance decide functions — kanban/completed/tape-points-landing-seeds.md
    // WI-3 (owner decisions 3, 4, 8). The per-competition declaration of the
    // SET of instruments in use, each binding a tape to a named metric — an
    // event, like ParameterBinding, precisely because re-scoring must
    // reproduce the instruments as they were actually declared. The
    // capture/amendment split holds here too: a first declaration is declared,
    // every change after is a correction carrying its reason (AmendMeasurement's
    // precedent — a correction's justification is a substantive record, so
    // Reason is validated here, while By is the handler's audit breadcrumb,
    // BindParameter's precedent).
    //
    // Every pairing the declaration names is refused unless WI-1's composition
    // can be built from it: the class table's boundaries must be a subset of
    // the tape's (TapeComposition), else that side of the tape cannot score
    // this class — and the declaration is where that is actionable. An empty
    // set is valid and is the default (DeclaredInstruments null folds as
    // empty): distances only, the existing path unchanged.
    //
    // Metrics and lookup tables resolve against AdoptedRules.Definition — the
    // same definition TaskResolver hands capture — so a declaration capture
    // cannot honour is never admitted.
    public Result<InstrumentsDeclared> DeclareInstruments(
        ImmutableArray<DeclaredInstrument> instruments, string by, DateTimeOffset at)
    {
        if (DeclaredInstruments is not null)
        {
            return Result<InstrumentsDeclared>.Failure(
                "declareInstruments.alreadyDeclared",
                "Instruments have already been declared for this competition. " +
                "Changing the set is InstrumentDeclarationCorrected's job, not a second declaration.");
        }

        var defect = ValidateInstrumentSet(instruments, "declareInstruments");
        if (defect is not null)
        {
            return Result<InstrumentsDeclared>.Failure(defect.Code, defect.Message);
        }

        return Result<InstrumentsDeclared>.Success(
            new InstrumentsDeclared(new InstrumentDeclaration { Instruments = instruments, By = by, At = at }));
    }

    public Result<InstrumentDeclarationCorrected> CorrectInstrumentDeclaration(
        ImmutableArray<DeclaredInstrument> instruments, string reason, string by, DateTimeOffset at)
    {
        if (DeclaredInstruments is null)
        {
            return Result<InstrumentDeclarationCorrected>.Failure(
                "correctInstrumentDeclaration.notDeclared",
                "No instruments have been declared for this competition yet; there is nothing to correct. " +
                "A first set is a declaration, not a correction.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result<InstrumentDeclarationCorrected>.Failure(
                "correctInstrumentDeclaration.reasonRequired",
                "A reason is required — it is the recorded justification for the correction, not an audit breadcrumb.");
        }

        var defect = ValidateInstrumentSet(instruments, "correctInstrumentDeclaration");
        if (defect is not null)
        {
            return Result<InstrumentDeclarationCorrected>.Failure(defect.Code, defect.Message);
        }

        return Result<InstrumentDeclarationCorrected>.Success(
            new InstrumentDeclarationCorrected(new InstrumentDeclarationCorrection
            {
                Instruments = instruments,
                Reason = reason,
                By = by,
                At = at,
            }));
    }

    /// <summary>
    /// The pairing checks shared by declaration and correction: names, metric
    /// declared and numeric, and every lookup over the metric composable with
    /// the tape through WI-1's <see cref="TapeComposition.Compose(ReadingScale, MetricDefinition, LookupTerm)"/> — the
    /// same function scoring will resolve through (WI-4), so a refused pairing
    /// can never reach scoring in any form. First defect wins: declaration-time
    /// refusal is actionable per pairing, not a batch report. A refused
    /// pairing keeps WI-1's stable <c>tapeComposition.*</c> code — surfaced
    /// unchanged, the capture-handler precedent — wrapped in the declaration's
    /// answer: that side of the tape cannot score this class.
    /// </summary>
    private Defect? ValidateInstrumentSet(ImmutableArray<DeclaredInstrument> instruments, string codePrefix)
    {
        var seen = new HashSet<string>();
        foreach (var binding in instruments)
        {
            if (string.IsNullOrWhiteSpace(binding.Instrument))
            {
                return new Defect($"{codePrefix}.instrumentBlank", "$.instruments", "A declared instrument must be named.");
            }

            if (!seen.Add(binding.Instrument))
            {
                return new Defect(
                    $"{codePrefix}.duplicateInstrument",
                    "$.instruments",
                    $"Instrument '{binding.Instrument}' is declared more than once — a measurement names an instrument, so names must resolve uniquely.");
            }

            if (string.IsNullOrWhiteSpace(binding.Metric))
            {
                return new Defect(
                    $"{codePrefix}.metricBlank",
                    "$.instruments",
                    $"Instrument '{binding.Instrument}' names no metric — a declaration binds a tape to a named metric.");
            }

            var metric = AdoptedRules.Definition.Phases
                .SelectMany(p => p.Tasks)
                .SelectMany(t => t.Metrics)
                .FirstOrDefault(m => m.Name == binding.Metric);
            if (metric is null)
            {
                return new Defect(
                    $"{codePrefix}.metricNotDeclared",
                    "$.instruments",
                    $"Instrument '{binding.Instrument}' names metric '{binding.Metric}', which no adopted task declares.");
            }

            if (metric.Kind != MeasuredKind.Number)
            {
                return new Defect(
                    $"{codePrefix}.metricNotNumeric",
                    "$.instruments",
                    $"Instrument '{binding.Instrument}' names metric '{binding.Metric}', which is a {metric.Kind} metric — a tape reads numbers.");
            }

            foreach (var lookup in LookupTermsOver(binding.Metric))
            {
                var composed = TapeComposition.Compose(binding.Scale, metric, lookup);
                if (composed.IsFailure)
                {
                    return new Defect(
                        composed.Code!,
                        "$.instruments",
                        $"Instrument '{binding.Instrument}' cannot score metric '{binding.Metric}': " +
                        "that side of the tape cannot score this class — " +
                        composed.Message);
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Every LookupTerm consuming <paramref name="metric"/>, wherever it sits:
    /// the raw Score list, the post-normalisation ScoreNormalised list, and
    /// inside any ConditionalTerm's branches. Composition rewrites only what a
    /// lookup is evaluated against (owner decision 7) — so the declaration
    /// check must see every lookup it could reach, not just top-level ones. A
    /// metric no lookup consumes composes vacuously and contributes no check.
    /// </summary>
    private IEnumerable<LookupTerm> LookupTermsOver(string metric)
    {
        foreach (var task in AdoptedRules.Definition.Phases.SelectMany(p => p.Tasks))
        {
            foreach (var term in task.Score.Concat(task.ScoreNormalised))
            {
                foreach (var lookup in LookupTermsIn(term))
                {
                    if (lookup.MetricRef == metric)
                    {
                        yield return lookup;
                    }
                }
            }
        }
    }

    private static IEnumerable<LookupTerm> LookupTermsIn(ScoreTerm term)
    {
        switch (term)
        {
            case LookupTerm lookup:
                yield return lookup;
                break;
            case ConditionalTerm conditional:
                foreach (var inner in LookupTermsIn(conditional.Then))
                {
                    yield return inner;
                }

                if (conditional.Else is { } otherwise)
                {
                    foreach (var inner in LookupTermsIn(otherwise))
                    {
                        yield return inner;
                    }
                }

                break;
        }
    }

    // Instance decide function — WI-1 (kanban/completed/phase-drawn-steel-thread-plan.md).
    // Not the Defect-chain style RegisterCompetitor/WithdrawCompetitor use:
    // later checks need values (phaseDefinition, the eligible field,
    // resolved MinPerGroup) computed by earlier ones, and the happy path
    // needs them again to build the event, so this reads top-to-bottom with
    // early returns instead.
    public Result<PhaseDrawn> DrawPhase(int rounds, ImmutableArray<string> taskRefs, DateTimeOffset at, int? targetGroupSize = null, ImmutableArray<int?>? targetGroupSizes = null)
    {
        if (targetGroupSize is < 2)
        {
            return Result<PhaseDrawn>.Failure(
                "drawPhase.targetGroupSizeInvalid", "Target group size must be at least 2.");
        }

        var resolved = ResolveSchedule(rounds, taskRefs, "drawPhase", targetGroupSize, targetGroupSizes);
        if (resolved.IsFailure)
        {
            return Result<PhaseDrawn>.Failure(resolved.Code!, resolved.Message!);
        }

        var (phaseDefinition, tasksPerRound, resolvedTaskRefs, field, minPerGroupByTaskRound, _, _, scheduleWarnings) = resolved.Value;

        // One partition per task-round, flattened round-major (see ResolvedSchedule).
        // The organiser's back-to-back policy rides along: false (the default)
        // keeps pilots out of the last group of one task-round and the first
        // of the next; true keeps the historical unconstrained behaviour.
        var groupedTaskRounds = PhaseDraw.BuildGroups(field, minPerGroupByTaskRound, DeriveProtectedPairs(field), allowBackToBack: AllowBackToBacks);

        var rows = Enumerable.Range(0, groupedTaskRounds.Length / tasksPerRound)
            .Select(roundIndex => new Round
            {
                Ordinal = roundIndex + 1,
                TaskRounds = [.. Enumerable.Range(0, tasksPerRound).Select(taskIndex =>
                {
                    var taskRoundIndex = roundIndex * tasksPerRound + taskIndex;
                    return new TaskRound
                    {
                        Ordinal = taskIndex + 1,
                        State = TaskRoundState.Drawn,
                        TaskRef = resolvedTaskRefs[taskRoundIndex],
                        Groups = [.. groupedTaskRounds[taskRoundIndex]
                            .Select((members, groupIndex) => new Group
                            {
                                Id = GroupId.New(),
                                Ordinal = groupIndex + 1,
                                CompetitorRefs = members,
                            })],
                    };
                })],
            })
            .ToImmutableArray();

        // One warning entry per breached SHOULD gate (above) plus, when the
        // organiser's policy says prevent, one per round boundary where
        // back-to-back flying survived — prevention is best-effort (see
        // PhaseDraw.BuildGroups), so the surviving boundaries ride here and,
        // identically, on the synchronous advisories: the caller (and the UI)
        // sees the warning without a second round-trip (WI-2). An allowed
        // draw never warns: the organiser opted into back-to-backs.
        var warnings = scheduleWarnings.ToBuilder();
        if (!AllowBackToBacks)
        {
            for (var k = 0; k + 1 < groupedTaskRounds.Length; k++)
            {
                var previousLast = groupedTaskRounds[k][^1].ToImmutableHashSet();
                var overlap = groupedTaskRounds[k + 1][0].Count(previousLast.Contains);
                if (overlap > 0)
                {
                    warnings.Add(new Advisory(
                        "drawPhase.backToBackUnavoidable",
                        string.Create(CultureInfo.InvariantCulture, $"{DrawBoundaryLabel(k, k + 1, tasksPerRound, resolvedTaskRefs)}: {overlap} pilot(s) fly the last group of the earlier task-round and the first group of the later one; back-to-back flying could not be avoided there — drawn with a recorded warning.")));
                }
            }
        }

        var @event = new PhaseDrawn(
            PhaseOrdinal: Phases.Length,
            Type: phaseDefinition.Type,
            Draw: new Draw { CreatedAt = at, Status = "drawn" },
            Rounds: rows,
            At: at,
            // A SHOULD-minimum breach resolved warn-through above rides here
            // (usually empty — the happy path is unchanged) and, identically,
            // on the synchronous advisories: the caller sees the warning
            // without a second round-trip (WI-2).
            Warnings: [.. warnings]);

        return Result<PhaseDrawn>.Success(@event, [.. warnings]);
    }

    /// <summary>
    /// Names one draw-order boundary between two consecutive flattened
    /// task-rounds for a back-to-back warning — the ResolveSchedule label
    /// shape (round only for single-task phases, round plus task-round and
    /// task code for multi-task ones), joined by an arrow.
    /// </summary>
    private static string DrawBoundaryLabel(int prevTaskRoundIndex, int nextTaskRoundIndex, int tasksPerRound, ImmutableArray<string> taskRefs)
    {
        if (tasksPerRound == 1)
        {
            return string.Create(CultureInfo.InvariantCulture, $"Round {prevTaskRoundIndex + 1} → Round {nextTaskRoundIndex + 1}");
        }

        return string.Create(CultureInfo.InvariantCulture, $"Round {prevTaskRoundIndex / tasksPerRound + 1}, task-round {prevTaskRoundIndex % tasksPerRound + 1} ('{taskRefs[prevTaskRoundIndex]}')")
            + string.Create(CultureInfo.InvariantCulture, $" → Round {nextTaskRoundIndex / tasksPerRound + 1}, task-round {nextTaskRoundIndex % tasksPerRound + 1} ('{taskRefs[nextTaskRoundIndex]}')");
    }

    /// <summary>
    /// The protected-pair set <see cref="DrawPhase"/> hands the builder
    /// (teams-mvp.md §Draw wiring): for each <see cref="ProtectionGroup"/>,
    /// every unordered pair of its LIVE members — registered and not
    /// withdrawn, which is exactly the eligible <paramref name="field"/>
    /// ResolveSchedule resolved, so withdrawn members drop out because the
    /// draw field excludes them — unioned across groups and deduped by
    /// canonical key (<see cref="ProtectedPair"/>'s constructor canonicalises,
    /// so plain set equality dedups whatever the group shapes overlap on).
    /// The builder sees pairs only; nothing here or in PhaseDraw branches on
    /// a class or a team. <see cref="PrescribeDraw"/> is deliberately not
    /// wired to this: prescribed imports stay diagnostic-only, never a
    /// rejection path (teams-mvp.md, owner decision 5).
    /// </summary>
    private ImmutableArray<ProtectedPair> DeriveProtectedPairs(ImmutableArray<CompetitorId> field)
    {
        var eligible = new HashSet<CompetitorId>(field);
        var pairs = new HashSet<ProtectedPair>();

        foreach (var members in ProtectionGroupMemberships
            .GroupBy(m => m.GroupRef)
            .Select(g => g.Select(m => m.CompetitorRef).Where(eligible.Contains).ToArray()))
        {
            for (var i = 0; i < members.Length; i++)
            {
                for (var j = i + 1; j < members.Length; j++)
                {
                    pairs.Add(new ProtectedPair(members[i], members[j]));
                }
            }
        }

        return [.. pairs];
    }

    /// <summary>
    /// Sets the live phase's schedule explicitly — the prescribed-draw path
    /// beside <see cref="DrawPhase"/>
    /// (kanban/completed/prescribed-draw-import.md WI-1). Emits the same
    /// <see cref="PhaseDrawn"/> event, with provenance in
    /// <see cref="PhaseDrawn.PrescribedBy"/>; group and round ordinals are
    /// assigned by position and members are stored in the supplied flying
    /// order, preserved as-is. Validation is exactly what generation
    /// guarantees — the shared schedule checks, then each round partitions
    /// the eligible field exactly once with groups of at least two and no
    /// smaller than the round's resolved minimum (per task-round for a
    /// multi-task phase, each supplied as a <see cref="PrescribedTaskRound"/>
    /// in definition order) — and nothing stricter:
    /// fairness, group counts and pairing minimisation are the generator's
    /// business (D2), so a realised draw can be reproduced verbatim.
    /// </summary>
    public Result<PhaseDrawn> PrescribeDraw(IReadOnlyList<PrescribedRound> rounds, string by, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(rounds);

        var resolved = ResolveSchedule(
            rounds.Count,
            [.. rounds.Where(r => r.TaskRef is not null).Select(r => r.TaskRef!)],
            "prescribeDraw");

        if (resolved.IsFailure)
        {
            return Result<PhaseDrawn>.Failure(resolved.Code!, resolved.Message!);
        }

        var (phaseDefinition, tasksPerRound, resolvedTaskRefs, field, minPerGroupByTaskRound, enforcementByTaskRound, hasGroupByTaskRound, scheduleWarnings) = resolved.Value;

        // The groups of each task-round, flattened in the same order as
        // resolvedTaskRefs (round-major, definition-order minor). A single-task
        // round is its own one task-round; a multi-task round supplies one
        // per task-round through the TaskRounds arm, never Groups.
        var groupsByTaskRound = new List<IReadOnlyList<PrescribedGroup>>(resolvedTaskRefs.Length);

        for (var roundIndex = 0; roundIndex < rounds.Count; roundIndex++)
        {
            var round = rounds[roundIndex];

            if (tasksPerRound == 1)
            {
                if (round.TaskRounds is not null)
                {
                    return Result<PhaseDrawn>.Failure(
                        "prescribeDraw.taskRoundsNotPermitted",
                        string.Create(CultureInfo.InvariantCulture, $"Round {roundIndex + 1}: TaskRounds is accepted only for a phase that flies more than one task per round; supply Groups."));
                }

                groupsByTaskRound.Add(round.Groups);
                continue;
            }

            if (round.TaskRounds is null)
            {
                return Result<PhaseDrawn>.Failure(
                    "prescribeDraw.taskRoundsRequired",
                    string.Create(CultureInfo.InvariantCulture, $"Round {roundIndex + 1}: this phase flies {tasksPerRound} tasks per round; supply TaskRounds, one per task-round, instead of Groups."));
            }

            if (round.Groups.Count > 0)
            {
                return Result<PhaseDrawn>.Failure(
                    "prescribeDraw.taskRoundsNotPermitted",
                    string.Create(CultureInfo.InvariantCulture, $"Round {roundIndex + 1}: supply either Groups or TaskRounds, not both."));
            }

            if (round.TaskRounds.Count != tasksPerRound)
            {
                return Result<PhaseDrawn>.Failure(
                    "prescribeDraw.taskRoundCountMismatch",
                    string.Create(CultureInfo.InvariantCulture, $"Round {roundIndex + 1}: this phase flies {tasksPerRound} tasks per round; {round.TaskRounds.Count} task-round(s) were supplied."));
            }

            groupsByTaskRound.AddRange(round.TaskRounds.Select(taskRound => taskRound.Groups));
        }

        // One warning entry per breached SHOULD gate (WI-2): G4 entries
        // resolved warn-through above ride along, G6 entries collect below.
        var warnings = scheduleWarnings.ToBuilder();

        for (var taskRoundIndex = 0; taskRoundIndex < groupsByTaskRound.Count; taskRoundIndex++)
        {
            var roundIndex = taskRoundIndex / tasksPerRound;
            var label = tasksPerRound == 1
                ? string.Create(CultureInfo.InvariantCulture, $"Round {roundIndex + 1}")
                : string.Create(CultureInfo.InvariantCulture, $"Round {roundIndex + 1}, task-round {taskRoundIndex % tasksPerRound + 1} ('{resolvedTaskRefs[taskRoundIndex]}')");

            var failure = CheckPrescribedGroups(
                groupsByTaskRound[taskRoundIndex],
                label,
                field,
                minPerGroupByTaskRound[taskRoundIndex],
                enforcementByTaskRound[taskRoundIndex],
                hasGroupByTaskRound[taskRoundIndex],
                warnings);

            if (failure is not null)
            {
                return Result<PhaseDrawn>.Failure(failure.Value.Code, failure.Value.Message);
            }
        }

        var rows = Enumerable.Range(0, rounds.Count)
            .Select(roundIndex => new Round
            {
                Ordinal = roundIndex + 1,
                TaskRounds = [.. Enumerable.Range(0, tasksPerRound).Select(taskIndex =>
                {
                    var taskRoundIndex = roundIndex * tasksPerRound + taskIndex;
                    return new TaskRound
                    {
                        Ordinal = taskIndex + 1,
                        State = TaskRoundState.Drawn,
                        TaskRef = resolvedTaskRefs[taskRoundIndex],
                        Groups = [.. groupsByTaskRound[taskRoundIndex]
                            .Select((group, groupIndex) => new Group
                            {
                                Id = GroupId.New(),
                                Ordinal = groupIndex + 1,
                                CompetitorRefs = [.. group.Competitors],
                            })],
                    };
                })],
            })
            .ToImmutableArray();

        var @event = new PhaseDrawn(
            PhaseOrdinal: Phases.Length,
            Type: phaseDefinition.Type,
            Draw: new Draw { CreatedAt = at, Status = "drawn" },
            Rounds: rows,
            At: at,
            PrescribedBy: by,
            Warnings: [.. warnings]);

        return Result<PhaseDrawn>.Success(@event, [.. warnings]);
    }

    // The partition checks one prescribed group set must pass: each eligible
    // competitor placed exactly once, and every group of at least two and no
    // smaller than the task-round's resolved minimum. label names the round
    // (and, for a multi-task round, the task-round and task) so the same
    // check serves a single-task round and each task-round of a multi-task
    // one. Returns the first failure, or null; a SHOULD-minimum breach is
    // appended to warnings and does not fail.
    private (string Code, string Message)? CheckPrescribedGroups(
        IReadOnlyList<PrescribedGroup> groups,
        string label,
        ImmutableArray<CompetitorId> field,
        int minPerGroup,
        MinEnforcement enforcement,
        bool hasGroup,
        ImmutableArray<Advisory>.Builder warnings)
    {
        var placed = new HashSet<CompetitorId>();

        foreach (var group in groups)
        {
            foreach (var member in group.Competitors)
            {
                var competitor = Competitors.FirstOrDefault(c => c.Id == member);
                if (competitor is null || competitor.WithdrawnAt is not null)
                {
                    return ("prescribeDraw.competitorNotInField",
                        $"{label}: a grouped id is not an eligible competitor in this competition.");
                }

                if (!placed.Add(member))
                {
                    return ("prescribeDraw.competitorRepeated",
                        $"{label}: the same competitor appears more than once.");
                }
            }
        }

        foreach (var eligible in field)
        {
            if (!placed.Contains(eligible))
            {
                return ("prescribeDraw.competitorMissing",
                    $"{label}: an eligible competitor appears in no group.");
            }
        }

        for (var groupIndex = 0; groupIndex < groups.Count; groupIndex++)
        {
            var size = groups[groupIndex].Competitors.Count;

            if (size < 2)
            {
                return ("prescribeDraw.groupTooSmall",
                    string.Create(CultureInfo.InvariantCulture, $"{label}, group {groupIndex + 1}: a group needs at least 2 members; got {size}."));
            }

            // No GroupConstraint (NZ N/P) means the class does not
            // group-score: groups are flight management only, so any
            // size down to the sub-2 floor above is admissible and there
            // is no class minimum to breach.
            if (!hasGroup)
            {
                continue;
            }

            if (size < minPerGroup)
            {
                // WI-2 (kanban/completed/should-level-minima-warn-dont-refuse.md):
                // a SHOULD-level minimum prescribes with a recorded
                // warning; a shall minimum (the default — every existing
                // path) refuses exactly as before. The sub-2 floor above
                // stands on both hardnesses: a lone pilot cannot
                // group-score, whatever the class says.
                if (enforcement == MinEnforcement.Should)
                {
                    warnings.Add(new Advisory(
                        "prescribeDraw.groupBelowClassMinimum",
                        string.Create(CultureInfo.InvariantCulture, $"{label}, group {groupIndex + 1}: the group has {size} member(s), smaller than the class's SHOULD-level minimum group size ({minPerGroup}); scheduled with a recorded warning.")));
                }
                else
                {
                    return ("prescribeDraw.groupBelowClassMinimum",
                        string.Create(CultureInfo.InvariantCulture, $"{label}, group {groupIndex + 1}: the group has {size} member(s), smaller than the class's minimum group size ({minPerGroup})."));
                }
            }
        }

        return null;
    }

    // Per task-round, flattened round-major then definition order: index
    // roundIndex * TasksPerRound + taskIndex. For single-task phases this is
    // one entry per round.
    internal sealed record ResolvedSchedule(
        PhaseDefinition Phase,
        int TasksPerRound,
        ImmutableArray<string> TaskRefsByTaskRound,
        ImmutableArray<CompetitorId> Field,
        ImmutableArray<int> MinPerGroupByTaskRound,
        ImmutableArray<MinEnforcement> EnforcementByTaskRound,
        ImmutableArray<bool> HasGroupByTaskRound,
        ImmutableArray<Advisory> Warnings);

    // The schedule validation shared by DrawPhase and PrescribeDraw — guards,
    // task resolution, eligible field, per-round minPerGroup resolution. The
    // defect-code prefix is a parameter so each command keeps its own codes
    // for identical conditions: a caller can tell which command rejected
    // without reading the message (TaskRoundFound's rule). Every message is
    // verbatim the one DrawPhase has always emitted.
    // targetGroupSize is the organiser/CD's requested group size (DrawPhase
    // only; PrescribeDraw leaves it null and names its own groups): it
    // overrides the class minimum as the draw's shaping size, but never
    // lowers the bar silently — below a SHALL minimum it refuses, below a
    // SHOULD minimum it draws with a recorded warning. For tasks without a
    // GroupConstraint (NZ N/P) there is no class minimum at all, so the
    // request shapes operational flight groups (individually scored) with an
    // informational warning, and is the only way such a phase splits.
    // targetGroupSizes is the per-task-round form of the same knob (DrawPhase
    // only; PrescribeDraw leaves it null): one entry per resolved task-round,
    // round-major; a null entry falls back to that task-round's class minimum.
    internal Result<ResolvedSchedule> ResolveSchedule(int rounds, ImmutableArray<string> taskRefs, string codePrefix, int? targetGroupSize = null, ImmutableArray<int?>? targetGroupSizes = null)
    {
        // Per-task-round sizes (per-task-group-sizes WI-1): the scalar and
        // the array are alternative arms — supplying both refuses the whole
        // draw atomically. PrescribeDraw never passes the array, so it
        // cannot trip this.
        if (targetGroupSize is not null && targetGroupSizes is not null)
        {
            return Result<ResolvedSchedule>.Failure(
                $"{codePrefix}.targetGroupSizesAndSizeBothSupplied",
                "Supply either TargetGroupSize or TargetGroupSizes, not both.");
        }

        // The guard is "no live phase", not "never drawn": rejecting a draw
        // removes its phase (D2), so a redraw or re-prescription after a
        // rejection is legal and Phases.Length is again the preliminary's
        // ordinal. Flyoff-phase draws stay deferred (deferred-decisions.md).
        if (!Phases.IsEmpty)
        {
            return Result<ResolvedSchedule>.Failure(
                $"{codePrefix}.alreadyDrawn", "A phase has already been drawn for this competition.");
        }

        // Positional index into the class's ordered phase list — NOT a
        // lookup by PhaseDefinition.Ordinal, which is the rulebook's own
        // (often 1-based) numbering and a different scheme entirely.
        var phaseDefinition = AdoptedRules.Definition.Phases[Phases.Length];

        if (rounds < 1)
        {
            return Result<ResolvedSchedule>.Failure($"{codePrefix}.roundsInvalid", "Rounds must be at least 1.");
        }

        if (phaseDefinition.Rounds.MaxRounds is { } maxRounds && rounds > maxRounds)
        {
            return Result<ResolvedSchedule>.Failure(
                $"{codePrefix}.roundsInvalid", string.Create(CultureInfo.InvariantCulture, $"Rounds must not exceed the class's maximum of {maxRounds}."));
        }

        var tasksPerRound = phaseDefinition.Rounds.TasksPerRound;

        // Catalogue choice is per-round single-task by construction; no corpus
        // class needs more, so the combination is refused with a message naming it.
        if (tasksPerRound != 1 && phaseDefinition.Rounds.Kind != CompositionKind.FixedSequence)
        {
            return Result<ResolvedSchedule>.Failure(
                $"{codePrefix}.unsupportedRoundComposition",
                "This phase chooses more than one task per round from a catalogue, which the draw has no rule for choosing.");
        }

        ImmutableArray<string> resolvedTaskRefs;

        if (phaseDefinition.Rounds.Kind == CompositionKind.FixedSequence)
        {
            if (!taskRefs.IsEmpty)
            {
                return Result<ResolvedSchedule>.Failure(
                    $"{codePrefix}.taskSelectionNotPermitted",
                    "This phase's rounds follow a fixed sequence; the class leaves no task choice to make.");
            }

            // A FixedSequence phase whose declared tasks do not match its
            // tasksPerRound has no rule for which tasks fly in a round — no
            // corpus class is in this state today.
            if (phaseDefinition.Tasks.Length != tasksPerRound)
            {
                return Result<ResolvedSchedule>.Failure(
                    $"{codePrefix}.unsupportedRoundComposition",
                    tasksPerRound == 1
                        ? "This phase declares more than one task for a fixed sequence; the draw has no rule for choosing within it."
                        : string.Create(CultureInfo.InvariantCulture, $"This phase flies {tasksPerRound} task(s) per round but declares {phaseDefinition.Tasks.Length}; the draw has no rule for choosing within it."));
            }

            // Definition order, once per round (round-major, task-minor).
            resolvedTaskRefs = [.. Enumerable.Range(0, rounds).SelectMany(_ => phaseDefinition.Tasks.Select(t => t.Code))];
        }
        else
        {
            if (taskRefs.IsEmpty)
            {
                return Result<ResolvedSchedule>.Failure(
                    $"{codePrefix}.taskSelectionRequired",
                    "This phase's rounds are chosen from a catalogue; a task must be named for every round.");
            }

            if (taskRefs.Length != rounds)
            {
                return Result<ResolvedSchedule>.Failure(
                    $"{codePrefix}.taskSelectionCountMismatch",
                    string.Create(CultureInfo.InvariantCulture, $"{rounds} round(s) were requested but {taskRefs.Length} task(s) were named."));
            }

            var catalogueCodes = phaseDefinition.Tasks.Select(t => t.Code).ToImmutableArray();
            var unknownCode = taskRefs.FirstOrDefault(code => !catalogueCodes.Contains(code));
            if (unknownCode is not null)
            {
                return Result<ResolvedSchedule>.Failure(
                    $"{codePrefix}.taskNotInCatalogue",
                    $"'{unknownCode}' is not one of this phase's catalogue task codes ({string.Join(", ", catalogueCodes)}).");
            }

            if (phaseDefinition.Rounds.RequireDistinctTaskPerRound && taskRefs.Distinct().Count() != taskRefs.Length)
            {
                return Result<ResolvedSchedule>.Failure(
                    $"{codePrefix}.taskSelectionNotDistinct",
                    $"This phase requires a different task every round; the catalogue offers {catalogueCodes.Length} distinct task(s).");
            }

            resolvedTaskRefs = taskRefs;
        }

        // The supplied per-task-round array names one entry per resolved
        // task-round (rounds x tasksPerRound); anything else refuses the
        // whole draw atomically. An empty supplied list is a supplied list.
        if (targetGroupSizes is { } suppliedSizes && suppliedSizes.Length != resolvedTaskRefs.Length)
        {
            return Result<ResolvedSchedule>.Failure(
                $"{codePrefix}.targetGroupSizesCountMismatch",
                $"The draw resolves to {resolvedTaskRefs.Length} task-round(s) but {suppliedSizes.Length} per-task-round group size(s) were supplied.");
        }

        var field = Competitors
            .Where(c => c.WithdrawnAt is null)
            .Select(c => c.Id)
            .ToImmutableArray();

        if (field.IsEmpty)
        {
            return Result<ResolvedSchedule>.Failure($"{codePrefix}.fieldEmpty", "No eligible competitors to draw.");
        }

        // No round context: a round-scoped binding can only name a round that
        // already exists (ValidateRoundScope), and the rounds this draw is
        // about to create do not exist yet — only unscoped bindings can apply.
        var bindings = ScoringService.FlattenParameterBindings(ParameterBindings);

        // Resolved for every round before the builder runs, not lazily
        // inside it: the draw is atomic, so an unbound parameter on round 5
        // must fail the whole draw rather than emit a partial schedule.
        var minPerGroupByTaskRound = ImmutableArray.CreateBuilder<int>(resolvedTaskRefs.Length);
        var enforcementByTaskRound = ImmutableArray.CreateBuilder<MinEnforcement>(resolvedTaskRefs.Length);
        var hasGroupByTaskRound = ImmutableArray.CreateBuilder<bool>(resolvedTaskRefs.Length);
        var scheduleWarnings = ImmutableArray.CreateBuilder<Advisory>();

        for (var k = 0; k < resolvedTaskRefs.Length; k++)
        {
            var roundIndex = k / tasksPerRound;
            var taskCode = resolvedTaskRefs[k];
            var task = phaseDefinition.Tasks.First(t => t.Code == taskCode);
            var label = tasksPerRound == 1
                ? string.Create(CultureInfo.InvariantCulture, $"Round {roundIndex + 1} ('{task.Code}')")
                : string.Create(CultureInfo.InvariantCulture, $"Round {roundIndex + 1}, task-round {k % tasksPerRound + 1} ('{task.Code}')");
            var hasGroup = task.Group is not null;

            // Per-task-round entry (per-task-group-sizes WI-1): a non-null
            // entry below 2 refuses naming this task-round; a null entry
            // falls back to the class minimum below (never to the scalar —
            // both arms supplied is refused at the head).
            if (targetGroupSizes?[k] is < 2)
            {
                return Result<ResolvedSchedule>.Failure(
                    $"{codePrefix}.targetGroupSizesEntryInvalid",
                    string.Create(CultureInfo.InvariantCulture, $"{label}: the requested group size ({targetGroupSizes.Value[k]}) must be at least 2."));
            }

            // Effective shaping size for this task-round: the array entry
            // when the array is supplied (null = class minimum), else the
            // scalar apply-to-all shorthand.
            var wantedForTaskRound = targetGroupSizes is { } sizes ? sizes[k] : targetGroupSize;

            // Absent GroupConstraint means the class does not group-score at
            // all (NZ N/P) — one whole-field group, every round; minPerGroup
            // == field.Length makes PhaseDraw.BuildGroups's groupCount
            // formula produce exactly one group without a special case. No
            // minimum, so nothing to warn on; Shall is the inert default.
            // An organiser targetGroupSize overrides that single-group shape
            // with operational flight groups (individually scored — the split
            // changes logistics, not scores), recorded as an informational
            // warning so the choice is visible in the event log.
            if (!hasGroup && wantedForTaskRound is { } wantedOperational)
            {
                hasGroupByTaskRound.Add(false);
                enforcementByTaskRound.Add(MinEnforcement.Shall);

                if (wantedOperational > field.Length)
                {
                    minPerGroupByTaskRound.Add(field.Length);
                    scheduleWarnings.Add(new Advisory(
                        $"{codePrefix}.targetGroupSizeTooLarge",
                        string.Create(CultureInfo.InvariantCulture, $"{label}: the requested group size ({wantedOperational}) exceeds the eligible field ({field.Length}); drawn as a single group.")));
                }
                else
                {
                    minPerGroupByTaskRound.Add(wantedOperational);
                    scheduleWarnings.Add(new Advisory(
                        $"{codePrefix}.operationalGroups",
                        string.Create(CultureInfo.InvariantCulture, $"{label}: drawn in groups of {wantedOperational} at the organiser's request; this class scores individually, so the groups manage flying order only.")));
                }

                continue;
            }

            var minPerGroup = field.Length;
            var enforcement = MinEnforcement.Shall;

            if (task.Group is not null)
            {
                ResolvedGroupConstraint resolvedGroup;
                try
                {
                    resolvedGroup = ParameterResolver.ResolveGroup(task.Group, bindings, AdoptedRules.Definition.Parameters);
                }
                catch (UnresolvedParameterException ex)
                {
                    return Result<ResolvedSchedule>.Failure(
                        $"{codePrefix}.parameterUnbound", $"{label}: {ex.Message}");
                }

                minPerGroup = (int)resolvedGroup.MinPerGroup;
                enforcement = resolvedGroup.MinEnforcement;

                if (wantedForTaskRound is { } wanted)
                {
                    // Organiser-requested shaping size: it may raise the bar
                    // freely (fewer, fuller groups — the F3K.9.1 / 5.5.11.8
                    // direction), but lowering it below the class minimum
                    // follows the minimum's own hardness — SHALL refuses,
                    // SHOULD draws with a recorded warning.
                    if (wanted < minPerGroup)
                    {
                        if (enforcement == MinEnforcement.Should)
                        {
                            scheduleWarnings.Add(new Advisory(
                                $"{codePrefix}.groupBelowClassMinimum",
                                string.Create(CultureInfo.InvariantCulture, $"{label}: the requested group size ({wanted}) is smaller than the class's SHOULD-level minimum group size ({minPerGroup}); drawn with a recorded warning.")));
                            minPerGroup = wanted;
                        }
                        else
                        {
                            return Result<ResolvedSchedule>.Failure(
                                $"{codePrefix}.groupBelowClassMinimum",
                                string.Create(CultureInfo.InvariantCulture, $"{label}: the requested group size ({wanted}) is smaller than the class's minimum group size ({minPerGroup})."));
                        }
                    }
                    else if (wanted > field.Length)
                    {
                        if (enforcement == MinEnforcement.Should)
                        {
                            scheduleWarnings.Add(new Advisory(
                                $"{codePrefix}.fieldTooSmall",
                                string.Create(CultureInfo.InvariantCulture, $"{label}: the eligible field ({field.Length}) is smaller than the requested group size ({wanted}); scheduled with a recorded warning.")));
                        }
                        else
                        {
                            return Result<ResolvedSchedule>.Failure(
                                $"{codePrefix}.fieldTooSmall",
                                string.Create(CultureInfo.InvariantCulture, $"{label}: the eligible field ({field.Length}) is smaller than the requested group size ({wanted})."));
                        }
                    }
                    else
                    {
                        minPerGroup = wanted;
                    }
                }
                else if (minPerGroup > field.Length)
                {
                    // WI-2 (kanban/completed/should-level-minima-warn-dont-refuse.md
                    // G4): a SHOULD-level round minimum warns through — the
                    // draw proceeds (DrawPhase's generator already emits the
                    // single-group shape; a prescription's groups are checked
                    // against G5/G6 below) — while a shall minimum refuses
                    // byte-identically to before.
                    if (enforcement == MinEnforcement.Should)
                    {
                        scheduleWarnings.Add(new Advisory(
                            $"{codePrefix}.fieldTooSmall",
                            string.Create(CultureInfo.InvariantCulture, $"{label}: the eligible field ({field.Length}) is smaller than the class's SHOULD-level minimum group size ({minPerGroup}); scheduled with a recorded warning.")));
                    }
                    else
                    {
                        return Result<ResolvedSchedule>.Failure(
                            $"{codePrefix}.fieldTooSmall",
                            string.Create(CultureInfo.InvariantCulture, $"{label}: the eligible field ({field.Length}) is smaller than the class's minimum group size ({minPerGroup})."));
                    }
                }
            }

            minPerGroupByTaskRound.Add(minPerGroup);
            enforcementByTaskRound.Add(enforcement);
            hasGroupByTaskRound.Add(hasGroup);
        }

        return Result<ResolvedSchedule>.Success(new ResolvedSchedule(
            phaseDefinition,
            tasksPerRound,
            resolvedTaskRefs,
            field,
            minPerGroupByTaskRound.MoveToImmutable(),
            enforcementByTaskRound.MoveToImmutable(),
            hasGroupByTaskRound.MoveToImmutable(),
            scheduleWarnings.ToImmutable()));
    }

    // Instance decide function — WI-2 (kanban/completed/capture-a-score-steel-thread-plan.md).
    // Returns an event for the ENTRY aggregate's stream, not this one — new to
    // the repo and deliberate: the Competition is the sole authority on
    // whether an Entry may exist and what working time it gets (does this
    // coordinate exist, was this competitor drawn into this group, is the
    // field still valid), and Entry itself has no state yet to check any of
    // that against. DrawPhase's early-return style above, not
    // RegisterCompetitor's Defect-chain style: later checks need values (the
    // task-round, the group, the resolved working time) computed by earlier
    // ones, and the happy path needs them again to build the event.
    //
    // Deliberately absent: an "already open" check (a read-model concern —
    // see the plan's WI-8) and any PreparationTime handling (no domain
    // representation for a preparation window exists yet — out of scope).
    // The entry's ReflightRole is data, not a ruling this aggregate makes:
    // whether a competitor is entitled or a filler is a witnessed CD ruling
    // recorded as the role at open and as Reason on the reflight append
    // (kanban/completed/reflight-groups.md WI-3) — Competition cannot
    // adjudicate it, any more than it can hold Entry data.
    //
    // countsForRoundOrdinal/reason (reflight-aggregate-destination.md WI-2)
    // carry the make-up datum — the round whose ladder slot the score
    // aggregates into, and its required entitlement basis. Their write-side
    // rules live here, in the story's order: destinationOnOriginalRole (D6
    // bullet 1 — an Original counts for its own round, always),
    // destinationNotFound, destinationNotEarlier (an earlier round of the
    // same phase), reasonRequired (D4, the AppendReflightGroup parity). The
    // drawn-check is relaxed for reflight-role entries only (D5): the CD's
    // allocation is the act, so a reflight-role entry may be opened into any
    // group of the addressed task-round for a registered, non-withdrawn
    // competitor, and Group.CompetitorRefs stays "the drawn allocation, not
    // who flew" (reflight-groups finding 4). The event carries the datum
    // verbatim; the scoring side's destination-aware law
    // (ScoringService/ReflightSelector) is the belt.
    public Result<EntryOpened> OpenEntry(
        EntryId id,
        int phaseOrdinal,
        int roundOrdinal,
        int taskRoundOrdinal,
        GroupId groupRef,
        CompetitorId competitorRef,
        ReflightRole role,
        DateTimeOffset at,
        int? countsForRoundOrdinal = null,
        string? reason = null)
    {
        var phase = Phases.FirstOrDefault(p => p.Ordinal == phaseOrdinal);
        if (phase is null)
        {
            return Result<EntryOpened>.Failure(
                "openEntry.phaseNotDrawn", "No phase has been drawn with this ordinal.");
        }

        // D4 (kanban/completed/draw-acceptance-redraw.md): the competition
        // begins at acceptance, not at the draw — glossary "once accepted, the
        // competition can begin". Gating on the REFERENCED phase's status (not
        // "any accepted draw exists") is equivalent under P1 and truthful per
        // entry; ordering above is preserved, so an undrawn competition still
        // answers openEntry.phaseNotDrawn first.
        if (phase.Draw.Status != "accepted")
        {
            return Result<EntryOpened>.Failure(
                "entry.drawNotAccepted",
                "The draw has not been accepted — the competition cannot begin yet.");
        }

        var round = phase.Rounds.FirstOrDefault(r => r.Ordinal == roundOrdinal);
        if (round is null)
        {
            return Result<EntryOpened>.Failure(
                "openEntry.roundNotFound", "No round with this ordinal in this phase.");
        }

        var taskRound = round.TaskRounds.FirstOrDefault(tr => tr.Ordinal == taskRoundOrdinal);
        if (taskRound is null)
        {
            return Result<EntryOpened>.Failure(
                "openEntry.taskRoundNotFound", "No task-round with this ordinal in this round.");
        }

        var group = taskRound.Groups.FirstOrDefault(g => g.Id == groupRef);
        if (group is null)
        {
            return Result<EntryOpened>.Failure(
                "openEntry.groupNotFound", "No group with this id in this task-round.");
        }

        if (taskRound.State is TaskRoundState.Complete or TaskRoundState.Annulled)
        {
            return Result<EntryOpened>.Failure(
                "openEntry.taskRoundClosed", "This task-round is complete or annulled.");
        }

        // D5 (reflight-aggregate-destination.md): enforced for Original-role
        // opens only. A reflight-role entry may be opened into any group of
        // the addressed task-round — the CD's allocation is the act, and
        // Group.CompetitorRefs remains "the drawn allocation, not who flew".
        if (role == ReflightRole.Original && !group.CompetitorRefs.Contains(competitorRef))
        {
            return Result<EntryOpened>.Failure(
                "openEntry.competitorNotDrawn", "This competitor was not drawn into this group.");
        }

        // Registration is now checked explicitly, for every role: the
        // relaxation above removed the drawn-check that implicitly guaranteed
        // it for reflight-role opens.
        var competitor = Competitors.FirstOrDefault(c => c.Id == competitorRef);
        if (competitor is null)
        {
            return Result<EntryOpened>.Failure(
                "openEntry.competitorNotRegistered", "This competitor is not registered in this competition.");
        }

        if (competitor.WithdrawnAt is not null)
        {
            return Result<EntryOpened>.Failure(
                "openEntry.competitorWithdrawn", "This competitor has withdrawn.");
        }

        // TaskRound.TaskRef is the task's Code, "the only stable handle" to
        // reference it (Competition.cs, TaskRound's doc comment) — so the
        // task is found by scanning every phase's declared tasks, not by
        // indexing into AdoptedRules.Definition.Phases with this runtime
        // phaseOrdinal: the two numbering schemes are unrelated (see
        // DrawPhase's own note on PhaseDefinition.Ordinal above).
        var task = AdoptedRules.Definition.Phases
            .SelectMany(p => p.Tasks)
            .First(t => t.Code == taskRound.TaskRef);

        if (task.Timing.Kind == WorkingTimeKind.Fixed)
        {
            if (task.Timing.WorkingTime is not { } declaredWorkingTime)
            {
                return Result<EntryOpened>.Failure(
                    "openEntry.workingTimeUndeclared",
                    "This task's timing is Fixed but declares no WorkingTime — a definition defect.");
            }

            // Round-scoped binding for THIS round wins over an unscoped one,
            // per kanban/completed/per-round-parameter-bindings-plan.md.
            var bindings = ScoringService.FlattenParameterBindings(ParameterBindings, phaseOrdinal, roundOrdinal);

            try
            {
                // Validation only, deliberately: the resolved seconds are discarded. The
                // call exists for its two failure modes — openEntry.workingTimeUndeclared
                // above, and openEntry.parameterUnbound here, which is what forces a
                // CD-parameter working time (F5K) to be bound before entries can open.
                // No window is stored: remove-stored-working-time.md.
                _ = ParameterResolver.Resolve(
                    declaredWorkingTime, bindings, AdoptedRules.Definition.Parameters);
            }
            catch (UnresolvedParameterException ex)
            {
                return Result<EntryOpened>.Failure("openEntry.parameterUnbound", ex.Message);
            }
        }

        // The make-up validations (reflight-aggregate-destination.md WI-2,
        // D6/D4), in the story's order, only when a counts-for round is
        // supplied — null means the entry's own round and none of this fires.
        if (countsForRoundOrdinal is { } countsFor)
        {
            if (role == ReflightRole.Original)
            {
                return Result<EntryOpened>.Failure(
                    "openEntry.destinationOnOriginalRole",
                    "An Original entry always counts for its own round; a counts-for round belongs to a reflight-role entry.");
            }

            if (!phase.Rounds.Any(r => r.Ordinal == countsFor))
            {
                return Result<EntryOpened>.Failure(
                    "openEntry.destinationNotFound",
                    string.Create(CultureInfo.InvariantCulture, $"No round with ordinal {countsFor} exists in this phase — the counts-for round must be a drawn round of the same phase."));
            }

            if (countsFor < 1 || countsFor >= roundOrdinal)
            {
                return Result<EntryOpened>.Failure(
                    "openEntry.destinationNotEarlier",
                    string.Create(CultureInfo.InvariantCulture, $"The counts-for round ({countsFor}) must be an earlier round than this entry's own ({roundOrdinal}) — a make-up counts for a round the competitor missed."));
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                return Result<EntryOpened>.Failure(
                    "openEntry.reasonRequired",
                    "A reason is required — it is the recorded entitlement ruling, not an audit breadcrumb.");
            }
        }

        return Result<EntryOpened>.Success(new EntryOpened(
            id,
            Id,
            phaseOrdinal,
            roundOrdinal,
            taskRoundOrdinal,
            groupRef,
            competitorRef,
            role,
            at,
            countsForRoundOrdinal,
            reason));
    }

    // Task-round lifecycle decide functions — WI-1/WI-2/WI-2b
    // (kanban/completed/task-round-lifecycle.md). Defect-chain style, like
    // RegisterCompetitor/WithdrawCompetitor: no later check needs a value an
    // earlier one computed, only the task-round they all share.
    //
    // Deliberately absent from all three: any "has every group flown" check
    // (Competition holds no Entry data, and the CD is the authority on when a
    // round's scores are in) and any ordering check across rounds — rounds are
    // not required to complete in order, or at all (NFR-4). None of the three
    // is ever emitted as a side effect of anything; only its own command
    // produces it.

    public Result<TaskRoundCompleted> CompleteTaskRound(
        int phaseOrdinal, int roundOrdinal, int taskRoundOrdinal, DateTimeOffset at)
    {
        var taskRound = FindTaskRound(phaseOrdinal, roundOrdinal, taskRoundOrdinal);

        var defect = TaskRoundFound(taskRound, "completeTaskRound")
            ?? (taskRound!.State switch
            {
                TaskRoundState.Complete => new Defect(
                    "completeTaskRound.alreadyComplete", "$.taskRoundOrdinal",
                    "This task-round is already complete."),

                // An annulment is a resolution, not a way-station: an annulled
                // task-round is reopened first, never completed in place.
                TaskRoundState.Annulled => new Defect(
                    "completeTaskRound.annulled", "$.taskRoundOrdinal",
                    "This task-round is annulled; reopen it before completing it."),
                _ => null,
            });

        return defect is not null
            ? Result<TaskRoundCompleted>.Failure(defect.Code, defect.Message)
            : Result<TaskRoundCompleted>.Success(
                new TaskRoundCompleted(phaseOrdinal, roundOrdinal, taskRoundOrdinal, at));
    }

    /// <summary>
    /// A Complete task-round MAY be annulled — the reverse of
    /// <see cref="CompleteTaskRound"/>'s rule: a round read out and then found
    /// faulty is the ordinary case. <paramref name="reason"/> is validated here
    /// rather than in the handler (unlike BindParameter's <c>By</c>) because it
    /// is a substantive record of a ruling, not an audit breadcrumb.
    /// </summary>
    public Result<TaskRoundAnnulled> AnnulTaskRound(
        int phaseOrdinal, int roundOrdinal, int taskRoundOrdinal, string reason, DateTimeOffset at)
    {
        var taskRound = FindTaskRound(phaseOrdinal, roundOrdinal, taskRoundOrdinal);

        var defect = TaskRoundFound(taskRound, "annulTaskRound")
            ?? (taskRound!.State is TaskRoundState.Annulled
                ? new Defect("annulTaskRound.alreadyAnnulled", "$.taskRoundOrdinal", "This task-round is already annulled.")
                : null)
            ?? ReasonGiven(reason, "annulTaskRound");

        return defect is not null
            ? Result<TaskRoundAnnulled>.Failure(defect.Code, defect.Message)
            : Result<TaskRoundAnnulled>.Success(
                new TaskRoundAnnulled(phaseOrdinal, roundOrdinal, taskRoundOrdinal, reason, at));
    }

    /// <summary>
    /// Complete → Drawn and Annulled → Drawn are BOTH permitted: an annulment
    /// made in error is as correctable as a premature completion, and refusing
    /// the second would reintroduce exactly the dead end this event exists to
    /// remove.
    /// <para>
    /// Reopening does not touch any <see cref="Finalisation"/>. A competition
    /// finalised and then reopened at the round level will have a declared
    /// result that no longer matches the derived one — that divergence being
    /// visible is the entire point of storing <see cref="DeclaredResult"/>s.
    /// </para>
    /// </summary>
    public Result<TaskRoundReopened> ReopenTaskRound(
        int phaseOrdinal, int roundOrdinal, int taskRoundOrdinal, string reason, DateTimeOffset at)
    {
        var taskRound = FindTaskRound(phaseOrdinal, roundOrdinal, taskRoundOrdinal);

        var defect = TaskRoundFound(taskRound, "reopenTaskRound")
            ?? (taskRound!.State is TaskRoundState.Complete or TaskRoundState.Annulled
                ? null
                : new Defect("reopenTaskRound.notClosed", "$.taskRoundOrdinal", $"This task-round is {taskRound.State}; there is nothing to reopen."))
            ?? ReasonGiven(reason, "reopenTaskRound");

        return defect is not null
            ? Result<TaskRoundReopened>.Failure(defect.Code, defect.Message)
            : Result<TaskRoundReopened>.Success(
                new TaskRoundReopened(phaseOrdinal, roundOrdinal, taskRoundOrdinal, reason, at));
    }

    // Instance decide function — WI-2 (kanban/completed/reflight-groups.md).
    // Early-return style, like DrawPhase/OpenEntry: later checks need the rule
    // and the resolved MinNewGroupSize that earlier ones computed, and the
    // happy path needs the resolved rule again to build the event.
    //
    // Deliberately absent (mirroring the lifecycle functions' own omissions):
    // any check that a member already flew this task-round, that an entitled
    // member exists, or that a member already holds a reflight entry —
    // Competition holds no Entry data (its own design note above, OpenEntry);
    // entitlement and membership are CD rulings recorded as `Reason` and as
    // Entry `Role`s, and the duplicate-reflight guard is WI-5's, on the Entry
    // side, where the data lives.
    public Result<ReflightGroupAppended> AppendReflightGroup(
        int phaseOrdinal,
        int roundOrdinal,
        int taskRoundOrdinal,
        ImmutableArray<CompetitorId> members,
        string reason,
        DateTimeOffset at)
    {
        var taskRound = FindTaskRound(phaseOrdinal, roundOrdinal, taskRoundOrdinal);
        if (taskRound is null)
        {
            return Result<ReflightGroupAppended>.Failure(
                "appendReflightGroup.taskRoundNotFound",
                "No task-round at these phase/round/task-round ordinals.");
        }

        // Annulled refuses; Complete/Drawn/InProgress all allow — the
        // protest-driven reflight after a round is read out is the ordinary
        // late case (planner's call, reflight-groups.md).
        if (taskRound.State is TaskRoundState.Annulled)
        {
            return Result<ReflightGroupAppended>.Failure(
                "appendReflightGroup.taskRoundAnnulled",
                "This task-round is annulled; reopen it before appending a reflight group.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result<ReflightGroupAppended>.Failure(
                "appendReflightGroup.reasonRequired",
                "A reason is required — it is the recorded entitlement ruling, not an audit breadcrumb.");
        }

        // TaskRound.TaskRef is the task's Code — the one stable handle (see
        // OpenEntry's own note). The class-level default, overridden per-task
        // where the task declares one.
        var rule = ResolveReflightRule(taskRound.TaskRef);

        if (rule.MinNewGroupSize is null)
        {
            return Result<ReflightGroupAppended>.Failure(
                "appendReflightGroup.newGroupNeverFormed",
                "This class never forms new reflight groups; the re-flyer rejoins the running order (F26).");
        }

        // Belt and braces: a hypothetical class declaring both a non-null min
        // and a NotPermitted selection. The seed corpus's null-min classes
        // (F3F.1.5, NZ N/P) ordinarily refuse above already.
        if (rule.EntitledScores is ReflightSelection.NotPermitted
            || rule.OthersScore is ReflightSelection.NotPermitted)
        {
            return Result<ReflightGroupAppended>.Failure(
                "appendReflightGroup.notPermitted",
                "This class permits no re-flight at all.");
        }

        var bindings = ScoringService.FlattenParameterBindings(ParameterBindings, phaseOrdinal, roundOrdinal);

        decimal resolvedMin;
        try
        {
            resolvedMin = ParameterResolver.Resolve(rule.MinNewGroupSize, bindings, AdoptedRules.Definition.Parameters);
        }
        catch (UnresolvedParameterException ex)
        {
            return Result<ReflightGroupAppended>.Failure(
                "appendReflightGroup.parameterUnbound", ex.Message);
        }

        if (members.IsEmpty)
        {
            return Result<ReflightGroupAppended>.Failure(
                "appendReflightGroup.membersEmpty",
                "A reflight group must name at least one member.");
        }

        if (members.Any(m => !Competitors.Any(c => c.Id == m)))
        {
            return Result<ReflightGroupAppended>.Failure(
                "appendReflightGroup.memberNotRegistered",
                "A reflight group member is not a registered competitor in this competition.");
        }

        if (members.Any(m => Competitors.First(c => c.Id == m).WithdrawnAt is not null))
        {
            return Result<ReflightGroupAppended>.Failure(
                "appendReflightGroup.memberWithdrawn",
                "A reflight group member has withdrawn.");
        }

        if (members.Distinct().Count() != members.Length)
        {
            return Result<ReflightGroupAppended>.Failure(
                "appendReflightGroup.memberDuplicated",
                "A reflight group names the same competitor more than once.");
        }

        var minNewGroupSize = (int)resolvedMin;
        if (members.Length < minNewGroupSize)
        {
            return Result<ReflightGroupAppended>.Failure(
                "appendReflightGroup.groupTooSmall",
                string.Create(CultureInfo.InvariantCulture, $"A reflight group needs at least {minNewGroupSize} members; got {members.Length}."));
        }

        var group = new Group
        {
            Id = GroupId.New(),
            Ordinal = taskRound.Groups.Length + 1,
            CompetitorRefs = members,
            Kind = GroupKind.Reflight,
        };

        return Result<ReflightGroupAppended>.Success(
            new ReflightGroupAppended(phaseOrdinal, roundOrdinal, taskRoundOrdinal, group, reason, at));
    }

    // Instance decide function — WI-2 (kanban/completed/lane-assignment.md).
    // Early-return style, like AppendReflightGroup beside it. Decisions D1–D4
    // of that story: D1 — one generic spot label, a distinct positive integer
    // per live member, not required contiguous (a broken lane skipped is the
    // ordinary case); D2 — always explicit, per group: the command assigns or
    // replaces the COMPLETE mapping, the domain never infers a spot from
    // sequence position, and until assigned a group simply reads unassigned;
    // D3 — live mutable, dies with the draw: no acceptance or task-round-state
    // gate beyond annulment (spots are operational configuration, assignable
    // from draw time onward, re-assignable while the round lives — last
    // assignment wins, the audit trail is the stream), and a rejected draw
    // removes the phase with every assignment on it; D4 — full coverage: one
    // command assigns every live member of the group, and a competitor who
    // withdraws after assignment leaves the entry recorded, reading as vacant
    // on the read side.
    //
    // Live membership is re-derived here from the fold, never trusted from the
    // caller: drawn ∧ exists in Competitors ∧ WithdrawnAt is null — the same
    // definition RecordingCore uses for Expected (TaskRoundRecording.cs,
    // ComputeGroupViews). Success emits the spots AS GIVEN — no reordering,
    // no normalisation; the fold stores exactly what was commanded and the
    // read view sorts.
    //
    // Rules check (fai-rules, 2026-08-31): no class rule varies the data
    // shape of an assignment — F5J 5.5.11.7 d/f and NZ.2.4.6 make the
    // designated spot a scoring consequence enforced by the consuming system;
    // re-flight priority 1's "additional launch spots" makes appended
    // reflight groups spot consumers too, which is why this works on any
    // group of the task-round, drawn or appended. Nothing lands in the class
    // definition (NFR-1/NFR-2 respected by absence).
    public Result<GroupSpotsAssigned> AssignGroupSpots(
        int phaseOrdinal, int roundOrdinal, int taskRoundOrdinal,
        GroupId groupRef,
        IReadOnlyList<GroupSpot> spots,
        DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(spots);

        var taskRound = FindTaskRound(phaseOrdinal, roundOrdinal, taskRoundOrdinal);
        if (taskRound is null)
        {
            return Result<GroupSpotsAssigned>.Failure(
                "assignSpots.taskRoundNotFound",
                "No task-round at these phase/round/task-round ordinals.");
        }

        // Annulled refuses; Complete/Drawn/InProgress all allow — the
        // AppendReflightGroup precedent: an annulment is a resolution, not a
        // way-station, but an annulled task-round has resolved the flying
        // these spots would arrange.
        if (taskRound.State is TaskRoundState.Annulled)
        {
            return Result<GroupSpotsAssigned>.Failure(
                "assignSpots.taskRoundAnnulled",
                "This task-round is annulled; reopen it before assigning field spots.");
        }

        var group = taskRound.Groups.FirstOrDefault(g => g.Id == groupRef);
        if (group is null)
        {
            return Result<GroupSpotsAssigned>.Failure(
                "assignSpots.groupNotFound",
                "No group with this id in this task-round.");
        }

        if (spots.Count == 0)
        {
            return Result<GroupSpotsAssigned>.Failure(
                "assignSpots.assignmentsEmpty",
                "A spot assignment must cover every live member of the group; the list is empty.");
        }

        // D4's live-membership boundary, derived above from the fold — an
        // unknown id and a withdrawn one are the same defect: neither is a
        // live member the assignment may name.
        var liveMembers = group.CompetitorRefs
            .Where(drawn => Competitors.FirstOrDefault(c => c.Id == drawn) is { WithdrawnAt: null })
            .ToImmutableArray();

        if (spots.Any(s => !liveMembers.Contains(s.CompetitorRef)))
        {
            return Result<GroupSpotsAssigned>.Failure(
                "assignSpots.competitorNotInGroup",
                "A spot is assigned to a competitor who is not a live member of this group — not drawn into it, or withdrawn.");
        }

        if (spots.Select(s => s.CompetitorRef).Distinct().Count() != spots.Count)
        {
            return Result<GroupSpotsAssigned>.Failure(
                "assignSpots.competitorRepeated",
                "A spot assignment names the same competitor more than once.");
        }

        if (spots.Select(s => s.Spot).Distinct().Count() != spots.Count)
        {
            return Result<GroupSpotsAssigned>.Failure(
                "assignSpots.spotDuplicated",
                "A spot assignment gives the same spot number more than once.");
        }

        if (spots.Any(s => s.Spot < 1))
        {
            return Result<GroupSpotsAssigned>.Failure(
                "assignSpots.spotInvalid",
                "A spot number must be a positive integer.");
        }

        // Full coverage (D4): a live member with no assignment is an
        // incomplete mapping, not a partially-applied one — the command
        // replaces whole or not at all.
        if (!liveMembers.All(member => spots.Any(s => s.CompetitorRef == member)))
        {
            return Result<GroupSpotsAssigned>.Failure(
                "assignSpots.memberMissing",
                "A live member of this group has no spot — the assignment must cover every live member.");
        }

        // As given: no reordering, no normalisation — the fold stores exactly
        // what was commanded; the read view sorts.
        return Result<GroupSpotsAssigned>.Success(
            new GroupSpotsAssigned(phaseOrdinal, roundOrdinal, taskRoundOrdinal, groupRef, [.. spots], at));
    }

    private TaskRound? FindTaskRound(int phaseOrdinal, int roundOrdinal, int taskRoundOrdinal) =>
        Phases.FirstOrDefault(p => p.Ordinal == phaseOrdinal)
            ?.Rounds.FirstOrDefault(r => r.Ordinal == roundOrdinal)
            ?.TaskRounds.FirstOrDefault(tr => tr.Ordinal == taskRoundOrdinal);

    // Both draw-lifecycle commands act on THE LIVE PHASE — the single element
    // of Phases (kanban/completed/draw-acceptance-redraw.md, P1: at most one).
    private Phase? LivePhase() =>
        Phases.IsEmpty ? null : Phases.Single();

    // One code per command rather than one shared code, so a caller can tell
    // which command rejected without reading the message — TaskRoundFound's
    // rule.
    private static Defect? DrawnPhaseFound(Phase? phase, string command) =>
        phase is null
            ? new Defect($"{command}.noDrawnPhase", "$.competitionId", "No phase has been drawn for this competition.")
            : null;

    // The task-scan + class-default fallback shared by AppendReflightGroup and
    // RecordReflightRuling (reflight-scoring-rulings.md WI-2): the class-level
    // ReflightRule, overridden per-task where the task declares one.
    private ReflightRule ResolveReflightRule(string taskCode) =>
        AdoptedRules.Definition.Phases
            .SelectMany(p => p.Tasks)
            .First(t => t.Code == taskCode)
            .Reflight ?? AdoptedRules.Definition.Reflight;

    // One code per command rather than one shared code, so a caller can tell
    // which command rejected without reading the message.
    private static Defect? TaskRoundFound(TaskRound? taskRound, string command) =>
        taskRound is null
            ? new Defect($"{command}.taskRoundNotFound", "$.taskRoundOrdinal", "No task-round at these phase/round/task-round ordinals.")
            : null;

    private static Defect? ReasonGiven(string reason, string command) =>
        string.IsNullOrWhiteSpace(reason)
            ? new Defect($"{command}.reasonRequired", "$.reason", "A reason is required — it is the recorded ruling, not an audit breadcrumb.")
            : null;

    // Instance decide function — WI-3 (kanban/completed/task-round-lifecycle.md).
    // DrawPhase's early-return style, not the Defect chain above: the validity
    // check needs the resolved MinRounds and the per-phase completed-round
    // counts, and the happy path needs neither again but the checks build on
    // each other.
    //
    // The gate is entirely data-driven off PhaseDefinition.Validity — the row
    // that varies across classes (F3J 4, F3K 5, F5J 4, F5L 4, F3B "1 round +
    // 1 task", F5K a CD parameter) is a field of the class model, never a
    // branch here (AGENTS.md's core architectural law).
    //
    // DeclaredResults and declaredTeamResults arrive already computed: the
    // handler scores the competition AND the team classification and maps
    // both, exactly as this aggregate receives an already-resolved
    // AdoptedRules rather than reaching out for one (teams-mvp.md WI-7).
    //
    // The two team checks beside noResults are the payload-shape pair of the
    // same shape the individual results have: a finalisation of a competition
    // whose team classification is enabled with teams defined MUST declare
    // team results (the handler derives them for every defined team, so an
    // empty set can only be caller error), and a competition without a
    // running team classification MUST NOT carry any. An enabled
    // classification with no teams defined permits empty — there is nothing
    // to declare, a state rather than an error, matching the engine's own
    // empty-standings stance.
    public Result<Finalised> Finalise(
        ImmutableArray<DeclaredResult> declaredResults,
        ImmutableArray<DeclaredTeamResult> declaredTeamResults,
        string by,
        DateTimeOffset at)
    {
        if (string.IsNullOrWhiteSpace(by))
        {
            return Result<Finalised>.Failure(
                "finalise.byRequired", "By is required — a self-declared CD name, not an authorisation claim.");
        }

        // Finalisation.DeclaredResults is 1..*.
        if (declaredResults.IsEmpty)
        {
            return Result<Finalised>.Failure(
                "finalise.noResults", "A finalisation must declare at least one result.");
        }

        var teamClassificationRunning = TeamClassification is { Enabled: true };

        if (!teamClassificationRunning && !declaredTeamResults.IsEmpty)
        {
            return Result<Finalised>.Failure(
                "finalise.teamResultsNotPermitted",
                "Team classification is disabled or never configured, so there is no team result to declare.");
        }

        if (teamClassificationRunning && !ScoringTeams.IsEmpty && declaredTeamResults.IsEmpty)
        {
            return Result<Finalised>.Failure(
                "finalise.teamResultsMissing",
                "Team classification is enabled and scoring teams are defined, so the finalisation must declare team results.");
        }

        if (Finalisations.Any(f => f.Scope == FinalisationScope.Competition))
        {
            var lastFinalisation = Finalisations
                .Where(f => f.Scope == FinalisationScope.Competition)
                .MaxBy(f => f.At);

            // Allow re-finalisation only if there are new tie-break outcomes
            // recorded after the last finalisation.
            var hasNewTieBreakOutcomes = lastFinalisation is not null && TieBreakOutcomes.Any(tbo => tbo.At > lastFinalisation.At);

            if (!hasNewTieBreakOutcomes)
            {
                return Result<Finalised>.Failure(
                    "finalise.alreadyFinalised", "This competition has already been finalised.");
            }
        }

        // No round context: MinRounds is a phase-level datum, exactly as
        // DrawPhase resolves MinPerGroup with no round context.
        var bindings = ScoringService.FlattenParameterBindings(ParameterBindings);

        // The plan (WI-3) predicted this needed no Phases.IsEmpty check —
        // "an undrawn competition has zero complete rounds and fails
        // notEnoughRounds". That reasoning was wrong and the tests caught it:
        // the gate below is a loop over Phases, so with no phases the body
        // never runs and the class's MinRounds is never consulted. Same defect
        // code, because it is the same fact about the same competition: it has
        // flown nothing.
        if (Phases.IsEmpty)
        {
            return Result<Finalised>.Failure(
                "finalise.notEnoughRounds", "No phase has been drawn, so no round has been flown to a result.");
        }

        foreach (var phase in Phases)
        {
            // Positional index, matching ScoringService — Phase.Ordinal is the
            // 0-based position PhaseDrawn assigned it, NOT a lookup by
            // PhaseDefinition.Ordinal, which is the rulebook's own (often
            // 1-based) numbering and an unrelated scheme. See DrawPhase's
            // fuller note on the same distinction.
            var validity = AdoptedRules.Definition.Phases[phase.Ordinal].Validity;

            decimal minRounds;
            try
            {
                minRounds = ParameterResolver.Resolve(validity.MinRounds, bindings, AdoptedRules.Definition.Parameters);
            }
            catch (UnresolvedParameterException ex)
            {
                return Result<Finalised>.Failure("finalise.parameterUnbound", string.Create(CultureInfo.InvariantCulture, $"Phase {phase.Ordinal}: {ex.Message}"));
            }

            // IsFullyFlown, not IsCompleteOrAnnulled: an annulled round
            // resolved the competition's progress but produced no result, so
            // it cannot make a contest valid. WI-0 gave the two questions two
            // names so this gate cannot pick up the wrong one.
            var flownRounds = phase.Rounds.Where(r => r.IsFullyFlown).ToImmutableArray();

            if (flownRounds.Length < minRounds)
            {
                return Result<Finalised>.Failure(
                    "finalise.notEnoughRounds",
                    string.Create(CultureInfo.InvariantCulture, $"Phase {phase.Ordinal}: {flownRounds.Length} round(s) flown to a result, but the class requires {minRounds}."));
            }

            if (validity.MinTasks is { } minTasks)
            {
                var distinctTasks = flownRounds
                    .SelectMany(r => r.TaskRounds)
                    .Select(tr => tr.TaskRef)
                    .Distinct()
                    .Count();

                if (distinctTasks < minTasks)
                {
                    return Result<Finalised>.Failure(
                        "finalise.notEnoughTasks",
                        string.Create(CultureInfo.InvariantCulture, $"Phase {phase.Ordinal}: {distinctTasks} distinct task(s) flown to a result, but the class requires {minTasks}."));
                }
            }
        }

        var finalisation = new Finalisation
        {
            Scope = FinalisationScope.Competition,
            // Always 1 this thread — alreadyFinalised above rejects a second.
            // Written generically so reopening (revision >= 2) needs no change
            // here when it lands.
            Revision = Finalisations.Count(f => f.Scope == FinalisationScope.Competition) + 1,
            By = by,
            At = at,
            DeclaredResults = declaredResults,
            DeclaredTeamResults = declaredTeamResults,
        };

        return Result<Finalised>.Success(new Finalised(finalisation));
    }

    // Instance decide function — WI-4 (kanban/completed/annul-and-penalise-the-second-entry-thread.md).
    // Defect-chain style, like WithdrawCompetitor: no later check needs a value
    // an earlier one computed. Reads AdoptedRules.Definition.Penalties from its
    // own state — the same self-service read OpenEntry makes of AdoptedRules;
    // unlike Entry, Competition holds the adopted rules. Deliberately no
    // finalisation gate (an aggregate penalty is a ruling about recorded
    // results, and the ordinary case is a protest after the contest looked
    // finished — NFR-4's world, the same stance as decision 6's annulment
    // note) and no withdrawn check (decision 8: withdrawal leaves scores
    // intact, so an aggregate deduction against a withdrawn competitor's
    // accumulated score still deducts).
    public Result<PenaltyRecorded> RecordPenalty(Penalty penalty)
    {
        ArgumentNullException.ThrowIfNull(penalty);

        var defect = ValidatePenaltyScope(penalty)
            ?? ValidateCompetitorSubject(penalty)
            ?? ValidateCompetitorExists(penalty.CompetitorRef!.Value)
            ?? ValidateDeclaredShape(penalty)
            ?? ValidateTaskRoundCoordinate(penalty.TaskRound, "recordPenalty")
            ?? ValidateInfractionType(penalty.InfractionType)
            ?? ValidatePermittedScopes(penalty)
            ?? ValidateZeroEffectHasTaskRound(penalty)
            ?? ValidateByNotBlank(penalty.By, "recordPenalty");

        return defect is not null
            ? Result<PenaltyRecorded>.Failure(defect.Code, defect.Message)
            : Result<PenaltyRecorded>.Success(new PenaltyRecorded(penalty));
    }

    // Scope is derived: no task-round means Competition scope, a task-round means TaskRound scope.
    // The adopted class is not consulted: a discretionary penalty names no declared infraction.
    public Result<PenaltyRecorded> RecordDiscretionaryPenalty(
        CompetitorId competitorRef, TaskRoundCoordinate? taskRound, PenaltyEffectSpec effect, string reason, string? by)
    {
        ArgumentNullException.ThrowIfNull(effect);
        var defect = ValidateCompetitorExists(competitorRef)
            ?? ValidateDiscretionaryReason(reason)
            ?? ValidateDiscretionaryEffect(effect)
            ?? ValidateTaskRoundCoordinate(taskRound, "recordDiscretionaryPenalty")
            ?? ValidateZeroEffectTaskRound(effect, taskRound)
            ?? ValidateByNotBlank(by, "recordDiscretionaryPenalty");

        if (defect is not null)
        {
            return Result<PenaltyRecorded>.Failure(defect.Code, defect.Message);
        }

        var penalty = new Penalty
        {
            Scope = taskRound is null ? PenaltyScope.Competition : PenaltyScope.TaskRound,
            CompetitorRef = competitorRef,
            TaskRound = taskRound,
            Discretionary = effect,
            Reason = reason,
            By = by,
        };
        return Result<PenaltyRecorded>.Success(new PenaltyRecorded(penalty));
    }

    // A declared penalty takes its cost from the class definition and carries no reason.
    private static Defect? ValidateDeclaredShape(Penalty penalty)
    {
        if (penalty.Discretionary is not null)
        {
            return new Defect("recordPenalty.discretionaryNotAllowed", "$.discretionary",
                "A declared penalty takes its cost from the class definition; a discretionary cost needs the discretionary command.");
        }

        return penalty.Reason is not null
            ? new Defect("recordPenalty.reasonNotAllowed", "$.reason",
                "A declared penalty carries no reason; the reason belongs to a discretionary penalty.")
            : null;
    }

    private static Defect? ValidateDiscretionaryReason(string reason) =>
        string.IsNullOrWhiteSpace(reason)
            ? new Defect("recordDiscretionaryPenalty.reasonRequired", "$.reason",
                "A discretionary penalty needs a reason in the recorder's own words.")
            : null;

    // Flight scope is not open to discretionary penalties, so ZeroFlight is refused.
    // A discretionary penalty is never harsher than Disqualify (C.19.1).
    private static Defect? ValidateDiscretionaryEffect(PenaltyEffectSpec effect) => effect.Effect switch
    {
        PenaltyEffect.DeductPoints when effect.Points is null =>
            new Defect("recordDiscretionaryPenalty.amountRequired", "$.effect.points", "A points deduction needs an amount."),
        PenaltyEffect.DeductPoints when effect.Points <= 0m =>
            new Defect("recordDiscretionaryPenalty.amountNotPositive", "$.effect.points", "A points deduction must be above zero."),
        PenaltyEffect.DeductPoints => null,
        PenaltyEffect.Disqualify or PenaltyEffect.ZeroRound or PenaltyEffect.ZeroTask when effect.Points is not null =>
            new Defect("recordDiscretionaryPenalty.amountForbidden", "$.effect.points", "Only a points deduction takes an amount."),
        PenaltyEffect.Disqualify or PenaltyEffect.ZeroRound or PenaltyEffect.ZeroTask => null,
        PenaltyEffect.ZeroFlight => new Defect("recordDiscretionaryPenalty.zeroFlightRefused", "$.effect",
            "A discretionary penalty cannot zero a flight; flight scope is not open to discretionary penalties."),
        _ => new Defect("recordDiscretionaryPenalty.effectNotDefined", "$.effect",
            "The effect is not one of the defined penalty effects."),
    };

    // Each zeroing effect names the task-round it zeroes.
    private static Defect? ValidateZeroEffectTaskRound(PenaltyEffectSpec effect, TaskRoundCoordinate? taskRound) =>
        (effect.Effect is PenaltyEffect.ZeroRound or PenaltyEffect.ZeroTask) && taskRound is null
            ? new Defect("recordDiscretionaryPenalty.zeroEffectRequiresTaskRound", "$.taskRound",
                "A zeroing effect zeroes the task-round it names, so a task-round is required.")
            : null;

    private static Defect? ValidatePenaltyScope(Penalty penalty) =>
        penalty.Scope is PenaltyScope.TaskRound or PenaltyScope.Competition
            ? null
            : new Defect("recordPenalty.wrongScope", "$.scope",
                $"A penalty recorded against a Competition must be TaskRound or Competition scoped; got {penalty.Scope}.");

    private static Defect? ValidateCompetitorSubject(Penalty penalty) =>
        penalty.CompetitorRef is null
            ? new Defect("recordPenalty.competitorRequired", "$.competitorRef",
                "A TaskRound/Competition-scoped penalty must name the competitor it is against.")
            : null;

    // Code-prefix parameter, not a hardcoded "recordPenalty.*": the coordinate
    // navigation is shared with RecordReflightRuling
    // (reflight-scoring-rulings.md WI-2), and each command keeps its own code.
    private Defect? ValidateTaskRoundCoordinate(TaskRoundCoordinate? coordinate, string command)
    {
        if (coordinate is null)
        {
            return null;
        }

        var phase = Phases.FirstOrDefault(p => p.Ordinal == coordinate.PhaseOrdinal);
        if (phase is null)
        {
            return new Defect($"{command}.taskRoundNotFound", "$.taskRound",
                string.Create(CultureInfo.InvariantCulture, $"No phase has been drawn with ordinal {coordinate.PhaseOrdinal}."));
        }

        var round = phase.Rounds.FirstOrDefault(r => r.Ordinal == coordinate.RoundOrdinal);
        if (round is null)
        {
            return new Defect($"{command}.taskRoundNotFound", "$.taskRound",
                string.Create(CultureInfo.InvariantCulture, $"No round with ordinal {coordinate.RoundOrdinal} in phase {coordinate.PhaseOrdinal}."));
        }

        var taskRound = round.TaskRounds.FirstOrDefault(tr => tr.Ordinal == coordinate.TaskRoundOrdinal);
        if (taskRound is null)
        {
            return new Defect($"{command}.taskRoundNotFound", "$.taskRound",
                string.Create(CultureInfo.InvariantCulture, $"No task-round with ordinal {coordinate.TaskRoundOrdinal} in round {coordinate.RoundOrdinal}."));
        }

        return null;
    }

    // The single infraction-type lookup for the decide chain (WI-1:
    // kanban/completed/aggregated-scoped-zero-effects-and-entry-scoped-disqualify-no-op.md#wi-1) —
    // extracted so ValidateInfractionType and the Zero*-anchoring check below
    // share it instead of each re-scanning AdoptedRules.Definition.Penalties.
    // First match wins, the same discipline PenaltyEngine.BuildDefinitionLookup
    // uses at score time.
    private PenaltyDefinition? FindPenaltyDefinition(string? infractionType) =>
        AdoptedRules.Definition.Penalties.FirstOrDefault(d => d.InfractionType == infractionType);

    private Defect? ValidateInfractionType(string? infractionType) =>
        FindPenaltyDefinition(infractionType) is not null
            ? null
            : new Defect("recordPenalty.infractionTypeNotDeclared", "$.infractionType",
                $"'{infractionType}' is not an infraction type declared by the adopted class definition.");

    // Scope gate (WI-1: kanban/completed/permitted-scopes-on-penalty-definitions.md#wi-1,
    // D-2): sits immediately after ValidateInfractionType so it shares the
    // FindPenaltyDefinition lookup, and precedes ValidateZeroEffectHasTaskRound
    // so a mis-scoped Zero* record reports the scope, not the missing coordinate.
    private Defect? ValidatePermittedScopes(Penalty penalty) =>
        FindPenaltyDefinition(penalty.InfractionType) is { } def
        && def.PermittedScopes is { } permitted
        && !permitted.Contains(penalty.Scope)
            ? new Defect("recordPenalty.scopeNotAllowed", "$.scope",
                $"'{penalty.InfractionType}' declares permitted scopes "
                + $"[{string.Join(", ", permitted)}]; {penalty.Scope} is not one of them.")
            : null;

    // WI-1, D-A3 (write side): every zeroing clause in the rule corpus names its
    // round (F3K.1.2, F3K.4.1, F3B.2.2 p — story cross-references), so a
    // Zero*-carrying record without a task-round coordinate is incomplete data,
    // not a differently-scoped one: the coordinate is what routes the zeroing
    // to the one stage that can act on it (ScoringService's task-round walk).
    // Keyed off PenaltyEffect values generically, never on a class (NFR-1).
    // Wired after ValidateInfractionType so the definition lookup is shared.
    private Defect? ValidateZeroEffectHasTaskRound(Penalty penalty) =>
        FindPenaltyDefinition(penalty.InfractionType) is { } def
        && def.Effects.Any(e => e.Effect is PenaltyEffect.ZeroFlight
                                         or PenaltyEffect.ZeroRound
                                         or PenaltyEffect.ZeroTask)
        && penalty.TaskRound is null
            ? new Defect("recordPenalty.zeroEffectRequiresTaskRound", "$.taskRound",
                $"'{penalty.InfractionType}' carries a zeroing effect, which acts on the task-round it "
                + "zeroes — a task-round coordinate is required.")
            : null;

    private static Defect? ValidateByNotBlank(string? by, string command) =>
        by is not null && string.IsNullOrWhiteSpace(by)
            ? new Defect($"{command}.byBlank", "$.by",
                "By, when supplied, must not be blank — an absent By is fine, a blank one is a typo.")
            : null;

    // Instance decide function — WI-2 (reflight-scoring-rulings.md). Defect-chain
    // style, like RecordPenalty beside it: no later check needs a value an
    // earlier one computed beyond what FindTaskRound already returns. Validates
    // the ruling against the adopted class's RESOLVED ReflightRule — data, never
    // a branch on class (AGENTS.md's core architectural law).
    //
    // Deliberately absent (lifecycle-function style):
    //   - No entry-existence or pair-shape check (planner's call 3, NFR-4): a
    //     ruling may precede capture (the CD rules at the incident) or follow
    //     it (scoring recomputes per query). A ruling whose pair of entries
    //     never materialises simply never matches a candidate pair.
    //   - No uniqueness check (decision 2): re-recording for the same
    //     (task-round, competitor) supersedes — the most recently logged ruling
    //     is the effective one, and the log keeps every decision.
    //   - No per-role necessity check in mixed classes (planner's call 4): where
    //     exactly one slot is silent (F3F), Competition holds no entry data, so
    //     it cannot know the competitor's role; such a ruling may turn out inert,
    //     and scoring ignores it by RR1.
    public Result<ReflightRulingRecorded> RecordReflightRuling(ReflightRuling ruling)
    {
        ArgumentNullException.ThrowIfNull(ruling);

        var taskRound = FindTaskRound(
            ruling.TaskRound.PhaseOrdinal, ruling.TaskRound.RoundOrdinal, ruling.TaskRound.TaskRoundOrdinal);

        var defect = ValidateSelectionIsAResolution(ruling.Selection)
            ?? ReasonGiven(ruling.Reason, "recordReflightRuling")
            ?? ValidateByNotBlank(ruling.By, "recordReflightRuling")
            ?? ValidateTaskRoundCoordinate(ruling.TaskRound, "recordReflightRuling")
            ?? ValidateTaskRoundNotAnnulled(taskRound)
            ?? ValidateRulingCompetitorRegistered(ruling.CompetitorRef)
            ?? ValidateClassRuleSilent(taskRound);

        return defect is not null
            ? Result<ReflightRulingRecorded>.Failure(defect.Code, defect.Message)
            : Result<ReflightRulingRecorded>.Success(new ReflightRulingRecorded(ruling));
    }

    private static Defect? ValidateSelectionIsAResolution(ReflightSelection selection) =>
        selection is ReflightSelection.Replacement or ReflightSelection.BetterOf
            ? null
            : new Defect("recordReflightRuling.selectionNotAResolution", "$.selection",
                $"A ruling must decide: Replacement or BetterOf. '{selection}' asserts what the " +
                "rulebook forbids or where it is silent — neither is a decision.");

    private static Defect? ValidateTaskRoundNotAnnulled(TaskRound? taskRound) =>
        taskRound is { State: TaskRoundState.Annulled }
            ? new Defect("recordReflightRuling.taskRoundAnnulled", "$.taskRound",
                "This task-round is annulled; nothing scores there, so there is nothing to rule on.")
            : null;

    // Typo protection only: a ruling keyed to nobody would silently never
    // apply. Withdrawal is NOT checked — AppendReflightGroup refuses withdrawn
    // members because it forms a group; a ruling does not, and a moot ruling
    // for a withdrawn competitor is inert, not harmful (planner's call 2).
    private Defect? ValidateRulingCompetitorRegistered(CompetitorId competitorRef) =>
        Competitors.Any(c => c.Id == competitorRef)
            ? null
            : new Defect("recordReflightRuling.competitorNotFound", "$.competitorRef",
                "No such competitor in this competition.");

    // Decision 3: where BOTH resolved slots are concrete — Replacement,
    // BetterOf or NotPermitted, e.g. F3K, F5J — the rulebook governs and there
    // is nothing to fill. Accepting a ruling there would let a CD believe they
    // settled something that had no effect. Classes with at least one silent
    // slot stay acceptable; a ruling against the one speaking slot in a mixed
    // class (F3F) is accepted here and ignored at scoring by RR1.
    private Defect? ValidateClassRuleSilent(TaskRound? taskRound)
    {
        if (taskRound is null)
        {
            return null;
        }

        var rule = ResolveReflightRule(taskRound.TaskRef);
        return rule.EntitledScores is ReflightSelection.UndefinedRequiresRuling
               || rule.OthersScore is ReflightSelection.UndefinedRequiresRuling
            ? null
            : new Defect("recordReflightRuling.classRuleSpeaks", "$.selection",
                "The adopted class rules state which of a competitor's attempts counts here; " +
                "there is no silence for a ruling to fill.");
    }

    // Instance decide function — operational-tie-break-resolution.md WI-1.
    // Defect-chain style, like RecordReflightRuling beside it: no later check
    // needs a value an earlier one computed. Validates the outcome's shape and
    // rulebook context against the adopted class definition — data, never a
    // branch on class (AGENTS.md's core architectural law).
    //
    // Deliberately absent (lifecycle-function style):
    //   - No pending-ness check (D6, NFR-4): the outcome lands whenever the CD
    //     records it — before, during or after the tie it resolves. An outcome
    //     matching no halted group is inert, never refused.
    //   - No uniqueness check (D4): re-recording for the same group
    //     supersedes — the most recently logged outcome is the effective one,
    //     and the log keeps every decision.
    public Result<TieBreakOutcomeRecorded> RecordTieBreakOutcome(TieBreakOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);

        var defect = ValidateTieBreakPhaseDrawn(outcome.PhaseOrdinal)
            ?? ValidateDirectiveIsAResolution(outcome.Directive)
            ?? ValidateDirectiveStated(outcome.PhaseOrdinal, outcome.Directive)
            ?? ValidateOutcomeCompetitorsRegistered(outcome.Placings)
            ?? ValidatePlacingsWellFormed(outcome.Placings)
            ?? ReasonGiven(outcome.Reason, "recordTieBreakOutcome")
            ?? ValidateByNotBlank(outcome.By, "recordTieBreakOutcome");

        return defect is not null
            ? Result<TieBreakOutcomeRecorded>.Failure(defect.Code, defect.Message)
            : Result<TieBreakOutcomeRecorded>.Success(new TieBreakOutcomeRecorded(outcome));
    }

    // Drawn state, not merely authored — a pending tie cannot exist before the
    // phase exists. Positional index (the PhaseDrawn convention), NOT
    // PhaseDefinition.Ordinal — trap 7.
    private Defect? ValidateTieBreakPhaseDrawn(int phaseOrdinal) =>
        Phases.Any(p => p.Ordinal == phaseOrdinal)
            ? null
            : new Defect("recordTieBreakOutcome.phaseNotFound", "$.phaseOrdinal",
                string.Create(CultureInfo.InvariantCulture, $"No phase has been drawn with ordinal {phaseOrdinal}."));

    private static Defect? ValidateDirectiveIsAResolution(TieBreakDirective directive) =>
        directive is AdditionalFullRound or TieBreakFlyoff or ClassificationRounds or UndefinedRequiresRuling
            ? null
            : new Defect("recordTieBreakOutcome.directiveNotAResolution", "$.directive",
                $"A tie-break outcome must resolve an operational or UndefinedRequiresRuling rung. '{directive.GetType().Name}' " +
                "never halts the ladder — a comparator never halts, and EqualPlaces settles itself — so there is nothing to record against it.");

    // ValidateClassRuleSilent's analogue: accepting an outcome where the
    // adopted rules state no operational/undefined rung would let a CD believe
    // they settled something that had no effect. Kind-matched (the runtime
    // type), not record-equal — the directive kind is what halts the ladder.
    private Defect? ValidateDirectiveStated(int phaseOrdinal, TieBreakDirective directive)
    {
        var phaseDefinition = AdoptedRules.Definition.Phases.ElementAtOrDefault(phaseOrdinal);
        return phaseDefinition is not null
            && phaseDefinition.TieBreaks.Any(stated => stated.GetType() == directive.GetType())
            ? null
            : new Defect("recordTieBreakOutcome.directiveNotStated", "$.directive",
                string.Create(CultureInfo.InvariantCulture, $"The adopted class definition states no '{directive.GetType().Name}' rung on phase {phaseOrdinal}; ") +
                "there is no halted ladder for this outcome to resolve.");
    }

    // Typo protection only: an outcome keyed to nobody would silently never
    // apply. Withdrawal is NOT checked — the ruling precedent's planner's
    // call 2: a moot outcome for a withdrawn competitor is inert, not harmful.
    private Defect? ValidateOutcomeCompetitorsRegistered(ImmutableArray<TieBreakOutcomePlacing> placings)
    {
        var unknown = placings.FirstOrDefault(p => !Competitors.Any(c => c.Id == p.CompetitorRef));
        return unknown is null
            ? null
            : new Defect("recordTieBreakOutcome.competitorNotFound", "$.placings",
                "No such competitor in this competition.");
    }

    // D1's shape: every member exactly once (refs distinct, ≥2, covering
    // exactly the placing refs), dense skip-ahead numbering from 1 — place 1
    // exists, and the place after a k-way tie at place p is p+k.
    private static Defect? ValidatePlacingsWellFormed(ImmutableArray<TieBreakOutcomePlacing> placings)
    {
        if (placings.Length < 2 || placings.Select(p => p.CompetitorRef).Distinct().Count() != placings.Length)
        {
            return new Defect("recordTieBreakOutcome.placingsMalformed", "$.placings",
                "Placings must name at least two competitors, each exactly once.");
        }

        var groups = placings
            .GroupBy(p => p.PlaceInGroup)
            .OrderBy(g => g.Key)
            .ToImmutableArray();

        var expected = 1;
        foreach (var group in groups)
        {
            if (group.Key != expected)
            {
                return new Defect("recordTieBreakOutcome.placingsMalformed", "$.placings",
                    string.Create(CultureInfo.InvariantCulture, $"Placings must number densely from 1 with skip-ahead after ties: expected place {expected}, found {group.Key}."));
            }

            expected += group.Count();
        }

        return null;
    }

    // Compares against *all* competitors, including withdrawn ones — a
    // withdrawal is not a re-entry ticket (invariant 1, the plan's Context).
    private Defect? ValidateNotAlreadyRegistered(PersonId personRef) =>
        Competitors.Any(c => c.PersonRef == personRef)
            ? new Defect("competition.competitor.alreadyRegistered", "$.personRef", "This person is already registered in this competition.")
            : null;

    // Frozen means the live draw is ACCEPTED, not merely drawn (D6,
    // kanban/completed/draw-acceptance-redraw.md): a competitor who turns up
    // after the draw can still be registered until the CD stands behind it.
    // Withdrawal stays ungated forever (WithdrawCompetitor's note above;
    // aggregate-roots.md §3's field-freeze note unchanged). Shares
    // HasAnAcceptedDraw with ValidateParameterNotFrozen so the two cannot
    // drift; they stay separate checks — they ask different questions (is the
    // field closed, vs is this parameter settled) and keep separate codes.
    private Defect? ValidateFieldNotFrozen() =>
        HasAnAcceptedDraw()
            ? new Defect("competition.field.frozen", "$.personRef", "The field is frozen: the draw has been accepted.")
            : null;

    private Defect? ValidateCompetitorExists(CompetitorId competitorRef) =>
        Competitors.Any(c => c.Id == competitorRef)
            ? null
            : new Defect("competition.competitor.notFound", "$.competitorRef", "No such competitor in this competition.");

    private Defect? ValidateNotAlreadyWithdrawn(CompetitorId competitorRef) =>
        Competitors.Single(c => c.Id == competitorRef).WithdrawnAt is not null
            ? new Defect("competition.competitor.alreadyWithdrawn", "$.competitorRef", "This competitor has already withdrawn.")
            : null;

    private Defect? ValidateParameterDeclared(string parameterName) =>
        AdoptedRules.Definition.Parameters.Any(p => p.Name == parameterName)
            ? null
            : new Defect("competition.parameter.notDeclared", "$.parameterName", $"'{parameterName}' is not a parameter of the adopted class.");

    private Defect? ValidateParameterKind(string parameterName, MeasuredValue value)
    {
        var parameter = AdoptedRules.Definition.Parameters.FirstOrDefault(p => p.Name == parameterName);
        return parameter is not null && value.Kind != parameter.Kind
            ? new Defect("competition.parameter.kindMismatch", "$.value", $"'{parameterName}' expects a {parameter.Kind} value, not {value.Kind}.")
            : null;
    }

    private Defect? ValidateParameterValueAllowed(string parameterName, MeasuredValue value)
    {
        var parameter = AdoptedRules.Definition.Parameters.FirstOrDefault(p => p.Name == parameterName);
        return parameter is not null && !parameter.AllowedValues.IsEmpty && !parameter.AllowedValues.Contains(value)
            ? new Defect("competition.parameter.valueNotAllowed", "$.value", $"The bound value is not one of '{parameterName}''s allowed values.")
            : null;
    }

    // See ValidateFieldNotFrozen above for the other consumer of
    // HasAnAcceptedDraw — this asks whether THIS PARAMETER is settled, not
    // whether the field is closed, and keeps its own code for it. Frozen at
    // acceptance too (D7, kanban/completed/draw-acceptance-redraw.md):
    // rebinding minPerGroup between reject and redraw may be precisely why
    // the CD rejected. Scoped to CompetitionSetup only: a BeforeFlying
    // parameter (e.g. F5K's nlh) is legitimately bound even after acceptance.
    private Defect? ValidateParameterNotFrozen(string parameterName)
    {
        var parameter = AdoptedRules.Definition.Parameters.FirstOrDefault(p => p.Name == parameterName);
        return parameter is not null && parameter.BoundAt == ParameterBindingPoint.CompetitionSetup && HasAnAcceptedDraw()
            ? new Defect("competition.parameter.frozen", "$.parameterName", $"'{parameterName}' is bound at competition setup and cannot be changed once the draw has been accepted.")
            : null;
    }

    // One accepted-draw check shared by both freeze validators (D6/D7) so the
    // two cannot drift — kanban/completed/draw-acceptance-redraw.md.
    private bool HasAnAcceptedDraw() =>
        Phases.Any(p => p.Draw.Status == "accepted");

    // kanban/completed/per-round-parameter-bindings-plan.md. phaseOrdinal/roundOrdinal
    // null-null means an unscoped bind — every parameter, PerRound or not, may
    // still be bound unscoped (Appendix A's resolution order falls back to it).
    // Only a genuinely round-scoped bind (both given) triggers the checks below.
    private Defect? ValidateRoundScope(string parameterName, int? phaseOrdinal, int? roundOrdinal, bool roundHasEntries)
    {
        if (phaseOrdinal is null && roundOrdinal is null)
        {
            return null;
        }

        if (phaseOrdinal is null || roundOrdinal is null)
        {
            return new Defect(
                "competition.parameter.roundScopeIncomplete", "$.roundOrdinal",
                "A round-scoped binding must name both a phase and a round.");
        }

        var parameter = AdoptedRules.Definition.Parameters.FirstOrDefault(p => p.Name == parameterName);
        if (parameter is not null && parameter.BoundAt != ParameterBindingPoint.PerRound)
        {
            return new Defect(
                "competition.parameter.roundScopeNotPermitted", "$.roundOrdinal",
                $"'{parameterName}' is not bound per round; a round-scoped binding is not permitted.");
        }

        var round = Phases.FirstOrDefault(p => p.Ordinal == phaseOrdinal)?.Rounds.FirstOrDefault(r => r.Ordinal == roundOrdinal);
        if (round is null)
        {
            return new Defect(
                "competition.parameter.roundNotFound", "$.roundOrdinal",
                string.Create(CultureInfo.InvariantCulture, $"No round {roundOrdinal} in phase {phaseOrdinal} has been drawn."));
        }

        // Any-consumes: a round of N task-rounds (F3B: A, B, C) is in scope for
        // a parameter when at least one of its tasks consumes it. Permissive by
        // design — a future per-task PerRound parameter stays usable without a
        // change here (kanban/completed/ss_multi-task-round-draws.md WI-2).
        var tasks = round.TaskRounds
            .Select(tr => AdoptedRules.Definition.Phases.SelectMany(p => p.Tasks).First(t => t.Code == tr.TaskRef))
            .ToList();

        if (!tasks.Exists(t => ParameterResolver.TaskReferencesParameter(t, parameterName)))
        {
            var taskCodes = string.Join(", ", tasks.Select(t => $"'{t.Code}'"));
            return new Defect(
                "competition.parameter.notConsumedByTask", "$.parameterName",
                string.Create(CultureInfo.InvariantCulture, $"Round {roundOrdinal}'s task{(tasks.Count > 1 ? "s" : "")} ({taskCodes}) do{(tasks.Count > 1 ? "" : "es")} not consume '{parameterName}'."));
        }

        // The freeze rule, in the two halves it was always meant to have:
        // the round is closed (per-round-parameter-bindings-plan.md's original
        // approximation), or flying has actually started in it. The second
        // half closed that plan's recorded gap — a rebind after a flight had
        // opened but before the round was marked complete used to be silently
        // accepted (task-round-lifecycle.md WI-9). Two codes, not one: they
        // are different situations and a CD can act on the difference.
        // Any task-round leaving Drawn freezes the whole round: its parameters
        // are settled for every task that flies in it.
        var frozenTaskRound = round.TaskRounds.FirstOrDefault(tr => tr.State != TaskRoundState.Drawn);
        if (frozenTaskRound is not null)
        {
            return new Defect(
                "competition.parameter.roundFrozen", "$.roundOrdinal",
                string.Create(CultureInfo.InvariantCulture, $"Round {roundOrdinal} is {frozenTaskRound.State}; a round-scoped binding can no longer be made."));
        }

        if (roundHasEntries)
        {
            return new Defect(
                "competition.parameter.roundInProgress", "$.roundOrdinal",
                string.Create(CultureInfo.InvariantCulture, $"Round {roundOrdinal} has flights already opened; a round-scoped binding can no longer be made."));
        }

        return null;
    }

    // Team decide functions — WI-3 (kanban/completed/teams-mvp.md).
    // Defect-chain style, like WithdrawCompetitor/RecordPenalty: no later check
    // needs a value an earlier one computed. Two standing rules, both settled
    // with the owner (decision 6):
    //   - Scoring-team commands have NO draw gate ever — the draw never sees
    //     scoring teams — and no finalisation gate either: there is no
    //     reopen/refinalise path today, so post-finalisation corrections are
    //     explicit, auditable events whose divergence from the declared team
    //     results is the declared-vs-derived read's business (WI-7), not a
    //     mutation of the declaration.
    //   - Protection-membership commands are refused while ANY live phase
    //     exists — one gate covers drawn-not-accepted (the CD rejects — free
    //     pre-acceptance — then edits, then redraws) and accepted (frozen with
    //     acceptance). A rejected draw removes the phase (D2,
    //     draw-acceptance-redraw.md) and reopens editing.
    //
    // Name uniqueness is enforced within a kind only: a scoring team and a
    // protection group may share a name — they are unrelated vocabularies
    // (the roster view keeps the two sections visibly structural, WI-6).

    /// <summary>
    /// Defines one scoring team. Re-define/rename are not modelled (no
    /// team-removal or rename events — teams-mvp.md's standing exclusions); a
    /// duplicate name is refused case-insensitively.
    /// </summary>
    public Result<ScoringTeamDefined> DefineScoringTeam(ScoringTeamId id, string name, DateTimeOffset at)
    {
        var defect = NameNotBlank(name, "defineScoringTeam")
            ?? (ScoringTeams.Any(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase))
                ? new Defect("defineScoringTeam.nameTaken", "$.name", "A scoring team with this name already exists.")
                : null);

        return defect is not null
            ? Result<ScoringTeamDefined>.Failure(defect.Code, defect.Message)
            : Result<ScoringTeamDefined>.Success(
                new ScoringTeamDefined(new ScoringTeam { Id = id, Name = name }, at));
    }

    /// <summary>Same shape as <see cref="DefineScoringTeam"/>; names may coincide across kinds.</summary>
    public Result<ProtectionGroupDefined> DefineProtectionGroup(ProtectionGroupId id, string name, DateTimeOffset at)
    {
        var defect = NameNotBlank(name, "defineProtectionGroup")
            ?? (ProtectionGroups.Any(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase))
                ? new Defect("defineProtectionGroup.nameTaken", "$.name", "A protection group with this name already exists.")
                : null);

        return defect is not null
            ? Result<ProtectionGroupDefined>.Failure(defect.Code, defect.Message)
            : Result<ProtectionGroupDefined>.Success(
                new ProtectionGroupDefined(new ProtectionGroup { Id = id, Name = name }, at));
    }

    /// <summary>
    /// Assigns a competitor to a scoring team, or — naming the SAME team —
    /// corrects their contribution eligibility (the flip of
    /// <see cref="ScoringTeamMembership.Contributes"/>; the fold replaces the
    /// record). An assignment naming a DIFFERENT team while a membership exists
    /// is refused: clear the membership first.
    /// </summary>
    public Result<ScoringTeamMembershipAssigned> AssignScoringTeamMembership(
        CompetitorId competitorRef, ScoringTeamId teamRef, bool contributes, DateTimeOffset at)
    {
        var defect = ScoringTeamFound(teamRef)
            ?? CompetitorFound(competitorRef, "assignTeamMembership")
            ?? CompetitorNotWithdrawn(competitorRef, "assignTeamMembership")
            ?? (ScoringTeamMemberships.FirstOrDefault(m => m.CompetitorRef == competitorRef) is { } existing
                && existing.TeamRef != teamRef
                ? new Defect(
                    "assignTeamMembership.competitorAlreadyAssigned", "$.competitorRef",
                    "This competitor is already assigned to a different scoring team; clear the membership first.")
                : null);

        return defect is not null
            ? Result<ScoringTeamMembershipAssigned>.Failure(defect.Code, defect.Message)
            : Result<ScoringTeamMembershipAssigned>.Success(
                new ScoringTeamMembershipAssigned(
                    new ScoringTeamMembership
                    {
                        CompetitorRef = competitorRef,
                        TeamRef = teamRef,
                        Contributes = contributes,
                    },
                    at));
    }

    /// <summary>Removes the competitor's scoring-team membership, whatever team it named.</summary>
    public Result<ScoringTeamMembershipCleared> ClearScoringTeamMembership(
        CompetitorId competitorRef, DateTimeOffset at)
    {
        var defect = ScoringTeamMemberships.Any(m => m.CompetitorRef == competitorRef)
            ? null
            : new Defect(
                "clearTeamMembership.membershipNotFound", "$.competitorRef",
                "This competitor holds no scoring-team membership to clear.");

        return defect is not null
            ? Result<ScoringTeamMembershipCleared>.Failure(defect.Code, defect.Message)
            : Result<ScoringTeamMembershipCleared>.Success(new ScoringTeamMembershipCleared(competitorRef, at));
    }

    /// <summary>
    /// Adds a competitor to a protection group. Multi-group membership is
    /// allowed and expected (owner decision 3); a duplicate of THIS group is
    /// the duplicateMembership defect.
    /// </summary>
    public Result<ProtectionGroupMemberAdded> AddProtectionGroupMember(
        CompetitorId competitorRef, ProtectionGroupId groupRef, DateTimeOffset at)
    {
        var defect = ProtectionNotFrozen("addProtectionMember")
            ?? ProtectionGroupFound(groupRef)
            ?? CompetitorFound(competitorRef, "addProtectionMember")
            ?? CompetitorNotWithdrawn(competitorRef, "addProtectionMember")
            ?? (ProtectionGroupMemberships.Any(m => m.CompetitorRef == competitorRef && m.GroupRef == groupRef)
                ? new Defect(
                    "addProtectionMember.duplicateMembership", "$.competitorRef",
                    "This competitor is already a member of this protection group.")
                : null);

        return defect is not null
            ? Result<ProtectionGroupMemberAdded>.Failure(defect.Code, defect.Message)
            : Result<ProtectionGroupMemberAdded>.Success(
                new ProtectionGroupMemberAdded(
                    new ProtectionGroupMembership { CompetitorRef = competitorRef, GroupRef = groupRef },
                    at));
    }

    /// <summary>Removes one (competitor, group) membership pair.</summary>
    public Result<ProtectionGroupMemberRemoved> RemoveProtectionGroupMember(
        CompetitorId competitorRef, ProtectionGroupId groupRef, DateTimeOffset at)
    {
        var defect = ProtectionNotFrozen("removeProtectionMember")
            ?? (ProtectionGroupMemberships.Any(m => m.CompetitorRef == competitorRef && m.GroupRef == groupRef)
                ? null
                : new Defect(
                    "removeProtectionMember.membershipNotFound", "$.competitorRef",
                    "This competitor is not a member of this protection group."));

        return defect is not null
            ? Result<ProtectionGroupMemberRemoved>.Failure(defect.Code, defect.Message)
            : Result<ProtectionGroupMemberRemoved>.Success(
                new ProtectionGroupMemberRemoved(competitorRef, groupRef, at));
    }

    /// <summary>
    /// Protects an existing scoring team's current live members in the draw —
    /// kanban/completed/ui_protect-scoring-team.md. Finds the protection
    /// group linked to <paramref name="teamRef"/> (D2), creating one with a
    /// derived, auto-uniquified name on first press (D3), and emits one member
    /// add for each live team member missing from it. Idempotent top-up: never
    /// removes anyone (D1), emits nothing when nothing is missing, and reports
    /// one advisory per withdrawn non-member so the client can explain them
    /// (D4). The whole command is refused while any live phase exists (D5).
    /// </summary>
    /// <param name="teamRef">The scoring team whose live members are protected.</param>
    /// <param name="newGroupId">Minted by the handler; used only when there is no linked group yet.</param>
    /// <param name="at">When the command is applied; stamped on every emitted event.</param>
    public Result<ProtectScoringTeamDecision> ProtectScoringTeam(
        ScoringTeamId teamRef, ProtectionGroupId newGroupId, DateTimeOffset at)
    {
        var team = ScoringTeams.FirstOrDefault(t => t.Id == teamRef);

        // The freeze gate is first, matching AddProtectionGroupMember: a
        // frozen competition refuses the same way whatever the team state,
        // including a would-be no-op (D5). The team-existence check is this
        // decide's own — the ScoringTeamFound helper hardcodes
        // assignTeamMembership.teamNotFound and would emit the wrong code.
        var defect = ProtectionNotFrozen("protectScoringTeam")
            ?? (team is null
                ? new Defect(
                    "protectScoringTeam.teamNotFound", "$.teamRef",
                    "No scoring team with this id in this competition.")
                : null);

        if (defect is not null)
        {
            return Result<ProtectScoringTeamDecision>.Failure(defect.Code, defect.Message);
        }

        var linked = ProtectionGroups.FirstOrDefault(g => g.ScoringTeamRef == teamRef);

        // Join to Competitors so a corrupt stream (a membership naming an
        // absent competitor) cannot make this decide throw: an unresolved
        // membership is treated as not live and produces no advisory. Do not
        // use CompetitorNotWithdrawn here — it assumes existence (Single).
        var members = ScoringTeamMemberships
            .Where(m => m.TeamRef == teamRef)
            .Select(m => (Membership: m, Competitor: Competitors.FirstOrDefault(c => c.Id == m.CompetitorRef)))
            .Where(x => x.Competitor is not null)
            .OrderBy(x => x.Competitor!.CompetitorNumber)
            .ToArray();

        var live = members.Where(x => x.Competitor!.WithdrawnAt is null).ToArray();
        var withdrawn = members.Where(x => x.Competitor!.WithdrawnAt is not null).ToArray();

        if (live.Length == 0)
        {
            return Result<ProtectScoringTeamDecision>.Failure(
                "protectScoringTeam.noLiveMembers",
                "This scoring team has no live members to keep apart.");
        }

        HashSet<CompetitorId> currentMemberIds = linked is null
            ? []
            : [.. ProtectionGroupMemberships
                .Where(m => m.GroupRef == linked.Id)
                .Select(m => m.CompetitorRef)];

        var missing = live
            .Where(x => !currentMemberIds.Contains(x.Membership.CompetitorRef))
            .ToArray();

        // The advisory set describes the team's state, not this press's delta:
        // a withdrawn non-member is reported on every press, including a no-op,
        // so consecutive presses on an unchanged state answer identically.
        var advisories = withdrawn
            .Where(x => !currentMemberIds.Contains(x.Membership.CompetitorRef))
            .Select(x => new Advisory(
                "protectScoringTeam.memberSkippedWithdrawn",
                string.Create(CultureInfo.InvariantCulture, $"Competitor #{x.Competitor!.CompetitorNumber} has withdrawn, so was not kept apart."),
                [new AdvisorySubject("competitor", x.Membership.CompetitorRef.Value)]))
            .ToArray();

        var groupRef = linked?.Id ?? newGroupId;
        var events = ImmutableArray.CreateBuilder<CompetitionEvent>();

        if (linked is null)
        {
            events.Add(new ProtectionGroupDefined(
                new ProtectionGroup
                {
                    Id = newGroupId,
                    Name = DeriveProtectionGroupName(team!.Name),
                    ScoringTeamRef = teamRef,
                },
                at));
        }

        foreach (var member in missing)
        {
            events.Add(new ProtectionGroupMemberAdded(
                new ProtectionGroupMembership
                {
                    CompetitorRef = member.Membership.CompetitorRef,
                    GroupRef = groupRef,
                },
                at));
        }

        return Result<ProtectScoringTeamDecision>.Success(
            new ProtectScoringTeamDecision { GroupRef = groupRef, Events = events.ToImmutable() },
            advisories);
    }

    /// <summary>
    /// Declares (or re-declares — last-wins) the competition's team
    /// classification policy. The MVP's closed vocabulary has exactly one
    /// member (owner decision 7), so the decide emits it literally; an
    /// unknown token reaching the classification engine later is
    /// teamClassification.unknownMethod, the forward-compat guard. No gates:
    /// classification-only metadata (paper design principle 3).
    /// </summary>
    public static Result<TeamClassificationConfigured> ConfigureTeamClassification(bool enabled, string by, DateTimeOffset at)
    {
        var defect = ByNotBlank(by);

        return defect is not null
            ? Result<TeamClassificationConfigured>.Failure(defect.Code, defect.Message)
            : Result<TeamClassificationConfigured>.Success(
                new TeamClassificationConfigured(
                    new TeamClassificationConfiguration { Enabled = enabled, Method = "bestThreeScoreSum" },
                    at));
    }

    // Static decide function — authentication-and-authorisation.md WI-4
    // (D10). Competition-level configuration, never class data (AGENTS.md's
    // core architectural law). Strict shape checks — the client says what it
    // means: an AllowList names at least one capturer, and only an AllowList
    // names capturers. Deliberately no gates (ConfigureTeamClassification's
    // stance): reconfiguration is allowed at any time, including mid-contest —
    // it changes who may enter, never what has been entered — and latest wins
    // in the fold while the log keeps every configuration. Person existence is
    // NOT checked here — Competition cannot read people; that is the handler's
    // cross-aggregate read (WI-7, the CreateCompetition precedent).
    public static Result<CapturePolicyConfigured> ConfigureCapturePolicy(CapturePolicy policy, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(policy);

        // Null-tolerant on Capturers — nullable annotations are compile-time
        // only, and a client that omits "capturers" from the request JSON
        // binds one straight through to null (ValidateContact's reasoning):
        // a null allow-list is an empty one.
        // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
        var capturers = policy.Capturers ?? [];

        Defect? defect = null;
        if (policy.Mode == CapturePolicyMode.AllowList && capturers.Count == 0)
        {
            defect = new Defect(
                "competition.capturePolicy.emptyAllowList", "$.policy.capturers",
                "An AllowList policy must name at least one capturer — an empty one denies everyone but the organisers; configure OrganisersOnly instead.");
        }
        else if (policy.Mode != CapturePolicyMode.AllowList && capturers.Count > 0)
        {
            defect = new Defect(
                "competition.capturePolicy.capturersIgnored", "$.policy.capturers",
                $"Only an AllowList policy reads a capturer list; {policy.Mode} ignores it — send the list only with AllowList.");
        }

        return defect is not null
            ? Result<CapturePolicyConfigured>.Failure(defect.Code, defect.Message)
            : Result<CapturePolicyConfigured>.Success(new CapturePolicyConfigured(policy, at));
    }

    /// <summary>
    /// Declares (or re-declares — last-wins) the competition's back-to-back
    /// flying policy. No gates beyond the audit breadcrumb: it shapes the
    /// next generated draw, never what has already been drawn — and a
    /// prescribed draw reproduces its imported schedule verbatim either way.
    /// </summary>
    public static Result<BackToBackPolicyConfigured> ConfigureBackToBackPolicy(bool allowBackToBacks, string by, DateTimeOffset at)
    {
        if (string.IsNullOrWhiteSpace(by))
        {
            return Result<BackToBackPolicyConfigured>.Failure(
                "configureBackToBackPolicy.byBlank", "By must not be blank — the configuration records who declared the policy.");
        }

        return Result<BackToBackPolicyConfigured>.Success(new BackToBackPolicyConfigured(allowBackToBacks, at));
    }

    // One code per command rather than one shared code, so a caller can tell
    // which command rejected without reading the message — TaskRoundFound's
    // rule. The prefix parameters below exist for the same reason.

    private static Defect? NameNotBlank(string name, string command) =>
        string.IsNullOrWhiteSpace(name)
            ? new Defect($"{command}.nameBlank", "$.name", "Name must not be blank.")
            : null;

    private static Defect? ByNotBlank(string by) =>
        string.IsNullOrWhiteSpace(by)
            ? new Defect("configureTeamClassification.byBlank", "$.by",
                "By must not be blank — the configuration records who declared the policy.")
            : null;

    private Defect? ScoringTeamFound(ScoringTeamId teamRef) =>
        ScoringTeams.Any(t => t.Id == teamRef)
            ? null
            : new Defect("assignTeamMembership.teamNotFound", "$.teamRef", "No scoring team with this id in this competition.");

    private Defect? ProtectionGroupFound(ProtectionGroupId groupRef) =>
        ProtectionGroups.Any(g => g.Id == groupRef)
            ? null
            : new Defect("addProtectionMember.groupNotFound", "$.groupRef", "No protection group with this id in this competition.");

    private Defect? CompetitorFound(CompetitorId competitorRef, string command) =>
        Competitors.Any(c => c.Id == competitorRef)
            ? null
            : new Defect($"{command}.competitorNotFound", "$.competitorRef", "No such competitor in this competition.");

    private Defect? CompetitorNotWithdrawn(CompetitorId competitorRef, string command) =>
        Competitors.Single(c => c.Id == competitorRef).WithdrawnAt is not null
            ? new Defect($"{command}.competitorWithdrawn", "$.competitorRef", "This competitor has withdrawn.")
            : null;

    // The protection-membership phase gate, shared by add and remove so the
    // two cannot drift (HasAnAcceptedDraw's precedent for shared gates).
    // Refusing on Phases.IsEmpty NOT holding — i.e. any live phase, drawn or
    // accepted — is the owner-settled lifecycle rule: D2's phase removal is
    // what reopens editing after a rejection.
    private Defect? ProtectionNotFrozen(string command) =>
        Phases.IsEmpty
            ? null
            : new Defect(
                $"{command}.drawExists", "$.competitionId",
                "Protection membership is frozen once a phase has been drawn; reject the draw first.");

    // The protect-scoring-team decide's own team check lives at the call
    // site (kanban/completed/ui_protect-scoring-team.md WI-2): the shared
    // ScoringTeamFound helper hardcodes assignTeamMembership.teamNotFound and
    // would emit the wrong code.

    // Cosmetic only (D3): the stored link is the join. The smallest free
    // integer >= 2, re-derived from the base each time; case-insensitive
    // against protection groups only, exactly like DefineProtectionGroup. The
    // search terminates because ProtectionGroups is finite, so there is no cap
    // and no nameTaken failure.
    private string DeriveProtectionGroupName(string teamName)
    {
        var baseName = $"{teamName} (team)";
        if (!ProtectionGroupNameExists(baseName))
        {
            return baseName;
        }

        var n = 2;
        while (true)
        {
            var candidate = string.Create(CultureInfo.InvariantCulture, $"{baseName} {n}");
            if (!ProtectionGroupNameExists(candidate))
            {
                return candidate;
            }

            n++;
        }
    }

    private bool ProtectionGroupNameExists(string name) =>
        ProtectionGroups.Any(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase));
}
