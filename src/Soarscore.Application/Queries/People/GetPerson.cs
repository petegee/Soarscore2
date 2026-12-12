// Lookup by id folds the stream; this record is also the wire shape.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.People;
using Soarscore.Domain;
using Soarscore.Domain.People;

namespace Soarscore.Application.Queries.People;

// Self-or-organiser: the policy reads the coordinate, query or command alike.
public readonly record struct GetPerson(PersonId Id) : IQuery<Person>, ISelfPersonCommand
{
    PersonId ISelfPersonCommand.PersonRef => Id;
}

public sealed class GetPersonHandler(IEventStore eventStore) : IQueryHandler<GetPerson, Person>
{
    public async Task<Result<Person>> HandleAsync(GetPerson query, CancellationToken cancellationToken)
    {
        var loaded = await PersonLoader.LoadAsync(eventStore, query.Id, cancellationToken);
        return loaded.IsFailure
            ? Result<Person>.Failure(loaded.Code!, loaded.Message!, loaded.Defects)
            : Result<Person>.Success(loaded.Value.Person);
    }
}
