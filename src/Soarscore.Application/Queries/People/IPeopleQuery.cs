// Query port for the `people` read model, only for cross-stream lookups; lookup by id folds
// the stream. FindByIdsAsync results are for labelling, not authoritative.

using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Domain.People;

namespace Soarscore.Application.Queries.People;

public interface IPeopleQuery
{
    Task<PersonSummary?> FindByEmailAsync(string email, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PersonSummary>> SearchByNameAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Names for a batch of people; those absent from the read model are missing from the result.
    /// </summary>
    Task<IReadOnlyList<PersonSummary>> FindByIdsAsync(IReadOnlyList<PersonId> ids, CancellationToken cancellationToken = default);

    /// <summary>
    /// The person and roles for a token's identity, called per request so grants apply at once;
    /// null when no identity link matches.
    /// </summary>
    Task<PersonIdentityMatch?> FindIdentityAsync(string provider, string subject, CancellationToken cancellationToken = default);

    /// <summary>
    /// How many hold a role, for the race-tolerant last-organiser guard on revoke.
    /// </summary>
    Task<int> CountByRoleAsync(PersonRole role, CancellationToken cancellationToken = default);

    /// <summary>
    /// One organiser's pilot groups, a cross-stream listing; deleted groups have no row.
    /// </summary>
    Task<IReadOnlyList<PilotGroupSummary>> FindPilotGroupsByOwnerAsync(PersonId owner, CancellationToken cancellationToken = default);
}

/// <summary>
/// An identity link joined to its person's roles; both rows are part of the people read model
/// (LADR-0004 §D2).
/// </summary>
public sealed record PersonIdentityMatch(PersonId PersonId, IReadOnlyList<PersonRole> Roles);
