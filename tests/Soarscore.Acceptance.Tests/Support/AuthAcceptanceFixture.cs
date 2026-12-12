// Second WebApplicationFactory in Auth:Mode=mock against its own store, so the auth features drive the shipped JwtBearer
// enforcement path with only the issuer and key local. Both Program types are ambiguous (CS0433), hence the ApiAsm alias.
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
    /// The store's own connection, for the one acceptance write the typed event append cannot make
    /// (<see cref="StoredEventPatch"/>). Awaits the fixture's lazy initialisation first.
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
        // Idempotent under the initialisation gate: a plain [Fact] may have built the fixture first, and rebuilding
        // would orphan a second store and leak a container.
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
            // A second container: the none-mode container is private to its class and lifetime.
            Container = new PostgreSqlBuilder("postgres:16-alpine").Build();
            await Container.StartAsync(Xunit.TestContext.Current.CancellationToken);
            connectionString = Container.GetConnectionString();
        }
        else
        {
            // A file, not :memory: — the Api host and the direct read-side provider must see the same data, and an
            // in-memory SQLite database is scoped to the connection that opened it.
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

            // Pete is the working organiser, Tama the working competitor, FieldRig roleless, Nova bootstrap-listed; Newcomer is unseeded.
            // The Testing environment pins appsettings.json so a local Development file cannot merge extra personas by position.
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

        // A second, independent connection to the Api's database so Then steps can fold an entry's stream. Reads only;
        // the Api is the sole writer.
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

    /// <summary>
    /// The auth-mode factory via ConfigureWebHost, minus the throwaway seed instance WithWebHostBuilder leaves undisposed (CA2000);
    /// the seed cannot be disposed separately because the parent's DisposeAsync disposes the derived factory.
    /// </summary>
    private sealed class TestingFactory : WebApplicationFactory<ApiAsm::Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.UseEnvironment("Testing");
    }
}
