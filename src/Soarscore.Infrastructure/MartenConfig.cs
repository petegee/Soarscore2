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
        var store = Marten.DocumentStore.For(opts =>
        {
            opts.Connection(connectionString);

            // LADR-0001 §4.4/§4.8, MartenEventStore.cs: Rich mode is required for the
            // version-checked Append overload; Quick (the Marten 9 default) does not
            // support it.
            opts.Events.AppendMode = EventAppendMode.Rich;

            // kanban/completed/event-actor-attribution.md WI-3, LADR-0001 §9.
            // The append-time actor rides an event header; on the pinned Marten
            // 9.24.0 that header is NOT persisted by default —
            // EventMetadataCollection.Headers is constructed Enabled = false and
            // the `headers` column is only added when enabled, so SetHeader is
            // silently dropped on Postgres without this. The divergence from
            // Fisher (which needs its own EnableHeaders toggle) was discovered by
            // building, per LADR-0001 §8's "prove the seam on both stores"
            // discipline — not read from package documentation.
            opts.Events.MetadataConfig.HeadersEnabled = true;

            // The alias table lives in SoarscoreEventTypes.cs — one list, read by
            // every store's composition root, because these aliases are the on-disk
            // event-type names and LADR-0001 §5's store-to-store migration is a
            // replay that reads one store's and writes the other's. What stays here
            // is Marten's own registration call.
            foreach (var (type, alias) in SoarscoreEventTypes.All)
            {
                opts.Events.MapEventType(type, alias);
            }

            // Casing and enum storage must be passed explicitly here even though
            // SoarscoreEventJson.Options already sets them: Marten's overload rebuilds
            // its own options from these two parameters and silently discards the
            // PropertyNamingPolicy already on the options instance if they're omitted
            // (verified empirically — the default resets every event payload to
            // PascalCase).
            opts.UseSystemTextJsonForSerialization(
                SoarscoreEventJson.Options,
                enumStorage: EnumStorage.AsString,
                casing: Casing.CamelCase);

            // LADR-0001 §2/§3: the sole cross-stream index this thread builds, and the
            // one invariant the whole Inline-vs-async decision rests on.
            opts.Schema.For<PersonSummary>().UniqueIndex(x => x.Email);

            // authentication-and-authorisation.md WI-8 — the identity rows join the
            // people read model (LADR-0004 §D2: not a fifth read model). The
            // compound computed unique index on (Provider, Subject) is the D5 link
            // arbiter, mirroring the PersonSummary.Email index above: a second
            // person claiming an already-linked identity fails INSIDE the append
            // transaction, the adapter translates the violation into
            // eventStore.uniqueConstraintViolation, and LinkSignIn's bounded retry
            // resolves on it. Multi-column form per Marten's UniqueIndex(params
            // Expression[]) — one index over both columns, not one index each.
            opts.Schema.For<PersonIdentityRowDocument>().UniqueIndex(x => x.Provider, x => x.Subject);

            // jasperfx-shared-store-contracts.md WI-5: what gets registered here is
            // the per-store shim (Marten*Projection), not the store-agnostic fold it
            // derives from — Marten's registration API wants its own IProjection
            // marker, which is the one thing JasperFx does not share.
            //
            // The third argument matters and is not decoration. Marten derives a
            // projection's registered name from the instance's type name, so the shim
            // would silently re-register `PersonSummaryProjection` as
            // `MartenPersonSummaryProjection`. That name is the async-daemon
            // progression key and the handle RebuildProjectionAsync takes, so letting
            // it drift would rename existing progression rows and break every
            // rebuild-by-name call site. Pinning it keeps the name a property of the
            // read model rather than of whichever store-specific shim is wiring it.
            // pilot-groups.md WI-6 — the pilot-group rows join the people read
            // model (Gate G0′ Option A, the PersonIdentityRow LADR-0004 §D2
            // precedent above). The compound unique index on (Owner, Name) is
            // the owner-scoped name-uniqueness arbiter, mirroring the
            // (Provider, Subject) index above: pre-reads are best-effort, the
            // adapter translates the projection-time violation to
            // eventStore.uniqueConstraintViolation, and no handler retry is
            // added (a lost name race is a 409 the client resolves by
            // renaming, not a transient to replay — unlike D5's link race,
            // there is no deterministic re-resolution). Names match exactly
            // (ordinal, case-sensitive): "NZ Pilots" and "nz pilots" coexist.
            //
            // The index arms are plain scalars on the storage-owned document
            // (PilotGroupSummaryDocument: Guid OwnerId, string Name) — not
            // the Application row's nested PersonId Owner, which Marten maps
            // to a uuid column but feeds the whole {"value":"…"} JSON (22P02,
            // proven by the WI-6 suite; the nested-scalar form fails
            // identically). That is the strong-typed-id finding
            // (DocumentPeopleQuery's header, the in-memory filters) on the
            // index path, and why storage owns its document shape here (the
            // PersonIdentityRowDocument precedent).
            opts.Schema.For<PilotGroupSummaryDocument>().UniqueIndex(x => x.OwnerId, x => x.Name);

            opts.Projections.Add(new MartenPersonSummaryProjection(), ProjectionLifecycle.Inline, "PersonSummaryProjection");

            // authentication-and-authorisation.md WI-8 — the identity rows of the
            // people read model (LADR-0004 §D2), the read side of the (Provider,
            // Subject) arbiter declared above. Inline with the rest so the link is
            // readable and arbitrated in the same transaction that appended it.
            opts.Projections.Add(new MartenPersonIdentityProjection(), ProjectionLifecycle.Inline, "PersonIdentityProjection");

            // WI-5 (class-definition-adoption-steel-thread-plan.md): no unique index —
            // the content hash's uniqueness is already the Marten stream key
            // (ExistingStreamIdCollisionException, handled in PublishClassDefinition.cs),
            // not a document-level constraint. Inline for read-your-own-writes, not for
            // an invariant class_library enforces.
            opts.Projections.Add(new MartenClassDefinitionSummaryProjection(), ProjectionLifecycle.Inline, "ClassDefinitionSummaryProjection");

            // WI-4 (create-competition-steel-thread-plan.md): no unique index —
            // nothing about CompetitionSummary's fields is unique the way
            // PersonSummary.Email is.
            opts.Projections.Add(new MartenCompetitionSummaryProjection(), ProjectionLifecycle.Inline, "CompetitionSummaryProjection");

            // ss_capture-policy-modes.md WI-1 — the competitor rows of the
            // `competitions` read model (LADR-0004 §D2: join rows, not a new
            // read model). No unique index: one-person-one-competitor is a
            // decide-time invariant (alreadyRegistered), not a document
            // constraint, the EntryIndexProjection precedent. Inline so the
            // D10 policy's competitor lookup is read-your-own-writes.
            opts.Projections.Add(new MartenCompetitionCompetitorRowProjection(), ProjectionLifecycle.Inline, "CompetitionCompetitorProjection");

            // WI-9 (capture-a-score-steel-thread-plan.md): no unique index — two
            // Entries can legitimately share a (task-round, competitor) pair once
            // reflights exist (EntrySummary.cs), so nothing here is unique the way
            // PersonSummary.Email is. Inline for read-your-own-writes on the
            // openEntry.alreadyOpen check (WI-8), not for an invariant entry_index
            // itself enforces.
            opts.Projections.Add(new MartenEntryIndexProjection(), ProjectionLifecycle.Inline, "EntryIndexProjection");

            // pilot-groups.md WI-6 — the Inline twin of the people-model
            // registration above: the same store-agnostic fold
            // (PilotGroupSummaryProjection.Apply) under the same pinned name
            // on both backends, so the name means the same thing in a rebuild
            // whichever store answers it. Inline for read-your-own-writes for
            // the WI-3 pre-reads (nameTaken friendliness, member existence),
            // not only for the (Owner, Name) arbiter the index above declares.
            opts.Projections.Add(new MartenPilotGroupSummaryProjection(), ProjectionLifecycle.Inline, "PilotGroupSummaryProjection");
        });
        return store;
    }
}