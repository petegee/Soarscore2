// kanban/completed/ss_capture-policy-modes.md WI-1. The Inline projection for
// the competitor rows of the `competitions` read model — Application's
// CompetitionCompetitorProjection.Apply is the portable fold, this file is
// the jasperfx-shared-store-contracts.md WI-3 split around it: a
// store-agnostic IJasperFxProjection<TOperations> plus the two per-store
// registration shims at the foot (the only things here that name a store).
// Mirrors People/PersonIdentityProjection.cs, with one difference that
// matters: identity rows are mint-only, while withdrawals UPDATE a row, so
// this shim loads where that one never does.
//
// The per-stream local cache is the whole correctness story for that load.
// Withdrawals routinely land in a later batch than their registration
// (separate appends), so the row must load from the store — but a
// registration and its withdrawal can also share one batch (a test appending
// both before the projection runs Inline sees them together), and a load
// mid-batch cannot be assumed to see this batch's own stores. Every stored
// row is cached, and the cache is consulted before the store, so both orders
// fold identically with one load per affected competitor per batch at most —
// a legitimate trade at field scale (≤20 pilots per competition,
// docs/non-functional-requirements.md's Key constraints).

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

    // The strong-typed-id seam — CompetitionCompetitorRow.Id is a
    // CompetitorId, not a bare Guid. People/PersonSummaryProjection.cs's
    // LoadCurrentAsync writes the finding down once (kanban/completed/
    // jasperfx-shared-store-contracts.md WI-6: the shared contract's
    // Guid-only identity overloads cannot express this); the two shims below
    // override it per store exactly as the four summary projections do. The
    // default passes the competitor's inner Guid to the shared overload and is
    // never taken by a real store — both override — mirroring the summaries'
    // base, which is likewise unreachable behind its own shims.
    protected virtual Task<CompetitionCompetitorRow?> LoadRowAsync(
        TOperations operations, CompetitorId competitorRef, CancellationToken cancellation)
        => operations.LoadAsync<CompetitionCompetitorRow>(competitorRef.Value, cancellation);
}

// Registration marker plus the one per-store override. Marten.Events.Projections.IProjection
// is IJasperFxProjection<Marten.IDocumentOperations> plus IMartenRegistrable, which declares
// no instance members — the base class above satisfies every member of both.
internal sealed class MartenCompetitionCompetitorRowProjection
    : CompetitionCompetitorRowProjection<Marten.IDocumentOperations>, Marten.Events.Projections.IProjection
{
    // Marten's runtime-dispatching LoadAsync<T>(object id) overload, which a
    // CompetitorId binds to because it declares no conversion to Guid. Mirrors
    // People/PersonSummaryProjection.cs's override exactly.
    protected override Task<CompetitionCompetitorRow?> LoadRowAsync(
        Marten.IDocumentOperations operations, CompetitorId competitorRef, CancellationToken cancellation)
        => operations.LoadAsync<CompetitionCompetitorRow>(competitorRef, cancellation);
}

// The Fisher/SQLite shim — kanban/completed/multi-backend-deployment.md WI-3.
// Mirrors the Marten shim above exactly; the full note on why both stores need a
// strong-typed-id load override is on People/PersonSummaryProjection.cs.
internal sealed class FisherCompetitionCompetitorRowProjection
    : CompetitionCompetitorRowProjection<Fisher.IDocumentSession>, Fisher.Projections.IProjection
{
    protected override Task<CompetitionCompetitorRow?> LoadRowAsync(
        Fisher.IDocumentSession operations, CompetitorId competitorRef, CancellationToken cancellation)
        => operations.LoadAsync<CompetitionCompetitorRow, CompetitorId>(competitorRef, cancellation);
}
