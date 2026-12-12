// Application's one seam to "who is acting", implemented by the Api. Roles never live in
// tokens, so a grant takes effect on the next request.

using Soarscore.Domain.People;

namespace Soarscore.Application.Auth;

public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    string? Provider { get; }      // "google-oauth2", "auth0", …

    string? Subject { get; }       // IdP user id

    string? Email { get; }

    // Used to register a person on first sign-in; a name is never authorisation.
    string? Name { get; }

    // Email matching and the bootstrap grant act on this email, so the identity provider must
    // vouch for it: an unverified address is attacker-chosen.
    bool EmailVerified { get; }

    PersonId? PersonId { get; }    // null until linked

    IReadOnlyList<PersonRole> Roles { get; }

    bool HasRole(PersonRole role);

    /// <summary>
    /// Recorded on every append as provenance. On the port, not inferred from
    /// <see cref="Provider"/>, because machine detection is an Api convention.
    /// </summary>
    Actor Actor { get; }
}

/// <summary>
/// For seeder scopes only, never a request, so seeding inherits no caller's authority.
/// Authenticated Organiser with no identity link.
/// </summary>
public sealed record SystemCurrentUser : ICurrentUser
{
    public bool IsAuthenticated => true;

    public string? Provider => null;

    public string? Subject => null;

    public string? Email => null;

    public string? Name => null;

    // No email-born decisions run as the system actor, but it is not an
    // attacker either — there is no unverified claim to distrust.
    public bool EmailVerified => true;

    public PersonId? PersonId => null;

    public IReadOnlyList<PersonRole> Roles { get; init; } = [PersonRole.Organiser];

    public bool HasRole(PersonRole role) => Roles.Contains(role);

    public Actor Actor => Actor.System;
}

/// <summary>
/// The none-mode principal: unauthenticated and unlinked. Nothing consults it there; it keeps
/// the port always resolvable.
/// </summary>
public sealed record AnonymousCurrentUser : ICurrentUser
{
    public bool IsAuthenticated => false;

    public string? Provider => null;

    public string? Subject => null;

    public string? Email => null;

    public string? Name => null;

    public bool EmailVerified => false;

    public PersonId? PersonId => null;

    public IReadOnlyList<PersonRole> Roles { get; } = [];

    public bool HasRole(PersonRole role) => false;

    public Actor Actor => Actor.Anonymous;
}
