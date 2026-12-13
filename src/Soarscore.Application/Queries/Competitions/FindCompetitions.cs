// Cross-stream listing from the `competitions` read model; both filters are optional.

using Soarscore.Domain;

namespace Soarscore.Application.Queries.Competitions;

public readonly record struct FindCompetitions(DateOnly? OnOrAfter, string? ClassContentHash) : IQuery<IReadOnlyList<CompetitionSummary>>;

public sealed class FindCompetitionsHandler(ICompetitionsQuery competitionsQuery)
    : IQueryHandler<FindCompetitions, IReadOnlyList<CompetitionSummary>>
{
    public async Task<Result<IReadOnlyList<CompetitionSummary>>> HandleAsync(FindCompetitions query, CancellationToken cancellationToken)
    {
        var matches = await competitionsQuery.SearchAsync(query.OnOrAfter, query.ClassContentHash, cancellationToken);
        return Result<IReadOnlyList<CompetitionSummary>>.Success(matches);
    }
}
