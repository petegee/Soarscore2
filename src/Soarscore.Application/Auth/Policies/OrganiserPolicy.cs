// Contest structure and rulings need the Organiser role: 401 when unauthenticated,
// otherwise auth.forbidden (403).

using Soarscore.Domain.People;

namespace Soarscore.Application.Auth.Policies;

public sealed class OrganiserPolicy : ICommandPolicy
{
    public Task<AuthzOutcome> AuthorizeAsync(object command, ICurrentUser user, IServiceProvider services, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!user.IsAuthenticated)
        {
            return Task.FromResult(AuthzOutcome.Deny("auth.notAuthenticated", "An authenticated principal is required."));
        }

        return Task.FromResult(user.HasRole(PersonRole.Organiser)
            ? AuthzOutcome.Allow()
            : AuthzOutcome.Deny("auth.forbidden", "The Organiser role is required."));
    }
}
