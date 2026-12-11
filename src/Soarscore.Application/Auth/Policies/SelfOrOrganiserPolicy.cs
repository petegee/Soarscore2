// Own record or organiser: 401 when unauthenticated. Self is the read-model PersonId, so an
// unlinked identity can pass only as organiser.

using Soarscore.Domain.People;

namespace Soarscore.Application.Auth.Policies;

public sealed class SelfOrOrganiserPolicy : ICommandPolicy
{
    public Task<AuthzOutcome> AuthorizeAsync(object command, ICurrentUser user, IServiceProvider services, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!user.IsAuthenticated)
        {
            return Task.FromResult(AuthzOutcome.Deny("auth.notAuthenticated", "An authenticated principal is required."));
        }

        if (command is ISelfPersonCommand self && user.PersonId == self.PersonRef)
        {
            return Task.FromResult(AuthzOutcome.Allow());
        }

        return Task.FromResult(user.HasRole(PersonRole.Organiser)
            ? AuthzOutcome.Allow()
            : AuthzOutcome.Deny("auth.forbidden", "Only the person themself or an organiser may do this."));
    }
}
