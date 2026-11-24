using Soarscore.Application.Common.Entries;
using Soarscore.Application.Queries.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Entries;

namespace Soarscore.Application.Queries.Scoring;

public sealed partial class GetTaskRoundRecordingHandler
{
    // Fold each matched entry stream, keyed by EntryId — the recording view is
    // computed over already-loaded state.
    private async Task<Result<Dictionary<EntryId, Entry>>> LoadEntriesAsync(
        IReadOnlyList<EntrySummary> summaries, CancellationToken cancellationToken)
    {
        var entries = new Dictionary<EntryId, Entry>(summaries.Count);
        foreach (var summaryId in summaries.Select(summary => summary.Id))
        {
            var loadedEntry = await EntryLoader.LoadAsync(eventStore, summaryId, cancellationToken);
            if (loadedEntry.IsFailure)
            {
                return Result<Dictionary<EntryId, Entry>>.Failure(
                    loadedEntry.Code!, loadedEntry.Message!, loadedEntry.Defects);
            }

            entries[summaryId] = loadedEntry.Value.Entry;
        }

        return Result<Dictionary<EntryId, Entry>>.Success(entries);
    }
}
