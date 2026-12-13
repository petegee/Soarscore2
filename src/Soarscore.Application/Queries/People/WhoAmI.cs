// The CurrentUser view: PersonId and roles cannot be derived from the token. The handler does
// its own identity lookup, so the view is right whatever the middleware populated.

using Soarscore.Application.Auth;
using Soarscore.Domain;
using Soarscore.Domain.People;

namespace Soarscore.Application.Queries.People;

public sealed record WhoAmI : IQuery<CurrentUserView>;

public sealed record CurrentUserView(
    bool IsAuthenticated,
    PersonId? PersonId,
    IReadOnlyList<PersonRole> Roles,
    string? Name);

public sealed class WhoAmIHandler(ICurrentUser currentUser, IPeopleQuery peopleQuery) : IQueryHandler<WhoAmI, CurrentUserView>
{
    public async Task<Result<CurrentUserView>> HandleAsync(WhoAmI query, CancellationToken cancellationToken)
    {
        if (!currentUser.IsAuthenticated)
        {
            return Result<CurrentUserView>.Success(new CurrentUserView(false, null, [], null));
        }

        // D2 — identity resolution is a per-request read-model lookup; roles
        // never live in tokens.
        if (currentUser.Provider is { } provider && currentUser.Subject is { } subject)
        {
            var identity = await peopleQuery.FindIdentityAsync(provider, subject, cancellationToken);
            if (identity is { } match)
            {
                var summaries = await peopleQuery.FindByIdsAsync([match.PersonId], cancellationToken);
                return Result<CurrentUserView>.Success(new CurrentUserView(
                    true, match.PersonId, match.Roles, summaries.Count > 0 ? summaries[0].Name : currentUser.Name));
            }
        }

        // An unlinked identity is nobody: no PersonId or roles, only the token's name.
        return Result<CurrentUserView>.Success(new CurrentUserView(true, null, [], currentUser.Name));
    }
}
