// The Api's ICurrentUser implementation — authentication-and-authorisation.md
// WI-9 step 4 (D2). One instance per request, registered scoped; the
// current-principal middleware (Composition) binds the JwtBearer-validated
// ClaimsPrincipal to it and resolves the identity in the same pass.
//
// The token supplies sub/email/name plus email_verified — the last is the
// IdP's vouching for the address, and it is the only claim beyond sub that
// an email-born decision (D5's email-match link and create arms, D3's
// bootstrap grant) is allowed to act on (security review 2026-09-16).
//
// The sub claim is parsed on the FIRST '|': "provider|subject" is an
// interactive identity; a sub WITHOUT '|' is a client-credentials (machine)
// token — the client itself is the actor, provider "client-credentials",
// subject = the client id (D12). A sub that parses to empty halves (or is
// missing entirely) leaves the user unauthenticated so the pipeline answers
// auth.notAuthenticated (401) instead of guessing at an identity.
//
// D2: PersonId and roles are never claims. They resolve from the people read
// model — one indexed IPeopleQuery.FindIdentityAsync per request, resolved in
// the middleware and cached here for the request's lifetime — so a role grant
// takes effect on the caller's next request with no token-refresh dance.

using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using Soarscore.Application.Auth;
using Soarscore.Application.Queries.People;
using Soarscore.Domain.People;

namespace Soarscore.Api.Auth;

internal sealed class HttpCurrentUser(IPeopleQuery peopleQuery) : ICurrentUser
{
    // D12: machine tokens carry sub without the '|' separator.
    private const string ClientCredentialsProvider = "client-credentials";

    private ClaimsPrincipal? principal;
    private string? provider;
    private string? subject;
    private PersonId? personId;
    private IReadOnlyList<PersonRole> roles = [];

    /// <summary>
    /// Binds the validated principal and resolves the identity (one indexed
    /// read-model lookup per request, D2). Called once, by the middleware,
    /// before the endpoint — everything downstream (policies, handlers)
    /// reads the cached values.
    /// </summary>
    // CA1308 is deliberate: the provider part of a sub is normalized to
    // lowercase because identity links are stored and resolved as exact
    // lowercase strings on BOTH sides (the seeder writes "mock|<slug>", IdP
    // providers are compared the same way). Uppercasing would break matching
    // against stored identities; no security decision rests on casing.
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "Identity provider names are stored and matched lowercase on both write and read sides (identity-link resolution is exact-string); uppercasing would break matching against stored identities. No security decision rests on casing.")]
    public async Task BindAsync(ClaimsPrincipal claimsPrincipal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claimsPrincipal);

        this.principal = claimsPrincipal;

        if (claimsPrincipal.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var sub = claimsPrincipal.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(sub))
        {
            return;
        }

        var separator = sub.IndexOf('|', StringComparison.Ordinal);
        if (separator < 0)
        {
            // D12: no '|' ⇒ the sub is a client id — the client is the actor.
            this.provider = ClientCredentialsProvider;
            this.subject = sub;
        }
        else
        {
            var parsedProvider = sub[..separator];
            var parsedSubject = sub[(separator + 1)..];
            if (parsedProvider.Length == 0 || parsedSubject.Length == 0)
            {
                // Malformed — the principal stays unauthenticated so the
                // pipeline 401s (step 4). No invented identity.
                return;
            }

            // CA1308 is deliberate here: the provider part of a sub is
            // normalized to lowercase because identity links are stored and
            // resolved as exact lowercase strings on BOTH sides (the seeder
            // writes "mock|<slug>", IdP providers are compared the same way).
            // Uppercasing would break matching against stored identities;
            // no security decision rests on casing.
            this.provider = parsedProvider.ToLowerInvariant();
            this.subject = parsedSubject;
        }

        if (await peopleQuery.FindIdentityAsync(this.provider, this.subject, cancellationToken) is { } match)
        {
            this.personId = match.PersonId;
            this.roles = match.Roles;
        }
    }

    // Authenticated means: a validated principal whose sub parsed into a
    // (provider, subject) pair. An unlinked identity is still authenticated
    // (nobody yet — PersonId null); a missing or malformed sub is not.
    public bool IsAuthenticated => this.subject is not null;

    public string? Provider => this.provider;

    public string? Subject => this.subject;

    public string? Email => this.principal?.FindFirstValue("email");

    // MapInboundClaims is false, so the wire claim name is "email_verified".
    // JwtBearer surfaces claim values as strings and an IdP boolean may
    // arrive as "True"/"true" — bool.TryParse handles both; a missing or
    // unparseable claim reads as unverified (fail closed, security review
    // 2026-09-16).
    public bool EmailVerified => bool.TryParse(this.principal?.FindFirstValue("email_verified"), out var verified) && verified;

    public string? Name => this.principal?.FindFirstValue("name");

    public PersonId? PersonId => this.personId;

    public IReadOnlyList<PersonRole> Roles => this.roles;

    public bool HasRole(PersonRole role) => this.roles.Contains(role);

    // The actor this request appends under (LADR-0001 §9). Before bind, or for
    // a principal whose sub never parsed, nobody is acting (subject is null ⇒
    // Anonymous). A client-credentials token (D12: sub without '|') is the
    // machine whose client id is the subject; every other parsed sub is the
    // person, linked or not (PersonId null while authenticated-but-unlinked).
    public Actor Actor
    {
        get
        {
            if (this.subject is null)
            {
                return Actor.Anonymous;
            }

            return this.provider == ClientCredentialsProvider
                ? Actor.Machine(this.subject)
                : Actor.ForPerson(this.personId, this.provider!, this.subject);
        }
    }
}
