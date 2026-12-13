// The owner comes from the token, never the body; it is attribution only, as allow/deny is
// the pipeline's job.

using Soarscore.Application.Auth;
using Soarscore.Application.Queries.People;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;

namespace Soarscore.Application.Commands.PilotGroups;

public sealed record CreatePilotGroup(string Name, IReadOnlyList<PersonId> Members) : ICommand<PilotGroupId>;

public sealed class CreatePilotGroupHandler(
    IEventStore eventStore, IPeopleQuery peopleQuery, ICurrentUser currentUser, TimeProvider clock)
    : ICommandHandler<CreatePilotGroup, PilotGroupId>
{
    public async Task<Result<PilotGroupId>> HandleAsync(CreatePilotGroup command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        // Refuse a blank name or ownerless caller before any store contact; both are 400, never auth
        // failures.
        if (string.IsNullOrWhiteSpace(command.Name))
        {
            return Result<PilotGroupId>.Failure("pilotGroup.name.blank", "Name must not be blank.");
        }

        if (currentUser.PersonId is not { } owner)
        {
            return Result<PilotGroupId>.Failure(
                "pilotGroup.ownerMissing", "No linked person to own the group — sign in with a linked identity first.");
        }

        // The decide cannot read people, so check every member exists here.
        // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
        var members = command.Members ?? [];
        if (members.Count > 0)
        {
            var known = await peopleQuery.FindByIdsAsync(members, cancellationToken);
            var missing = members.Except(known.Select(p => p.Id)).ToList();
            if (missing.Count > 0)
            {
                return Result<PilotGroupId>.Failure(
                    "pilotGroup.unknownPerson", $"No person found with id {missing[0]} — every group member must be a registered person.");
            }
        }

        // Name uniqueness per owner is cross-stream: pre-read for a friendly failure, with the
        // read model's unique index as arbiter.
        var owned = await peopleQuery.FindPilotGroupsByOwnerAsync(owner, cancellationToken);
        if (owned.Any(g => g.Name == command.Name))
        {
            return Result<PilotGroupId>.Failure(
                "pilotGroup.nameTaken", $"A pilot group named '{command.Name}' already exists.");
        }

        // Minted here, never in the decide, so the decide stays deterministic.
        var id = PilotGroupId.New();
        var decision = PilotGroup.Create(id, owner, command.Name, members, clock.GetUtcNow());
        if (decision.IsFailure)
        {
            return Result<PilotGroupId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        var append = await eventStore.AppendAsync(id.Value, ExpectedVersion.NoStream, currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<PilotGroupId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<PilotGroupId>.Success(id);
    }
}
