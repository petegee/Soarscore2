// Hand-written fake (LADR-0003 "Doubles") for the WI-5 policy and pipeline
// truth-table tests — the real ICurrentUser implementations are the Api
// layer's (HttpCurrentUser, WI-9), and what every policy reads is the port.
// The fake pins the principal shapes the truth tables walk: anonymous,
// authenticated-unlinked, competitor, organiser (and any allow-listed person,
// which is a competitor whose PersonId the competition's allow-list names —
// roles beyond the list are never read by the capture policy).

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
    // Defaults to verified (security review 2026-09-16): the shapes the
    // truth tables walk make no email-born decision, and the sign-in tests
    // that do opt out explicitly.
    bool EmailVerified = true) : ICurrentUser
{
    // The port's property type is IReadOnlyList — the positional array is the
    // fake's convenience, projected once here.
    public IReadOnlyList<PersonRole> Roles => HeldRoles ?? [];

    public bool HasRole(PersonRole role) => HeldRoles?.Contains(role) ?? false;

    // A person fake: an identity with both Provider and Subject set acts as a
    // linked/unlinked person; otherwise nobody is acting. Simple by design —
    // the truth tables only ever need the person/anonymous distinction.
    public Actor Actor => Provider is not null && Subject is not null
        ? Actor.ForPerson(PersonId, Provider, Subject)
        : Actor.Anonymous;
}
