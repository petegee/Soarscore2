// The caller's own pilot groups. The owner comes from the principal, never from request
// JSON, so there is nothing to spoof.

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
        // No PersonId (anonymous or unlinked) owns no groups: an empty list, no store contact.
        // The pipeline's AuthenticatedPolicy owns the authentication denial.
        if (currentUser.PersonId is not { } owner)
        {
            return Result<IReadOnlyList<PilotGroupSummary>>.Success([]);
        }

        var groups = await peopleQuery.FindPilotGroupsByOwnerAsync(owner, cancellationToken);
        return Result<IReadOnlyList<PilotGroupSummary>>.Success(groups);
    }
}
