// Cross-stream lookup through `entry_index`. CompetitionRef is required, as listing every
// Entry in the system serves no caller.

using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Queries.Entries;

public readonly record struct FindEntries(
    CompetitionId CompetitionRef,
    int? PhaseOrdinal,
    int? RoundOrdinal,
    int? TaskRoundOrdinal,
    GroupId? GroupRef,
    CompetitorId? CompetitorRef) : IQuery<IReadOnlyList<EntrySummary>>;

public sealed class FindEntriesHandler(IEntryQuery entryQuery) : IQueryHandler<FindEntries, IReadOnlyList<EntrySummary>>
{
    public async Task<Result<IReadOnlyList<EntrySummary>>> HandleAsync(FindEntries query, CancellationToken cancellationToken)
    {
        var matches = await entryQuery.FindAsync(
            query.CompetitionRef,
            query.PhaseOrdinal,
            query.RoundOrdinal,
            query.TaskRoundOrdinal,
            query.GroupRef,
            query.CompetitorRef, cancellationToken: cancellationToken);

        return Result<IReadOnlyList<EntrySummary>>.Success(matches);
    }
}
