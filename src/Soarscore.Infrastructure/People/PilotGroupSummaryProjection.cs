// The Inline projection for the pilot-group rows of the `people` read model —
// kanban/completed/pilot-groups.md WI-6, wrapping Application's
// PilotGroupProjection.Apply fold (WI-4). The rows join the `people` read
// model (Gate G0′ Option A, the PersonIdentityRow LADR-0004 §D2
// precedent), not a fifth read model; the (OwnerId, Name) compound unique
// index each composition root declares on the row document (MartenConfig.cs /
// FisherConfig.cs, the (Provider, Subject) precedent, LADR-0001 §2) is the
// owner-scoped name-uniqueness arbiter. A second group claiming an
// already-taken (owner, name) fails INSIDE the append transaction, and the
// per-store event-store adapters translate that into
// eventStore.uniqueConstraintViolation — a lost name race is a 409 the client
// resolves by renaming, never retried (unlike D5's link race, there is no
// deterministic re-resolution).
//
// kanban/completed/jasperfx-shared-store-contracts.md WI-3's split applies as
// for the other projections: the fold below is store-agnostic ballast against
// IJasperFxProjection<TOperations> / IDocumentWriteOperations, and the two
// per-store shims at the foot of this file (Marten* / Fisher*) are the only
// things here that name a store — registration markers plus the one seam
// (the explicit delete).
//
// === Why a storage-owned document with plain-scalar members ==============
//
// Application's PilotGroupSummary carries a PersonId Owner — a strong-typed
// id stored as nested {"value":"…"} JSON. Indexing that member directly does
// not survive Marten: UniqueIndex(x => x.Owner) maps the arm to a uuid column
// but feeds it the whole Owner JSON (22P02, proven by the WI-6 suite), and
// the nested-scalar form UniqueIndex(x => x.Owner.Value) fails identically —
// Marten resolves the arm's type from the inner member but extracts the outer
// member's value. That is the strong-typed-id finding (DocumentPeopleQuery's
// header, the in-memory filters) on the index path. Fisher duplicates the
// member as deterministic JSON text, where the whole value IS the comparable,
// so the direct form works there — but the stored shape must be one thing on
// both backends (LADR-0001 §5 migration replays one store's documents into
// the other), so both stores keep the scalar-owned document below and declare
// the same (OwnerId, Name) compound index over plain scalars. The
// PersonIdentityRowDocument precedent exactly (storage derives its own key;
// the fold's output shape stays clean).
//
// === Why this shim deletes where the four summary shims never do =========
//
// WI-4's fold returns null for PilotGroupDeleted — the fold-level "row absent"
// signal — and both stores' shims today only Store when the fold is non-null
// and never Delete, so a null fold would leave the row in place (verified
// against PersonSummaryProjection.cs and CompetitionSummaryProjection.cs,
// neither of which deletes). Each per-store shim below therefore translates
// null-after-fold-with-a-row-loaded into a document delete by the loaded row
// itself (not a skipped Store, and not a delete by scalar id). A batch whose
// fold is null with no row loaded deletes nothing.

using System.Diagnostics.CodeAnalysis;
using JasperFx.Events;
using JasperFx.Events.Documents;
using JasperFx.Events.Projections;
using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;

namespace Soarscore.Infrastructure.People;

/// <summary>
/// The stored form of one <see cref="PilotGroupSummary"/>. Application's row
/// is the fold's output shape and deliberately carries strong-typed ids — the
/// key and the indexed columns are this projection's storage decision,
/// derived here so the two stores see one consistent shape for the row (the
/// header note above: indexing the nested Owner JSON does not survive
/// Marten). Public so the WI-6 store-backed tests can name it in
/// DropDocumentsAsync (an operator's action, IStoreFixture's contract).
/// </summary>
// CA1002: the member collection stays a List<Guid> — System.Text.Json (Marten's
// serializer) cannot deserialize a ReadOnlyCollection<Guid> (no parameterless or
// singular parameterized constructor; verified by round-trip repro), so the
// persisted document shape requires the List.
[SuppressMessage("Design", "CA1002:Do not expose generic lists",
    Justification = "Marten-persisted document; List<Guid> is required for round-trip")]
[SuppressMessage("Design", "MA0016:Prefer using collection abstraction instead of implementation",
    Justification = "Marten-persisted document; List<Guid> is required for round-trip")]
public sealed record PilotGroupSummaryDocument(Guid Id, Guid OwnerId, string Name, List<Guid> MemberIds)
{
    /// <summary>The key is the group's stream id, plain Guid — the same
    /// stream-id-as-id derivation every summary projection's LoadCurrentAsync
    /// uses, without the strong-typed-id seam (a Guid key needs none: the
    /// shared contract's Guid identity overload addresses it directly).</summary>
    public static PilotGroupSummaryDocument From(PilotGroupSummary row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return new(row.Id.Value, row.Owner.Value, row.Name, [.. row.Members.Select(m => m.Value)]);
    }

    public PilotGroupSummary ToSummary() =>
        new(new PilotGroupId(Id), new PersonId(OwnerId), Name, [.. MemberIds.Select(g => new PersonId(g))]);
}

internal class PilotGroupSummaryProjection<TOperations> : IJasperFxProjection<TOperations>
    where TOperations : IDocumentWriteOperations
{
    public async Task ApplyAsync(TOperations operations, IReadOnlyList<IEvent> events, CancellationToken cancellation)
    {
        foreach (var stream in events.GroupBy(e => e.StreamId))
        {
            var loaded = await LoadCurrentAsync(operations, stream.Key, cancellation);
            var current = loaded?.ToSummary();
            foreach (var e in stream.OrderBy(e => e.Version))
            {
                if (e.Data is PilotGroupEvent groupEvent)
                {
                    current = PilotGroupProjection.Apply(current, groupEvent);
                }
            }

            if (current is not null)
            {
                operations.Store(PilotGroupSummaryDocument.From(current));
            }
            else if (loaded is not null)
            {
                // Null-after-fold with a row present: the explicit delete, by
                // the loaded row itself — neither shim needs a scalar-id
                // overload, and a missing row is never passed, so there is
                // nothing to no-op on.
                await DeleteAsync(operations, loaded, cancellation);
            }
        }
    }

    // Plain-Guid key: the shared contract's Guid identity overload addresses
    // the document directly on both backends — no strong-typed-id seam (the
    // header note: storage owns this key exactly so the seam is unnecessary).
    // Virtual so the shims below stay registration-shaped like every other
    // projection's; the default is the whole implementation.
    protected virtual async Task<PilotGroupSummaryDocument?> LoadCurrentAsync(
        TOperations operations, Guid streamId, CancellationToken cancellation)
        => await operations.LoadAsync<PilotGroupSummaryDocument>(streamId, cancellation);

    // The explicit-delete seam — the default (no store behind it) deletes
    // nothing; both shims override. Per-store by necessity, one arm per shim,
    // the fold itself staying store-agnostic.
    protected virtual Task DeleteAsync(
        TOperations operations, PilotGroupSummaryDocument document, CancellationToken cancellation) =>
        Task.CompletedTask;
}

// Registration marker plus the one per-store override. Marten.Events.Projections.IProjection
// is IJasperFxProjection<Marten.IDocumentOperations> plus IMartenRegistrable, which declares
// no instance members — the base class above satisfies every member of both.
internal sealed class MartenPilotGroupSummaryProjection
    : PilotGroupSummaryProjection<Marten.IDocumentOperations>, Marten.Events.Projections.IProjection
{
    // Delete by document, so the row's own key mapping is used. Mirrors the
    // load above: the key is a plain Guid either way.
    protected override Task DeleteAsync(
        Marten.IDocumentOperations operations, PilotGroupSummaryDocument document, CancellationToken cancellation)
    {
        operations.Delete(document);
        return Task.CompletedTask;
    }
}

// The Fisher/SQLite shim — kanban/completed/multi-backend-deployment.md WI-3.
// Fisher.Projections.IProjection is IJasperFxProjection<Fisher.IDocumentSession>
// and declares no members of its own, so the fold above satisfies it whole.
internal sealed class FisherPilotGroupSummaryProjection
    : PilotGroupSummaryProjection<Fisher.IDocumentSession>, Fisher.Projections.IProjection
{
    protected override Task DeleteAsync(
        Fisher.IDocumentSession operations, PilotGroupSummaryDocument document, CancellationToken cancellation)
    {
        operations.Delete(document);
        return Task.CompletedTask;
    }
}
