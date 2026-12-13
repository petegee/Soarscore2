// The handler template: read, fold, decide, append at ExpectedVersion.Exact.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.People;
using Soarscore.Domain;
using Soarscore.Domain.People;

namespace Soarscore.Application.Commands.People;

// ISelfPersonCommand's PersonRef is this record's Id, bridged explicitly.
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
