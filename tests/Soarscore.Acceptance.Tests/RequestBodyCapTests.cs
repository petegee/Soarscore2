// Every POST route refuses a declared body over the cap with 413 before
// authentication, the largest legal class definition still publishes, and the
// largest legal command (a 65 x 16 three-task PrescribeDraw) fits under the cap.

using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Acceptance.Tests;

public sealed class RequestBodyCapTests
{
    private const int TwoMiB = 2 * 1024 * 1024;

    [Fact]
    public async Task A_two_MiB_declared_body_is_refused_with_413_on_every_command_route_without_a_login()
    {
        await AuthAcceptanceFixture.EnsureInitializedAsync();
        var routes = AuthAcceptanceFixture.PostRoutes();
        routes.Should().Contain("/publish-class-definition").And.Contain("/prescribe-draw");

        foreach (var route in routes)
        {
            using var content = new ByteArrayContent(new byte[TwoMiB]);
            content.Headers.ContentType = new("application/json");
            using var response = await AuthAcceptanceFixture.Client.PostAsync(
                new Uri(route, UriKind.Relative), content, TestContext.Current.CancellationToken);

            response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge, route);
        }
    }

    [Fact]
    public async Task Kestrel_is_limited_server_wide_to_the_cap_so_chunked_bodies_are_refused_too()
    {
        await AuthAcceptanceFixture.EnsureInitializedAsync();

        AuthAcceptanceFixture.ServerBodyLimit().Should().Be(ClassDefinitionIngestion.MaxPayloadBytes);
    }

    [Fact]
    public async Task The_largest_seed_class_definition_still_publishes()
    {
        var largest = Corpus.All
            .OrderByDescending(c => JsonSerializer.SerializeToUtf8Bytes(new PublishClassDefinition(c.Definition), ApiClient.Options).Length)
            .First();
        JsonSerializer.SerializeToUtf8Bytes(new PublishClassDefinition(largest.Definition), ApiClient.Options)
            .Length.Should().BeLessThan((int)ClassDefinitionIngestion.MaxPayloadBytes);

        var hash = await AuthApi.PostCommandAsync<string>(
            TestJwt.ForPerson(AuthActors.Organiser), "/publish-class-definition",
            new PublishClassDefinition(largest.Definition));

        hash.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void A_65_by_16_three_task_PrescribeDraw_fits_under_the_cap()
    {
        var competitors = Enumerable.Range(0, 65).Select(_ => CompetitorId.New()).ToList();
        var groups = competitors.Chunk(13).Select(chunk => new PrescribedGroup([.. chunk])).ToList();
        var rounds = Enumerable.Range(1, 16)
            .Select(_ => new PrescribedRound(
                null, [], [.. Enumerable.Range(0, 3).Select(_ => new PrescribedTaskRound(groups))]))
            .ToList();
        var command = new PrescribeDraw(CompetitionId.New(), rounds, "Contest Director");

        JsonSerializer.SerializeToUtf8Bytes(command, ApiClient.Options)
            .Length.Should().BeLessThan((int)ClassDefinitionIngestion.MaxPayloadBytes);
    }
}
