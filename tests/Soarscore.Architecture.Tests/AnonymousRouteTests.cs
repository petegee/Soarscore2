// Anonymous access is closed by default: every route the app maps is a command,
// a query, or on a named allowlist, and every command and query policy denies an
// anonymous caller. Swagger UI and the wwwroot static files (the integrators
// guide) are open middleware, not routes, so they are outside this enumeration.
//
// In-process with no store: the composition is built in Development (auth mode
// none registers no pipeline), so the policies are called directly with an
// anonymous principal and an empty service provider.

using System.Reflection;
using System.Runtime.CompilerServices;
using AwesomeAssertions;
using Microsoft.AspNetCore.Routing;
using Soarscore.Api;
using Soarscore.Application;
using Soarscore.Application.Auth;
using Xunit;

namespace Soarscore.ArchitectureTests;

public sealed class AnonymousRouteTests
{
    private static readonly string[] AnonymousAllowlist = ["GET /openapi/{documentName}.json"];

    private sealed record MappedRoute(string Verbs, string Path, Type? MessageType)
    {
        public string Label => $"{Verbs} {Path}";
    }

    private static List<MappedRoute> MappedRoutes()
    {
        var app = Composition.Build([
            "--environment=Development",
            "--Soarscore:Store=postgres",
            "--ConnectionStrings:Soarscore=Host=127.0.0.1;Port=1;Database=archtest;Username=archtest;Password=archtest",
        ]);

        IEndpointRouteBuilder endpoints = app;

        return [.. endpoints.DataSources
            .SelectMany(dataSource => dataSource.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(endpoint => new MappedRoute(
                string.Join(',', endpoint.Metadata.OfType<HttpMethodMetadata>().SelectMany(m => m.HttpMethods)),
                endpoint.RoutePattern.RawText ?? string.Empty,
                MessageTypeOf(endpoint)))];
    }

    private static Type? MessageTypeOf(RouteEndpoint endpoint) =>
        endpoint.Metadata.OfType<MethodInfo>().FirstOrDefault()
            ?.GetParameters().ElementAtOrDefault(0)?.ParameterType is { } type &&
        type.GetInterfaces().Any(i => i.IsGenericType &&
            i.GetGenericTypeDefinition() is var generic &&
            (generic == typeof(ICommand<>) || generic == typeof(IQuery<>)))
            ? type
            : null;

    [Fact]
    public void Every_mapped_route_is_a_command_a_query_or_allowlisted()
    {
        var routes = MappedRoutes();

        routes.Count(route => route.MessageType is not null).Should().BeGreaterThanOrEqualTo(78);

        var unaccounted = routes
            .Where(route => route.MessageType is null && !AnonymousAllowlist.Contains(route.Label))
            .Select(route => route.Label)
            .ToList();

        unaccounted.Should().BeEmpty(
            "a route that is neither a command, a query nor on the anonymous allowlist is open to anyone");
    }

    [Fact]
    public void Every_allowlisted_route_is_a_GET_and_still_mapped()
    {
        var labels = MappedRoutes().Select(route => route.Label).ToList();

        AnonymousAllowlist.Should().OnlyContain(entry => entry.StartsWith("GET ", StringComparison.Ordinal));
        labels.Should().Contain(AnonymousAllowlist);
    }

    [Fact]
    public async Task Every_command_and_query_policy_denies_an_anonymous_caller()
    {
        var messageTypes = MappedRoutes()
            .Select(route => route.MessageType)
            .OfType<Type>()
            .Distinct()
            .ToList();

        messageTypes.Should().HaveCountGreaterThanOrEqualTo(78);

        var anonymous = new AnonymousCurrentUser();
        var emptyServices = new EmptyServiceProvider();

        var admitted = new List<string>();
        foreach (var messageType in messageTypes)
        {
            var policy = CommandPolicyTable.Table[messageType];
            var message = RuntimeHelpers.GetUninitializedObject(messageType);
            var outcome = await policy.AuthorizeAsync(message, anonymous, emptyServices, TestContext.Current.CancellationToken);
            if (outcome.Allowed || outcome.Code != "auth.notAuthenticated")
            {
                admitted.Add($"{messageType.Name} -> {(outcome.Allowed ? "allowed" : outcome.Code)}");
            }
        }

        admitted.Should().BeEmpty("every policy must refuse an anonymous caller with auth.notAuthenticated");
    }

    private sealed class EmptyServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }
}
