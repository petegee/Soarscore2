// The Marten/PostgreSQL fixture — WI-9 (kanban/completed/command-side-steel-thread-plan.md),
// generalised to IStoreFixture by kanban/completed/multi-backend-deployment.md
// WI-6. A real PostgreSQL container wired up exactly the way
// AddSoarscoreInfrastructure does, so these tests exercise the same composition
// as the running Api rather than a hand-assembled DocumentStore.
//
// One container per test class (IClassFixture), not per test method — the tests
// sharing it use distinct emails/stream ids to stay independent of each other
// and of test order.
//
// The store is selected in code (SoarscoreStore.Postgres) rather than through
// configuration, so that one `dotnet test` run can host this fixture and
// SqliteFixture side by side without a single process-wide setting deciding for
// both.

using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Soarscore.Application;
using Soarscore.Application.Queries.CompetitionClasses;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Queries.People;
using Soarscore.Domain;
using Testcontainers.PostgreSql;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public sealed class PostgresFixture : IStoreFixture, IAsyncLifetime
{
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:16-alpine").Build();
    private ServiceProvider? provider;

    public IEventStore EventStore => this.provider!.GetRequiredService<IEventStore>();

    public IPeopleQuery PeopleQuery => this.provider!.GetRequiredService<IPeopleQuery>();

    public IClassLibraryQuery ClassLibraryQuery => this.provider!.GetRequiredService<IClassLibraryQuery>();

    public ICompetitionsQuery CompetitionsQuery => this.provider!.GetRequiredService<ICompetitionsQuery>();

    /// <summary>capture-a-score-steel-thread-plan.md WI-12 — the entry_index query port.</summary>
    public IEntryQuery EntryQuery => this.provider!.GetRequiredService<IEntryQuery>();

    private IDocumentStore DocumentStore => this.provider!.GetRequiredService<IDocumentStore>();

    public Task DropDocumentsAsync<TDocument>(CancellationToken cancellationToken)
        where TDocument : notnull =>
        DocumentStore.Advanced.Clean.DeleteDocumentsByTypeAsync(typeof(TDocument), cancellationToken);

    public async Task RebuildProjectionAsync(string projectionName, CancellationToken cancellationToken)
    {
        using var daemon = await DocumentStore.BuildProjectionDaemonAsync();
        await daemon.RebuildProjectionAsync(projectionName, cancellationToken);
    }

    /// <summary>WI-4: a headerless row through Marten directly — see IStoreFixture.</summary>
    public async Task AppendWithoutActorHeaderAsync(
        Guid streamId, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken)
    {
        await using var session = DocumentStore.LightweightSession();
        session.Events.StartStream(streamId, events.Cast<object>().ToList());
        await session.SaveChangesAsync(cancellationToken);
    }

    public async ValueTask InitializeAsync()
    {
        await this.container.StartAsync(TestContext.Current.CancellationToken);

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Soarscore"] = this.container.GetConnectionString(),
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSoarscoreInfrastructure(configuration, SoarscoreStore.Postgres);
        this.provider = services.BuildServiceProvider();
    }

    public async ValueTask DisposeAsync()
    {
        if (this.provider is not null)
        {
            await this.provider.DisposeAsync();
        }

        await this.container.DisposeAsync();
    }
}
