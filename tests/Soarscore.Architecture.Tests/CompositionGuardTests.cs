// The Production auth guard: any mode but "oidc" crashes at boot naming Soarscore:Auth:Mode,
// and so does a mock signing key. No store is opened; the guard throws before one is built.

using AwesomeAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Soarscore.Api;
using Xunit;

namespace Soarscore.ArchitectureTests;

public sealed class CompositionGuardTests
{
    // Marten never opens this fake connection at build time; sqlite/Fisher is
    // constructed eagerly and would turn the positive oidc case into a store test.
    private const string StoreArgs =
        "--Soarscore:Store=postgres --ConnectionStrings:Soarscore=Host=127.0.0.1;Port=1;Database=archtest;Username=archtest;Password=archtest";

    // The dev key appsettings.Development.json ships: a real base64 key of at least 32 bytes.
    private const string DevSigningKey =
        "CWXAris6K9JZ7Jl0Yndf0RyozBB3jkfdjpuWjnLvx4LmQaKc6GijFxPkBlYj7Xpk";

    [Fact]
    public void Production_refuses_an_unset_auth_mode()
    {
        var boot = () => Composition.Build(
            ("--environment=Production " + StoreArgs).Split(' '));

        boot.Should().Throw<InvalidOperationException>()
            .WithMessage("*Soarscore:Auth:Mode*");
    }

    [Fact]
    public void Production_refuses_none_mode()
    {
        var boot = () => Composition.Build(
            ("--environment=Production --Soarscore:Auth:Mode=none " + StoreArgs).Split(' '));

        boot.Should().Throw<InvalidOperationException>()
            .WithMessage("*Soarscore:Auth:Mode*");
    }

    [Fact]
    public void Production_refuses_mock_mode()
    {
        var boot = () => Composition.Build(
            ("--environment=Production --Soarscore:Auth:Mode=mock "
             + "--Soarscore:Auth:Mock:SigningKey=Qu1Yb2FkcHdkcmFzc2lzdHM9Cg== " + StoreArgs).Split(' '));

        boot.Should().Throw<InvalidOperationException>()
            .WithMessage("*Soarscore:Auth:Mode*");
    }

    [Fact]
    public void Production_allows_oidc()
    {
        // The only Production-legal mode — and it boots without a live IdP:
        // JwtBearer's Authority discovery is per-request, never at Build.
        var boot = () => Composition.Build(
            ("--environment=Production --Soarscore:Auth:Mode=oidc "
             + "--Soarscore:Auth:Domain=example.eu.auth0.com --Soarscore:Auth:Audience=soarscore-api "
             + StoreArgs).Split(' '));

        boot.Should().NotThrow();
    }

    [Fact]
    public void Production_refuses_oidc_pinned_to_the_static_signing_key()
    {
        // The static key ships in this repo, so a Production deployment that inherited it would
        // let any reader mint valid tokens for arbitrary identities, even in oidc mode.
        var boot = () => Composition.Build(
            ("--environment=Production --Soarscore:Auth:Mode=oidc "
             + "--Soarscore:Auth:Domain=example.eu.auth0.com --Soarscore:Auth:Audience=soarscore-api "
             + $"--Soarscore:Auth:Mock:SigningKey={DevSigningKey} " + StoreArgs).Split(' '));

        boot.Should().Throw<InvalidOperationException>()
            .WithMessage("*Soarscore:Auth:Mock:SigningKey*");
    }

    [Fact]
    public void Development_boots_oidc_pinned_to_the_static_signing_key()
    {
        // The pinned configuration Production refuses boots in Development and still pins.
        // The explicit SigningKey makes the test independent of the content root.
        var app = Composition.Build(
            ("--environment=Development --Soarscore:Auth:Mode=oidc "
             + "--Soarscore:Auth:Domain=example.eu.auth0.com --Soarscore:Auth:Audience=soarscore-api "
             + $"--Soarscore:Auth:Mock:SigningKey={DevSigningKey} " + StoreArgs).Split(' '));

        var jwt = app.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme).TokenValidationParameters;

        jwt.ValidIssuer.Should().Be("https://example.eu.auth0.com/");
        jwt.ValidAudience.Should().Be("soarscore-api");
        jwt.IssuerSigningKey.Should().BeOfType<SymmetricSecurityKey>()
            .Which.Key.Should().Equal(Convert.FromBase64String(DevSigningKey));
    }

    [Fact]
    public void Oidc_refuses_a_missing_domain_or_audience()
    {
        var missingBoth = () => Composition.Build(
            ("--environment=Development --Soarscore:Auth:Mode=oidc " + StoreArgs).Split(' '));

        missingBoth.Should().Throw<InvalidOperationException>()
            .WithMessage("*Soarscore:Auth:Domain*");

        var missingAudience = () => Composition.Build(
            ("--environment=Development --Soarscore:Auth:Mode=oidc --Soarscore:Auth:Domain=example.eu.auth0.com "
             + StoreArgs).Split(' '));

        missingAudience.Should().Throw<InvalidOperationException>()
            .WithMessage("*Soarscore:Auth:Audience*");
    }

    [Fact]
    public void Mock_refuses_a_missing_signing_key()
    {
        var boot = () => Composition.Build(
            ("--environment=Development --Soarscore:Auth:Mode=mock "
             + "--Soarscore:Auth:Mock:SigningKey= " + StoreArgs).Split(' '));

        boot.Should().Throw<InvalidOperationException>()
            .WithMessage("*Soarscore:Auth:Mock:SigningKey*");
    }

    [Fact]
    public void Mock_refuses_a_short_signing_key()
    {
        var boot = () => Composition.Build(
            ("--environment=Development --Soarscore:Auth:Mode=mock "
             + "--Soarscore:Auth:Mock:SigningKey=dG9vLXNob3J0Cg== " + StoreArgs).Split(' '));

        boot.Should().Throw<InvalidOperationException>()
            .WithMessage("*at least 32*");
    }

    [Fact]
    public void Mock_refuses_a_non_base64_signing_key()
    {
        var boot = () => Composition.Build(
            ("--environment=Development --Soarscore:Auth:Mode=mock "
             + "--Soarscore:Auth:Mock:SigningKey=not!base64 " + StoreArgs).Split(' '));

        boot.Should().Throw<InvalidOperationException>()
            .WithMessage("*not valid base64*")
            .WithInnerException<FormatException>();
    }

    [Fact]
    public void An_unknown_mode_value_refuses_to_boot()
    {
        var boot = () => Composition.Build(
            ("--environment=Development --Soarscore:Auth:Mode=winging-it " + StoreArgs).Split(' '));

        boot.Should().Throw<InvalidOperationException>()
            .WithMessage("*Soarscore:Auth:Mode*");
    }
}
