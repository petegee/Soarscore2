// Shared ReadStreamsAsync body for the full in-memory IEventStore fakes.

using Soarscore.Domain;

namespace Soarscore.Application.Tests.Common;

internal static class EventStoreReads
{
    public static async Task<Result<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>> ReadStreamsAsync(
        IEventStore store, IReadOnlyCollection<Guid> streamIds, CancellationToken cancellationToken)
    {
        if (streamIds.Contains(Guid.Empty))
        {
            return Result<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>.Failure(
                "eventStore.emptyStreamId", "A stream id must not be Guid.Empty.");
        }

        var streams = new Dictionary<Guid, IReadOnlyList<RecordedEvent>>();
        foreach (var id in streamIds.Distinct())
        {
            streams[id] = (await store.ReadStreamAsync(id, 0, cancellationToken)).Value;
        }

        return Result<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>.Success(streams);
    }
}
