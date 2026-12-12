// Lookup by id folds the stream, never the read model, and returns the plain ClassDefinition.

using Soarscore.Domain;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Application.Queries.CompetitionClasses;

public readonly record struct GetClassDefinition(string ContentHash) : IQuery<ClassDefinition>;

public sealed class GetClassDefinitionHandler(IEventStore eventStore) : IQueryHandler<GetClassDefinition, ClassDefinition>
{
    public async Task<Result<ClassDefinition>> HandleAsync(GetClassDefinition query, CancellationToken cancellationToken)
    {
        var loaded = await ClassDefinitionLoader.LoadAsync(eventStore, query.ContentHash, cancellationToken);
        return loaded.IsFailure
            ? Result<ClassDefinition>.Failure(loaded.Code!, loaded.Message!, loaded.Defects)
            : Result<ClassDefinition>.Success(loaded.Value.Definition);
    }
}
