// The penalty-list read is published: GET /competition-penalties is in the
// OpenAPI document with a 200 response that is an array of penalty rows, the
// shape the penalty-list scenarios assert on the wire.

using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Acceptance.Tests.Support;
using Xunit;

namespace Soarscore.Acceptance.Tests;

public sealed class CompetitionPenaltiesOpenApiTests
{
    [Fact]
    public async Task The_penalty_list_read_is_described_in_the_OpenAPI_document()
    {
        await AcceptanceFixture.EnsureInitializedAsync();
        var response = await AcceptanceFixture.Client.GetAsync(
            new Uri("/openapi/v1.json", UriKind.RelativeOrAbsolute), Xunit.TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.Should().BeTrue("the in-box OpenAPI document must serve");

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken));
        var operation = document.RootElement.GetProperty("paths").GetProperty("/competition-penalties").GetProperty("get");

        var schema = operation.GetProperty("responses").GetProperty("200").GetProperty("content")
            .GetProperty("application/json").GetProperty("schema");
        schema.GetProperty("type").GetString().Should().Be("array");

        var parameters = operation.GetProperty("parameters").EnumerateArray()
            .Select(p => p.GetProperty("name").GetString());
        parameters.Should().Contain("Id");
    }
}
