// Entry-opening helpers for the Competition aggregate.

using System.Collections.Immutable;
using System.Globalization;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;

namespace Soarscore.Domain.Competitions;

public sealed partial record Competition
{
    // A Fixed-timing task's working time must be bound before entries can open.
    private Result<bool> ValidateWorkingTime(int phaseOrdinal, int roundOrdinal, TaskRound taskRound)
    {
        var task = AdoptedRules.Definition.GetTask(taskRound.TaskRef);

        if (task.Timing.Kind != WorkingTimeKind.Fixed)
        {
            return Result<bool>.Success(true);
        }

        if (task.Timing.WorkingTime is not { } declaredWorkingTime)
        {
            return Result<bool>.Failure(
                "openEntry.workingTimeUndeclared",
                "This task's timing is Fixed but declares no WorkingTime — a definition defect.");
        }

        // Round-scoped binding for THIS round wins over an unscoped one.
        var bindings = ScoringService.FlattenParameterBindings(ParameterBindings, phaseOrdinal, roundOrdinal);

        try
        {
            // Resolved only to surface an unbound parameter as a failure; the seconds are discarded.
            _ = ParameterResolver.Resolve(
                declaredWorkingTime, bindings, AdoptedRules.Definition.Parameters);
        }
        catch (UnresolvedParameterException ex)
        {
            return Result<bool>.Failure("openEntry.parameterUnbound", ex.Message);
        }

        return Result<bool>.Success(true);
    }

    // An Original never counts for another round; a reflight's counts-for round must exist, be
    // earlier than its own and carry a reason.
    private static Result<bool> ValidateMakeUpDestination(
        ImmutableArray<Round> phaseRounds,
        int roundOrdinal,
        ReflightRole role,
        int? countsForRoundOrdinal,
        string? reason)
    {
        if (countsForRoundOrdinal is not { } countsFor)
        {
            return Result<bool>.Success(true);
        }

        if (role == ReflightRole.Original)
        {
            return Result<bool>.Failure(
                "openEntry.destinationOnOriginalRole",
                "An Original entry always counts for its own round; a counts-for round belongs to a reflight-role entry.");
        }

        if (!phaseRounds.Any(r => r.Ordinal == countsFor))
        {
            return Result<bool>.Failure(
                "openEntry.destinationNotFound",
                string.Create(CultureInfo.InvariantCulture, $"No round with ordinal {countsFor} exists in this phase — the counts-for round must be a drawn round of the same phase."));
        }

        if (countsFor < 1 || countsFor >= roundOrdinal)
        {
            return Result<bool>.Failure(
                "openEntry.destinationNotEarlier",
                string.Create(CultureInfo.InvariantCulture, $"The counts-for round ({countsFor}) must be an earlier round than this entry's own ({roundOrdinal}) — a make-up counts for a round the competitor missed."));
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result<bool>.Failure(
                "openEntry.reasonRequired",
                "A reason is required — it is the recorded entitlement ruling, not an audit breadcrumb.");
        }

        return Result<bool>.Success(true);
    }
}
