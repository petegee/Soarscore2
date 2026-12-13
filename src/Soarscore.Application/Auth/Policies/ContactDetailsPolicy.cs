// Organiser, or self keeping the stored email or setting the token's verified one. Otherwise a
// user could claim the bootstrap organiser's address and capture that sign-in.

using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.People;
using Soarscore.Domain.People;

namespace Soarscore.Application.Auth.Policies;

public sealed class ContactDetailsPolicy : ICommandPolicy
{
    public async Task<AuthzOutcome> AuthorizeAsync(object command, ICurrentUser user, IServiceProvider services, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(services);

        if (!user.IsAuthenticated)
        {
            return AuthzOutcome.Deny("auth.notAuthenticated", "An authenticated principal is required.");
        }

        if (user.HasRole(PersonRole.Organiser))
        {
            return AuthzOutcome.Allow();
        }

        if (command is not ChangePersonContactDetails change)
        {
            return AuthzOutcome.Deny(
                "auth.policyMissing",
                $"{command.GetType().Name} is mapped to the contact-details policy but is not a ChangePersonContactDetails; the pipeline fails closed.");
        }

        // The self-half: the principal's D2-resolved PersonId equals the
        // command's target (SelfOrOrganiserPolicy's exact semantics).
        if (user.PersonId is not { } personId || personId != change.Id)
        {
            return AuthzOutcome.Deny("auth.forbidden", "Only the person themself or an organiser may do this.");
        }

        if (services.GetService(typeof(IPeopleQuery)) is not IPeopleQuery peopleQuery)
        {
            return AuthzOutcome.Deny(
                "auth.policyMissing",
                "The contact-details policy could not read the person's stored address — no IPeopleQuery is registered; the pipeline fails closed.");
        }

        var summaries = await peopleQuery.FindByIdsAsync([personId], ct);
        var storedEmail = summaries.Count > 0 ? summaries[0].Email : null;

        // An omitted "contact" binds null, which is neither unchanged nor verified, so it is denied.
        // ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
        var newEmail = change.Contact?.Email;
        var unchanged = !string.IsNullOrWhiteSpace(newEmail)
            && string.Equals(newEmail, storedEmail, StringComparison.OrdinalIgnoreCase);
        var verified = user.EmailVerified
            && !string.IsNullOrWhiteSpace(newEmail)
            && string.Equals(newEmail, user.Email, StringComparison.OrdinalIgnoreCase);

        return unchanged || verified
            ? AuthzOutcome.Allow()
            : AuthzOutcome.Deny(
                "auth.contact.emailOwnership",
                "A person may keep their contact email unchanged or set it to the address their identity provider has verified — ask an organiser for any other change.");
    }
}
