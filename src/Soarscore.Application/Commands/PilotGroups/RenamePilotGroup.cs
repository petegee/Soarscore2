// Owner isolation: the folded Owner must equal the caller's PersonId, else auth.forbidden.
// Anonymous and unlinked callers fail the same comparison.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.PilotGroups;
using Soarscore.Domain;
using Soarscore.Domain.PilotGroups;

namespace Soarscore.Application.Commands.PilotGroups;

public sealed record RenamePilotGroup(PilotGroupId Id, string Name) : ICommand<PilotGroupId>;

public sealed class RenamePilotGroupHandler(IEventStore eventStore, ICurrentUser currentUser, TimeProvider clock)
    : ICommandHandler<RenamePilotGroup, PilotGroupId>
{
    public async Task<Result<PilotGroupId>> HandleAsync(RenamePilotGroup command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await PilotGroupLoader.LoadAsync(eventStore, command.Id, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<PilotGroupId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (group, version) = loaded.Value;
        if (group.Owner != currentUser.PersonId)
        {
            return Result<PilotGroupId>.Failure("auth.forbidden", "This pilot group belongs to another organiser.");
        }

        // No extra read: the decide owns the blank check.
        var decision = group.Rename(command.Name, clock.GetUtcNow());
        if (decision.IsFailure)
        {
            return Result<PilotGroupId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        var append = await eventStore.AppendAsync(command.Id.Value, ExpectedVersion.Exact(version), currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<PilotGroupId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<PilotGroupId>.Success(command.Id);
    }
}
