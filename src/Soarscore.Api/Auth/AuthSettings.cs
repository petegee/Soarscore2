// Auth mode is validated once at build, so a bad or unsafe setup crashes at boot instead of
// running a silently open or mock-keyed API.

using System.Diagnostics;
using Soarscore.Domain.People;

namespace Soarscore.Api.Auth;

internal enum AuthMode
{
    None,
    Mock,
    Oidc,
}

internal sealed record AuthSettings
{
    public required AuthMode Mode { get; init; }

    // Config-listed emails whose holders become Organiser at sign-in or link time; empty by default.
    public required IReadOnlyList<string> BootstrapOrganisers { get; init; }

    public string? Domain { get; init; }

    public string? Audience { get; init; }

    // The static signing key (base64-decoded), honoured under "oidc" too.
    public byte[]? StaticSigningKey { get; init; }

    // Non-null only under "mock": the persona set the seeder provisions.
    public MockAuthOptions? Mock { get; init; }

    public static AuthSettings From(IConfiguration configuration, bool isProduction)
    {
        var rawMode = configuration["Soarscore:Auth:Mode"];
        var mode = rawMode switch
        {
            null or "" or "none" => AuthMode.None,
            "mock" => AuthMode.Mock,
            "oidc" => AuthMode.Oidc,
            _ => throw new InvalidOperationException(
                $"Soarscore:Auth:Mode '{rawMode}' is not one of none | mock | oidc — fix the configuration; the composition refuses to guess."),
        };
        if (isProduction && mode != AuthMode.Oidc)
        {
            var shownMode = rawMode is null or "" ? "not set" : $"'{rawMode}'";
            throw new InvalidOperationException(
                $"Soarscore:Auth:Mode is {shownMode} — "
                + "Production refuses every mode but \"oidc\" (authentication-and-authorisation.md D8): "
                + "a release deployment that wanted to dodge auth gets this loud crash, not a silently open or mock-keyed API.");
        }

        // The static key's material ships in this repo, so Production refuses it under "oidc":
        // anyone with the repo could mint tokens for arbitrary identities.
        if (isProduction && mode == AuthMode.Oidc
            && !string.IsNullOrWhiteSpace(configuration["Soarscore:Auth:Mock:SigningKey"]))
        {
            throw new InvalidOperationException(
                "Soarscore:Auth:Mock:SigningKey is set under mode \"oidc\" — the static key is a test/dev "
                + "pinning mechanism whose material ships in this repo, so validating Production tokens "
                + "against it means anyone with the repo can mint arbitrary identities. Production refuses "
                + "it (authentication-and-authorisation.md D8, security review 2026-09-16).");
        }

        var bootstrap = configuration.GetSection("Soarscore:Auth:BootstrapOrganisers").Get<string[]>() ?? [];

        return mode switch
        {
            AuthMode.None => new AuthSettings { Mode = mode, BootstrapOrganisers = bootstrap },
            AuthMode.Mock => MockAuth(configuration, bootstrap),
            AuthMode.Oidc => OidcAuth(configuration, bootstrap),
            _ => throw new UnreachableException(),
        };
    }

    private static AuthSettings MockAuth(IConfiguration configuration, IReadOnlyList<string> bootstrap)
    {
        var signingKey = ParseSigningKey(
            configuration["Soarscore:Auth:Mock:SigningKey"],
            "Soarscore:Auth:Mock:SigningKey is missing — mock mode validates tokens with this static key "
            + "(authentication-and-authorisation.md D8/D11).");
        var audience = RequireValue(
            configuration["Soarscore:Auth:Mock:Audience"],
            "Soarscore:Auth:Mock:Audience is missing — mock mode pins the persona tokens' audience to it (D11).");

        return new AuthSettings
        {
            Mode = AuthMode.Mock,
            BootstrapOrganisers = bootstrap,
            Audience = audience,
            StaticSigningKey = signingKey,
            Mock = new MockAuthOptions(audience, signingKey, ParsePersonas(configuration)),
        };
    }

    private static AuthSettings OidcAuth(IConfiguration configuration, IReadOnlyList<string> bootstrap)
    {
        var domain = RequireValue(
            configuration["Soarscore:Auth:Domain"],
            "Soarscore:Auth:Domain is missing — under mode \"oidc\" the API validates tokens against the "
            + "identity provider's domain (authentication-and-authorisation.md D8).");
        var audience = RequireValue(
            configuration["Soarscore:Auth:Audience"],
            "Soarscore:Auth:Audience is missing — under mode \"oidc\" the API validates the token's "
            + "audience claim against it (authentication-and-authorisation.md D8).");

        // A static key under "oidc" pins the validation parameters (no metadata retrieval);
        // without one JwtBearer does normal Authority discovery.
        var rawStaticKey = configuration["Soarscore:Auth:Mock:SigningKey"];
        var staticKey = string.IsNullOrWhiteSpace(rawStaticKey)
            ? null
            : ParseSigningKey(rawStaticKey, "Soarscore:Auth:Mock:SigningKey is not a usable static key");

        return new AuthSettings
        {
            Mode = AuthMode.Oidc,
            BootstrapOrganisers = bootstrap,
            Domain = domain,
            Audience = audience,
            StaticSigningKey = staticKey,
        };
    }

    private static byte[] ParseSigningKey(string? raw, string failure)
    {
        if (raw is not { Length: > 0 })
        {
            throw new InvalidOperationException(failure);
        }

        byte[] key;
        try
        {
            key = Convert.FromBase64String(raw);
        }
        catch (FormatException ex)
        {
            throw new InvalidOperationException($"{failure}: the value is not valid base64.", ex);
        }

        return key.Length >= 32
            ? key
            : throw new InvalidOperationException(
                $"{failure}: the decoded key is {key.Length} bytes — HS256 needs at least 32 (256 bits).");
    }

    // Every persona is validated here (name, email, known roles, unique slug) so a config typo
    // fails at boot rather than mid-seed.
    private static List<MockPersona> ParsePersonas(IConfiguration configuration)
    {
        var section = configuration.GetSection("Soarscore:Auth:Mock:Personas");
        var personas = new List<MockPersona>();

        foreach (var persona in section.GetChildren())
        {
            var name = RequireValue(persona["Name"], $"Soarscore:Auth:Mock:Personas[{persona.Key}].Name is missing.");
            var email = RequireValue(persona["Email"], $"Soarscore:Auth:Mock:Personas[{persona.Key}].Email is missing.");

            var roles = new List<PersonRole>();
            foreach (var roleValue in persona.GetSection("Roles").GetChildren().Select(role => role.Value))
            {
                if (!Enum.TryParse(roleValue, ignoreCase: true, out PersonRole parsed))
                {
                    throw new InvalidOperationException(
                        $"Soarscore:Auth:Mock:Personas[{persona.Key}].Roles has '{roleValue}' — not a PersonRole "
                        + "(Competitor | Organiser).");
                }

                roles.Add(parsed);
            }

            personas.Add(new MockPersona(name, email, roles));
        }

        var duplicated = personas.Select(p => p.Slug).GroupBy(slug => slug).FirstOrDefault(group => group.Count() > 1);
        if (duplicated is { } clash)
        {
            throw new InvalidOperationException(
                $"Two configured personas derive the same slug '{clash.Key}' — the identity link (provider \"mock\", "
                + "subject = slug) must be unique. Rename one of the personas.");
        }

        return personas;
    }

    private static string RequireValue(string? value, string failure) =>
        string.IsNullOrWhiteSpace(value) ? throw new InvalidOperationException(failure) : value;
}
