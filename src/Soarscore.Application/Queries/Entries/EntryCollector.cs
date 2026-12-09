// Assembles every Entry in a competition for the scoring queries: the
// entry_index read model says which Entry streams exist, one batched read
// fetches them all, and each is folded as EntryLoader folds a single entry.
//
// Scores are never projected, so every stream is read fresh on each call.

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
