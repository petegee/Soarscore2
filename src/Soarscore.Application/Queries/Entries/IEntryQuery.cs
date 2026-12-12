// Query port for `entry_index`. Lookup by id folds the stream; but entryRef alone is a
// complete key here, so competitionRef is then ignored (the policy does not know it yet).

using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;

namespace Soarscore.Application.Queries.Entries;

public interface IEntryQuery
{
    Task<IReadOnlyList<EntrySummary>> FindAsync(
        CompetitionId competitionRef,
        int? phaseOrdinal,
        int? roundOrdinal,
        int? taskRoundOrdinal,
        GroupId? groupRef,
        CompetitorId? competitorRef,
        EntryId? entryRef = null,
        CancellationToken cancellationToken = default);
}
