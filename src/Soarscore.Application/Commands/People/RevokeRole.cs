// Refuses revoking the last Organiser (nobody could grant it back). A race-tolerant
// read-model count, not an aggregate invariant, run only after the decide accepts.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.People;
using Soarscore.Application.Queries.People;
using Soarscore.Domain;
using Soarscore.Domain.People;

namespace Soarscore.Application.Commands.People;

public sealed record RevokeRole(PersonId PersonRef, PersonRole Role) : ICommand<PersonId>;

public sealed class RevokeRoleHandler(IEventStore eventStore, IPeopleQuery peopleQuery, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<RevokeRole, PersonId>
{
    public async Task<Result<PersonId>> HandleAsync(RevokeRole command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await PersonLoader.LoadAsync(eventStore, command.PersonRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<PersonId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (person, version) = loaded.Value;
        var decision = person.RevokeRole(command.Role, clock.GetUtcNow());
        if (decision.IsFailure)
        {
            return Result<PersonId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        // Cross-stream deadlock guard, race-tolerant by design; only an Organiser revoke pays for it.
        if (command.Role == PersonRole.Organiser &&
            await peopleQuery.CountByRoleAsync(PersonRole.Organiser, cancellationToken) == 1)
        {
            return Result<PersonId>.Failure(
                "person.lastOrganiser",
                "Refusing to revoke the only Organiser — no one would be left able to grant roles back.");
        }

        var append = await eventStore.AppendAsync(
            command.PersonRef.Value, ExpectedVersion.Exact(version), currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<PersonId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<PersonId>.Success(command.PersonRef);
    }
}
