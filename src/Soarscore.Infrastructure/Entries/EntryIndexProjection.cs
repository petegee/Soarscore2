// Inline projection for the `entry_index` read model: a store-agnostic fold, with a per-store
// registration shim below.

using JasperFx.Events;
using JasperFx.Events.Documents;
using JasperFx.Events.Projections;
using Soarscore.Application.Queries.Entries;
using Soarscore.Domain.Entries;

namespace Soarscore.Infrastructure.Entries;

internal class EntryIndexProjection<TOperations> : IJasperFxProjection<TOperations>
    where TOperations : IDocumentWriteOperations
{
    public async Task ApplyAsync(TOperations operations, IReadOnlyList<IEvent> events, CancellationToken cancellation)
    {
        foreach (var stream in events.GroupBy(e => e.StreamId))
        {
            var current = await LoadCurrentAsync(operations, stream.Key, cancellation);

            foreach (var e in stream.OrderBy(e => e.Version))
            {
                if (e.Data is EntryEvent entryEvent)
                {
                    current = EntryProjection.Apply(current, entryEvent);
                }
            }

            if (current is not null)
            {
                operations.Store(current);
            }
        }
    }

    // Per-store load seam: EntrySummary.Id is an EntryId, which the shared contract's Guid-only
    // overloads cannot express.
    protected virtual async Task<EntrySummary?> LoadCurrentAsync(
        TOperations operations, Guid streamId, CancellationToken cancellation)
        => await operations.LoadAsync<EntrySummary>(streamId, cancellation);
}

// Registration marker plus the one per-store override.
internal sealed class MartenEntryIndexProjection
    : EntryIndexProjection<Marten.IDocumentOperations>, Marten.Events.Projections.IProjection
{
    // Marten's LoadAsync<T>(object id) overload, which an EntryId binds to.
    protected override async Task<EntrySummary?> LoadCurrentAsync(
        Marten.IDocumentOperations operations, Guid streamId, CancellationToken cancellation)
        => await operations.LoadAsync<EntrySummary>(new EntryId(streamId), cancellation);
}

// The Fisher/SQLite shim, mirroring the Marten one.
internal sealed class FisherEntryIndexProjection
    : EntryIndexProjection<Fisher.IDocumentSession>, Fisher.Projections.IProjection
{
    protected override async Task<EntrySummary?> LoadCurrentAsync(
        Fisher.IDocumentSession operations, Guid streamId, CancellationToken cancellation)
        => await operations.LoadAsync<EntrySummary, EntryId>(new EntryId(streamId), cancellation);
}
