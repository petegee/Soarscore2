// Pilot-group rows of `people`, unique per (OwnerId, Name), stored with plain scalars since Marten cannot
// index inside a strong-typed id and both stores must hold one shape. Shims delete when the fold nulls a row.

using System.Diagnostics.CodeAnalysis;
using JasperFx.Events;
using JasperFx.Events.Documents;
using JasperFx.Events.Projections;
using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;

namespace Soarscore.Infrastructure.People;

/// <summary>Stored <see cref="PilotGroupSummary"/>; public so store-backed tests can drop the documents.</summary>
// CA1002: a List<Guid>, because System.Text.Json cannot deserialize a ReadOnlyCollection<Guid>.
[SuppressMessage("Design", "CA1002:Do not expose generic lists",
    Justification = "Marten-persisted document; List<Guid> is required for round-trip")]
[SuppressMessage("Design", "MA0016:Prefer using collection abstraction instead of implementation",
    Justification = "Marten-persisted document; List<Guid> is required for round-trip")]
public sealed record PilotGroupSummaryDocument(Guid Id, Guid OwnerId, string Name, List<Guid> MemberIds)
{
    /// <summary>The key is the group's stream id as a plain Guid, so no strong-typed-id seam.</summary>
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
                // The fold nulled a loaded row: delete it by the row itself.
                await DeleteAsync(operations, loaded, cancellation);
            }
        }
    }

    // A plain-Guid key works with the shared overload on both stores; virtual only to match the others.
    protected virtual async Task<PilotGroupSummaryDocument?> LoadCurrentAsync(
        TOperations operations, Guid streamId, CancellationToken cancellation)
        => await operations.LoadAsync<PilotGroupSummaryDocument>(streamId, cancellation);

    // The default deletes nothing; both shims override.
    protected virtual Task DeleteAsync(
        TOperations operations, PilotGroupSummaryDocument document, CancellationToken cancellation) =>
        Task.CompletedTask;
}

// Registration marker plus the one per-store override.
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

// The Fisher/SQLite shim.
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
