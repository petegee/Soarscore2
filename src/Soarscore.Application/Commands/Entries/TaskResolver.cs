// Every failure here should be unreachable (the coordinate was validated at OpenEntry and
// drawn rounds are never removed), so the whole walk shares one code.

using System.Globalization;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Scoring;

namespace Soarscore.Application.Commands.Entries;

internal static class TaskResolver
{
    public static Result<ResolvedTask> Resolve(
        Competition competition, int phaseOrdinal, int roundOrdinal, int taskRoundOrdinal)
    {
        var phase = competition.Phases.FirstOrDefault(p => p.Ordinal == phaseOrdinal);
        if (phase is null)
        {
            return Result<ResolvedTask>.Failure(
                "entry.taskRoundNotFound", string.Create(CultureInfo.InvariantCulture, $"No phase with ordinal {phaseOrdinal} in competition {competition.Id}."));
        }

        var round = phase.Rounds.FirstOrDefault(r => r.Ordinal == roundOrdinal);
        if (round is null)
        {
            return Result<ResolvedTask>.Failure(
                "entry.taskRoundNotFound", string.Create(CultureInfo.InvariantCulture, $"No round with ordinal {roundOrdinal} in phase {phaseOrdinal}."));
        }

        var taskRound = round.TaskRounds.FirstOrDefault(tr => tr.Ordinal == taskRoundOrdinal);
        if (taskRound is null)
        {
            return Result<ResolvedTask>.Failure(
                "entry.taskRoundNotFound", string.Create(CultureInfo.InvariantCulture, $"No task-round with ordinal {taskRoundOrdinal} in round {roundOrdinal}."));
        }

        var task = competition.AdoptedRules.Definition.FindTask(taskRound.TaskRef);
        if (task is null)
        {
            return Result<ResolvedTask>.Failure(
                "entry.taskRoundNotFound",
                $"Task-round references task '{taskRound.TaskRef}', which is not declared by the adopted class definition.");
        }

        // A binding scoped to this round wins over an unscoped one.
        var bindings = ScoringService.FlattenParameterBindings(competition.ParameterBindings, phaseOrdinal, roundOrdinal);

        try
        {
            var resolvedTask = ParameterResolver.ResolveTask(task, bindings, competition.AdoptedRules.Definition.Parameters);
            return Result<ResolvedTask>.Success(resolvedTask);
        }
        catch (UnresolvedParameterException ex)
        {
            return Result<ResolvedTask>.Failure("entry.parameterUnbound", ex.Message);
        }
    }
}
