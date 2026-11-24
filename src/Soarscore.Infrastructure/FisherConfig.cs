// The Fisher/SQLite composition root. The deliberate mirror of MartenConfig.cs:
// same event-type aliases, same serialization conventions, same unique indexes,
// same Inline projections under the same pinned names. Read the two files side
// by side; where they differ, the difference is Fisher's API and is commented as
// such.
//
// Per LADR-0001 §4.1-3, a composition root is exactly what is NOT shared between
// backends. AddFisher/Fisher.StoreOptions and AddMarten/Marten.StoreOptions are
// different APIs by JasperFx's own design.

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

        // Fisher does not build its schema lazily on first use the way Marten
        // does, so against a fresh database the first append would fail with "no
        // such table: fi_streams". Apply the schema here, once, while the store
        // is built — the composition root runs before the first request, on a
        // local file, with nothing contending for the connection. Marten needs no
        // counterpart.
        store.ApplyAllConfiguredChangesToDatabaseAsync().GetAwaiter().GetResult();

        return store;
    }

    private static void ConfigureEvents(Fisher.StoreOptions opts)
    {
        // No AppendMode here: Fisher has no Rich/Quick distinction — the
        // version-checked Append overload is simply how appending works.

        // The append-time actor rides an event header; Fisher persists headers
        // only when enabled.
        opts.Events.EnableHeaders = true;

        // Fisher takes the alias as a settable EventTypeName on the mapping
        // rather than as an argument to Marten's MapEventType(type, alias).
        foreach (var (type, alias) in SoarscoreEventTypes.All)
        {
            opts.Events.AddEventType(type);
            opts.EventGraph.EventMappingFor(type).EventTypeName = alias;
        }

        // Fisher's serialization API is a mutate-in-place callback over its own
        // JsonSerializerOptions, so the conventions are copied onto Fisher's
        // instance from the single source (SoarscoreEventJson.Options) so the two
        // stores cannot drift. Casing and enum storage are passed as the dedicated
        // parameters.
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
                foreach (var converter in SoarscoreEventJson.Options.Converters)
                {
                    json.Converters.Add(converter);
                }
            });
    }

    private static void ConfigureSchema(Fisher.StoreOptions opts)
    {
        // The sole cross-stream index, and the invariant the Inline-vs-async
        // decision rests on. Same call shape as Marten's.
        opts.Schema.For<PersonSummary>().UniqueIndex(x => x.Email);

        // The identity rows join the people read model; the compound (Provider,
        // Subject) index is the link arbiter. Fisher's overload takes the columns
        // as an expression array (not params, unlike Marten's) — one index over
        // both columns.
        opts.Schema.For<PersonIdentityRowDocument>()
            .UniqueIndex([x => x.Provider, x => x.Subject]);

        // The pilot-group rows join the people read model; the Fisher twin of
        // Marten's (OwnerId, Name) arbiter over the same storage-owned document.
        // The expression-array form builds ONE index over both columns.
        opts.Schema.For<PilotGroupSummaryDocument>()
            .UniqueIndex([x => x.OwnerId, x => x.Name]);
    }

    private static void ConfigureProjections(Fisher.StoreOptions opts)
    {
        // The per-store shims, with their names pinned for the same reason
        // MartenConfig.cs pins them: a projection's registered name is derived
        // from the instance's type, so the shim would otherwise re-register
        // `PersonSummaryProjection` as `FisherPersonSummaryProjection`. That name
        // is the handle RebuildProjectionAsync takes, and it must mean the same
        // thing on both backends.
        opts.Projections.Add(new FisherPersonSummaryProjection(), ProjectionLifecycle.Inline, "PersonSummaryProjection");
        opts.Projections.Add(new FisherPersonIdentityProjection(), ProjectionLifecycle.Inline, "PersonIdentityProjection");
        opts.Projections.Add(new FisherClassDefinitionSummaryProjection(), ProjectionLifecycle.Inline, "ClassDefinitionSummaryProjection");
        opts.Projections.Add(new FisherCompetitionSummaryProjection(), ProjectionLifecycle.Inline, "CompetitionSummaryProjection");
        opts.Projections.Add(new FisherCompetitionCompetitorRowProjection(), ProjectionLifecycle.Inline, "CompetitionCompetitorProjection");
        opts.Projections.Add(new FisherEntryIndexProjection(), ProjectionLifecycle.Inline, "EntryIndexProjection");
        opts.Projections.Add(new FisherPilotGroupSummaryProjection(), ProjectionLifecycle.Inline, "PilotGroupSummaryProjection");
    }
}
