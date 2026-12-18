// The Fisher/SQLite composition root, mirroring MartenConfig: same aliases, serialization, unique
// indexes and Inline projection names. Composition roots are not shared between backends.

using JasperFx.Events.Projections;
using Soarscore.Application;
using Soarscore.Application.Queries.People;
using Soarscore.Infrastructure.CompetitionClasses;
using Soarscore.Infrastructure.Competitions;
using Soarscore.Infrastructure.Entries;
using Soarscore.Infrastructure.People;
using Weasel.Core;

namespace Soarscore.Infrastructure;

public static class FisherConfig
{
    public static Fisher.DocumentStore ConfigureDocumentStore(string connectionString)
    {
        var store = Fisher.DocumentStore.For(opts =>
        {
            opts.Connection(connectionString);
            ConfigureEvents(opts);
            ConfigureSchema(opts);
            ConfigureProjections(opts);
        });

        // Fisher does not build its schema lazily, so apply it here, before the first request, or the
        // first append fails with "no such table". Start-up has no request to cancel.
        store.ApplyAllConfiguredChangesToDatabaseAsync(CancellationToken.None).GetAwaiter().GetResult();

        return store;
    }

    private static void ConfigureEvents(Fisher.StoreOptions opts)
    {
        // The append-time actor rides an event header; Fisher persists headers only when enabled.
        opts.Events.EnableHeaders = true;

        // Fisher takes the alias as a settable EventTypeName on the mapping
        // rather than as an argument to Marten's MapEventType(type, alias).
        foreach (var (type, alias) in SoarscoreEventTypes.All)
        {
            opts.Events.AddEventType(type);
            opts.EventGraph.EventMappingFor(type).EventTypeName = alias;
        }

        // Fisher mutates its own JsonSerializerOptions, so copy the conventions from
        // SoarscoreEventJson.Options to keep the two stores from drifting.
        opts.ConfigureSerialization(
            EnumStorage.AsString,
            Casing.CamelCase,
            CollectionStorage.Default,
            NonPublicMembersStorage.Default,
            json =>
            {
                json.PropertyNamingPolicy = SoarscoreEventJson.Options.PropertyNamingPolicy;
                json.DefaultIgnoreCondition = SoarscoreEventJson.Options.DefaultIgnoreCondition;
                json.AllowOutOfOrderMetadataProperties = SoarscoreEventJson.Options.AllowOutOfOrderMetadataProperties;
                // First, so they win over the string-enum converter EnumStorage.AsString registers.
                foreach (var (converter, position) in SoarscoreEventJson.Options.Converters.Select((c, i) => (c, i)))
                {
                    json.Converters.Insert(position, converter);
                }
            });
    }

    private static void ConfigureSchema(Fisher.StoreOptions opts)
    {
        // The sole cross-stream index, and the invariant the Inline-vs-async
        // decision rests on. Same call shape as Marten's.
        opts.Schema.For<PersonSummary>().UniqueIndex(x => x.Email);

        // Unique (Provider, Subject) index arbitrates links; the expression array makes one index
        // over both columns.
        opts.Schema.For<PersonIdentityRowDocument>()
            .UniqueIndex([x => x.Provider, x => x.Subject]);

        // Pilot-group rows join the people read model, with a unique (OwnerId, Name) index.
        opts.Schema.For<PilotGroupSummaryDocument>()
            .UniqueIndex([x => x.OwnerId, x => x.Name]);
    }

    private static void ConfigureProjections(Fisher.StoreOptions opts)
    {
        // Names are pinned: a projection's name derives from its type, and RebuildProjectionAsync
        // takes it, so it must be the same on both backends.
        opts.Projections.Add(new FisherPersonSummaryProjection(), ProjectionLifecycle.Inline, "PersonSummaryProjection");
        opts.Projections.Add(new FisherPersonIdentityProjection(), ProjectionLifecycle.Inline, "PersonIdentityProjection");
        opts.Projections.Add(new FisherClassDefinitionSummaryProjection(), ProjectionLifecycle.Inline, "ClassDefinitionSummaryProjection");
        opts.Projections.Add(new FisherCompetitionSummaryProjection(), ProjectionLifecycle.Inline, "CompetitionSummaryProjection");
        opts.Projections.Add(new FisherCompetitionCompetitorRowProjection(), ProjectionLifecycle.Inline, "CompetitionCompetitorProjection");
        opts.Projections.Add(new FisherEntryIndexProjection(), ProjectionLifecycle.Inline, "EntryIndexProjection");
        opts.Projections.Add(new FisherPilotGroupSummaryProjection(), ProjectionLifecycle.Inline, "PilotGroupSummaryProjection");
    }
}
