// One store per run (SOARSCORE_TEST_STORE: postgres by default, or sqlite), reached over HTTP and directly.
// ApiAsm aliases the Api, whose global `Program` clashes with SeedData's.
extern alias ApiAsm;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;
using Soarscore.Application;
using Soarscore.Application.Queries.Entries;
using Soarscore.Infrastructure;
using Soarscore.SeedData;
using Testcontainers.PostgreSql;

namespace Soarscore.Acceptance.Tests.Support;

[Binding]
public static class AcceptanceFixture
{
    private static PostgreSqlContainer? Container;
    private static string? SqlitePath;
    private static WebApplicationFactory<ApiAsm::Program>? Factory;
    private static ServiceProvider? StoreProvider;

    private static HttpClient? SharedClient;

    public static HttpClient Client =>
        SharedClient ?? throw new InvalidOperationException("The acceptance fixture is not initialised.");

    public static IEventStore EventStore { get; private set; } = null!;

    public static IEntryQuery EntryQuery { get; private set; } = null!;

    private static readonly SemaphoreSlim InitGate = new(1, 1);

    /// <summary>
    /// Idempotent init for plain [Fact]s, which run outside Reqnroll's [BeforeTestRun];
    /// the first caller builds the store, host and client.
    /// </summary>
    public static async Task EnsureInitializedAsync()
    {
        if (SharedClient is not null)
        {
            return;
        }

        await InitGate.WaitAsync(Xunit.TestContext.Current.CancellationToken);

        try
        {
            // BeforeTestRunAsync re-checks Client under this gate, so no
            // second check is needed here.
            await BeforeTestRunAsync();
        }
        finally
        {
            InitGate.Release();
        }
    }

    [BeforeTestRun]
    public static async Task BeforeTestRunAsync()
    {
        // A plain [Fact] may have built the fixture first; rebuilding would orphan its data and
        // leak a container.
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
            Container = new PostgreSqlBuilder("postgres:16-alpine").Build();
            await Container.StartAsync(Xunit.TestContext.Current.CancellationToken);
            connectionString = Container.GetConnectionString();
        }
        else
        {
            // A file, not :memory:, since two independent stores must see one database.
            SqlitePath = Path.Combine(Path.GetTempPath(), $"soarscore-acceptance-{Guid.NewGuid():N}.db");
            connectionString = $"Data Source={SqlitePath}";
        }

        // Composition.Build reads configuration before the factory's callbacks reliably apply, so
        // the store is passed as environment variables.
        Environment.SetEnvironmentVariable("ConnectionStrings__Soarscore", connectionString);
        Environment.SetEnvironmentVariable("Soarscore__Store", storeName);

        // The Api seeds the class corpus at startup; point it at the repo's frozen corpus.
        Environment.SetEnvironmentVariable("Soarscore__SeedCorpusDirectory", SeedCorpusLocation.FindJsonDirectory());

        // AuthAcceptanceFixture pins mock auth process-wide; this host must run mode none, so
        // pin it before the factory builds.
        Environment.SetEnvironmentVariable("Soarscore__Auth__Mode", "none");

        // Boot in Testing, never Development, so a local appsettings.Development.json cannot merge
        // persona arrays by index into the shared host.
        Factory = new TestingFactory();
        SharedClient = Factory.CreateClient();

        // A second, independent connection to the Api's database; on SQLite this provider only
        // reads and the Api is the sole writer.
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
        EntryQuery = StoreProvider.GetRequiredService<IEntryQuery>();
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
        EntryQuery = null!;

        if (Container is not null)
        {
            await Container.DisposeAsync();
            Container = null;
        }

        if (SqlitePath is not null)
        {
            // -wal and -shm are SQLite's write-ahead-log sidecars; deleting the
            // main file alone leaves litter in the temp directory every run.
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

    /// <summary>The run-wide factory, using ConfigureWebHost rather than WithWebHostBuilder
    /// to avoid an undisposed seed instance.</summary>
    private sealed class TestingFactory : WebApplicationFactory<ApiAsm::Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.UseEnvironment("Testing");
    }
}
