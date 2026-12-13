// Duplicate email is not pre-checked: the `people` projection's unique index arbitrates, as
// read-check-write is forbidden (LADR-0001 §4.4).

using Soarscore.Application.Auth;
using Soarscore.Domain;
using Soarscore.Domain.People;

namespace Soarscore.Application.Commands.People;

public sealed record RegisterPerson(string Name, ContactDetails Contact, ClubAffiliation? Club) : ICommand<PersonId>;

public sealed class RegisterPersonHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser) : ICommandHandler<RegisterPerson, PersonId>
{
    public async Task<Result<PersonId>> HandleAsync(RegisterPerson command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var id = PersonId.New();

        var decision = Person.Register(id, command.Name, command.Contact, command.Club, clock.GetUtcNow());
        if (decision.IsFailure)
        {
            return Result<PersonId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        var append = await eventStore.AppendAsync(id.Value, ExpectedVersion.NoStream, currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<PersonId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<PersonId>.Success(id);
    }
}
