// The duration flag rides on the existing reads: GET /class-definition and
// GET /competition show `duration: true` on the flagged metric and nothing on
// the others, and the OpenAPI document describes it as a nullable boolean on
// the MetricDefinition schema.

using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Xunit;

namespace Soarscore.Acceptance.Tests;

public sealed class MetricDurationFlagReadTests
{
    [Fact]
    public async Task The_duration_flag_reads_true_only_on_the_flagged_metric_from_both_reads()
    {
        await AcceptanceFixture.EnsureInitializedAsync();
        var client = AcceptanceFixture.Client;
        var hash = await ApiClient.PostCommandAsync<string>(
            client, "/publish-class-definition",
            new PublishClassDefinition(ClubClass.Build("time", declaresDuration: true)));
        var competitionId = await ApiClient.PostCommandAsync<Soarscore.Domain.Competitions.CompetitionId>(
            client, "/create-competition",
            new CreateCompetition($"Duration read {Guid.NewGuid():N}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), hash));

        var classRead = await client.GetStringAsync(
            new Uri($"/class-definition?contentHash={hash}", UriKind.RelativeOrAbsolute), TestContext.Current.CancellationToken);
        var competitionRead = await client.GetStringAsync(
            new Uri($"/competition?id={competitionId.Value}", UriKind.RelativeOrAbsolute), TestContext.Current.CancellationToken);

        foreach (var (read, json) in new[] { ("GET /class-definition", classRead), ("GET /competition", competitionRead) })
        {
            using var document = JsonDocument.Parse(json);
            var metrics = FindMetrics(document.RootElement).ToList();

            metrics.Select(m => m.GetProperty("name").GetString()).Should().BeEquivalentTo(["time", "height"], read);
            foreach (var metric in metrics)
            {
                var name = metric.GetProperty("name").GetString();
                var hasDuration = metric.TryGetProperty("duration", out var duration)
                    && duration.ValueKind != JsonValueKind.Null;
                hasDuration.Should().Be(name == "time", $"{read}: only the flagged metric carries a duration ({name})");
                if (hasDuration)
                    duration.ValueKind.Should().Be(JsonValueKind.True, read);
            }
        }
    }

    [Fact]
    public async Task The_MetricDefinition_schema_describes_duration_as_a_nullable_boolean()
    {
        await AcceptanceFixture.EnsureInitializedAsync();
        var response = await AcceptanceFixture.Client.GetAsync(
            new Uri("/openapi/v1.json", UriKind.RelativeOrAbsolute), TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.Should().BeTrue("the in-box OpenAPI document must serve");

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var metricSchema = document.RootElement.GetProperty("components").GetProperty("schemas")
            .GetProperty("MetricDefinition");

        metricSchema.GetProperty("properties").TryGetProperty("duration", out var duration)
            .Should().BeTrue("MetricDefinition must describe the duration flag");

        var types = duration.TryGetProperty("type", out var type) ? Types(type) : [];
        types.Should().Contain("boolean");
        var nullable = types.Contains("null")
            || (duration.TryGetProperty("nullable", out var n) && n.ValueKind == JsonValueKind.True);
        nullable.Should().BeTrue("a metric without the flag reads as null or absent");
    }

    private static List<string> Types(JsonElement type) =>
        type.ValueKind == JsonValueKind.Array
            ? [.. type.EnumerateArray().Select(t => t.GetString()!)]
            : [type.GetString()!];

    private static IEnumerable<JsonElement> FindMetrics(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.Name == "metrics" && property.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var metric in property.Value.EnumerateArray())
                        yield return metric;
                }
                else
                {
                    foreach (var found in FindMetrics(property.Value))
                        yield return found;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                foreach (var found in FindMetrics(item))
                    yield return found;
            }
        }
    }
}
