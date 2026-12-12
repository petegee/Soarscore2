// Mints acceptance tokens with the mock-mode host's HS256 key and issuer; roles never ride them.
// The issuer is restated because MockAuthOptions.Issuer is internal to the Api.

using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Soarscore.Acceptance.Tests.Support;

/// <summary>The personas the auth-mode fixture seeds, and the machine actor.</summary>
public sealed record AuthPersona(string Slug, string Name, string Email)
{
    public override string ToString() => Slug;
}

public static class AuthActors
{
    /// <summary>D12: the machine actor's sub is the bare client id — no | separator.</summary>
    public const string MachineClientId = "field-clock-rig";

    public static readonly AuthPersona Organiser = new("pete", "Pete", "pete@example.org");
    public static readonly AuthPersona Competitor = new("tama", "Tama", "tama@example.org");
    public static readonly AuthPersona Unlinked = new("fieldrig", "FieldRig", "rig@example.org");
    public static readonly AuthPersona Bootstrap = new("nova", "Nova", "nova@example.org");
}

public static class TestJwt
{
    // MockAuthOptions.Issuer (Soarscore.Api.Auth, internal) pins this exact
    // string; the mock-mode host and these tokens agree by construction.
    public const string Issuer = "https://soarscore.mock";

    public const string Audience = "soarscore-acceptance";

    /// <summary>A fixed >= 32-byte key, base64 — the same value the fixture config carries.</summary>
    public static readonly string SigningKeyBase64 =
        Convert.ToBase64String(Enumerable.Range(1, 64).Select(i => (byte)i).ToArray());

    public static string ForPerson(AuthPersona persona)
    {
        ArgumentNullException.ThrowIfNull(persona);

        return Mint($"mock|{persona.Slug}", persona.Email, persona.Name);
    }

    /// <summary>A token for an identity the seeder has never seen, so a sign-in scenario can assert
    /// that a person is created.</summary>
    public static string ForIdentity(string sub, string? email, string? name) => Mint(sub, email, name);

    /// <summary>A second IdP's token for the same human: different provider/subject, same email (D5's email-match arm).</summary>
    public static string ForSecondProvider(AuthPersona persona)
    {
        ArgumentNullException.ThrowIfNull(persona);

        return Mint($"google-oauth2|{persona.Slug}-alt", persona.Email, persona.Name);
    }

    /// <summary>A token with an unverified email: linking, creation and the bootstrap grant must
    /// refuse it with auth.signIn.emailNotVerified.</summary>
    public static string ForIdentityWithoutVerifiedEmail(string sub, string? email, string? name) =>
        Mint(sub, email, name, emailVerified: false);

    public static string ForMachine() => Mint(AuthActors.MachineClientId, null, AuthActors.MachineClientId);

    /// <summary>A machine token for an ad-hoc client id — sub without | (D12).</summary>
    public static string ForMachine(string clientId) => Mint(clientId, null, clientId);

    private static string Mint(string sub, string? email, string? name, bool emailVerified = true)
    {
        var claims = new List<Claim> { new("sub", sub) };
        if (email is not null)
        {
            claims.Add(new Claim("email", email));
        }

        claims.Add(new Claim("email_verified", emailVerified ? "true" : "false"));

        if (name is not null)
        {
            claims.Add(new Claim("name", name));
        }

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            IssuedAt = DateTime.UtcNow,
            Expires = DateTime.UtcNow.AddDays(1),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Convert.FromBase64String(SigningKeyBase64)),
                SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(claims),
        });
    }
}
