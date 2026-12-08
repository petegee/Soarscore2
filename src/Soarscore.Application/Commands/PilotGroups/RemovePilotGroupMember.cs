// kanban/completed/pilot-groups.md WI-3. Removal names no new person, so
// no existence read — the decide refuses absent members with
// pilotGroup.memberNotFound. Owner isolation as in RenamePilotGroup.cs.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.PilotGroups;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;

namespace Soarscore.Application.Commands.PilotGroups;

public sealed record RemovePilotGroupMember(PilotGroupId Id, PersonId PersonRef) : ICommand<PilotGroupId>;

public sealed class RemovePilotGroupMemberHandler(IEventStore eventStore, ICurrentUser currentUser, TimeProvider clock)
    : ICommandHandler<RemovePilotGroupMember, PilotGroupId>
{
    public async Task<Result<PilotGroupId>> HandleAsync(RemovePilotGroupMember command, CancellationToken cancellationToken)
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

        var decision = group.RemoveMember(command.PersonRef, clock.GetUtcNow());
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
