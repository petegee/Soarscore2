// The task-round-result read is published: GET /openapi/v1.json describes each
// flight with the post-normalisation `normalisedTerms` array beside the
// pre-normalisation `terms`, the widened shape the normalised-term scenarios
// read on the wire.

using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Acceptance.Tests.Support;
using Xunit;

namespace Soarscore.Acceptance.Tests;

public sealed class TaskRoundResultOpenApiTests
{
    [Fact]
    public async Task The_task_round_result_read_publishes_the_normalised_terms_on_each_flight()
    {
        await AcceptanceFixture.EnsureInitializedAsync();
        var response = await AcceptanceFixture.Client.GetAsync(
            new Uri("/openapi/v1.json", UriKind.RelativeOrAbsolute), TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.Should().BeTrue("the in-box OpenAPI document must serve");

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var root = document.RootElement;

        // Walk the response's own chain to the flight schema — GroupScoreView
        // -> results -> CompetitorTaskResultView -> flights -> FlightScoreView
        // — rather than assume a component name, so the assertion fails if the
        // read stops carrying flights rather than if a schema is renamed.
        var responseSchema = root.GetProperty("paths").GetProperty("/task-round-result")
            .GetProperty("get").GetProperty("responses").GetProperty("200")
            .GetProperty("content").GetProperty("application/json").GetProperty("schema");
        responseSchema.GetProperty("type").GetString().Should().Be("array");

        var groupView = Resolve(root, responseSchema.GetProperty("items").GetProperty("$ref").GetString());
        var competitorView = Resolve(root, groupView.GetProperty("properties").GetProperty("results")
            .GetProperty("items").GetProperty("$ref").GetString());
        var flightView = Resolve(root, competitorView.GetProperty("properties").GetProperty("flights")
            .GetProperty("items").GetProperty("$ref").GetString());

        flightView.GetProperty("properties").GetProperty("normalisedTerms")
            .GetProperty("type").GetString().Should().Be("array");
    }

    private static JsonElement Resolve(JsonElement root, string? reference)
    {
        const string prefix = "#/components/schemas/";
        reference.Should().StartWith(prefix);
        return root.GetProperty("components").GetProperty("schemas")
            .GetProperty(reference[prefix.Length..]);
    }
}
