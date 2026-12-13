// A cross-stream search of the `class_library` read model; lookup by id folds the stream.

using Soarscore.Domain;

namespace Soarscore.Application.Queries.CompetitionClasses;

// ActiveOnly needs a default: [AsParameters] returns 400 for a non-nullable bool omitted
// from the query string.
public readonly record struct FindClassDefinitions(string? Name, bool ActiveOnly = false) : IQuery<IReadOnlyList<ClassDefinitionSummary>>;

public sealed class FindClassDefinitionsHandler(IClassLibraryQuery classLibraryQuery)
    : IQueryHandler<FindClassDefinitions, IReadOnlyList<ClassDefinitionSummary>>
{
    public async Task<Result<IReadOnlyList<ClassDefinitionSummary>>> HandleAsync(FindClassDefinitions query, CancellationToken cancellationToken)
    {
        var matches = await classLibraryQuery.SearchAsync(query.Name, query.ActiveOnly, cancellationToken);
        return Result<IReadOnlyList<ClassDefinitionSummary>>.Success(matches);
    }
}
