// Penalty decide functions for the Competition aggregate.

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Competitions;

public sealed partial record Competition
{
    // Deliberately no finalisation gate (the ordinary case is a protest after the contest
    // looks finished) and no withdrawn check (withdrawal leaves scores to deduct from).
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
            ?? ValidateDeductionHasTaskRound(penalty)
            ?? ValidateFlightSequence(penalty)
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

    // First match wins, as it does at score time.
    private PenaltyDefinition? FindPenaltyDefinition(string? infractionType) =>
        AdoptedRules.Definition.Penalties.FirstOrDefault(d => d.InfractionType == infractionType);

    private Defect? ValidateInfractionType(string? infractionType) =>
        FindPenaltyDefinition(infractionType) is not null
            ? null
            : new Defect("recordPenalty.infractionTypeNotDeclared", "$.infractionType",
                $"'{infractionType}' is not an infraction type declared by the adopted class definition.");

    // Precedes the task-round checks, so a mis-scoped record reports its scope.
    private Defect? ValidatePermittedScopes(Penalty penalty) =>
        FindPenaltyDefinition(penalty.InfractionType) is { } def
        && def.PermittedScopes is { } permitted
        && !permitted.Contains(penalty.Scope)
            ? new Defect("recordPenalty.scopeNotAllowed", "$.scope",
                $"'{penalty.InfractionType}' declares permitted scopes "
                + $"[{string.Join(", ", permitted)}]; {penalty.Scope} is not one of them.")
            : null;

    // A zeroing effect acts on the task-round it zeroes, so the record must name it.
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

    // A class points penalty is charged per attempt, so the record names the task-round it happened in.
    private Defect? ValidateDeductionHasTaskRound(Penalty penalty) =>
        FindPenaltyDefinition(penalty.InfractionType) is { } def
        && def.Effects.Any(e => e.Effect == PenaltyEffect.DeductPoints)
        && penalty.TaskRound is null
            ? new Defect("recordPenalty.deductionRequiresTaskRound", "$.taskRound",
                $"'{penalty.InfractionType}' deducts points once per attempt, so a task-round is required.")
            : null;

    // The flight number labels an attempt within a task-round; captured flights are not consulted.
    private static Defect? ValidateFlightSequence(Penalty penalty) => penalty switch
    {
        { FlightSequence: < 1 } => new Defect("recordPenalty.flightSequenceInvalid", "$.flightSequence",
            "A flight number is 1 or more."),
        { FlightSequence: not null, TaskRound: null } => new Defect(
            "recordPenalty.flightSequenceRequiresTaskRound", "$.flightSequence",
            "A flight number names an attempt within a task-round, so a task-round is required."),
        _ => null,
    };
}
