// Entry-opening helpers for the Competition aggregate.

using System.Collections.Immutable;
using System.Globalization;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;

namespace Soarscore.Domain.Competitions;

public sealed partial record Competition
{
    // A Fixed-timing task's declared working time must resolve against the
    // round-scoped bindings (falling back to unscoped), so a CD-parameter working
    // time is bound before entries can open. Non-fixed timing needs no check.
    private Result<bool> ValidateWorkingTime(int phaseOrdinal, int roundOrdinal, TaskRound taskRound)
    {
        // TaskRound.TaskRef is the task's Code, the only stable handle to
        // reference it — so the task is found by scanning every phase's declared
        // tasks, not by indexing into AdoptedRules.Definition.Phases with this
        // runtime phaseOrdinal: the two numbering schemes are unrelated.
        var task = AdoptedRules.Definition.Phases
            .SelectMany(p => p.Tasks)
            .First(t => t.Code == taskRound.TaskRef);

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
            // Validation only, deliberately: the resolved seconds are discarded.
            // The call exists for its two failure modes — openEntry.workingTimeUndeclared
            // above, and openEntry.parameterUnbound here.
            _ = ParameterResolver.Resolve(
                declaredWorkingTime, bindings, AdoptedRules.Definition.Parameters);
        }
        catch (UnresolvedParameterException ex)
        {
            return Result<bool>.Failure("openEntry.parameterUnbound", ex.Message);
        }

        return Result<bool>.Success(true);
    }

    // The make-up (counts-for) validations: an Original never counts for another
    // round; a reflight-role entry's counts-for round must exist, be earlier than
    // the entry's own round, and carry a reason. Absent counts-for = the entry's
    // own round, so none of this fires.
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
