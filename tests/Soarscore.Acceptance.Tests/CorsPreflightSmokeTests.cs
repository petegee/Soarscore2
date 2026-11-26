// kanban/completed/cors-for-ndcscore-spa.md WI-3. CORS smoke tests: the
// NdcScore companion SPA (~/Source/NdcScore) is a pure web client of this API —
// no BFF — so a misconfigured CORS policy is a silent, browser-side failure
// every organiser would hit at home with nothing in any server log. These
// facts pin the contract end to end over real HTTP, each against its own
// standalone SQLite factory (no Docker, no shared AcceptanceFixture state —
// CORS is a per-deployment configuration, and these tests are exactly that
// configuration's behaviour):
//   1. preflight from a configured origin → 204 with the origin echoed;
//   2. a simple GET from a configured origin carries Access-Control-Allow-Origin;
//   3. no origins configured → no CORS headers even with an Origin header
//      (default-off, byte-identical to the pre-CORS behaviour);
//   4. the SOARSCORE_CORS_ORIGINS flat env alias resolves, comma-separated.

// The Api and SeedData entry assemblies both contribute an internal,
// global-namespace `Program` to this project (both IVT this test project), so
// a bare `Program` is ambiguous (CS0433). The csproj aliases the Api
// reference as ApiAsm; the alias-qualified type below names the composition
// root's Program.
extern alias ApiAsm;
using System.Net;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Soarscore.Acceptance.Tests.Support;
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
        // The empty alias is explicit, not incidental: it pins "no origins"
        // against an ambient SOARSCORE_CORS_ORIGINS on the running machine,
        // the same leak the Testing environment below pins shut for the
        // gitignored appsettings.Development.json.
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

    private static HttpRequestMessage Preflight(string path, string? origin = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, path);
        request.Headers.Add("Origin", origin ?? SpaOrigin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        return request;
    }

    /// <summary>
    /// <para>A standalone factory per fact, on its own throwaway SQLite file —
    /// explicit store settings rather than SOARSCORE_TEST_STORE, because these
    /// tests are about composition configuration, not about which store the
    /// scenario suite chose for this run. The seed-corpus hosted service runs
    /// here too and costs a moment per factory; that is the price of testing
    /// the real Build, not a mock of it. The caller owns both the factory and
    /// the file: dispose the factory, then DeleteDatabase.</para>
    /// <para>CORS hermeticity: the factory boots in the Testing environment, never
    /// Development, so a machine-local gitignored appsettings.Development.json
    /// (the dev's SPA origin) can never leak origins into these facts — every
    /// fact states its origins explicitly through settings, and anything
    /// unstated is empty (appsettings.json ships Origins: []). Your local
    /// Development file stays exactly as it is.</para>
    /// </summary>
    private static async Task<(WebApplicationFactory<ApiAsm::Program> Factory, string DbPath)> FactoryAsync(
        params (string Key, string Value)[] settings)
    {
        // The shared fixtures set process-wide Soarscore__Auth__* variables
        // while they initialise lazily; building a host in that window boots it
        // with auth active (401) or half-configured. Once initialised they
        // never touch the environment again.
        await AcceptanceFixture.EnsureInitializedAsync();
        await AuthAcceptanceFixture.EnsureInitializedAsync();

        var dbPath = Path.Combine(
            Path.GetTempPath(), $"soarscore-cors-{Guid.NewGuid():N}.db");

        // Ambient hierarchical overrides for the origins array itself
        // (Soarscore__Cors__Origins__*) merge by index into the array binding,
        // so unlike the flat alias they cannot be neutralised with a
        // UseSetting — the process environment is the only lever. Scoped to
        // this prefix: the suite's shared fixtures use Soarscore__Store /
        // SeedCorpusDirectory / Auth keys, never Cors ones.
        foreach (System.Collections.DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            if (entry.Key is string key
                && key.StartsWith("Soarscore__Cors__Origins", StringComparison.OrdinalIgnoreCase))
            {
                Environment.SetEnvironmentVariable(key, null);
            }
        }

        return (new CorsSmokeFactory(dbPath, settings), dbPath);
    }

    /// <summary>
    /// The standalone factory itself, configured through ConfigureWebHost —
    /// the same configuration point WithWebHostBuilder's lambda lands on (the
    /// base constructor wires its _configuration delegate to this virtual) —
    /// minus the throwaway seed instance the
    /// new WebApplicationFactory().WithWebHostBuilder(...) shape leaves
    /// undisposed (CA2000). The seed cannot be disposed separately: .NET 10's
    /// parent DisposeAsync recursively disposes the derived factory it
    /// returned, so the fact's factory would die with it.
    /// </summary>
    private sealed class CorsSmokeFactory(string dbPath, (string Key, string Value)[] settings)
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
