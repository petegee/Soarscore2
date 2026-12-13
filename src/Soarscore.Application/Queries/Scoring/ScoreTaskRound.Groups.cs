using System.Collections.Immutable;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;

namespace Soarscore.Application.Queries.Scoring;

public sealed partial class ScoreTaskRoundHandler
{
    // Aggregate-scoped Zero* penalties for this task-round plus the discretionary zeros. Every
    // group shares the map, so the provisional leaderboard shows the zeroing too.
    private static Result<ZeroPenaltyRouting> ResolveZeroPenalties(
        Competition competition, ClassDefinition classDef, TaskRoundCoordinate coordinate)
    {
        var taskRoundZeroPenalties = ScoringService.GetTaskRoundZeroPenalties(competition.Penalties, classDef, coordinate);
        var discretionaryZeros = ScoringService.GetDiscretionaryTaskRoundZeros(competition.Penalties, coordinate);
        if (taskRoundZeroPenalties.IsFailure)
        {
            return Result<ZeroPenaltyRouting>.Failure(
                taskRoundZeroPenalties.Code!, taskRoundZeroPenalties.Message!, taskRoundZeroPenalties.Defects);
        }

        return Result<ZeroPenaltyRouting>.Success(
            new ZeroPenaltyRouting(taskRoundZeroPenalties.Value, discretionaryZeros));
    }

    // Resolved once per task-round so MapGroupResult can project rows through both term lists.
    // Failure is unreachable normally: bindings were validated at declaration.
    private static Result<ResolvedTermLists> ResolveScoringTerms(
        ClassDefinition classDef, TaskDefinition taskDefinition, IReadOnlyDictionary<string, MeasuredValue> bindings)
    {
        try
        {
            var resolvedTask = ParameterResolver.ResolveTask(taskDefinition, bindings, classDef.Parameters);
            return Result<ResolvedTermLists>.Success(new ResolvedTermLists(resolvedTask.Score, resolvedTask.ScoreNormalised));
        }
        catch (UnresolvedParameterException ex)
        {
            return Result<ResolvedTermLists>.Failure("scoreTaskRound.parameterUnbound", ex.Message);
        }
    }

    // Score every in-scope group of the task-round into a view, skipping groups
    // nobody has flown yet.
    private static List<GroupScoreView> ScoreGroups(TaskRoundScoringContext context)
    {
        var views = new List<GroupScoreView>();
        foreach (var group in context.Groups)
        {
            var groupId = group.Id;
            // Keyed by entry: after a reflight a competitor may hold two live entries in one group,
            // which a competitor key would collapse into one row.
            var groupEntries = context.Entries.Values
                .Where(e => e.PhaseOrdinal == context.Query.PhaseOrdinal
                         && e.RoundOrdinal == context.Query.RoundOrdinal
                         && e.TaskRoundOrdinal == context.Query.TaskRoundOrdinal
                         && e.GroupRef == groupId
                         && e.Annulment is null)
                .ToImmutableDictionary(e => ReflightSelector.EntryKey(e), e => e);

            // A group nobody has flown yet contributes no view — mirrors
            // ScoreCompetition's "absent, not zero" rule.
            if (groupEntries.IsEmpty)
            {
                continue;
            }

            var groupResult = ScoringService.ScoreGroup(
                groupId.ToString(), context.TaskDefinition, context.ClassDef, groupEntries, context.Bindings,
                context.ZeroPenalties,
                // Declared instruments compose with the class table; none declared means distances only.
                context.DeclaredInstruments,
                context.DiscretionaryZeros);

            views.Add(MapGroupResult(
                group, groupResult, groupEntries, context.ScoreTerms, context.NormalisedTerms));
        }

        return views;
    }
}
