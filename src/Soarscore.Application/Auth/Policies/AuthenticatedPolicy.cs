// The default for queries and sign-in: a validated token is the only requirement; roles and
// capture policy are not consulted.

namespace Soarscore.Application.Auth.Policies;

public sealed class AuthenticatedPolicy : ICommandPolicy
{
    public Task<AuthzOutcome> AuthorizeAsync(object command, ICurrentUser user, IServiceProvider services, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult(user.IsAuthenticated
            ? AuthzOutcome.Allow()
            : AuthzOutcome.Deny("auth.notAuthenticated", "An authenticated principal is required."));
    }
}
