// Mock tokens carry sub/email/name/email_verified but never roles. email_verified is true so
// mock sign-ins exercise the verified path.

using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Soarscore.Api.Auth;

internal static class MockTokens
{
    public static string Mint(MockAuthOptions options, MockPersona persona, DateTimeOffset now) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = MockAuthOptions.Issuer,
            Audience = options.Audience,
            IssuedAt = now.UtcDateTime,
            Expires = now.UtcDateTime.AddDays(30),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(options.SigningKey),
                SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", $"mock|{persona.Slug}"),
                new Claim("email", persona.Email),
                new Claim("name", persona.Name),
                new Claim("email_verified", "true"),
            ]),
        });
}
