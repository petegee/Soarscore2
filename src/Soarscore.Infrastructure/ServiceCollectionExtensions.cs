// Composition root: one configuration root per store and a selector between them. Everything above
// the store (ports, query adapters, projection folds, aliases, JSON conventions) is shared.

using JasperFx.Events.Documents;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Soarscore.Application;
using Soarscore.Application.Queries.CompetitionClasses;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Queries.People;
using Soarscore.Infrastructure.CompetitionClasses;
using Soarscore.Infrastructure.Competitions;
using Soarscore.Infrastructure.Entries;
using Soarscore.Infrastructure.People;

namespace Soarscore.Infrastructure;

/// <summary>The event stores Soarscore can be composed against.</summary>
public enum SoarscoreStore
{
    /// <summary>Marten on PostgreSQL — LADR-0001's original and default choice.</summary>
    Postgres,

    /// <summary>
    /// Fisher on SQLite — an in-process file, no server, backup is <c>cp</c>.
    /// The club-secretary's-laptop deployment LADR-0001 §6 kept possible.
    /// </summary>
    Sqlite,
}

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Wires the store <c>Soarscore:Store</c> selects, <c>postgres</c> (default) or <c>sqlite</c>, from
    /// <c>ConnectionStrings:Soarscore</c> or <c>SOARSCORE_CONNECTION_STRING</c>.
    /// </summary>
    public static IServiceCollection AddSoarscoreInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var store = configuration["Soarscore:Store"] ?? configuration["SOARSCORE_STORE"];
        var selected = store switch
        {
            null or "" => SoarscoreStore.Postgres,
            _ when store.Equals("postgres", StringComparison.OrdinalIgnoreCase) => SoarscoreStore.Postgres,
            _ when store.Equals("sqlite", StringComparison.OrdinalIgnoreCase) => SoarscoreStore.Sqlite,
            _ => throw new InvalidOperationException(
                $"Unknown Soarscore store '{store}'. Valid values are 'postgres' and 'sqlite'."),
        };

        return services.AddSoarscoreInfrastructure(configuration, selected);
    }

    /// <summary>
    /// The same wiring with the store chosen in code, so one test run can exercise both backends.
    /// </summary>
    public static IServiceCollection AddSoarscoreInfrastructure(
        this IServiceCollection services, IConfiguration configuration, SoarscoreStore store)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var connectionString = configuration.GetConnectionString("Soarscore")
            ?? configuration["SOARSCORE_CONNECTION_STRING"]
            ?? throw new InvalidOperationException(
                "No Soarscore connection string configured (ConnectionStrings:Soarscore or SOARSCORE_CONNECTION_STRING).");

        // Each store registers under its own type (for rebuilds) and as IDocumentSessionFactory, which the
        // adapters are written against: one singleton under two contracts.
        switch (store)
        {
            case SoarscoreStore.Postgres:
                var marten = MartenConfig.ConfigureDocumentStore(connectionString);
                services.AddSingleton<Marten.IDocumentStore>(marten);
                services.AddSingleton<IDocumentSessionFactory>(marten);
                services.AddSingleton<IEventStore, MartenEventStore>();
                break;

            case SoarscoreStore.Sqlite:
                var fisher = FisherConfig.ConfigureDocumentStore(connectionString);
                services.AddSingleton<Fisher.IDocumentStore>(fisher);
                services.AddSingleton<IDocumentSessionFactory>(fisher);
                services.AddSingleton<IEventStore, FisherEventStore>();
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(store), store, "Unknown store.");
        }

        // Everything below is store-agnostic and registered identically for every backend.
        services.AddSingleton<IPeopleQuery, DocumentPeopleQuery>();
        services.AddSingleton<IClassLibraryQuery, DocumentClassLibraryQuery>();
        services.AddSingleton<ICompetitionsQuery, DocumentCompetitionsQuery>();
        services.AddSingleton<IEntryQuery, DocumentEntryQuery>();
        services.AddSingleton(TimeProvider.System);

        return services;
    }
}
