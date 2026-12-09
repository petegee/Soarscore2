// kanban/completed/pilot-groups.md WI-3. The creation command: the owner
// comes from ICurrentUser.PersonId, never from the body (LinkSignIn's
// precedent — a caller can spoof a body, never the token) —
// CreateCompetitionHandler's (currentUser.PersonId → OrganiserRef) shape, for
// owner attribution only, never for allow/deny (that is the pipeline's job
// alone, so this route stays open under none exactly like every other route).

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
        // Blank short-circuits before any store contact — no pre-read is
        // spent on a request the decide refuses unconditionally. As does a
        // null owner: unattributable in every composition (the pipeline
        // already denies those callers under mock/oidc, but the handler stays
        // total for direct construction). pilotGroup.ownerMissing is a domain
        // precondition in the 400 default bucket (no StatusCodeFor row),
        // identical in every composition, never an auth.* denial.
        if (string.IsNullOrWhiteSpace(command.Name))
        {
            return Result<PilotGroupId>.Failure("pilotGroup.name.blank", "Name must not be blank.");
        }

        if (currentUser.PersonId is not { } owner)
        {
            return Result<PilotGroupId>.Failure(
                "pilotGroup.ownerMissing", "No linked person to own the group — sign in with a linked identity first.");
        }

        // Referential containment (invariant 3): every MemberRef is a
        // registered person. The decide cannot check this (an aggregate
        // cannot read people — the CreateCompetition/ConfigureCapturePolicy
        // precedent); the handler's cross-aggregate bulk read does. A
        // best-effort pre-read for a fast, specific failure, never the
        // arbiter — Person is never deleted, so nothing here can go stale the
        // way RegisterCompetitor's already cannot.
        // A client that omits "members" binds null straight through the
        // non-nullable record property, so the guard is real.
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

        // Owner-scoped name uniqueness (invariant 1) is cross-stream, so like
        // email uniqueness it is not a decide check: the handler pre-reads
        // the owner's list for the friendly pilotGroup.nameTaken failure, and
        // WI-6's read-model unique compound index on (Owner, Name) is the
        // arbiter — a lost race surfaces as
        // eventStore.uniqueConstraintViolation, never a duplicate row.
        var owned = await peopleQuery.FindPilotGroupsByOwnerAsync(owner, cancellationToken);
        if (owned.Any(g => g.Name == command.Name))
        {
            return Result<PilotGroupId>.Failure(
                "pilotGroup.nameTaken", $"A pilot group named '{command.Name}' already exists.");
        }

        // The id is minted here and passed in — never in the decide
        // (determinism lets WI-2 compare expected against actual events).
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
