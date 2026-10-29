// kanban/completed/capture-a-score-steel-thread-plan.md WI-13. One PostgreSQL
// container, one WebApplicationFactory<Program> and one direct-to-store
// IServiceProvider for the whole test run — mirroring
// tests/Soarscore.Infrastructure.Tests/PostgresFixture.cs's "one container
// per test class, not per test method" choice (this project has exactly one
// feature/class-equivalent), via Reqnroll's [BeforeTestRun]/[AfterTestRun]
// rather than xunit's IClassFixture, which Reqnroll step-definition classes
// do not participate in directly.
//
// Two service surfaces are built against the SAME connection string:
//   - Client: real HTTP against the real Soarscore.Api, via
//     WebApplicationFactory<Program> — what every Given/When step drives.
//   - EventStore/EntryQuery: a direct AddSoarscoreInfrastructure
//     ServiceProvider, exactly PostgresFixture's own shape — needed only
//     because no GetEntry HTTP query exists yet (EntrySummary.cs's doc
//     comment: "a future work item, mirroring GetCompetition"), so a Then
//     step asserting an Entry's full folded state (a flight, a measurement)
//     has no HTTP surface to read it from and falls
//     back to the same raw-stream-read-and-fold
//     EntryCaptureEventStoreTests.cs's LoadEntryAsync already uses.
//
// Scenarios share this one container and are not isolated from each other by
// database — each creates its own competition with a name/emails unique to
// that scenario (Steps/CapturingAScoreSteps.cs), the same discipline
// EntryCaptureEventStoreTests.cs's several [Fact]s already use against one
// shared PostgresFixture instance.
//
// kanban/completed/multi-backend-deployment.md WI-7: which store backs the
// run is now chosen by the SOARSCORE_TEST_STORE environment variable —
// `postgres` (the default, so an existing invocation behaves exactly as before)
// or `sqlite`. AGENTS.md's rule that a backend is proven by the BDD suite
// passing on it says the BDD suite is what covers a real user-facing workflow
// end to end, so a support claim for a backend that has not run these scenarios
// is unbacked; CI runs the suite once per store.
//
// This is a per-RUN switch, not a per-class one, and that is forced rather than
// chosen: everything here hangs off Reqnroll's [BeforeTestRun], which fires once
// for the whole assembly. tests/Soarscore.Infrastructure.Tests does better —
// both backends in a single run, via IStoreFixture — because xunit's
// IClassFixture gives it a per-class seam that Reqnroll step definitions do not
// have.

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
using Soarscore.Application.Queries.Entries;
using Soarscore.Infrastructure;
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
    /// f5j-christchurch-parallel-run-witness.md WI-2 item 7 — idempotent
    /// initialisation for plain xunit [Fact]s in this assembly (the fixture
    /// example tests), which run outside Reqnroll's [BeforeTestRun] ordering:
    /// whichever runs first — a Reqnroll scenario or a fact — builds the one
    /// store, factory and client; every later caller reuses them. After
    /// [AfterTestRun] tears the fixture down (nulling Client), a late fact
    /// rebuilds standalone — Reqnroll is finished by then, so no second
    /// store can orphan scenario state.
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
        // Idempotent under EnsureInitializedAsync's gate: Reqnroll fires this
        // hook once per run, but a plain [Fact] may have built the fixture
        // first — rebuilding would orphan that fact's competitions on a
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
            Container = new PostgreSqlBuilder("postgres:16-alpine").Build();
            await Container.StartAsync(Xunit.TestContext.Current.CancellationToken);
            connectionString = Container.GetConnectionString();
        }
        else
        {
            // A file, not :memory: — an in-memory SQLite database is scoped to
            // the connection that opened it, and this suite deliberately runs
            // TWO independent stores against one database (see below). The file
            // is what makes them see each other, which is the whole point of
            // the second surface.
            SqlitePath = Path.Combine(Path.GetTempPath(), $"soarscore-acceptance-{Guid.NewGuid():N}.db");
            connectionString = $"Data Source={SqlitePath}";
        }

        // Composition.Build(args) runs via top-level statements (Program.cs),
        // not the IHostBuilder/IWebHostBuilder pipeline — WebApplicationFactory
        // hosts it through HostFactoryResolver's deferred-build mechanism, and
        // a ConfigureAppConfiguration callback registered on WithWebHostBuilder
        // does not reliably run before Composition.Build reads
        // builder.Configuration for a WebApplication.CreateBuilder app (verified
        // empirically: the connection string was still missing at that point).
        // The environment variable IS read by WebApplicationBuilder's default
        // configuration sources unconditionally, so it is set before the
        // factory ever builds the host — ASP.NET Core's standard "__" nesting
        // separator for ConnectionStrings:Soarscore. Soarscore__Store reaches
        // AddSoarscoreInfrastructure's own selector the same way, so the hosted
        // Api and the direct provider below agree on which store they are on.
        Environment.SetEnvironmentVariable("ConnectionStrings__Soarscore", connectionString);
        Environment.SetEnvironmentVariable("Soarscore__Store", storeName);

        // kanban/completed/seed-class-corpus-at-startup.md WI-5: the Api now
        // publishes the shipped class corpus at startup (ClassCorpusSeederHost).
        // Point the host at the repo's frozen corpus the same way the Docker
        // image points it at /app/seed — the suite then runs against a realistic
        // deployment, and SeedingTheClassCatalogueSteps proves the catalogue
        // landed. Same mechanism as the two variables above: read by
        // WebApplicationBuilder's default configuration before the factory
        // builds the host.
        Environment.SetEnvironmentVariable("Soarscore__SeedCorpusDirectory", FindSeedJsonDirectory());

        // Hermeticity against process-wide environment pollution from
        // AuthAcceptanceFixture: it pins Soarscore__Auth__Mode=mock whenever
        // it initializes (AuthApi, the [Fact] suites), and an assembly-level
        // init that runs before this fixture's BeforeTestRun would leave those
        // variables set while the factory below builds the host — the Api
        // would then boot with the auth pipeline active and every
        // unauthenticated call would 401 before any handler refusal could
        // fire. This suite's host must always run the none mode (the checked-in
        // appsettings.json value), so the mode is pinned here, before Factory
        // builds its host — the same WebApplicationBuilder-defaults read the
        // three variables above rely on. Auth-affected suites (AuthApi,
        // AuthAcceptanceFixture) set their own variables after their own
        // fixtures initialize, so the pin must not order those runs first;
        // this suite's BeforeTestRun only runs when this suite's tests run.
        Environment.SetEnvironmentVariable("Soarscore__Auth__Mode", "none");

        // Host hermeticity (CorsPreflightSmokeTests' precedent): boot in the
        // Testing environment, never Development, so a machine-local
        // gitignored appsettings.Development.json can never leak into the
        // suite's shared host. The failure it pins shut is config merge by
        // array index: a Development file with a longer persona array merges
        // into index-addressed overrides by position, so an un-overridden
        // fifth entry re-introduces a second FieldRig and ParsePersonas
        // refuses the duplicate slug at boot — and even without the clash,
        // un-overridden Roles entries would leak dev roles into seeded
        // personas. Under Testing only the checked-in appsettings.json loads.
        Factory = new TestingFactory();
        SharedClient = Factory.CreateClient();

        // Same AddSoarscoreInfrastructure wiring the Infrastructure fixtures
        // use, pointed at the same database — a second, independent connection
        // to the one the Api's own WebApplicationFactory-owned store holds,
        // exactly as two real processes sharing one database would be. On SQLite
        // that is also, incidentally, a live exercise of the concurrent-reader
        // side of LADR-0001 §6's one-writer ceiling: this provider only ever
        // reads, and the Api is the sole writer.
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

    /// <summary>The repo's frozen canonical corpus — what the seeder publishes at
    /// startup here, and what the Docker image copies to /app/seed.</summary>
    private static string FindSeedJsonDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        // .git is a *file* (gitdir pointer) in a linked worktree — this repo
        // works in them (e.g. SoarScore2-f3k-literal) — so accept either shape
        // or every worktree-hosted test run fails to find the seed corpus.
        while (directory is not null && !IsRepositoryRoot(directory.FullName))
        {
            directory = directory.Parent;
        }

        return directory is null
            ? throw new InvalidOperationException("Could not find the repository root from the test's base directory.")
            : Path.Combine(directory.FullName, "tools", "Soarscore.SeedData", "json");
    }

    private static bool IsRepositoryRoot(string path) =>
        Directory.Exists(Path.Combine(path, ".git")) || File.Exists(Path.Combine(path, ".git"));

    /// <summary>
    /// The run-wide factory, configured through ConfigureWebHost — the same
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
