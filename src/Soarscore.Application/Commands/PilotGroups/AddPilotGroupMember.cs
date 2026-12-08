// kanban/completed/pilot-groups.md WI-3. The RegisterCompetitor single-read
// shape: the handler confirms the added person exists (PersonLoader) before
// deciding — pilotGroup.unknownPerson on miss — because the decide cannot
// read people. Owner isolation as in RenamePilotGroup.cs; append at
// ExpectedVersion.Exact(version) — the arbiter for two concurrent edits to
// one group, delete-vs-edit included. No retry loop (no other handler has one).

using Soarscore.Application.Auth;
using Soarscore.Application.Common.People;
using Soarscore.Application.Common.PilotGroups;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;

namespace Soarscore.Application.Commands.PilotGroups;

public sealed record AddPilotGroupMember(PilotGroupId Id, PersonId PersonRef) : ICommand<PilotGroupId>;

public sealed class AddPilotGroupMemberHandler(IEventStore eventStore, ICurrentUser currentUser, TimeProvider clock)
    : ICommandHandler<AddPilotGroupMember, PilotGroupId>
{
    public async Task<Result<PilotGroupId>> HandleAsync(AddPilotGroupMember command, CancellationToken cancellationToken)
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

        var personLoaded = await PersonLoader.LoadAsync(eventStore, command.PersonRef, cancellationToken);
        if (personLoaded.IsFailure)
        {
            return Result<PilotGroupId>.Failure(
                "pilotGroup.unknownPerson", $"No person found with id {command.PersonRef} — every group member must be a registered person.");
        }

        var decision = group.AddMember(command.PersonRef, clock.GetUtcNow());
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
