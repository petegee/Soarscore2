// A PostgreSQL container composed as AddSoarscoreInfrastructure does, one per test
// class. The store is selected in code so it can run beside SqliteFixture.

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

    /// <summary>The entry_index query port.</summary>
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

    /// <summary>A headerless row through Marten directly.</summary>
    public async Task AppendWithoutActorHeaderAsync(
        Guid streamId, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken)
    {
        await using var session = DocumentStore.LightweightSession();
        session.Events.StartStream(streamId, events.Cast<object>().ToList());
        await session.SaveChangesAsync(cancellationToken);
    }

    public TDocument ReadStoredDocument<TDocument>(string json) =>
        DocumentStore.Options.Serializer().FromJson<TDocument>(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)));

    public string WriteStoredEvent<TEvent>(TEvent storedEvent)
        where TEvent : IDomainEvent =>
        DocumentStore.Options.Serializer().ToJson(storedEvent);

    public TEvent ReadStoredEvent<TEvent>(string json)
        where TEvent : IDomainEvent =>
        DocumentStore.Options.Serializer().FromJson<TEvent>(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)));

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
