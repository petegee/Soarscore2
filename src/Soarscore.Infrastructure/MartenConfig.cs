using JasperFx.Events;
using JasperFx.Events.Projections;
using Marten;
using Soarscore.Application;
using Soarscore.Application.Queries.People;
using Soarscore.Infrastructure.CompetitionClasses;
using Soarscore.Infrastructure.Competitions;
using Soarscore.Infrastructure.Entries;
using Soarscore.Infrastructure.People;
using Weasel.Core;

namespace Soarscore.Infrastructure;

public static class MartenConfig
{
    public static DocumentStore ConfigureDocumentStore(string connectionString)
    {
        var store = DocumentStore.For(opts =>
        {
            opts.Connection(connectionString);
            ConfigureEvents(opts);
            ConfigureSchema(opts);
            ConfigureProjections(opts);
        });
        return store;
    }

    private static void ConfigureEvents(StoreOptions opts)
    {
        // Rich mode is required for the version-checked Append overload; Quick
        // (the Marten 9 default) does not support it.
        opts.Events.AppendMode = EventAppendMode.Rich;

        // The append-time actor rides an event header; the pinned Marten 9.24.0
        // does not persist headers by default, so this enables the headers column.
        opts.Events.MetadataConfig.HeadersEnabled = true;

        // The alias table is the on-disk event-type names, shared by every store.
        foreach (var (type, alias) in SoarscoreEventTypes.All)
        {
            opts.Events.MapEventType(type, alias);
        }

        // Casing and enum storage are passed explicitly: Marten rebuilds its own
        // options from these two parameters and discards the naming policy already
        // on SoarscoreEventJson.Options if they are omitted.
        opts.UseSystemTextJsonForSerialization(
            SoarscoreEventJson.Options,
            enumStorage: EnumStorage.AsString,
            casing: Casing.CamelCase);
    }

    private static void ConfigureSchema(StoreOptions opts)
    {
        // The sole cross-stream index, and the invariant the Inline-vs-async
        // decision rests on.
        opts.Schema.For<PersonSummary>().UniqueIndex(x => x.Email);

        // The identity rows join the people read model; the compound (Provider,
        // Subject) index is the link arbiter — a second person claiming an
        // already-linked identity fails inside the append transaction, and
        // LinkSignIn's bounded retry resolves on it.
        opts.Schema.For<PersonIdentityRowDocument>().UniqueIndex(x => x.Provider, x => x.Subject);

        // The pilot-group rows join the people read model; the compound (Owner,
        // Name) index is the owner-scoped name-uniqueness arbiter. Names match
        // exactly (ordinal, case-sensitive).
        opts.Schema.For<PilotGroupSummaryDocument>().UniqueIndex(x => x.OwnerId, x => x.Name);
    }

    private static void ConfigureProjections(StoreOptions opts)
    {
        // Each per-store shim is registered under a name pinned as a property of
        // the read model, not of whichever store-specific shim wires it: Marten
        // derives the name from the instance's type, so an unpinned shim would
        // re-register it under its own type name and drift the rebuild handle.
        opts.Projections.Add(new MartenPersonSummaryProjection(), ProjectionLifecycle.Inline, "PersonSummaryProjection");
        opts.Projections.Add(new MartenPersonIdentityProjection(), ProjectionLifecycle.Inline, "PersonIdentityProjection");
        opts.Projections.Add(new MartenClassDefinitionSummaryProjection(), ProjectionLifecycle.Inline, "ClassDefinitionSummaryProjection");
        opts.Projections.Add(new MartenCompetitionSummaryProjection(), ProjectionLifecycle.Inline, "CompetitionSummaryProjection");
        opts.Projections.Add(new MartenCompetitionCompetitorRowProjection(), ProjectionLifecycle.Inline, "CompetitionCompetitorProjection");
        opts.Projections.Add(new MartenEntryIndexProjection(), ProjectionLifecycle.Inline, "EntryIndexProjection");
        opts.Projections.Add(new MartenPilotGroupSummaryProjection(), ProjectionLifecycle.Inline, "PilotGroupSummaryProjection");
    }
}
