// Reflight-group and finalisation helpers for the Competition aggregate.

using System.Collections.Immutable;
using System.Globalization;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;

namespace Soarscore.Domain.Competitions;

public sealed partial record Competition
{
    // The reflight rule's minimum new-group size, resolved against the round's
    // bindings. A class that never forms a reflight group, or permits no
    // re-flight at all, refuses; an unbound parameter refuses.
    private Result<int> ResolveReflightMinGroupSize(string taskRef, int phaseOrdinal, int roundOrdinal)
    {
        // TaskRound.TaskRef is the task's Code — the one stable handle. The
        // class-level default, overridden per-task where the task declares one.
        var rule = ResolveReflightRule(taskRef);

        if (rule.MinNewGroupSize is null)
        {
            return Result<int>.Failure(
                "appendReflightGroup.newGroupNeverFormed",
                "This class never forms new reflight groups; the re-flyer rejoins the running order (F26).");
        }

        // Belt and braces: a hypothetical class declaring both a non-null min
        // and a NotPermitted selection.
        if (rule.EntitledScores is ReflightSelection.NotPermitted
            || rule.OthersScore is ReflightSelection.NotPermitted)
        {
            return Result<int>.Failure(
                "appendReflightGroup.notPermitted",
                "This class permits no re-flight at all.");
        }

        var bindings = ScoringService.FlattenParameterBindings(ParameterBindings, phaseOrdinal, roundOrdinal);

        try
        {
            return Result<int>.Success(
                (int)ParameterResolver.Resolve(rule.MinNewGroupSize, bindings, AdoptedRules.Definition.Parameters));
        }
        catch (UnresolvedParameterException ex)
        {
            return Result<int>.Failure("appendReflightGroup.parameterUnbound", ex.Message);
        }
    }

    // A reflight group must name at least one member, all registered and not
    // withdrawn, with no duplicates, and at least the class's resolved minimum.
    private Result<bool> ValidateReflightMembers(ImmutableArray<CompetitorId> members, int minNewGroupSize)
    {
        if (members.IsEmpty)
        {
            return Result<bool>.Failure(
                "appendReflightGroup.membersEmpty",
                "A reflight group must name at least one member.");
        }

        if (members.Any(m => !Competitors.Any(c => c.Id == m)))
        {
            return Result<bool>.Failure(
                "appendReflightGroup.memberNotRegistered",
                "A reflight group member is not a registered competitor in this competition.");
        }

        if (members.Any(m => Competitors.First(c => c.Id == m).WithdrawnAt is not null))
        {
            return Result<bool>.Failure(
                "appendReflightGroup.memberWithdrawn",
                "A reflight group member has withdrawn.");
        }

        if (members.Distinct().Count() != members.Length)
        {
            return Result<bool>.Failure(
                "appendReflightGroup.memberDuplicated",
                "A reflight group names the same competitor more than once.");
        }

        if (members.Length < minNewGroupSize)
        {
            return Result<bool>.Failure(
                "appendReflightGroup.groupTooSmall",
                string.Create(CultureInfo.InvariantCulture, $"A reflight group needs at least {minNewGroupSize} members; got {members.Length}."));
        }

        return Result<bool>.Success(true);
    }

    // Every drawn phase must have flown at least its class's MinRounds (fully
    // flown, not merely complete — an annulled round produced no result) and, if
    // the class sets one, MinTasks distinct tasks.
    private Result<bool> ValidatePhaseValidity()
    {
        // No round context: MinRounds is a phase-level datum, exactly as DrawPhase
        // resolves MinPerGroup with no round context.
        var bindings = ScoringService.FlattenParameterBindings(ParameterBindings);

        foreach (var phase in Phases)
        {
            // Positional index, matching ScoringService — Phase.Ordinal is the
            // 0-based position PhaseDrawn assigned it, NOT a lookup by
            // PhaseDefinition.Ordinal.
            var validity = AdoptedRules.Definition.Phases[phase.Ordinal].Validity;

            decimal minRounds;
            try
            {
                minRounds = ParameterResolver.Resolve(validity.MinRounds, bindings, AdoptedRules.Definition.Parameters);
            }
            catch (UnresolvedParameterException ex)
            {
                return Result<bool>.Failure(
                    "finalise.parameterUnbound",
                    string.Create(CultureInfo.InvariantCulture, $"Phase {phase.Ordinal}: {ex.Message}"));
            }

            // IsFullyFlown, not IsCompleteOrAnnulled: an annulled round resolved
            // the competition's progress but produced no result, so it cannot
            // make a contest valid.
            var flownRounds = phase.Rounds.Where(r => r.IsFullyFlown).ToImmutableArray();

            if (flownRounds.Length < minRounds)
            {
                return Result<bool>.Failure(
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
                    return Result<bool>.Failure(
                        "finalise.notEnoughTasks",
                        string.Create(CultureInfo.InvariantCulture, $"Phase {phase.Ordinal}: {distinctTasks} distinct task(s) flown to a result, but the class requires {minTasks}."));
                }
            }
        }

        return Result<bool>.Success(true);
    }
}
