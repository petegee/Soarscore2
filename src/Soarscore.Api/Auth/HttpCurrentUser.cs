// One instance per request. PersonId and roles are never claims: they resolve from the people
// read model, so a role grant takes effect on the caller's next request.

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
    /// Binds the validated principal and resolves the identity; the middleware calls it once.
    /// </summary>
    // CA1308: identity links are stored and matched as lowercase provider strings on both sides.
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

            // Identity links are stored and resolved as exact lowercase strings on both sides, so the
            // provider is lowercased; no security decision rests on casing.
            this.provider = parsedProvider.ToLowerInvariant();
            this.subject = parsedSubject;
        }

        if (await peopleQuery.FindIdentityAsync(this.provider, this.subject, cancellationToken) is { } match)
        {
            this.personId = match.PersonId;
            this.roles = match.Roles;
        }
    }

    // An unlinked identity is still authenticated (PersonId null); a missing or malformed sub
    // is not.
    public bool IsAuthenticated => this.subject is not null;

    public string? Provider => this.provider;

    public string? Subject => this.subject;

    public string? Email => this.principal?.FindFirstValue("email");

    // Wire claim name, since MapInboundClaims is false. A missing or unparseable value reads as
    // unverified (fail closed).
    public bool EmailVerified => bool.TryParse(this.principal?.FindFirstValue("email_verified"), out var verified) && verified;

    public string? Name => this.principal?.FindFirstValue("name");

    public PersonId? PersonId => this.personId;

    public IReadOnlyList<PersonRole> Roles => this.roles;

    public bool HasRole(PersonRole role) => this.roles.Contains(role);

    // An unparsed sub is Anonymous; a sub without '|' is a machine client (client id as subject);
    // any other sub is the person, linked or not.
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
