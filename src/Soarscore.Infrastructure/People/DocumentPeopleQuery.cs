// The document-store adapter for IPeopleQuery — kanban/completed/command-side-steel-thread-plan.md
// WI-5/WI-7. Reads the `people` read model only; never the event log. No
// get-by-id here by design — see IPeopleQuery.cs.
//
// Written against JasperFx's store-agnostic document contracts rather than
// Marten's own types — kanban/completed/jasperfx-shared-store-contracts.md
// WI-2. This class names no store at all, and there are now two underneath it.
//
// kanban/completed/multi-backend-deployment.md WI-5 — the name search is the
// one query on this port whose meaning was an accident of the store rather than
// a decision. See SearchByNameAsync.

using JasperFx.Events.Documents;
using Soarscore.Application.Queries.People;
using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Domain.People;

namespace Soarscore.Infrastructure.People;

public sealed class DocumentPeopleQuery(IDocumentSessionFactory sessions) : IPeopleQuery
{
    public async Task<PersonSummary?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var normalised = Person.NormaliseEmail(email);
        return await session.Query<PersonSummary>().FirstOrDefaultAsync(p => p.Email == normalised, cancellationToken);
    }

    /// <summary>
    /// Case-insensitive substring match on the pilot's name — a decision, and
    /// tested as one (NameSearchTests, which runs against every backend).
    /// </summary>
    /// <remarks>
    /// kanban/completed/multi-backend-deployment.md WI-5. Plain
    /// <c>Contains(name)</c> compiles on every backend and means something
    /// slightly different on each: Postgres <c>LIKE</c> and SQLite <c>instr</c>
    /// are both case- and accent-sensitive, but neither store promises that and
    /// neither is what a secretary typing "lovelace" into a search box means.
    /// Saying <c>OrdinalIgnoreCase</c> out loud makes the behaviour ours rather
    /// than each store's default — Marten compiles it to <c>ILIKE</c> and Fisher
    /// to a lowered <c>instr</c>, and the test asserts they agree.
    /// </remarks>
    public async Task<IReadOnlyList<PersonSummary>> SearchByNameAsync(string name, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        return await session.Query<PersonSummary>()
            .Where(p => p.Name.Contains(name, StringComparison.OrdinalIgnoreCase))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// In-memory filter, same finding as DocumentEntryQuery's three id-typed
    /// filters: strong-typed ids are stored as nested JSON objects, so a
    /// server-side <c>Where</c> on <see cref="PersonSummary.Id"/> would hit
    /// Marten's bare-scalar duck-typing. The people read model is the whole
    /// club's population — a few dozen rows at this project's scale.
    /// </summary>
    public async Task<IReadOnlyList<PersonSummary>> FindByIdsAsync(IReadOnlyList<PersonId> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        if (ids.Count == 0)
        {
            return [];
        }

        await using var session = sessions.QuerySession();
        var all = await session.Query<PersonSummary>().ToListAsync(cancellationToken);
        return [.. all.Where(p => ids.Contains(p.Id))];
    }

    // authentication-and-authorisation.md WI-8 — the D2 identity resolution
    // read. Two document reads, exactly as WI-6's PersonIdentityMatch comment
    // anticipated:
    //
    //   1. the identity row by (Provider, Subject) — a server-side predicate on
    //      two plain strings, the FindByEmailAsync shape above; the store's
    //      compound unique index on those two columns (the D5 arbiter) makes
    //      the match total, so FirstOrDefault is not papering over ambiguity;
    //   2. that person's summary for its roles — an in-memory filter, the
    //      strong-typed-id finding applied to PersonSummary.Id exactly as
    //      FindByIdsAsync below applies it (the read model is the whole
    //      club's population — a few dozen rows at this project's scale).
    //
    // A link whose summary is not (yet) in the read model still resolves — the
    // LINK exists and is the identity; the roles are the join's other half and
    // ride along as empty rather than failing the lookup. Both documents are
    // inline projections of the same append transaction, so the window is
    // closed in practice; the empty-roles fallback keeps the read total.
    public async Task<PersonIdentityMatch?> FindIdentityAsync(string provider, string subject, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var row = await session.Query<PersonIdentityRowDocument>()
            .FirstOrDefaultAsync(r => r.Provider == provider && r.Subject == subject, cancellationToken);

        if (row is null)
        {
            return null;
        }

        var summaries = await session.Query<PersonSummary>().ToListAsync(cancellationToken);
        var roles = summaries.FirstOrDefault(p => p.Id == row.PersonId)?.Roles ?? [];

        return new PersonIdentityMatch(row.PersonId, roles);
    }

    /// <summary>
    /// WI-7's RevokeRole last-organiser guard reads this. Roles fold onto
    /// <see cref="PersonSummary.Roles"/> (WI-6) as a JSON array, so counting
    /// them store-side would ask each backend to translate containment over a
    /// JSON collection — precisely the per-store divergence the in-memory
    /// pattern exists to avoid (the header note on DocumentEntryQuery). The
    /// people read model is the club's population; the count is a
    /// race-tolerant UX guard (WI-7), not a hot path.
    /// </summary>
    public async Task<int> CountByRoleAsync(PersonRole role, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var all = await session.Query<PersonSummary>().ToListAsync(cancellationToken);
        return all.Count(p => p.Roles.Contains(role));
    }

    /// <summary>
    /// One organiser's pilot groups (pilot-groups.md WI-4, Gate G0′ Option A).
    /// A server-side predicate on the storage-owned document's plain-scalar
    /// OwnerId — the FindByEmailAsync shape, not the in-memory id-filter
    /// shape: PilotGroupSummaryDocument carries the owner as a bare Guid
    /// precisely so this filter is a scalar compare on both backends (the
    /// WI-6 header note: indexing or filtering the Application row's nested
    /// PersonId does not survive Marten). The deleted row is absent by WI-6's
    /// explicit document delete, so no deleted-filter is needed — the comment
    /// is the whole deleted-handling.
    /// </summary>
    public async Task<IReadOnlyList<PilotGroupSummary>> FindPilotGroupsByOwnerAsync(PersonId owner, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var rows = await session.Query<PilotGroupSummaryDocument>()
            .Where(d => d.OwnerId == owner.Value)
            .ToListAsync(cancellationToken);
        return [.. rows.Select(d => d.ToSummary())];
    }
}
