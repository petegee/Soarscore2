// GET /competition-penalties is published in the OpenAPI document as an array of penalty rows.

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
            new Uri("/openapi/v1.json", UriKind.RelativeOrAbsolute), TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.Should().BeTrue("the in-box OpenAPI document must serve");

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var operation = document.RootElement.GetProperty("paths").GetProperty("/competition-penalties").GetProperty("get");

        var schema = operation.GetProperty("responses").GetProperty("200").GetProperty("content")
            .GetProperty("application/json").GetProperty("schema");
        schema.GetProperty("type").GetString().Should().Be("array");

        var parameters = operation.GetProperty("parameters").EnumerateArray()
            .Select(p => p.GetProperty("name").GetString());
        parameters.Should().Contain("Id");

        var row = ResolveRef(document.RootElement, schema.GetProperty("items"));
        var properties = row.GetProperty("properties").EnumerateObject().Select(p => p.Name);
        properties.Should().Contain(["competitorRef", "taskRound"]);
    }

    private static JsonElement ResolveRef(JsonElement root, JsonElement node)
    {
        if (!node.TryGetProperty("$ref", out var reference))
        {
            return node;
        }

        return reference.GetString()!.TrimStart('#', '/').Split('/')
            .Aggregate(root, (current, part) => current.GetProperty(part));
    }
}
