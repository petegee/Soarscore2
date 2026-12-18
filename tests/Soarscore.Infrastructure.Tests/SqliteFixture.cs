// The Fisher/SQLite counterpart of PostgresFixture; no Docker, so no Storage trait.
// One temp file per class: parallel classes sharing one would test lock contention.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Soarscore.Application;
using Soarscore.Application.Queries.CompetitionClasses;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Queries.People;
using Soarscore.Domain;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public sealed class SqliteFixture : IStoreFixture, IAsyncLifetime
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"soarscore-tests-{Guid.NewGuid():N}.db");
    private ServiceProvider? provider;

    public IEventStore EventStore => this.provider!.GetRequiredService<IEventStore>();

    public IPeopleQuery PeopleQuery => this.provider!.GetRequiredService<IPeopleQuery>();

    public IClassLibraryQuery ClassLibraryQuery => this.provider!.GetRequiredService<IClassLibraryQuery>();

    public ICompetitionsQuery CompetitionsQuery => this.provider!.GetRequiredService<ICompetitionsQuery>();

    public IEntryQuery EntryQuery => this.provider!.GetRequiredService<IEntryQuery>();

    private Fisher.IDocumentStore DocumentStore => this.provider!.GetRequiredService<Fisher.IDocumentStore>();

    /// <summary>Fisher's <c>CleanAsync&lt;T&gt;</c>, the counterpart of Marten's <c>DeleteDocumentsByTypeAsync</c>.</summary>
    public Task DropDocumentsAsync<TDocument>(CancellationToken cancellationToken)
        where TDocument : notnull =>
        DocumentStore.Advanced.Clean.CleanAsync<TDocument>(cancellationToken);

    public async Task RebuildProjectionAsync(string projectionName, CancellationToken cancellationToken)
    {
        using var daemon = await DocumentStore.BuildProjectionDaemonAsync();
        await daemon.RebuildProjectionAsync(projectionName, cancellationToken);
    }

    /// <summary>A headerless row through Fisher directly.</summary>
    public async Task AppendWithoutActorHeaderAsync(
        Guid streamId, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken)
    {
        await using var session = DocumentStore.LightweightSession();
        session.Events.StartStream(streamId, events.Cast<object>().ToList());
        await session.SaveChangesAsync(cancellationToken);
    }

    public TDocument ReadStoredDocument<TDocument>(string json) =>
        DocumentStore.Options.Serializer.FromJson<TDocument>(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)));

    public string WriteStoredEvent<TEvent>(TEvent storedEvent)
        where TEvent : IDomainEvent =>
        DocumentStore.Options.Serializer.ToJson(storedEvent);

    public TEvent ReadStoredEvent<TEvent>(string json)
        where TEvent : IDomainEvent =>
        DocumentStore.Options.Serializer.FromJson<TEvent>(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)));

    public async ValueTask InitializeAsync()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Soarscore"] = $"Data Source={this.path}",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSoarscoreInfrastructure(configuration, SoarscoreStore.Sqlite);
        this.provider = services.BuildServiceProvider();

        await Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        if (this.provider is not null)
        {
            await this.provider.DisposeAsync();
        }

        // -wal and -shm are SQLite's write-ahead-log sidecars; deleting the main
        // file without them leaves litter in the temp directory on every run.
        foreach (var file in new[] { this.path, this.path + "-wal", this.path + "-shm" })
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
    }
}
