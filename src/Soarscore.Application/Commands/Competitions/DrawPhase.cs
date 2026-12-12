// No cross-aggregate read: the class definition is already copied into AdoptedRules.

using System.Collections.Immutable;
using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Commands.Competitions;

/// <summary>
/// Optional <see cref="TaskRefs"/> and <see cref="TargetGroupSizes"/> (round-major, null entry
/// is the class minimum) are nullable lists; give sizes or <see cref="TargetGroupSize"/>, not both.
/// </summary>
public sealed record DrawPhase(CompetitionId CompetitionId, int Rounds, IReadOnlyList<string>? TaskRefs = null, int? TargetGroupSize = null, IReadOnlyList<int?>? TargetGroupSizes = null, DummySetting Dummies = DummySetting.Off) : ICommand<CompetitionId>;

public sealed class DrawPhaseHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser) : ICommandHandler<DrawPhase, CompetitionId>
{
    public async Task<Result<CompetitionId>> HandleAsync(DrawPhase command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionId, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitionId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (competition, version) = loaded.Value;
        var taskRefs = command.TaskRefs?.ToImmutableArray() ?? [];
        var targetGroupSizes = command.TargetGroupSizes?.ToImmutableArray();
        var decision = competition.DrawPhase(command.Rounds, taskRefs, clock.GetUtcNow(), command.TargetGroupSize, targetGroupSizes, command.Dummies);
        if (decision.IsFailure)
        {
            return Result<CompetitionId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        // ExpectedVersion.Exact arbitrates concurrent draws: the loser's retry fails cleanly with
        // drawPhase.alreadyDrawn.
        var append = await eventStore.AppendAsync(
            command.CompetitionId.Value, ExpectedVersion.Exact(version), currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<CompetitionId>.Failure(append.Code!, append.Message!, append.Defects)
            // A SHOULD-minimum warning rides beside the id; empty on every other path.
            : Result<CompetitionId>.Success(command.CompetitionId, decision.Advisories);
    }
}
