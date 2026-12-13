// Replaces the group's whole spot mapping; the decide re-derives live membership from the
// fold. Returns the GroupId, like the other competition commands.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Commands.Competitions;

/// <summary>
/// Assigns or replaces the field spots of one group of a task-round. <see cref="Spots"/> must
/// cover every live member with distinct positive spots.
/// </summary>
public sealed record AssignGroupSpots(
    CompetitionId CompetitionRef,
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    GroupId GroupRef,
    IReadOnlyList<GroupSpot> Spots) : ICommand<GroupId>;

public sealed class AssignGroupSpotsHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<AssignGroupSpots, GroupId>
{
    public async Task<Result<GroupId>> HandleAsync(
        AssignGroupSpots command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<GroupId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (competition, version) = loaded.Value;
        var decision = competition.AssignGroupSpots(
            command.PhaseOrdinal,
            command.RoundOrdinal,
            command.TaskRoundOrdinal,
            command.GroupRef,
            command.Spots,
            clock.GetUtcNow());
        if (decision.IsFailure)
        {
            return Result<GroupId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        var append = await eventStore.AppendAsync(
            command.CompetitionRef.Value, ExpectedVersion.Exact(version), currentUser.Actor, [decision.Value], cancellationToken);
        if (append.IsFailure)
        {
            return Result<GroupId>.Failure(append.Code!, append.Message!, append.Defects);
        }

        return Result<GroupId>.Success(decision.Value.GroupRef);
    }
}
