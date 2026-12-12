// The mock issuer and persona set, built only under mode "mock"; Production refuses that mode.

using System.Diagnostics.CodeAnalysis;
using Soarscore.Domain.People;

namespace Soarscore.Api.Auth;

/// <summary>
/// One dev persona, seeded through the real command path. Roles are never claims, even in mock.
/// </summary>
internal sealed record MockPersona(string Name, string Email, IReadOnlyList<PersonRole> Roles)
{
    // One derivation feeds both the seeded identity link and the token's "mock|<slug>" sub, so it
    // is stable across boots. CA1308: dev-only slug, compared exactly on both sides.
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "URL-slug aesthetic for dev-only mock persona tokens; the slug is derived deterministically and matched exactly on both minting and resolution sides, so no security decision rests on casing.")]
    public string Slug { get; } = Name.ToLowerInvariant().Replace(' ', '-');
}

internal sealed record MockAuthOptions(string Audience, byte[] SigningKey, IReadOnlyList<MockPersona> Personas)
{
    /// <summary>
    /// Issuer shared by mock token minting and validation.
    /// </summary>
    public const string Issuer = "https://soarscore.mock";
}
