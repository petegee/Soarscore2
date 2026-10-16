// kanban/in-progress/pilot-groups.md WI-4. The picker list: the caller's own
// groups, with ownership implicit in the principal — nothing to spoof (the
// owner never comes from request JSON, LinkSignIn's precedent).
//
// A sealed record, not a record struct: bodiless like WhoAmI (no coordinates
// to bind from the query string), so no [AsParameters] shape is needed.

using Soarscore.Application.Auth;
using Soarscore.Application.Queries.People;
using Soarscore.Domain;

namespace Soarscore.Application.Queries.PilotGroups;

public sealed record FindMyPilotGroups : IQuery<IReadOnlyList<PilotGroupSummary>>;

public sealed class FindMyPilotGroupsHandler(ICurrentUser currentUser, IPeopleQuery peopleQuery)
    : IQueryHandler<FindMyPilotGroups, IReadOnlyList<PilotGroupSummary>>
{
    public async Task<Result<IReadOnlyList<PilotGroupSummary>>> HandleAsync(
        FindMyPilotGroups query, CancellationToken cancellationToken)
    {
        // Bodiless ownership from the principal (LinkSignIn/WhoAmI shape):
        // null PersonId (anonymous under none, unlinked under mock/oidc)
        // short-circuits to an empty list — an anonymous principal owns no
        // groups, so vacuity, not denial, and no store contact. No
        // auth.notAuthenticated branch here — the pipeline's
        // AuthenticatedPolicy owns that denial (the WhoAmI precedent: open
        // under none like every other query, denied at the pipeline under
        // mock/oidc). Privacy by construction: the query cannot name another
        // owner.
        if (currentUser.PersonId is not { } owner)
        {
            return Result<IReadOnlyList<PilotGroupSummary>>.Success([]);
        }

        var groups = await peopleQuery.FindPilotGroupsByOwnerAsync(owner, cancellationToken);
        return Result<IReadOnlyList<PilotGroupSummary>>.Success(groups);
    }
}
