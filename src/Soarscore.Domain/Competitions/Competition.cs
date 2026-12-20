// The setup and shape of one event: field, rulebook copy and schedule. It holds no live flight
// data; Entry references Group and Competitor by id, keeping scorer writes off this root.

using System.Collections.Immutable;
using System.Globalization;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;

namespace Soarscore.Domain.Competitions;

/// <summary><see cref="IParsable{TSelf}"/> lets Minimal API <c>[AsParameters]</c> records
/// bind this straight from the query string.</summary>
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

/// <summary>An entity inside this aggregate, referenced by id from Entry.
/// <see cref="IParsable{TSelf}"/> lets query-string values bind to it.</summary>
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

/// <summary>An entity inside this aggregate. Membership is not stored on the Group: it is the
/// set of Entries whose GroupRef points here.</summary>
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

/// <summary>The class definition copied at creation. Scoring reads this, never the library
/// class, so editing or retiring a class cannot disturb an event.</summary>
public sealed record AdoptedRules
{
    public required ClassDefinition Definition { get; init; }

    /// <summary>Content hash of the library ClassDefinition copied from; a plain string, as
    /// ClassDefinition has no minted identity.</summary>
    public required string SourceClassId { get; init; }

    public required string SourceVersion { get; init; }

    public required DateTimeOffset AdoptedAt { get; init; }
}

/// <summary>A corrected definition applying to the whole competition retroactively; results
/// are derived, so it costs only a re-query.</summary>
public sealed record RulesAmendment
{
    public required ClassDefinition Definition { get; init; }

    public required string Reason { get; init; }

    public required string By { get; init; }

    public required DateTimeOffset At { get; init; }
}

/// <summary>One choice the class left open, with when and who. Recorded as an event so that
/// re-scoring reproduces the decisions actually taken.</summary>
public sealed record ParameterBinding
{
    public required string ParameterName { get; init; }

    public required MeasuredValue BoundValue { get; init; }

    public required string By { get; init; }

    public required DateTimeOffset At { get; init; }

    /// <summary>0-based phase; both-or-neither with <see cref="RoundOrdinal"/>. Null is unscoped:
    /// it applies wherever no round-scoped binding of the parameter wins.</summary>
    public int? PhaseOrdinal { get; init; }

    /// <summary>1-based <see cref="Round.Ordinal"/>, not <see cref="TaskRound.Ordinal"/>;
    /// both-or-neither with <see cref="PhaseOrdinal"/>.</summary>
    public int? RoundOrdinal { get; init; }
}

/// <summary>Binds a reading scale to a named metric. The scale is a snapshot, so auditing a
/// reading never depends on the current declaration.</summary>
public sealed record DeclaredInstrument
{
    /// <summary>Which instrument — the name a measurement cites, unique within the declaration.</summary>
    public required string Instrument { get; init; }

    /// <summary>The adopted task's metric the tape was read against, e.g. "landingDistance".</summary>
    public required string Metric { get; init; }

    /// <summary>The scale that side reads in, bands in the metric's declared unit.</summary>
    public required ReadingScale Scale { get; init; }
}

/// <summary>The first declaration of instruments; later changes are
/// <see cref="InstrumentDeclarationCorrection"/>s. Empty is the default: distances only.</summary>
public sealed record InstrumentDeclaration
{
    public ImmutableArray<DeclaredInstrument> Instruments { get; init; } = [];

    public required string By { get; init; }

    public required DateTimeOffset At { get; init; }
}

/// <summary>A corrected declaration replacing the whole set, retroactive by re-derivation,
/// keeping reason, author and time.</summary>
public sealed record InstrumentDeclarationCorrection
{
    public ImmutableArray<DeclaredInstrument> Instruments { get; init; } = [];

    public required string Reason { get; init; }

    public required string By { get; init; }

    public required DateTimeOffset At { get; init; }
}

/// <summary>Freezes results for a phase or the whole competition. Reopening appends a further
/// revision; nothing is overwritten.</summary>
public sealed record Finalisation
{
    public required FinalisationScope Scope { get; init; }

    public required int Revision { get; init; }

    public required string By { get; init; }

    public required DateTimeOffset At { get; init; }

    /// <summary>1..*.</summary>
    public required ImmutableArray<DeclaredResult> DeclaredResults { get; init; }

    /// <summary>Team results as declared at finalisation, never re-derived; empty except at competition
    /// scope. Later corrections show as divergence, not edits here.</summary>
    public ImmutableArray<DeclaredTeamResult> DeclaredTeamResults { get; init; } = [];

    /// <summary>The organiser's ruling for finalising below a class minimum; null when none was needed.</summary>
    public string? BelowMinimumReason { get; init; }

    /// <summary>Minima unmet at declaration, one per phase and minimum; empty when all were met.</summary>
    public ImmutableArray<UnmetMinimum> UnmetMinima { get; init; } = [];
}

public enum ValidityMinimum { MinRounds, MinTasks }

/// <summary>A class validity minimum the competition had not reached when it was finalised.</summary>
public sealed record UnmetMinimum
{
    public required int PhaseOrdinal { get; init; }

    public required ValidityMinimum Minimum { get; init; }

    public required decimal Required { get; init; }

    public required int Achieved { get; init; }
}

/// <summary>Answers "what was declared", never "what is the score": results can always be
/// re-derived from raw measurements and compared.</summary>
public sealed record DeclaredResult
{
    public required CompetitorId CompetitorRef { get; init; }

    public required decimal Aggregate { get; init; }

    public required int Placing { get; init; }

    public required bool Promoted { get; init; }
}

/// <summary>One team's declared result. Field names mirror <see cref="TeamStanding"/> so the two
/// can be diffed; members are deliberately dropped.</summary>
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

/// <summary>A person's registration, inside this aggregate because the draw needs the field as
/// one consistent set. References Person by id only.</summary>
public sealed record Competitor
{
    public required CompetitorId Id { get; init; }

    public required PersonId PersonRef { get; init; }

    public required int CompetitorNumber { get; init; }

    public required DateTimeOffset RegisteredAt { get; init; }

    /// <summary>Null while still fielded. Withdrawing leaves the draw intact.</summary>
    public DateTimeOffset? WithdrawnAt { get; init; }
}

/// <summary>How a group came to exist: at the draw, or appended as a reflight group.</summary>
public enum GroupKind { Draw, Reflight }

/// <summary><see cref="CompetitorRefs"/> is the drawn allocation, not who flew: who counts
/// after reflights and annulments is derived from Entries.</summary>
public sealed record Group
{
    public required GroupId Id { get; init; }

    public required int Ordinal { get; init; }

    // Defaults to Draw so a payload without a kind still reads; Apply(ReflightGroupAppended) stamps Reflight.
    public GroupKind Kind { get; init; } = GroupKind.Draw;

    /// <summary>2..* — the drawn allocation.</summary>
    // Array reference equality is fine: Group is never compared by value.
    // ReSharper disable once TypeWithSuspiciousEqualityIsUsedInRecord.Global
    public required ImmutableArray<CompetitorId> CompetitorRefs { get; init; }

    /// <summary>Explicit field spots, replaced whole by <see cref="GroupSpotsAssigned"/>; empty means unassigned.</summary>
    // Array reference equality is fine: Group is never compared by value.
    // ReSharper disable once TypeWithSuspiciousEqualityIsUsedInRecord.Global
    public ImmutableArray<GroupSpot> Spots { get; init; } = [];

    /// <summary>Placeholder slots that complete a short group; never competitors, so absent from <see cref="CompetitorRefs"/>.</summary>
    // ReSharper disable once TypeWithSuspiciousEqualityIsUsedInRecord.Global
    public ImmutableArray<DummySlot> Dummies { get; init; } = [];

    public bool HasDummy(string label) => Dummies.Any(d => d.Label == label);
}

/// <summary>A competitor's field position in a group, never implied by sequence. The venue gives
/// the label meaning (F5J 5.5.11.7 d/f, NZ.2.4.6); consumers enforce scoring effects.</summary>
public sealed record GroupSpot(CompetitorId CompetitorRef, int Spot);

/// <summary>References the class's TaskDefinition by Code, its only stable handle.</summary>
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

    /// <summary>Derived: every TaskRound is Complete or Annulled, so the competition may move on.
    /// Says nothing about whether a result was produced; see <see cref="IsFullyFlown"/>.</summary>
    public bool IsCompleteOrAnnulled => TaskRounds.All(tr => tr.State is TaskRoundState.Complete or TaskRoundState.Annulled);

    /// <summary>Derived: every TaskRound was flown, none annulled. Validity counts this, since an
    /// annulled round produced no result.</summary>
    public bool IsFullyFlown => TaskRounds.All(tr => tr.State is TaskRoundState.Complete);
}

/// <summary>Status is a string, <c>"drawn"</c> or <c>"accepted"</c>. A rejected draw's phase
/// is removed from Phases, so "rejected" never appears.</summary>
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

    /// <summary>Audit-only warnings recorded at draw time: SHOULD minima breached and back-to-backs that could not be avoided.</summary>
    public ImmutableArray<Advisory> Warnings { get; init; } = [];
}

/// <summary>One group's membership for <see cref="Competition.PrescribeDraw"/>, in flying
/// order and stored exactly as given.</summary>
public sealed record PrescribedGroup(IReadOnlyList<CompetitorId> Competitors, IReadOnlyList<DummySlot>? Dummies = null)
{
    /// <summary>Real competitors plus dummies: the number of flights in the group.</summary>
    internal int Size => Competitors.Count + DummyCount;

    internal int DummyCount => Dummies?.Count ?? 0;

    // A dummy label is unique in its group, and its flyer, when named, is an
    // eligible pilot who is not a real member of the group.
    internal (string Code, string Message)? CheckDummies(string label, ImmutableArray<CompetitorId> field)
    {
        var labels = new HashSet<string>();
        foreach (var dummy in Dummies ?? [])
        {
            if (!labels.Add(dummy.Label))
            {
                return ("prescribeDraw.dummyLabelRepeated",
                    $"{label}: a dummy label appears more than once in a group.");
            }

            if (dummy.Flyer is not { } flyer)
            {
                continue;
            }

            if (Competitors.Contains(flyer))
            {
                return ("prescribeDraw.dummyFlyerInGroup",
                    $"{label}: a dummy's flyer is a member of the same group.");
            }

            if (!field.Contains(flyer))
            {
                return ("prescribeDraw.dummyFlyerNotRegistered",
                    $"{label}: a dummy's flyer is not an eligible competitor in this competition.");
            }
        }

        return null;
    }

    internal static ImmutableArray<Group> ToGroups(IReadOnlyList<PrescribedGroup> groups) =>
        [.. groups.Select((group, index) => new Group
        {
            Id = GroupId.New(),
            Ordinal = index + 1,
            CompetitorRefs = [.. group.Competitors],
            Dummies = [.. group.Dummies ?? []],
        })];
}

/// <summary>One task-round of a multi-task round: groups numbered by position, the task taken
/// from the phase definition in definition order.</summary>
public sealed record PrescribedTaskRound(IReadOnlyList<PrescribedGroup> Groups);

/// <summary>One round's task choice (null for FixedSequence) and groups. A multi-task phase
/// supplies <c>TaskRounds</c> instead and leaves <c>Groups</c> empty.</summary>
public sealed record PrescribedRound(string? TaskRef, IReadOnlyList<PrescribedGroup> Groups, IReadOnlyList<PrescribedTaskRound>? TaskRounds = null);

/// <summary>The aggregate root.</summary>
public sealed partial record Competition
{
    public required CompetitionId Id { get; init; }

    public required string Name { get; init; }

    public required string Location { get; init; }

    public required DateOnly StartDate { get; init; }

    public required DateOnly EndDate { get; init; }

    public required string EvaluatorVersion { get; init; }

    /// <summary>The creating organiser, or null when none is recorded (such as the system seeder).
    /// Filter-only: no auth branches on it.</summary>
    public PersonId? OrganiserRef { get; init; }

    /// <summary>0..* — the field.</summary>
    public ImmutableArray<Competitor> Competitors { get; init; } = [];

    /// <summary>1..*.</summary>
    public required ImmutableArray<Phase> Phases { get; init; }

    public required AdoptedRules AdoptedRules { get; init; }

    public ImmutableArray<RulesAmendment> RulesAmendments { get; init; } = [];

    public ImmutableArray<ParameterBinding> ParameterBindings { get; init; } = [];

    /// <summary>Null behaves as the empty set: every measurement takes the distance path.
    /// Replaced whole; the log keeps every declaration.</summary>
    public InstrumentDeclaration? DeclaredInstruments { get; init; }

    public ImmutableArray<Finalisation> Finalisations { get; init; } = [];

    /// <summary>TaskRound / Competition scope only — Flight / Entry scoped penalties live on the Entry aggregate.</summary>
    public ImmutableArray<Penalty> Penalties { get; init; } = [];

    /// <summary>The CD's rulings where the class rulebook is silent; they accumulate, and the
    /// last logged wins.</summary>
    public ImmutableArray<ReflightRuling> Rulings { get; init; } = [];

    /// <summary>The CD's tie-break resolutions; they accumulate, and the last logged wins.</summary>
    public ImmutableArray<TieBreakOutcome> TieBreakOutcomes { get; init; } = [];

    // Team state: at most one ScoringTeamMembership per competitor, any number of
    // ProtectionGroupMemberships.
    public ImmutableArray<ScoringTeam> ScoringTeams { get; init; } = [];

    public ImmutableArray<ProtectionGroup> ProtectionGroups { get; init; } = [];

    public ImmutableArray<ScoringTeamMembership> ScoringTeamMemberships { get; init; } = [];

    public ImmutableArray<ProtectionGroupMembership> ProtectionGroupMemberships { get; init; } = [];

    /// <summary>Null until first configured; replaced whole by each TeamClassificationConfigured.</summary>
    public TeamClassificationConfiguration? TeamClassification { get; init; }

    /// <summary>Replaced whole, last wins. Null (never configured) evaluates as OrganisersOnly,
    /// the safe default, which evaluation decides rather than storing it here.</summary>
    public CapturePolicy? CapturePolicy { get; init; }

    /// <summary>Whether the draw may have a pilot fly back to back. False by default; a draw
    /// already made is never reshaped by reconfiguration.</summary>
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

    // One overload per non-creation event; Marten's conventional-method discovery matches on these.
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
            // Absent from a stored payload reads as null: normalise to empty, never store null.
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

    // Removal, not a status write: Phases holds only live phases, so a replacement draw,
    // registration and unscoped binds all reopen. The log keeps the rejected draw.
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

    // The payload is the complete set and replaces what was there; the log is the audit trail.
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

    // The payload is the complete mapping for its groups; groups it does not name are untouched.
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

    // At most one scoring-team membership per competitor, so assignment replaces; the decide
    // functions guarantee the same team and prevent duplicate protection-group members.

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

    // Latest wins; reconfiguration is allowed at any time, including mid-contest.
    public Competition Apply(CapturePolicyConfigured @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { CapturePolicy = @event.Policy };
    }

    // Latest wins; the log keeps every configuration.
    public Competition Apply(BackToBackPolicyConfigured @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { AllowBackToBacks = @event.AllowBackToBacks };
    }

    /// <summary>Replaces one TaskRound, finding Phase, Round and TaskRound by ordinal, never by
    /// array index.</summary>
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

    /// <summary>Generic replay over the closed event union; Marten calls the typed overloads.</summary>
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

    // Named Decide because Create is the fold. The caller mints the id and passes AdoptedRules
    // already resolved from a validated, immutable stream, so it is not re-validated.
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

    // Instance decides: they need the current field. The handler mints CompetitorId, keeping the
    // decide deterministic.

    public Result<CompetitorRegistered> RegisterCompetitor(CompetitorId id, PersonId personRef, DateTimeOffset at)
    {
        var defect = ValidateNotAlreadyRegistered(personRef) ?? ValidateFieldNotFrozen();
        if (defect is not null)
        {
            return Result<CompetitorRegistered>.Failure(defect.Code, defect.Message);
        }

        // max+1, not Count+1: numbers are never reused, as a withdrawn one is already on score sheets.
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
        // No field-freeze check: the draw closes registration, not withdrawal. A withdrawal is
        // recorded and leaves the draw intact.
        var defect = ValidateCompetitorExists(competitorRef) ?? ValidateNotAlreadyWithdrawn(competitorRef);
        return defect is not null
            ? Result<CompetitorWithdrawn>.Failure(defect.Code, defect.Message)
            : Result<CompetitorWithdrawn>.Success(new CompetitorWithdrawn(competitorRef, at));
    }

    // Both act on the single live phase. Rejecting an accepted draw is the ordinary correction
    // path; only entries block it, and a wrong phaseHasEntries would orphan them, so no default.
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

    // Re-binding before the draw is allowed; the draw resolves last-write-wins. roundHasEntries is
    // supplied by the handler, defaulted because unscoped binds cannot be round-frozen.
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

    // Refused unless the class table's boundaries are a subset of the tape's, as that side could
    // not score. Resolves against the definition capture uses; an empty set means distances only.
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

        var defect = InstrumentSetCheck.Validate(AdoptedRules.Definition, instruments, "declareInstruments");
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

        var defect = InstrumentSetCheck.Validate(AdoptedRules.Definition, instruments, "correctInstrumentDeclaration");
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

    // Later checks and the event need values computed by earlier ones, hence early returns
    // rather than a defect chain.
    public Result<PhaseDrawn> DrawPhase(int rounds, ImmutableArray<string> taskRefs, DateTimeOffset at, int? targetGroupSize = null, ImmutableArray<int?>? targetGroupSizes = null, DummySetting dummySetting = DummySetting.Off)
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

        // One partition per task-round, flattened round-major. Unless back-to-backs are allowed,
        // pilots are kept out of the last group of one task-round and the first of the next.
        var drawnTaskRounds = PhaseDraw.BuildGroups(
            field, minPerGroupByTaskRound, DeriveProtectedPairs(field), dummySetting, AllowBackToBacks);
        var rows = BuildDrawnRounds(drawnTaskRounds.Length / tasksPerRound, tasksPerRound, resolvedTaskRefs, drawnTaskRounds);

        // One warning per breached SHOULD gate and, unless back-to-backs are allowed, per boundary
        // where one survived (prevention is best-effort). Also returned as advisories.
        var warnings = scheduleWarnings.ToBuilder();
        if (!AllowBackToBacks)
        {
            foreach (var k in Enumerable.Range(0, Math.Max(0, drawnTaskRounds.Length - 1)))
            {
                var previousLast = drawnTaskRounds[k][^1].CompetitorRefs.ToImmutableHashSet();
                var overlap = drawnTaskRounds[k + 1][0].CompetitorRefs.Count(previousLast.Contains);
                if (overlap > 0)
                {
                    warnings.Add(new Advisory(
                        "drawPhase.backToBackUnavoidable",
                        string.Create(CultureInfo.InvariantCulture, $"{DrawBoundaryLabel(k, k + 1, tasksPerRound, resolvedTaskRefs)}: {overlap} pilot(s) fly the last group of the earlier task-round and the first group of the later one; back-to-back flying could not be avoided there — drawn with a recorded warning.")));
                }
            }
        }

        var openSlots = PhaseDraw.OpenDrawnSlots(dummySetting, drawnTaskRounds);
        foreach (var (k, open) in openSlots.Index())
        {
            if (open > 0)
            {
                warnings.Add(new Advisory(
                    "drawPhase.dummyFlyerUnavailable",
                    string.Create(CultureInfo.InvariantCulture, $"{DrawBoundaryLabel(k, k, tasksPerRound, resolvedTaskRefs)}: {open} dummy slot(s) have no drawn flyer because too few pilots are outside the short group; the slot(s) stay open.")));
            }
        }

        var @event = new PhaseDrawn(
            PhaseOrdinal: Phases.Length,
            Type: phaseDefinition.Type,
            Draw: new Draw { CreatedAt = at, Status = "drawn" },
            Rounds: rows,
            At: at,
            // Also returned on the synchronous advisories, so the caller sees warnings at once.
            Warnings: [.. warnings]);

        return Result<PhaseDrawn>.Success(@event, [.. warnings]);
    }

    /// <summary>Names the boundary between two consecutive task-rounds for a back-to-back warning.</summary>
    private static string DrawBoundaryLabel(int prevTaskRoundIndex, int nextTaskRoundIndex, int tasksPerRound, ImmutableArray<string> taskRefs)
    {
        if (tasksPerRound == 1)
        {
            return string.Create(CultureInfo.InvariantCulture, $"Round {prevTaskRoundIndex + 1} → Round {nextTaskRoundIndex + 1}");
        }

        return string.Create(CultureInfo.InvariantCulture, $"Round {prevTaskRoundIndex / tasksPerRound + 1}, task-round {prevTaskRoundIndex % tasksPerRound + 1} ('{taskRefs[prevTaskRoundIndex]}')")
            + string.Create(CultureInfo.InvariantCulture, $" → Round {nextTaskRoundIndex / tasksPerRound + 1}, task-round {nextTaskRoundIndex % tasksPerRound + 1} ('{taskRefs[nextTaskRoundIndex]}')");
    }

    /// <summary>Every unordered pair of eligible members of each ProtectionGroup, deduplicated.
    /// <see cref="PrescribeDraw"/> does not use it: prescribed draws are never refused on protection.</summary>
    private ImmutableArray<ProtectedPair> DeriveProtectedPairs(ImmutableArray<CompetitorId> field)
    {
        var eligible = new HashSet<CompetitorId>(field);
        return
        [
            .. ProtectionGroupMemberships
                .GroupBy(m => m.GroupRef)
                .SelectMany(g => g.Select(m => m.CompetitorRef).Where(eligible.Contains).ToArray().PairsOf())
                .Select(pair => new ProtectedPair(pair.First, pair.Second))
                .Distinct(),
        ];
    }

    /// <summary>Sets the schedule explicitly, in the supplied flying order. Validation is only what generation
    /// guarantees (field partitioned once, minimum sizes), so a realised draw reproduces verbatim.</summary>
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

        var flattened = FlattenPrescribedGroups(rounds, resolvedTaskRefs, tasksPerRound);
        if (flattened.IsFailure)
        {
            return Result<PhaseDrawn>.Failure(flattened.Code!, flattened.Message!);
        }

        var groupsByTaskRound = flattened.Value;

        // One warning entry per breached SHOULD gate: G4 entries resolved
        // warn-through above ride along, G6 entries collect below.
        var warnings = scheduleWarnings.ToBuilder();

        foreach (var (taskRoundIndex, taskRoundGroups) in groupsByTaskRound.Index())
        {
            var roundIndex = taskRoundIndex / tasksPerRound;
            var label = tasksPerRound == 1
                ? string.Create(CultureInfo.InvariantCulture, $"Round {roundIndex + 1}")
                : string.Create(CultureInfo.InvariantCulture, $"Round {roundIndex + 1}, task-round {taskRoundIndex % tasksPerRound + 1} ('{resolvedTaskRefs[taskRoundIndex]}')");

            var failure = CheckPrescribedGroups(
                taskRoundGroups,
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

        var rows = BuildDrawnRounds(rounds.Count, tasksPerRound, resolvedTaskRefs, groupsByTaskRound);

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

    // Each eligible competitor placed once, groups of at least two and the minimum. Returns the
    // first failure or null; a SHOULD-minimum breach only warns.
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
            var dummyFailure = group.CheckDummies(label, field);
            if (dummyFailure is not null)
            {
                return dummyFailure;
            }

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

        foreach (var (groupIndex, group) in groups.Index())
        {
            var size = group.Size;

            if (size < 2 || group.Competitors.Count == 0)
            {
                return ("prescribeDraw.groupTooSmall",
                    string.Create(CultureInfo.InvariantCulture, $"{label}, group {groupIndex + 1}: a group needs at least 2 members and at least 1 real competitor; got {group.Competitors.Count} real competitor(s) and {group.DummyCount} dummy(ies)."));
            }

            // No GroupConstraint (NZ N/P): groups are only flight management, with no minimum to breach.
            if (!hasGroup)
            {
                continue;
            }

            if (size < minPerGroup)
            {
                // A SHOULD minimum warns, SHALL refuses. The two-pilot floor above holds for both: a lone
                // pilot cannot group-score.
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

    // Per task-round, round-major: index roundIndex * TasksPerRound + taskIndex.
    internal sealed record ResolvedSchedule(
        PhaseDefinition Phase,
        int TasksPerRound,
        ImmutableArray<string> TaskRefsByTaskRound,
        ImmutableArray<CompetitorId> Field,
        ImmutableArray<int> MinPerGroupByTaskRound,
        ImmutableArray<MinEnforcement> EnforcementByTaskRound,
        ImmutableArray<bool> HasGroupByTaskRound,
        ImmutableArray<Advisory> Warnings);

    // Validation shared by DrawPhase and PrescribeDraw. A requested group size never silently
    // lowers the bar; with no GroupConstraint it shapes flight groups, with a warning.
    internal Result<ResolvedSchedule> ResolveSchedule(int rounds, ImmutableArray<string> taskRefs, string codePrefix, int? targetGroupSize = null, ImmutableArray<int?>? targetGroupSizes = null)
    {
        // The scalar and the array are alternative arms — supplying both refuses
        // the whole draw atomically. PrescribeDraw never passes the array.
        if (targetGroupSize is not null && targetGroupSizes is not null)
        {
            return Result<ResolvedSchedule>.Failure(
                $"{codePrefix}.targetGroupSizesAndSizeBothSupplied",
                "Supply either TargetGroupSize or TargetGroupSizes, not both.");
        }

        // "No live phase", not "never drawn": a rejected draw's phase is gone, so redraw is legal.
        if (!Phases.IsEmpty)
        {
            return Result<ResolvedSchedule>.Failure(
                $"{codePrefix}.alreadyDrawn", "A phase has already been drawn for this competition.");
        }

        // Positional index into the class's ordered phase list — not a lookup by
        // PhaseDefinition.Ordinal, which is the rulebook's own numbering.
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

        var taskSelection = ResolveTaskSelection(phaseDefinition, rounds, tasksPerRound, taskRefs, codePrefix);
        if (taskSelection.IsFailure)
        {
            return Result<ResolvedSchedule>.Failure(taskSelection.Code!, taskSelection.Message!);
        }

        var resolvedTaskRefs = taskSelection.Value;

        // A supplied per-task-round array (even empty) must name every resolved task-round.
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

        var result = ResolveTaskRoundMinimums(
            tasksPerRound, phaseDefinition, resolvedTaskRefs, field,
            targetGroupSize, targetGroupSizes, codePrefix);
        if (result.IsFailure)
        {
            return Result<ResolvedSchedule>.Failure(result.Code!, result.Message!);
        }

        return Result<ResolvedSchedule>.Success(
            result.Value with { Warnings = result.Value.Warnings.AddRange(PhaseValidity.AdviseRoundsBelowMinimum(this, phaseDefinition, rounds, codePrefix)) });
    }

    // Emits an Entry-stream event: only the Competition knows whether an entry may exist and its
    // working time. Entitlement to reflight or fill is a CD ruling, not adjudicated here.
    public Result<EntryOpened> OpenEntry(
        EntryId id,
        int phaseOrdinal,
        int roundOrdinal,
        int taskRoundOrdinal,
        GroupId groupRef,
        CompetitorId competitorRef,
        ReflightRole role,
        DateTimeOffset at,
        OpenEntryOptions? options = null)
    {
        var (countsForRoundOrdinal, reason, dummyLabel) = options ?? new OpenEntryOptions();
        var phase = Phases.FirstOrDefault(p => p.Ordinal == phaseOrdinal);
        if (phase is null)
        {
            return Result<EntryOpened>.Failure(
                "openEntry.phaseNotDrawn", "No phase has been drawn with this ordinal.");
        }

        // Gate on this phase's own draw being accepted; an undrawn one fails phaseNotDrawn first.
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

        if (ValidateGroupMembership(group, competitorRef, role, dummyLabel) is { } membership)
        {
            return Result<EntryOpened>.Failure(membership.Code, membership.Message);
        }

        // Checked for every role: reflight-role opens skip the drawn-check that would imply it.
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

        var workingTime = ValidateWorkingTime(phaseOrdinal, roundOrdinal, taskRound);
        if (workingTime.IsFailure)
        {
            return Result<EntryOpened>.Failure(workingTime.Code!, workingTime.Message!);
        }

        var makeUp = ValidateMakeUpDestination(phase.Rounds, roundOrdinal, role, countsForRoundOrdinal, reason);
        if (makeUp.IsFailure)
        {
            return Result<EntryOpened>.Failure(makeUp.Code!, makeUp.Message!);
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
            reason,
            dummyLabel));
    }

    // Only Original-role opens need the drawn-check. A dummy flight names a group dummy slot, is
    // flown by a pilot outside the group and is never a re-flight.
    private static (string Code, string Message)? ValidateGroupMembership(
        Group group, CompetitorId competitor, ReflightRole role, string? dummyLabel)
    {
        if (dummyLabel is null)
        {
            return role == ReflightRole.Original && !group.CompetitorRefs.Contains(competitor)
                ? ("openEntry.competitorNotDrawn", "This competitor was not drawn into this group.")
                : null;
        }

        if (!group.HasDummy(dummyLabel))
        {
            return ("openEntry.dummyNotInGroup", "This group has no dummy with this label.");
        }

        if (group.CompetitorRefs.Contains(competitor))
        {
            return ("openEntry.dummyFlownByGroupMember", "A pilot in the group cannot fly its dummy.");
        }

        return role == ReflightRole.Original ? null : ("openEntry.dummyNotAReflight", "A dummy flight is not a re-flight.");
    }

    // No "every group has flown" or round-order check: the CD decides when scores are in, and
    // rounds need not complete in order. Only its own command emits each event.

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

    /// <summary>A Complete task-round may be annulled: finding a fault after read-out is ordinary.
    /// The reason is validated here because it records a ruling.</summary>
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

    /// <summary>Complete and Annulled may both reopen. Finalisations are untouched, so a declared
    /// result visibly diverges from the derived one.</summary>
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

    // No check on who has flown or is entitled: that is a CD ruling recorded as Reason and entry
    // Role, and Competition holds no Entry data.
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

        // Only Annulled refuses: a protest reflight after read-out is the ordinary late case.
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

        var minNewGroupSize = ResolveReflightMinGroupSize(taskRound.TaskRef, phaseOrdinal, roundOrdinal);
        if (minNewGroupSize.IsFailure)
        {
            return Result<ReflightGroupAppended>.Failure(minNewGroupSize.Code!, minNewGroupSize.Message!);
        }

        var membersValid = ValidateReflightMembers(members, minNewGroupSize.Value);
        if (membersValid.IsFailure)
        {
            return Result<ReflightGroupAppended>.Failure(membersValid.Code!, membersValid.Message!);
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

    // Replaces a group's complete spot mapping (distinct positive integers, not contiguous).
    // Live membership is re-derived from the fold, never trusted from the caller.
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

        // Only Annulled refuses: it has no flying left for spots to arrange.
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

        // An unknown and a withdrawn competitor are the same defect: neither is a live member.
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

        // Full coverage: the mapping is replaced whole or not at all.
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

    // Phases holds at most one element: the live phase.
    private Phase? LivePhase() =>
        Phases.IsEmpty ? null : Phases.Single();

    // One code per command, so a caller can tell which command rejected.
    private static Defect? DrawnPhaseFound(Phase? phase, string command) =>
        phase is null
            ? new Defect($"{command}.noDrawnPhase", "$.competitionId", "No phase has been drawn for this competition.")
            : null;

    // The class-level ReflightRule, overridden per task where the task declares one.
    private ReflightRule ResolveReflightRule(string taskCode) =>
        AdoptedRules.Definition.GetTask(taskCode)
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

    // Validity is read from PhaseDefinition data. Results arrive already computed; team results
    // are required with classification on and teams defined, and refused with it off.
    public Result<Finalised> Finalise(
        ImmutableArray<DeclaredResult> declaredResults,
        ImmutableArray<DeclaredTeamResult> declaredTeamResults,
        string by,
        DateTimeOffset at,
        string? belowMinimumReason = null)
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

            // Re-finalisation is allowed only when new tie-break outcomes were
            // recorded after the last finalisation.
            var hasNewTieBreakOutcomes = lastFinalisation is not null && TieBreakOutcomes.Any(tbo => tbo.At > lastFinalisation.At);

            if (!hasNewTieBreakOutcomes)
            {
                return Result<Finalised>.Failure(
                    "finalise.alreadyFinalised", "This competition has already been finalised.");
            }
        }

        // With no phases the validity loop never runs, yet nothing has flown: same defect code.
        if (Phases.IsEmpty)
        {
            return Result<Finalised>.Failure(
                "finalise.notEnoughRounds", "No phase has been drawn, so no round has been flown to a result.");
        }

        var unmet = PhaseValidity.Decide(this, belowMinimumReason);
        if (unmet.IsFailure)
        {
            return Result<Finalised>.Failure(unmet.Code!, unmet.Message!);
        }

        var finalisation = new Finalisation
        {
            Scope = FinalisationScope.Competition,
            // Counted rather than fixed at 1, so reopening (revision >= 2) needs no change here.
            Revision = Finalisations.Count(f => f.Scope == FinalisationScope.Competition) + 1,
            By = by,
            At = at,
            DeclaredResults = declaredResults,
            DeclaredTeamResults = declaredTeamResults,
            BelowMinimumReason = unmet.Value.IsEmpty ? null : belowMinimumReason,
            UnmetMinima = unmet.Value,
        };

        return Result<Finalised>.Success(new Finalised(finalisation));
    }

    // The command prefix lets each caller keep its own defect code.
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

    private static Defect? ValidateByNotBlank(string? by, string command) =>
        by is not null && string.IsNullOrWhiteSpace(by)
            ? new Defect($"{command}.byBlank", "$.by",
                "By, when supplied, must not be blank — an absent By is fine, a blank one is a typo.")
            : null;

    // No entry or uniqueness check: a ruling may precede or follow capture, the last logged one
    // wins, and one that matches nothing is inert.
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

    // Typo protection only. Withdrawal is not checked: a moot ruling is inert.
    private Defect? ValidateRulingCompetitorRegistered(CompetitorId competitorRef) =>
        Competitors.Any(c => c.Id == competitorRef)
            ? null
            : new Defect("recordReflightRuling.competitorNotFound", "$.competitorRef",
                "No such competitor in this competition.");

    // Refused where both slots speak (e.g. F3K, F5J): the rulebook governs. In a mixed class
    // (F3F) a ruling against the speaking slot is accepted and ignored at scoring.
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

    // No pending-tie or uniqueness check: the CD may record before or after the tie, the last
    // logged outcome wins, and one matching no halted group is inert.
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

    // A pending tie needs a drawn phase. Positional ordinal, not PhaseDefinition.Ordinal.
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

    // Accepting an outcome no rule asks for would imply it had effect. Matched on runtime type,
    // not record equality, as the directive kind is what halts the ladder.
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

    // Typo protection only. Withdrawal is not checked: a moot outcome is inert.
    private Defect? ValidateOutcomeCompetitorsRegistered(ImmutableArray<TieBreakOutcomePlacing> placings)
    {
        var unknown = placings.FirstOrDefault(p => !Competitors.Any(c => c.Id == p.CompetitorRef));
        return unknown is null
            ? null
            : new Defect("recordTieBreakOutcome.competitorNotFound", "$.placings",
                "No such competitor in this competition.");
    }

    // Each member once, at least two; places dense from 1, a k-way tie at p is followed by p+k.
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

    // The field freezes at draw acceptance, not at the draw, so late arrivals can still register.
    // Kept separate from the parameter freeze: a different question with its own code.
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

    // CompetitionSetup parameters freeze at draw acceptance; a BeforeFlying one (e.g. F5K's nlh)
    // may still be bound afterwards.
    private Defect? ValidateParameterNotFrozen(string parameterName)
    {
        var parameter = AdoptedRules.Definition.Parameters.FirstOrDefault(p => p.Name == parameterName);
        return parameter is not null && parameter.BoundAt == ParameterBindingPoint.CompetitionSetup && HasAnAcceptedDraw()
            ? new Defect("competition.parameter.frozen", "$.parameterName", $"'{parameterName}' is bound at competition setup and cannot be changed once the draw has been accepted.")
            : null;
    }

    // Shared by both freeze validators so they cannot drift.
    private bool HasAnAcceptedDraw() =>
        Phases.Any(p => p.Draw.Status == "accepted");

    // Both ordinals null is an unscoped bind, open to every parameter; only a round-scoped bind
    // is checked below.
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

        // In scope when any task-round's task consumes the parameter, so multi-task rounds work.
        var tasks = round.TaskRounds
            .Select(tr => AdoptedRules.Definition.GetTask(tr.TaskRef))
            .ToList();

        if (!tasks.Exists(t => ParameterResolver.TaskReferencesParameter(t, parameterName)))
        {
            var taskCodes = string.Join(", ", tasks.Select(t => $"'{t.Code}'"));
            return new Defect(
                "competition.parameter.notConsumedByTask", "$.parameterName",
                string.Create(CultureInfo.InvariantCulture, $"Round {roundOrdinal}'s task{(tasks.Count > 1 ? "s" : "")} ({taskCodes}) do{(tasks.Count > 1 ? "" : "es")} not consume '{parameterName}'."));
        }

        // A round freezes once closed or once any task-round has left Drawn; two codes, as a CD can
        // act on the difference.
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

    // Scoring-team commands have no draw or finalisation gate; protection edits are refused while
    // a live phase exists. Names are unique within a kind only.
    /// <summary>Defines a scoring team; a duplicate name is refused case-insensitively.</summary>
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

    /// <summary>Assigns a competitor to a team, or re-assigns the same team to change eligibility.
    /// Naming a different team is refused until the membership is cleared.</summary>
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

    /// <summary>Adds a competitor to a protection group; membership of several groups is allowed.</summary>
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

    /// <summary>Tops up the team's linked protection group (creating it if absent) with missing live members.
    /// Never removes anyone; refused while a live phase exists. newGroupId is used only on creation.</summary>
    public Result<ProtectScoringTeamDecision> ProtectScoringTeam(
        ScoringTeamId teamRef, ProtectionGroupId newGroupId, DateTimeOffset at)
    {
        var team = ScoringTeams.FirstOrDefault(t => t.Id == teamRef);

        // Freeze gate first, so even a no-op refuses. The team check is local to keep this
        // command's own defect code.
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

        // Join to Competitors so a membership naming an absent competitor reads as not live instead
        // of throwing; CompetitorNotWithdrawn would assume it exists.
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

        // Advisories describe the team's state, not this press's change, so repeat presses match.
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

    /// <summary>Declares the team classification policy, last wins. No gates: it is
    /// classification-only metadata.</summary>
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

    // Competition config, changeable mid-contest (affects who may enter, never what was entered).
    // Person existence is the handler's check.
    public static Result<CapturePolicyConfigured> ConfigureCapturePolicy(CapturePolicy policy, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(policy);

        // A request omitting "capturers" binds null despite the annotation: treat as empty.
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

    /// <summary>Declares the back-to-back policy, last wins. It shapes the next generated draw only,
    /// never an existing or prescribed one.</summary>
    public static Result<BackToBackPolicyConfigured> ConfigureBackToBackPolicy(bool allowBackToBacks, string by, DateTimeOffset at)
    {
        if (string.IsNullOrWhiteSpace(by))
        {
            return Result<BackToBackPolicyConfigured>.Failure(
                "configureBackToBackPolicy.byBlank", "By must not be blank — the configuration records who declared the policy.");
        }

        return Result<BackToBackPolicyConfigured>.Success(new BackToBackPolicyConfigured(allowBackToBacks, at));
    }

    // One code per command, so a caller can tell which command rejected; the prefixes serve that.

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

    // Shared by add and remove so they cannot drift: any live phase freezes protection membership.
    private Defect? ProtectionNotFrozen(string command) =>
        Phases.IsEmpty
            ? null
            : new Defect(
                $"{command}.drawExists", "$.competitionId",
                "Protection membership is frozen once a phase has been drawn; reject the draw first.");

    // Cosmetic only; the stored link is the join. Takes the smallest free suffix from 2, which
    // terminates because the group list is finite.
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
