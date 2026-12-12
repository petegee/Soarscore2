// Identity rows of `people`, for per-request resolution and the unique (Provider, Subject) link
// arbiter. Nothing is loaded: IdentityLinked mints the row from the event and stream id alone.

using JasperFx.Events;
using JasperFx.Events.Documents;
using JasperFx.Events.Projections;
using Soarscore.Application.Queries.People;
using Soarscore.Domain.People;

namespace Soarscore.Infrastructure.People;

/// <summary>
/// Stored row, keyed (PersonId, Provider, Subject), person first: keyed by identity alone, a second
/// claim would upsert and steal the link. Parts are escaped since subjects may contain '|'.
/// </summary>
internal sealed record PersonIdentityRowDocument(string Id, string Provider, string Subject, PersonId PersonId)
{
    public static PersonIdentityRowDocument From(PersonIdentityRow row) =>
        new(Key(row.PersonId, row.Provider, row.Subject), row.Provider, row.Subject, row.PersonId);

    private static string Key(PersonId personId, string provider, string subject) =>
        $"{personId.Value:N}|{Uri.EscapeDataString(provider)}|{Uri.EscapeDataString(subject)}";
}

internal class PersonIdentityProjection<TOperations> : IJasperFxProjection<TOperations>
    where TOperations : IDocumentWriteOperations
{
    public Task ApplyAsync(TOperations operations, IReadOnlyList<IEvent> events, CancellationToken cancellation)
    {
        // Change events are not fed to the fold: they add nothing, and a person with no identity row would
        // trip its Require. Rows are independent documents, so no per-stream grouping is needed.
        foreach (var e in events)
        {
            if (e.Data is not IdentityLinked linked)
            {
                continue;
            }

            // IdentityLinked creates unconditionally, so `current` is null here.
            var row = PersonIdentityProjection.Apply(null, linked, new PersonId(e.StreamId))!;

            operations.Store(PersonIdentityRowDocument.From(row));
        }

        return Task.CompletedTask;
    }
}

// Registration marker only; there is no load override.
internal sealed class MartenPersonIdentityProjection
    : PersonIdentityProjection<Marten.IDocumentOperations>, Marten.Events.Projections.IProjection;

// The Fisher/SQLite shim: registration marker only.
internal sealed class FisherPersonIdentityProjection
    : PersonIdentityProjection<Fisher.IDocumentSession>, Fisher.Projections.IProjection;
