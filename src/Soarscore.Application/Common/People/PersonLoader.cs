// Read and fold a Person, returning the version for the next Exact append.

using Soarscore.Domain;
using Soarscore.Domain.People;

namespace Soarscore.Application.Common.People;

internal static class PersonLoader
{
    public static async Task<Result<(Person Person, long Version)>> LoadAsync(
        IEventStore eventStore, PersonId id, CancellationToken cancellationToken)
    {
        var read = await eventStore.ReadStreamAsync(id.Value, 0, cancellationToken);
        if (read.IsFailure)
        {
            return Result<(Person, long)>.Failure(read.Code!, read.Message!, read.Defects);
        }

        var events = read.Value.Select(r => r.Event).ToList();
        if (events.Count == 0)
        {
            return Result<(Person, long)>.Failure("person.notFound", $"No person found with id {id}.");
        }

        var person = events.Aggregate((Person?)null, (current, e) => Person.Apply(current, (PersonEvent)e))!;
        return Result<(Person, long)>.Success((person, events.Count));
    }
}
