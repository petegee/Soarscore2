// Inline projection for `class_library`, so a publish is readable at once. The fold is store-agnostic;
// each store has a registration shim below.

using JasperFx.Events;
using JasperFx.Events.Documents;
using JasperFx.Events.Projections;
using Soarscore.Application.Queries.CompetitionClasses;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Infrastructure.CompetitionClasses;

internal class ClassDefinitionSummaryProjection<TOperations> : IJasperFxProjection<TOperations>
    where TOperations : IDocumentWriteOperations
{
    public async Task ApplyAsync(TOperations operations, IReadOnlyList<IEvent> events, CancellationToken cancellation)
    {
        foreach (var stream in events.GroupBy(e => e.StreamId))
        {
            // ClassDefinitionSummary.Id is a bare Guid (the raw StreamId), so the shared LoadAsync overload
            // works with no per-store load seam.
            var current = await operations.LoadAsync<ClassDefinitionSummary>(stream.Key, cancellation);

            foreach (var e in stream.OrderBy(e => e.Version))
            {
                if (e.Data is ClassDefinitionEvent classDefinitionEvent)
                {
                    current = ClassDefinitionProjection.Apply(current, classDefinitionEvent);
                }
            }

            if (current is not null)
            {
                operations.Store(current);
            }
        }
    }
}

// Registration marker only: the base already satisfies Marten's IProjection.
internal sealed class MartenClassDefinitionSummaryProjection
    : ClassDefinitionSummaryProjection<Marten.IDocumentOperations>, Marten.Events.Projections.IProjection;

// Fisher/SQLite registration marker only; the bare Guid id needs nothing more.
internal sealed class FisherClassDefinitionSummaryProjection
    : ClassDefinitionSummaryProjection<Fisher.IDocumentSession>, Fisher.Projections.IProjection;
