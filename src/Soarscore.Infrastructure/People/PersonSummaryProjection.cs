// Inline projection for `people`: a store-agnostic fold plus per-store shims. Inline, never async,
// because email uniqueness is provable only inside the append transaction.

using JasperFx.Events;
using JasperFx.Events.Documents;
using JasperFx.Events.Projections;
using Soarscore.Application.Queries.People;
using Soarscore.Domain.People;

namespace Soarscore.Infrastructure.People;

internal class PersonSummaryProjection<TOperations> : IJasperFxProjection<TOperations>
    where TOperations : IDocumentWriteOperations
{
    public async Task ApplyAsync(TOperations operations, IReadOnlyList<IEvent> events, CancellationToken cancellation)
    {
        foreach (var stream in events.GroupBy(e => e.StreamId))
        {
            var current = await LoadCurrentAsync(operations, stream.Key, cancellation);
            foreach (var e in stream.OrderBy(e => e.Version))
            {
                if (e.Data is PersonEvent personEvent)
                {
                    current = PeopleProjection.Apply(current, personEvent);
                }
            }

            if (current is not null)
            {
                operations.Store(current);
            }
        }
    }

    // Strong-typed-id seam: the shared contract has only Guid and String identity overloads, so loading a
    // document keyed by PersonId throws DocumentIdTypeMismatchException; each store overrides this.
    protected virtual async Task<PersonSummary?> LoadCurrentAsync(
        TOperations operations, Guid streamId, CancellationToken cancellation)
        => await operations.LoadAsync<PersonSummary>(streamId, cancellation);
}

// Registration marker plus the one per-store override.
internal sealed class MartenPersonSummaryProjection
    : PersonSummaryProjection<Marten.IDocumentOperations>, Marten.Events.Projections.IProjection
{
    // Marten's LoadAsync<T>(object id) overload, which a PersonId binds to as it declares no Guid conversion.
    protected override async Task<PersonSummary?> LoadCurrentAsync(
        Marten.IDocumentOperations operations, Guid streamId, CancellationToken cancellation)
        => await operations.LoadAsync<PersonSummary>(new PersonId(streamId), cancellation);
}

// The Fisher/SQLite shim: the same limit of the shared contract, escaped by Fisher's LoadAsync<T, TId>.
internal sealed class FisherPersonSummaryProjection
    : PersonSummaryProjection<Fisher.IDocumentSession>, Fisher.Projections.IProjection
{
    protected override async Task<PersonSummary?> LoadCurrentAsync(
        Fisher.IDocumentSession operations, Guid streamId, CancellationToken cancellation)
        => await operations.LoadAsync<PersonSummary, PersonId>(new PersonId(streamId), cancellation);
}
