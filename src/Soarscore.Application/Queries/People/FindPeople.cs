// Cross-stream lookup in the `people` read model, bound straight from the query string.

using Soarscore.Domain;

namespace Soarscore.Application.Queries.People;

public readonly record struct FindPeople(string? Email, string? Name) : IQuery<IReadOnlyList<PersonSummary>>;

public sealed class FindPeopleHandler(IPeopleQuery peopleQuery) : IQueryHandler<FindPeople, IReadOnlyList<PersonSummary>>
{
    public async Task<Result<IReadOnlyList<PersonSummary>>> HandleAsync(FindPeople query, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(query.Email))
        {
            var match = await peopleQuery.FindByEmailAsync(query.Email, cancellationToken);
            return Result<IReadOnlyList<PersonSummary>>.Success(match is null ? [] : [match]);
        }

        if (!string.IsNullOrWhiteSpace(query.Name))
        {
            var matches = await peopleQuery.SearchByNameAsync(query.Name, cancellationToken);
            return Result<IReadOnlyList<PersonSummary>>.Success(matches);
        }

        return Result<IReadOnlyList<PersonSummary>>.Failure("findPeople.noCriteria", "Provide an email or a name to search by.");
    }
}
