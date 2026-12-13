// IClassLibraryQuery over the `class_library` read model, never the event log, using JasperFx's
// store-agnostic document contracts.

using JasperFx.Events.Documents;
using Soarscore.Application.Queries.CompetitionClasses;

namespace Soarscore.Infrastructure.CompetitionClasses;

public sealed class DocumentClassLibraryQuery(IDocumentSessionFactory sessions) : IClassLibraryQuery
{
    public async Task<ClassDefinitionSummary?> FindByHashAsync(string contentHash, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        return await session.Query<ClassDefinitionSummary>().FirstOrDefaultAsync(s => s.ContentHash == contentHash, cancellationToken);
    }

    public async Task<IReadOnlyList<ClassDefinitionSummary>> SearchAsync(string? name, bool activeOnly, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var query = session.Query<ClassDefinitionSummary>();

        if (!string.IsNullOrWhiteSpace(name))
        {
            // Case-insensitive, to match the other name searches on the query ports.
            query = query.Where(s => s.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
        }

        if (activeOnly)
        {
            query = query.Where(s => s.RetiredAt == null);
        }

        return await query.ToListAsync(cancellationToken);
    }
}
