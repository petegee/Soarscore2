// Every Entry of a competition for scoring: entry_index lists the streams, one batched read
// fetches them. Scores are never projected, so each call reads fresh.

using Soarscore.Application.Common.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;

namespace Soarscore.Application.Queries.Entries;

internal static class EntryCollector
{
    public static async Task<Result<IReadOnlyDictionary<EntryId, Entry>>> CollectAsync(
        IEventStore eventStore,
        IEntryQuery entryQuery,
        CompetitionId competitionRef,
        CancellationToken cancellationToken)
    {
        var summaries = await entryQuery.FindAsync(
            competitionRef,
            phaseOrdinal: null,
            roundOrdinal: null,
            taskRoundOrdinal: null,
            groupRef: null,
            competitorRef: null, cancellationToken: cancellationToken);

        var read = await eventStore.ReadStreamsAsync(
            [.. summaries.Select(summary => summary.Id.Value)], cancellationToken);
        if (read.IsFailure)
        {
            return Result<IReadOnlyDictionary<EntryId, Entry>>.Failure(read.Code!, read.Message!, read.Defects);
        }

        var entries = new Dictionary<EntryId, Entry>(summaries.Count);

        foreach (var summaryId in summaries.Select(summary => summary.Id))
        {
            var loaded = EntryLoader.Fold(summaryId, read.Value[summaryId.Value]);
            if (loaded.IsFailure)
            {
                return Result<IReadOnlyDictionary<EntryId, Entry>>.Failure(
                    loaded.Code!, loaded.Message!, loaded.Defects);
            }

            entries[summaryId] = loaded.Value.Entry;
        }

        return Result<IReadOnlyDictionary<EntryId, Entry>>.Success(entries);
    }
}
