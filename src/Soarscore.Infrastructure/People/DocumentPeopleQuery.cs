// IPeopleQuery over the `people` read model, never the event log, using JasperFx's store-agnostic
// document contracts. There is no get-by-id by design.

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
    /// Case-insensitive substring match, said out loud (OrdinalIgnoreCase) so that it is our behaviour
    /// rather than each store's default.
    /// </summary>
    public async Task<IReadOnlyList<PersonSummary>> SearchByNameAsync(string name, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        return await session.Query<PersonSummary>()
            .Where(p => p.Name.Contains(name, StringComparison.OrdinalIgnoreCase))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Filtered in memory: ids are stored as nested JSON objects that a server-side Where mishandles.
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

    // The identity row (unique per Provider and Subject), then that person's roles. A link without a
    // summary still resolves, with empty roles.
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
    /// Counted in memory, as containment over a JSON array differs per store; this guard for the last
    /// organiser is not a hot path.
    /// </summary>
    public async Task<int> CountByRoleAsync(PersonRole role, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var all = await session.Query<PersonSummary>().ToListAsync(cancellationToken);
        return all.Count(p => p.Roles.Contains(role));
    }

    /// <summary>
    /// One organiser's pilot groups. OwnerId is a bare Guid so the filter is a scalar compare on both
    /// stores; deleted groups are removed outright, so need no filter.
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
