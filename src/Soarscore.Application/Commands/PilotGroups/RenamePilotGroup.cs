// kanban/completed/pilot-groups.md WI-3. The RenamePerson
// read→fold→decide→append template, plus the owner-isolation check
// (invariant 4): the folded Owner against ICurrentUser.PersonId, denying with
// auth.forbidden on mismatch — a handler-resolved fact, the
// ContactDetailsPolicy precedent, not an auth gate. No IsAuthenticated
// consult and no principal-shape branch: anonymous (null PersonId under none)
// and unlinked callers fail the same lifted comparison.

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

        // Renames name no person and take no extra read — the decide owns the
        // blank check unconditionally (a blank rename refused here spends no
        // further store contact beyond the load above).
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
