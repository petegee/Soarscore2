// kanban/completed/command-side-steel-thread-plan.md WI-6. The handler template
// every later mutation copies: read stream → fold to current state → call
// decide → append with ExpectedVersion.Exact(version).

using Soarscore.Application.Auth;
using Soarscore.Application.Common.People;
using Soarscore.Domain;
using Soarscore.Domain.People;

namespace Soarscore.Application.Commands.People;

// ISelfPersonCommand (authentication-and-authorisation.md §Per-command policy
// table): the marker's vocabulary is the policy's (PersonRef); the record's
// own coordinate is Id — the one-line explicit implementation bridges without
// renaming, and SelfOrOrganiserPolicy's self-half reads exactly this.
public sealed record RenamePerson(PersonId Id, string Name) : ICommand<PersonId>, ISelfPersonCommand
{
    PersonId ISelfPersonCommand.PersonRef => Id;
}

public sealed class RenamePersonHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser) : ICommandHandler<RenamePerson, PersonId>
{
    public async Task<Result<PersonId>> HandleAsync(RenamePerson command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await PersonLoader.LoadAsync(eventStore, command.Id, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<PersonId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (_, version) = loaded.Value;
        var decision = Person.Rename(command.Name, clock.GetUtcNow());
        if (decision.IsFailure)
        {
            return Result<PersonId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        var append = await eventStore.AppendAsync(command.Id.Value, ExpectedVersion.Exact(version), currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<PersonId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<PersonId>.Success(command.Id);
    }
}
