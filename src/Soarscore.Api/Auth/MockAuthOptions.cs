// The mock issuer + persona set — authentication-and-authorisation.md WI-9
// (D11). Produced by AuthSettings only under Soarscore:Auth:Mode=mock and
// registered as a singleton for the persona seeder host. Production never
// sees one (D8 refuses mock before this type could exist).

using System.Diagnostics.CodeAnalysis;
using Soarscore.Domain.People;

namespace Soarscore.Api.Auth;

/// <summary>
/// One dev persona: a person, an identity link (provider "mock", subject = the
/// slug) and the roles to grant — seeded at startup via the real command path,
/// so switching personas locally exercises the real grant → resolve → enforce
/// chain (D11). Roles are never claims, not even in mock.
/// </summary>
internal sealed record MockPersona(string Name, string Email, IReadOnlyList<PersonRole> Roles)
{
    // The persona's identity subject: the seeded identity link is
    // (provider "mock", subject = slug) and the persona token's sub is
    // "mock|<slug>" — one derivation feeding both sides of the resolution.
    // Stable across boots, which is what makes re-running the seeder find
    // the personas it seeded last time. Duplicated slugs are refused by
    // AuthSettings at boot.
    // CA1308 is deliberate: the slug is a URL-safe aesthetic derivation for
    // mock persona tokens (dev-only); it is compared exactly against the same
    // derivation on both the minting and the resolution side, so casing never
    // affects a security decision.
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "URL-slug aesthetic for dev-only mock persona tokens; the slug is derived deterministically and matched exactly on both minting and resolution sides, so no security decision rests on casing.")]
    public string Slug { get; } = Name.ToLowerInvariant().Replace(' ', '-');
}

internal sealed record MockAuthOptions(string Audience, byte[] SigningKey, IReadOnlyList<MockPersona> Personas)
{
    /// <summary>
    /// The local issuer mock tokens carry and the mock JwtBearer validation
    /// pins — the one string both the seeder's minting and the validation
    /// agree on. WI-10's TestJwt mints against the same constants, which is
    /// what makes mock and the acceptance suite the same mechanism (D11).
    /// </summary>
    public const string Issuer = "https://soarscore.mock";
}
