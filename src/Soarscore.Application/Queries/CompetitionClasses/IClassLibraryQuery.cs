// Query port for the `class_library` read model, only for cross-stream search; a lookup
// needing the full definition folds the stream.

namespace Soarscore.Application.Queries.CompetitionClasses;

public interface IClassLibraryQuery
{
    Task<ClassDefinitionSummary?> FindByHashAsync(string contentHash, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ClassDefinitionSummary>> SearchAsync(string? name, bool activeOnly, CancellationToken cancellationToken = default);
}
