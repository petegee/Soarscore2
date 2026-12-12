// Identity comes from the token only: link, else email match, else create. Every email-born
// decision needs a verified email; the unique index arbitrates races, with one retry.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.People;
using Soarscore.Application.Queries.People;
using Soarscore.Domain;
using Soarscore.Domain.People;

namespace Soarscore.Application.Commands.People;

// No body fields — identity comes from ICurrentUser, never from request JSON.
public sealed record LinkSignIn : ICommand<LinkSignInResult>;

// No created/linked distinction in the response — an account-existence oracle
// (security review 2026-09-16); clients use /who-am-i.
public sealed record LinkSignInResult(PersonId PersonId);

public sealed class LinkSignInHandler(
    IEventStore eventStore,
    IPeopleQuery peopleQuery,
    ICurrentUser currentUser,
    TimeProvider clock,
    AuthBootstrap bootstrap,
    // Real access tokens carry no email, so /userinfo is asked only when it is missing.
    // Optional so mock and none compositions need no provider.
    IUserInfoProvider? userInfo = null) : ICommandHandler<LinkSignIn, LinkSignInResult>
{
    public async Task<Result<LinkSignInResult>> HandleAsync(LinkSignIn command, CancellationToken cancellationToken)
    {
        var result = await SignInOnceAsync(cancellationToken);

        // A unique violation means a concurrent sign-in won: resolve once more; a second violation
        // propagates.
        if (result.IsFailure && result.Code == "eventStore.uniqueConstraintViolation")
        {
            result = await SignInOnceAsync(cancellationToken);
        }

        return result;
    }

    private async Task<Result<LinkSignInResult>> SignInOnceAsync(CancellationToken cancellationToken)
    {
        // Captured once: the null check below does not carry across property reads.
        var name = currentUser.Name;

        // Arm 1: identity link found. The bootstrap check runs here too: a listed email makes this
        // sign-in the organiser, however the person was created.
        if (currentUser.Provider is { } provider && currentUser.Subject is { } subject)
        {
            var identity = await peopleQuery.FindIdentityAsync(provider, subject, cancellationToken);
            if (identity is { } match)
            {
                var granted = await ApplyBootstrapGrantAsync(
                    match.PersonId, currentUser.Email, currentUser.EmailVerified, cancellationToken);
                return granted.IsSuccess
                    ? Result<LinkSignInResult>.Success(new LinkSignInResult(match.PersonId))
                    : Result<LinkSignInResult>.Failure(granted.Code!, granted.Message!, granted.Defects);
            }
        }

        // Arms 2 and 3 need an email; a token without one costs a single /userinfo lookup.
        // It counts as verified only if the IdP says so.
        var email = currentUser.Email;
        var emailVerified = currentUser.EmailVerified;
        if (string.IsNullOrWhiteSpace(email) && userInfo is not null)
        {
            var lookup = await LookupUserInfoAsync(cancellationToken);
            if (lookup.IsFailure)
            {
                return Result<LinkSignInResult>.Failure(lookup.Code!, lookup.Message!, lookup.Defects);
            }

            if (lookup.Value is { Email: { } recovered } info && !string.IsNullOrWhiteSpace(recovered))
            {
                email = recovered;
                emailVerified = info.EmailVerified;
                name ??= info.Name;
            }
        }

        // No email claim ⇒ neither can run (D5's create arm
        // names the failure).
        if (string.IsNullOrWhiteSpace(email))
        {
            return Result<LinkSignInResult>.Failure(
                "auth.signIn.emailRequired",
                "Sign-in requires an email claim — it is how the identity is matched to, or creates, a person.");
        }

        // An unverified email can neither match nor create a person, else anyone registering a
        // victim's address at the IdP could take over their record.
        if (!emailVerified)
        {
            return Result<LinkSignInResult>.Failure(
                "auth.signIn.emailNotVerified",
                "The sign-in email address is not verified — the identity provider must vouch for the address before it can match an existing person or create one.");
        }

        // Arm 2: a person registered under this email, linked only if they have no identity yet
        // (the organiser pre-registration path).
        var existing = await peopleQuery.FindByEmailAsync(email, cancellationToken);
        if (existing is { } person)
        {
            return await LinkToExistingPersonAsync(
                person.Id, currentUser.Provider, currentUser.Subject, email, emailVerified, cancellationToken);
        }

        // Arm 3 — nobody to match: create the person from the token claims
        // and link the identity in the same NoStream append.
        return await CreatePersonAsync(email, name, cancellationToken);
    }

    // Null means no recoverable email (falls through to emailRequired); only a transport failure
    // is an error (502).
    private async Task<Result<UserInfoResult?>> LookupUserInfoAsync(CancellationToken cancellationToken)
    {
        try
        {
            return Result<UserInfoResult?>.Success(await userInfo!.LookupAsync(cancellationToken));
        }
        catch (UserInfoLookupException ex)
        {
            return Result<UserInfoResult?>.Failure("auth.signIn.identityLookupFailed", ex.Message);
        }
    }

    // Arm 2: link the identity at ExpectedVersion.Exact, then run the bootstrap check.
    private async Task<Result<LinkSignInResult>> LinkToExistingPersonAsync(
        PersonId personId, string? provider, string? subject, string email, bool emailVerified, CancellationToken cancellationToken)
    {
        var loaded = await PersonLoader.LoadAsync(eventStore, personId, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<LinkSignInResult>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (folded, version) = loaded.Value;

        // Email match alone is not proof of possession (it is self-editable), so a person who already
        // signs in absorbs no new identity. A racing same-identity link just resolves to them.
        var link = folded.LinkIdentity(provider, subject, clock.GetUtcNow());
        if (link.Code != "person.identityAlreadyLinked")
        {
            if (!folded.Identities.IsEmpty)
            {
                return Result<LinkSignInResult>.Failure(
                    "auth.signIn.explicitLinkRequired",
                    "The verified email matches a person that already has a linked sign-in — automatic linking would merge accounts. Ask an organiser to link this identity explicitly.");
            }

            if (link.IsFailure)
            {
                return Result<LinkSignInResult>.Failure(link.Code!, link.Message!, link.Defects);
            }

            var append = await eventStore.AppendAsync(
                personId.Value, ExpectedVersion.Exact(version), currentUser.Actor, [link.Value], cancellationToken);
            if (append.IsFailure)
            {
                return Result<LinkSignInResult>.Failure(append.Code!, append.Message!, append.Defects);
            }
        }

        var granted = await ApplyBootstrapGrantAsync(personId, email, emailVerified, cancellationToken);
        return granted.IsSuccess
            ? Result<LinkSignInResult>.Success(new LinkSignInResult(personId))
            : Result<LinkSignInResult>.Failure(granted.Code!, granted.Message!, granted.Defects);
    }

    // Arm 3: person, identity link and any bootstrap grant go in one NoStream append, so no
    // account exists that cannot be signed into.
    private async Task<Result<LinkSignInResult>> CreatePersonAsync(
        string email, string? name, CancellationToken cancellationToken)
    {
        var id = PersonId.New();

        // Name from the token's name claim, else the email local-part.
        var displayName = !string.IsNullOrWhiteSpace(name)
            ? name
            : email.Split('@')[0];

        var registered = Person.Register(id, displayName, new ContactDetails { Email = email }, null, clock.GetUtcNow());
        if (registered.IsFailure)
        {
            return Result<LinkSignInResult>.Failure(registered.Code!, registered.Message!, registered.Defects);
        }

        var person = Person.Apply(null, registered.Value);
        var link = person.LinkIdentity(currentUser.Provider, currentUser.Subject, clock.GetUtcNow());
        if (link.IsFailure)
        {
            return Result<LinkSignInResult>.Failure(link.Code!, link.Message!, link.Defects);
        }

        var events = new List<IDomainEvent> { registered.Value, link.Value };

        // A new person holds no roles, so granting cannot hit the duplicate refusal.
        if (IsBootstrapEmail(email))
        {
            var grant = person.GrantRole(PersonRole.Organiser, clock.GetUtcNow());
            if (grant.IsFailure)
            {
                return Result<LinkSignInResult>.Failure(grant.Code!, grant.Message!, grant.Defects);
            }

            events.Add(grant.Value);
        }

        var append = await eventStore.AppendAsync(id.Value, ExpectedVersion.NoStream, currentUser.Actor, events, cancellationToken);
        return append.IsFailure
            ? Result<LinkSignInResult>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<LinkSignInResult>.Success(new LinkSignInResult(id));
    }

    // Grant for arms 1 and 2, skipped if already Organiser, so re-signing-in is safe. Email and
    // verified are parameters: they may come from /userinfo, not the token.
    private async Task<Result<PersonId>> ApplyBootstrapGrantAsync(
        PersonId personId, string? email, bool emailVerified, CancellationToken cancellationToken)
    {
        if (!IsBootstrapEmail(email))
        {
            return Result<PersonId>.Success(personId);
        }

        // A listed email without the IdP's vouching is the takeover shape: refuse loudly, failing
        // the whole sign-in.
        if (!emailVerified)
        {
            return Result<PersonId>.Failure(
                "auth.signIn.emailNotVerified",
                "The sign-in email address is not verified — the identity provider must vouch for the address before it can claim a bootstrap grant.");
        }

        var loaded = await PersonLoader.LoadAsync(eventStore, personId, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<PersonId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (person, version) = loaded.Value;
        if (person.Roles.Contains(PersonRole.Organiser))
        {
            return Result<PersonId>.Success(personId);
        }

        var grant = person.GrantRole(PersonRole.Organiser, clock.GetUtcNow());
        if (grant.IsFailure)
        {
            return Result<PersonId>.Failure(grant.Code!, grant.Message!, grant.Defects);
        }

        var append = await eventStore.AppendAsync(
            personId.Value, ExpectedVersion.Exact(version), currentUser.Actor, [grant.Value], cancellationToken);
        return append.IsFailure
            ? Result<PersonId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<PersonId>.Success(personId);
    }

    // D3: the list contains email addresses; the comparison is
    // ordinal-ignore-case because emails differ in case across providers.
    private bool IsBootstrapEmail(string? email) =>
        !string.IsNullOrWhiteSpace(email) && bootstrap.OrganiserEmails.Contains(email, StringComparer.OrdinalIgnoreCase);
}
