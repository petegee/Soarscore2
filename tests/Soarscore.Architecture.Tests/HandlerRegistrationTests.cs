// A mapped command or query with no DI registration would only fail as a 500 on first request.
// Message types come from each endpoint lambda's first parameter; every handler must resolve.

using System.Reflection;
using AwesomeAssertions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Soarscore.Api;
using Soarscore.Application;
using Xunit;

namespace Soarscore.ArchitectureTests;

public sealed class HandlerRegistrationTests
{
    [Fact]
    public void Every_mapped_command_and_query_resolves_its_handler_from_DI()
    {
        // Production refuses every auth mode but "oidc", so the composition is built in
        // Development, with a fake, unreachable store connection.
        var app = Composition.Build([
            "--environment=Development",
            "--Soarscore:Store=postgres",
            "--ConnectionStrings:Soarscore=Host=127.0.0.1;Port=1;Database=archtest;Username=archtest;Password=archtest",
        ]);

        IEndpointRouteBuilder endpoints = app;

        // Only endpoints whose first parameter is an ICommand<> or IQuery<> are ours;
        // other endpoints (MapOpenApi takes a bare HttpContext) are ignored.
        var mappedMessages = endpoints.DataSources
            .SelectMany(dataSource => dataSource.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(endpoint => new
            {
                Route = endpoint.RoutePattern.RawText,
                MessageType = endpoint.Metadata.OfType<MethodInfo>().FirstOrDefault()
                    ?.GetParameters().ElementAtOrDefault(0)?.ParameterType,
            })
            .Where(x => x.MessageType is not null)
            .Select(x => new { x.Route, MessageType = x.MessageType!, HandlerType = HandlerInterfaceFor(x.MessageType!) })
            .Where(x => x.HandlerType is not null)
            .Select(x => new { x.Route, x.MessageType, HandlerType = x.HandlerType! })
            .ToList();

        // If the endpoint metadata shape changes, the enumeration goes empty and the test would pass
        // vacuously. The floor sits below the live count so ordinary growth does not trip it.
        mappedMessages.Should().HaveCountGreaterThanOrEqualTo(60);

        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;

        foreach (var mapped in mappedMessages)
        {
            services.GetService(mapped.HandlerType).Should().NotBeNull(
                $"{mapped.Route} maps {mapped.MessageType.Name} but no {mapped.HandlerType.Name} " +
                "is registered in Composition.cs (AddScoped is missing)");
        }
    }

    /// <summary>Mirrors Dispatcher.Invoke: the message's ICommand/IQuery interface supplies
    /// TResult, which closes the handler interface asked of the service provider.</summary>
    private static Type? HandlerInterfaceFor(Type messageType)
    {
        var commandInterface = messageType.GetInterfaces()
            .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICommand<>));
        if (commandInterface is not null)
        {
            return typeof(ICommandHandler<,>).MakeGenericType(messageType, commandInterface.GetGenericArguments()[0]);
        }

        var queryInterface = messageType.GetInterfaces()
            .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IQuery<>));
        if (queryInterface is not null)
        {
            return typeof(IQueryHandler<,>).MakeGenericType(messageType, queryInterface.GetGenericArguments()[0]);
        }

        return null;
    }
}
