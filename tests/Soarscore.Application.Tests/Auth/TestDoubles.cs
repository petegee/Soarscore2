// Fake ICurrentUser for the policy truth tables: anonymous, unlinked, competitor and organiser.
// An allow-listed person is a competitor whose PersonId the competition's list names.

using Soarscore.Application.Auth;
using Soarscore.Domain.People;

namespace Soarscore.Application.Tests.Auth;

internal sealed record FakeCurrentUser(
    bool IsAuthenticated = false,
    PersonId? PersonId = null,
    PersonRole[]? HeldRoles = null,
    string? Provider = null,
    string? Subject = null,
    string? Email = null,
    string? Name = null,
    // Verified by default; sign-in tests that need otherwise opt out.
    bool EmailVerified = true) : ICurrentUser
{
    // The port's property type is IReadOnlyList — the positional array is the
    // fake's convenience, projected once here.
    public IReadOnlyList<PersonRole> Roles => HeldRoles ?? [];

    public bool HasRole(PersonRole role) => HeldRoles?.Contains(role) ?? false;

    // A person only when both Provider and Subject are set; otherwise nobody is acting.
    public Actor Actor => Provider is not null && Subject is not null
        ? Actor.ForPerson(PersonId, Provider, Subject)
        : Actor.Anonymous;
}
