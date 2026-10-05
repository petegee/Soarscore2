// ss_tape-catalogue-on-the-wire.md WI-5. The route-shape call-out for the tape
// catalogue: /tapes and /tape exist, and both are GET — the route-shape law
// (RouteShapeTests) covers this by construction, but the story calls it out
// explicitly. Handler registration needs no call-out: HandlerRegistrationTests
// resolves every mapped query's handler from DI, tape queries included.

using AwesomeAssertions;
using Microsoft.AspNetCore.Routing;
using Soarscore.Api;
using Xunit;

namespace Soarscore.ArchitectureTests;

public sealed class TapeRouteTests
{
    [Fact]
    public void The_tape_catalogue_is_served_GET_only()
    {
        IEndpointRouteBuilder app = Composition.Build([
            "--environment=Development",
            "--Soarscore:Store=postgres",
            "--ConnectionStrings:Soarscore=Host=127.0.0.1;Port=1;Database=archtest;Username=archtest;Password=archtest",
        ]);

        var routes = app.DataSources
            .SelectMany(dataSource => dataSource.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint =>
                endpoint.RoutePattern.RawText is "/tapes" or "/tape")
            .Select(endpoint => new
            {
                Route = endpoint.RoutePattern.RawText,
                Methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [],
            })
            .ToList();

        routes.Should().HaveCount(2, "FindTapes → GET /tapes and GetTape → GET /tape, nothing else");
        foreach (var route in routes)
        {
            route.Methods.Should().ContainSingle().Which.Should().Be("GET",
                $"{route.Route} is a Query — verbs, never nouns");
        }
    }
}
