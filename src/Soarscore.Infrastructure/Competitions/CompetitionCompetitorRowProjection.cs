// Competitor rows of `competitions`. Withdrawals update a row, possibly in the same batch as its
// registration, so a per-stream cache is consulted before the store; a mid-batch load may miss writes.

using JasperFx.Events;
using JasperFx.Events.Documents;
using JasperFx.Events.Projections;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;

namespace Soarscore.Infrastructure.Competitions;

internal class CompetitionCompetitorRowProjection<TOperations> : IJasperFxProjection<TOperations>
    where TOperations : IDocumentWriteOperations
{
    public async Task ApplyAsync(TOperations operations, IReadOnlyList<IEvent> events, CancellationToken cancellation)
    {
        var rows = new Dictionary<CompetitorId, CompetitionCompetitorRow?>();
        foreach (var stream in events.GroupBy(e => e.StreamId))
        {
            var competitionRef = new CompetitionId(stream.Key);
            foreach (var e in stream.OrderBy(e => e.Version))
            {
                if (e.Data is not CompetitionEvent competitionEvent)
                {
                    continue;
                }

                var affected = competitionEvent switch
                {
                    CompetitorRegistered r => (CompetitorId?)r.Competitor.Id,
                    CompetitorWithdrawn w => w.CompetitorRef,
                    _ => null,
                };

                if (affected is null)
                {
                    continue;
                }

                if (!rows.TryGetValue(affected.Value, out var current))
                {
                    current = await LoadRowAsync(operations, affected.Value, cancellation);
                }

                var next = CompetitionCompetitorProjection.Apply(current, competitionEvent, competitionRef);
                rows[affected.Value] = next;

                if (next is not null)
                {
                    operations.Store(next);
                }
            }
        }
    }

    // Per-store load seam: CompetitionCompetitorRow.Id is a CompetitorId, which the shared contract's
    // Guid-only overloads cannot express. Both shims override, so this default is never taken.
    protected virtual Task<CompetitionCompetitorRow?> LoadRowAsync(
        TOperations operations, CompetitorId competitorRef, CancellationToken cancellation)
        => operations.LoadAsync<CompetitionCompetitorRow>(competitorRef.Value, cancellation);
}

// Registration marker plus the one per-store override.
internal sealed class MartenCompetitionCompetitorRowProjection
    : CompetitionCompetitorRowProjection<Marten.IDocumentOperations>, Marten.Events.Projections.IProjection
{
    // Marten's LoadAsync<T>(object id) overload, which a CompetitorId binds to.
    protected override Task<CompetitionCompetitorRow?> LoadRowAsync(
        Marten.IDocumentOperations operations, CompetitorId competitorRef, CancellationToken cancellation)
        => operations.LoadAsync<CompetitionCompetitorRow>(competitorRef, cancellation);
}

// The Fisher/SQLite shim, mirroring the Marten one.
internal sealed class FisherCompetitionCompetitorRowProjection
    : CompetitionCompetitorRowProjection<Fisher.IDocumentSession>, Fisher.Projections.IProjection
{
    protected override Task<CompetitionCompetitorRow?> LoadRowAsync(
        Fisher.IDocumentSession operations, CompetitorId competitorRef, CancellationToken cancellation)
        => operations.LoadAsync<CompetitionCompetitorRow, CompetitorId>(competitorRef, cancellation);
}
