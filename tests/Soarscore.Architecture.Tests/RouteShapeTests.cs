// Only POST (a Command) and GET (a Query), never PUT/PATCH/DELETE/OPTIONS. Builds the real
// route table without starting Kestrel; the store connection is fake and never opened.

using AwesomeAssertions;
using Microsoft.AspNetCore.Routing;
using Soarscore.Api;
using Xunit;

namespace Soarscore.ArchitectureTests;

public sealed class RouteShapeTests
{
    [Fact]
    public void Every_endpoint_is_GET_or_POST()
    {
        // Production refuses every auth mode but "oidc", so the composition is built in
        // Development, with a fake, unreachable store connection.
        IEndpointRouteBuilder app = Composition.Build([
            "--environment=Development",
            "--Soarscore:Store=postgres",
            "--ConnectionStrings:Soarscore=Host=127.0.0.1;Port=1;Database=archtest;Username=archtest;Password=archtest",
        ]);

        var methods = app.DataSources
            .SelectMany(dataSource => dataSource.Endpoints)
            .OfType<RouteEndpoint>()
            .SelectMany(endpoint => endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [])
            .Distinct()
            .ToList();

        methods.Should().NotBeEmpty();
        methods.Should().OnlyContain(method => method == "GET" || method == "POST");
    }
}
