// Inline projection for the `competitions` read model: a store-agnostic fold, with a per-store
// registration shim below.

using JasperFx.Events;
using JasperFx.Events.Documents;
using JasperFx.Events.Projections;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;

namespace Soarscore.Infrastructure.Competitions;

internal class CompetitionSummaryProjection<TOperations> : IJasperFxProjection<TOperations>
    where TOperations : IDocumentWriteOperations
{
    public async Task ApplyAsync(TOperations operations, IReadOnlyList<IEvent> events, CancellationToken cancellation)
    {
        foreach (var stream in events.GroupBy(e => e.StreamId))
        {
            var current = await LoadCurrentAsync(operations, stream.Key, cancellation);

            foreach (var e in stream.OrderBy(e => e.Version))
            {
                if (e.Data is CompetitionEvent competitionEvent)
                {
                    current = CompetitionProjection.Apply(current, competitionEvent);
                }
            }

            if (current is not null)
            {
                operations.Store(current);
            }
        }
    }

    // Per-store load seam: CompetitionSummary.Id is a CompetitionId, which the shared contract's
    // Guid-only overloads cannot express.
    protected virtual async Task<CompetitionSummary?> LoadCurrentAsync(
        TOperations operations, Guid streamId, CancellationToken cancellation)
        => await operations.LoadAsync<CompetitionSummary>(streamId, cancellation);
}

// Registration marker plus the one per-store override.
internal sealed class MartenCompetitionSummaryProjection
    : CompetitionSummaryProjection<Marten.IDocumentOperations>, Marten.Events.Projections.IProjection
{
    // Marten's LoadAsync<T>(object id) overload, which a CompetitionId binds to.
    protected override async Task<CompetitionSummary?> LoadCurrentAsync(
        Marten.IDocumentOperations operations, Guid streamId, CancellationToken cancellation)
        => await operations.LoadAsync<CompetitionSummary>(new CompetitionId(streamId), cancellation);
}

// The Fisher/SQLite shim, mirroring the Marten one.
internal sealed class FisherCompetitionSummaryProjection
    : CompetitionSummaryProjection<Fisher.IDocumentSession>, Fisher.Projections.IProjection
{
    protected override async Task<CompetitionSummary?> LoadCurrentAsync(
        Fisher.IDocumentSession operations, Guid streamId, CancellationToken cancellation)
        => await operations.LoadAsync<CompetitionSummary, CompetitionId>(new CompetitionId(streamId), cancellation);
}
