// End-to-end CORS pins over real HTTP: a misconfigured policy fails silently in the browser.
// ApiAsm aliases the Api reference, since SeedData also contributes a global `Program` (CS0433).
extern alias ApiAsm;
using System.Net;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.Acceptance.Tests;

[Collection(ProcessEnvironmentGroup.Name)]
public sealed class CorsPreflightSmokeTests
{
    private const string SpaOrigin = "http://localhost:5173";

    [Fact]
    public async Task Preflight_from_a_configured_origin_is_allowed_and_echoes_the_origin()
    {
        var (factory, dbPath) = await FactoryAsync(("Soarscore:Cors:Origins:0", SpaOrigin));
        try
        {
            var client = factory.CreateClient();

            using var request = Preflight("/class-definitions");
            var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

            response.StatusCode.Should().Be(HttpStatusCode.NoContent);
            response.Headers.GetValues("Access-Control-Allow-Origin").Should().ContainSingle()
                .Which.Should().Be(SpaOrigin);
        }
        finally
        {
            await factory.DisposeAsync();
            DeleteDatabase(dbPath);
        }
    }

    [Fact]
    public async Task A_simple_get_from_a_configured_origin_carries_the_allow_origin_header()
    {
        var (factory, dbPath) = await FactoryAsync(("Soarscore:Cors:Origins:0", SpaOrigin));
        try
        {
            var client = factory.CreateClient();

            using var request = new HttpRequestMessage(HttpMethod.Get, "/class-definitions");
            request.Headers.Add("Origin", SpaOrigin);
            var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Headers.GetValues("Access-Control-Allow-Origin").Should().ContainSingle()
                .Which.Should().Be(SpaOrigin);
        }
        finally
        {
            await factory.DisposeAsync();
            DeleteDatabase(dbPath);
        }
    }

    [Fact]
    public async Task With_no_origins_configured_no_cors_headers_are_added()
    {
        // An explicit empty value pins "no origins" against an ambient SOARSCORE_CORS_ORIGINS.
        var (factory, dbPath) = await FactoryAsync(("SOARSCORE_CORS_ORIGINS", ""));
        try
        {
            var client = factory.CreateClient();

            using var request = new HttpRequestMessage(HttpMethod.Get, "/class-definitions");
            request.Headers.Add("Origin", SpaOrigin);
            var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
        }
        finally
        {
            await factory.DisposeAsync();
            DeleteDatabase(dbPath);
        }
    }

    [Fact]
    public async Task The_SOARSCORE_CORS_ORIGINS_alias_is_honoured_comma_separated()
    {
        const string otherOrigin = "https://ndcscore.example";
        var (factory, dbPath) = await FactoryAsync(("SOARSCORE_CORS_ORIGINS", $"{SpaOrigin},{otherOrigin}"));
        try
        {
            var client = factory.CreateClient();

            using var allowedRequest = Preflight("/class-definitions", otherOrigin);
            var allowed = await client.SendAsync(allowedRequest, TestContext.Current.CancellationToken);
            using var disallowedRequest = Preflight("/class-definitions", "https://stranger.example");
            var disallowed = await client.SendAsync(disallowedRequest, TestContext.Current.CancellationToken);

            allowed.Headers.GetValues("Access-Control-Allow-Origin").Should().ContainSingle()
                .Which.Should().Be(otherOrigin);
            disallowed.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
        }
        finally
        {
            await factory.DisposeAsync();
            DeleteDatabase(dbPath);
        }
    }

    [Fact]
    public async Task An_unhandled_query_failure_is_a_readable_500_that_still_carries_the_allow_origin_header()
    {
        var (factory, dbPath) = await FactoryAsync(
            services => services.AddSingleton<ICompetitionsQuery, ThrowingCompetitionsQuery>(),
            ("Soarscore:Cors:Origins:0", SpaOrigin));
        try
        {
            var client = factory.CreateClient();

            using var request = new HttpRequestMessage(HttpMethod.Get, "/competitions");
            request.Headers.Add("Origin", SpaOrigin);
            var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

            response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
            response.Headers.GetValues("Access-Control-Allow-Origin").Should().ContainSingle()
                .Which.Should().Be(SpaOrigin);
            response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        }
        finally
        {
            await factory.DisposeAsync();
            DeleteDatabase(dbPath);
        }
    }

    private sealed class ThrowingCompetitionsQuery : ICompetitionsQuery
    {
        public Task<IReadOnlyList<CompetitionSummary>> SearchAsync(DateOnly? onOrAfter, string? classContentHash, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");

        public Task<CapturePolicy?> FindCapturePolicyAsync(CompetitionId competitionRef, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");

        public Task<CompetitorLookup?> FindCompetitorForPersonAsync(CompetitionId competitionRef, PersonId personId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");

        public Task<IReadOnlyList<CompetitionCompetitorRow>> FindCompetitorRowsForPersonAsync(PersonId personId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");
    }

    private static HttpRequestMessage Preflight(string path, string? origin = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, path);
        request.Headers.Add("Origin", origin ?? SpaOrigin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        return request;
    }

    /// <summary>
    /// A standalone factory on a throwaway SQLite file, in Testing so that a local Development file
    /// cannot leak origins. The caller disposes the factory, then deletes the database.
    /// </summary>
    private static async Task<(WebApplicationFactory<ApiAsm::Program> Factory, string DbPath)> FactoryAsync(
        params (string Key, string Value)[] settings) =>
        await FactoryAsync(null, settings);

    private static async Task<(WebApplicationFactory<ApiAsm::Program> Factory, string DbPath)> FactoryAsync(
        Action<IServiceCollection>? configureServices, params (string Key, string Value)[] settings)
    {
        // The shared fixtures set process-wide auth variables while initialising; a host built in that
        // window boots half-configured.
        await AcceptanceFixture.EnsureInitializedAsync();
        await AuthAcceptanceFixture.EnsureInitializedAsync();

        var dbPath = Path.Combine(
            Path.GetTempPath(), $"soarscore-cors-{Guid.NewGuid():N}.db");

        // Hierarchical Cors origin overrides merge by index, so only clearing the environment works.
        // Scoped to this prefix, which the shared fixtures never set.
        foreach (System.Collections.DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            if (entry.Key is string key
                && key.StartsWith("Soarscore__Cors__Origins", StringComparison.OrdinalIgnoreCase))
            {
                Environment.SetEnvironmentVariable(key, null);
            }
        }

        return (new CorsSmokeFactory(dbPath, settings, configureServices), dbPath);
    }

    /// <summary>
    /// Configured via ConfigureWebHost: WithWebHostBuilder leaves a seed factory undisposed (CA2000),
    /// and disposing it would dispose the derived one too.
    /// </summary>
    private sealed class CorsSmokeFactory(string dbPath, (string Key, string Value)[] settings, Action<IServiceCollection>? configureServices)
        : WebApplicationFactory<ApiAsm::Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Soarscore:Store", "sqlite");
            builder.UseSetting("ConnectionStrings:Soarscore", $"Data Source={dbPath}");
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            if (configureServices is not null)
            {
                builder.ConfigureTestServices(configureServices);
            }
        }
    }

    private static void DeleteDatabase(string dbPath)
    {
        try
        {
            if (File.Exists(dbPath))
                File.Delete(dbPath);
        }
        catch (IOException)
        {
            // best effort — a leftover temp file is not a test failure
        }
    }
}
