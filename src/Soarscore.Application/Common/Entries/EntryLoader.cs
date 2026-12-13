// Read and fold an Entry, returning the version for the next Exact append.

using Soarscore.Domain;
using Soarscore.Domain.Entries;

namespace Soarscore.Application.Common.Entries;

internal static class EntryLoader
{
    public static async Task<Result<(Entry Entry, long Version)>> LoadAsync(
        IEventStore eventStore, EntryId id, CancellationToken cancellationToken)
    {
        var read = await eventStore.ReadStreamAsync(id.Value, 0, cancellationToken);
        if (read.IsFailure)
        {
            return Result<(Entry, long)>.Failure(read.Code!, read.Message!, read.Defects);
        }

        return Fold(id, read.Value);
    }

    public static Result<(Entry Entry, long Version)> Fold(EntryId id, IReadOnlyList<RecordedEvent> recorded)
    {
        var events = recorded.Select(r => r.Event).ToList();
        if (events.Count == 0)
        {
            return Result<(Entry, long)>.Failure("entry.notFound", $"No entry found with id {id}.");
        }

        var entry = events.Aggregate((Entry?)null, (current, e) => Entry.Apply(current, (EntryEvent)e))!;
        return Result<(Entry, long)>.Success((entry, events.Count));
    }
}
