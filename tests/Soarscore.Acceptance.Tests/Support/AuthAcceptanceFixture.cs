// authentication-and-authorisation.md WI-10 — the auth-enabled acceptance
// fixture (D11): a second WebApplicationFactory<Program> whose host runs in
// Soarscore:Auth:Mode=mock, against its OWN store, next to the none-mode
// factory AcceptanceFixture owns. Existing scenarios stay on the none-mode
// instance untouched — zero churn — while the four auth features drive the
// shipped enforcement path: same JwtBearer validation, same pipeline, same
// policy table, only the issuer/signing key local (D11's point — the suite
// proves what ships).
//
// The mock config travels the only seam that reliably reaches
// Composition.Build for a WebApplication-hosted WebApplication.CreateBuilder
// app: environment variables, read by the default configuration sources when
// the deferred host build fires (AcceptanceFixture.cs's header records the
// empirical finding; this fixture sets the mock block the same way, builds
// the host by creating the client, then RESTORES every variable it touched —
// the none-mode host has long since built, and the direct-store provider
// below reads an explicit ConfigurationBuilder, so restoring is safe).
//
// The persona seeder runs at the mock host's startup, seeding each persona
// through real commands into the real store — that is the point (D11): the
// suite exercises the real grant → resolve → enforce chain. Lazy initialisa-
// tion mirrors AcceptanceFixture.EnsureInitializedAsync: whichever auth step
// runs first builds the factory, gated by a semaphore; plain facts and later
// steps reuse it.

// The Api and SeedData entry assemblies both contribute an internal,
// global-namespace `Program` to this project (both IVT this test project), so
// a bare `Program` is ambiguous (CS0433). The csproj aliases the Api
// reference as ApiAsm; the alias-qualified type below names the composition
// root's Program.
extern alias ApiAsm;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;
using Soarscore.Application;
using Soarscore.Infrastructure;
using Soarscore.SeedData;
using Testcontainers.PostgreSql;

namespace Soarscore.Acceptance.Tests.Support;

[Binding]
public static class AuthAcceptanceFixture
{
    private static PostgreSqlContainer? Container;
    private static string? SqlitePath;
    private static WebApplicationFactory<ApiAsm::Program>? Factory;
    private static ServiceProvider? StoreProvider;

    private static HttpClient? SharedClient;

    public static HttpClient Client =>
        SharedClient ?? throw new InvalidOperationException("The acceptance fixture is not initialised.");

    public static IEventStore EventStore { get; private set; } = null!;

    /// <summary>
    /// The store's own connection, chosen at initialisation — for the one
    /// acceptance write the typed event append cannot make
    /// (<see cref="StoredEventPatch"/>: bytes a store predating the removal
    /// holds). Awaiting the fixture's normal lazy initialisation first.
    /// </summary>
    public static async Task<(string ConnectionString, SoarscoreStore Store)> StoreConnectionAsync()
    {
        await EnsureInitializedAsync();
        return (StoreConnectionString, StoreKind);
    }

    private static string StoreConnectionString { get; set; } = string.Empty;

    private static SoarscoreStore StoreKind { get; set; }

    /// <summary>The server-wide request-body limit the host configures on Kestrel.</summary>
    public static long? ServerBodyLimit() =>
        (Factory ?? throw new InvalidOperationException("The acceptance fixture is not initialised."))
            .Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions>>()
            .Value.Limits.MaxRequestBodySize;

    /// <summary>The route patterns of every POST endpoint the host maps.</summary>
    public static IReadOnlyList<string> PostRoutes() =>
    [
        .. (Factory ?? throw new InvalidOperationException("The acceptance fixture is not initialised."))
            .Services.GetServices<Microsoft.AspNetCore.Routing.EndpointDataSource>()
            .SelectMany(source => source.Endpoints)
            .OfType<Microsoft.AspNetCore.Routing.RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()
                ?.HttpMethods.Contains("POST") == true)
            .Select(endpoint => endpoint.RoutePattern.RawText!),
    ];

    private static readonly SemaphoreSlim InitGate = new(1, 1);

    public static async Task EnsureInitializedAsync()
    {
        if (SharedClient is not null)
        {
            return;
        }

        await InitGate.WaitAsync(Xunit.TestContext.Current.CancellationToken);

        try
        {
            await InitialiseAsync();
        }
        finally
        {
            InitGate.Release();
        }
    }

    private static async Task InitialiseAsync()
    {
        // Idempotent under EnsureInitializedAsync's gate, mirroring
        // AcceptanceFixture.BeforeTestRunAsync's own guard: a plain [Fact]
        // may have built the fixture first — rebuilding would orphan it on a
        // second store (a second sqlite file) and leak a container.
        if (SharedClient is not null)
        {
            return;
        }

        var storeName = Environment.GetEnvironmentVariable("SOARSCORE_TEST_STORE") ?? "postgres";
        var store = storeName.ToLowerInvariant() switch
        {
            "postgres" => SoarscoreStore.Postgres,
            "sqlite" => SoarscoreStore.Sqlite,
            _ => throw new InvalidOperationException(
                $"Unknown SOARSCORE_TEST_STORE '{storeName}'. Valid values are 'postgres' and 'sqlite'."),
        };

        string connectionString;
        if (store == SoarscoreStore.Postgres)
        {
            // A second container, not a second database on AcceptanceFixture's:
            // that container is private to its class and its lifetime, and the
            // auth store must outlive no scenario the none-mode store does not.
            Container = new PostgreSqlBuilder("postgres:16-alpine").Build();
            await Container.StartAsync(Xunit.TestContext.Current.CancellationToken);
            connectionString = Container.GetConnectionString();
        }
        else
        {
            // A file, not :memory: — same reasoning as AcceptanceFixture: the
            // Api host and the direct read-side provider below must see the
            // same data, and an in-memory SQLite database is scoped to the
            // connection that opened it.
            SqlitePath = Path.Combine(Path.GetTempPath(), $"soarscore-acceptance-auth-{Guid.NewGuid():N}.db");
            connectionString = $"Data Source={SqlitePath}";
        }

        StoreConnectionString = connectionString;
        StoreKind = store;

        var touched = CaptureEnvironment(
        [
            "ConnectionStrings__Soarscore",
            "Soarscore__Store",
            "Soarscore__SeedCorpusDirectory",
            "Soarscore__Auth__Mode",
            "Soarscore__Auth__BootstrapOrganisers__0",
            "Soarscore__Auth__Mock__Audience",
            "Soarscore__Auth__Mock__SigningKey",
            "Soarscore__Auth__Mock__Personas__0__Name",
            "Soarscore__Auth__Mock__Personas__0__Email",
            "Soarscore__Auth__Mock__Personas__0__Roles__0",
            "Soarscore__Auth__Mock__Personas__1__Name",
            "Soarscore__Auth__Mock__Personas__1__Email",
            "Soarscore__Auth__Mock__Personas__1__Roles__0",
            "Soarscore__Auth__Mock__Personas__2__Name",
            "Soarscore__Auth__Mock__Personas__2__Email",
            "Soarscore__Auth__Mock__Personas__3__Name",
            "Soarscore__Auth__Mock__Personas__3__Email",
        ]);

        try
        {
            Environment.SetEnvironmentVariable("ConnectionStrings__Soarscore", connectionString);
            Environment.SetEnvironmentVariable("Soarscore__Store", storeName);
            Environment.SetEnvironmentVariable("Soarscore__SeedCorpusDirectory", SeedCorpusLocation.FindJsonDirectory());

            // D11's config shape, exercised for real: mode mock, a local
            // audience, the static signing key, and the persona set. Pete is
            // the working organiser; Tama the working competitor; FieldRig a
            // roleless person (and the email-match path); Nova is
            // bootstrap-listed with no seeded role — her first sign-in must
            // land her the Organiser role (D3), and re-signing re-grants it
            // idempotently, which keeps the Roles.feature scenarios
            // order-independent. AuthActors.Newcomer is deliberately NOT a
            // seeded persona: SigningIn.feature's creation scenarios need a
            // caller no seeder has ever turned into a person.
            //
            // Testing-environment hermeticity (CorsPreflightSmokeTests'
            // precedent): the ConfigureWebHost override — the same seam
            // WithWebHostBuilder's UseEnvironment lands on — reaches host
            // creation in time for a WebApplication.CreateBuilder app, and it
            // pins file selection to the checked-in appsettings.json — a
            // machine-local gitignored
            // appsettings.Development.json (extra dev personas) would
            // otherwise merge a longer persona array into these
            // index-addressed overrides by position, re-introducing a second
            // FieldRig that ParsePersonas refuses at boot (and leaking dev
            // Roles into FieldRig's and Nova's roleless slots even without
            // the clash).
            Environment.SetEnvironmentVariable("Soarscore__Auth__Mode", "mock");
            Environment.SetEnvironmentVariable("Soarscore__Auth__Mock__Audience", TestJwt.Audience);
            Environment.SetEnvironmentVariable("Soarscore__Auth__Mock__SigningKey", TestJwt.SigningKeyBase64);
            Environment.SetEnvironmentVariable("Soarscore__Auth__BootstrapOrganisers__0", AuthActors.Bootstrap.Email);
            Environment.SetEnvironmentVariable("Soarscore__Auth__Mock__Personas__0__Name", "Pete");
            Environment.SetEnvironmentVariable("Soarscore__Auth__Mock__Personas__0__Email", AuthActors.Organiser.Email);
            Environment.SetEnvironmentVariable("Soarscore__Auth__Mock__Personas__0__Roles__0", "Organiser");
            Environment.SetEnvironmentVariable("Soarscore__Auth__Mock__Personas__1__Name", "Tama");
            Environment.SetEnvironmentVariable("Soarscore__Auth__Mock__Personas__1__Email", AuthActors.Competitor.Email);
            Environment.SetEnvironmentVariable("Soarscore__Auth__Mock__Personas__1__Roles__0", "Competitor");
            Environment.SetEnvironmentVariable("Soarscore__Auth__Mock__Personas__2__Name", "FieldRig");
            Environment.SetEnvironmentVariable("Soarscore__Auth__Mock__Personas__2__Email", AuthActors.Unlinked.Email);
            Environment.SetEnvironmentVariable("Soarscore__Auth__Mock__Personas__3__Name", "Nova");
            Environment.SetEnvironmentVariable("Soarscore__Auth__Mock__Personas__3__Email", AuthActors.Bootstrap.Email);

            Factory = new TestingFactory();
            SharedClient = Factory.CreateClient();
        }
        finally
        {
            RestoreEnvironment(touched);
        }

        // The same read-side surface AcceptanceFixture builds: a second,
        // independent connection to the one database the Api owns, so Then
        // steps can fold an entry's stream (no GetEntry query exists yet —
        // EntryReader.cs's header). Reads only; the Api is the sole writer.
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Soarscore"] = connectionString,
            })
            .Build();
        services.AddSoarscoreInfrastructure(configuration, store);
        StoreProvider = services.BuildServiceProvider();

        EventStore = StoreProvider.GetRequiredService<IEventStore>();
    }

    [AfterTestRun]
    public static async Task AfterTestRunAsync()
    {
        SharedClient?.Dispose();
        SharedClient = null;

        if (Factory is not null)
        {
            await Factory.DisposeAsync();
            Factory = null;
        }

        if (StoreProvider is not null)
        {
            await StoreProvider.DisposeAsync();
            StoreProvider = null;
        }

        EventStore = null!;

        StoreConnectionString = string.Empty;
        StoreKind = default;

        if (Container is not null)
        {
            await Container.DisposeAsync();
            Container = null;
        }

        if (SqlitePath is not null)
        {
            foreach (var file in new[] { SqlitePath, SqlitePath + "-wal", SqlitePath + "-shm" })
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }

            SqlitePath = null;
        }
    }

    private static Dictionary<string, string?> CaptureEnvironment(IReadOnlyList<string> keys)
    {
        var captured = new Dictionary<string, string?>();
        foreach (var key in keys)
        {
            captured[key] = Environment.GetEnvironmentVariable(key);
        }

        return captured;
    }

    private static void RestoreEnvironment(Dictionary<string, string?> captured)
    {
        foreach (var (key, value) in captured)
        {
            Environment.SetEnvironmentVariable(key, value);
        }
    }

    /// <summary>The repo's frozen canonical corpus — AcceptanceFixture's copy, same mechanism.</summary>
    /// <summary>
    /// The auth-mode factory, configured through ConfigureWebHost — the same
    /// configuration point WithWebHostBuilder's UseEnvironment lambda lands on
    /// (the base constructor wires its _configuration delegate to this
    /// virtual) — minus the throwaway seed instance the
    /// new WebApplicationFactory().WithWebHostBuilder(...) shape leaves
    /// undisposed (CA2000). The seed cannot be disposed separately: .NET 10's
    /// parent DisposeAsync recursively disposes the derived factory it
    /// returned, so the suite's factory would die with it.
    /// </summary>
    private sealed class TestingFactory : WebApplicationFactory<ApiAsm::Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.UseEnvironment("Testing");
    }
}
