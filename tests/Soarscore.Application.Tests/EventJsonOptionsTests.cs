using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Application.Tests;

public class EventJsonOptionsTests
{
    [Fact]
    public void An_enum_is_written_as_its_name()
    {
        JsonSerializer.Serialize(DummySetting.Drawn, SoarscoreEventJson.Options).Should().Be("\"Drawn\"");
    }

    [Fact]
    public void A_literal_number_reference_is_written_as_a_string()
    {
        JsonSerializer.Serialize<NumberOrParam>(12.5m, SoarscoreEventJson.Options).Should().Be("\"12.5\"");
    }

    [Fact]
    public void The_kind_discriminator_may_follow_the_other_properties()
    {
        var at = new DateTimeOffset(2026, 9, 15, 9, 0, 0, TimeSpan.Zero);
        CompetitionEvent configured = new CapturePolicyConfigured(new CapturePolicy(CapturePolicyMode.CompetitorsOnly, []), at);
        var node = JsonNode.Parse(JsonSerializer.Serialize(configured, SoarscoreEventJson.Options))!.AsObject();
        var kind = node["$kind"]!.GetValue<string>();
        node.Remove("$kind");
        node["$kind"] = kind;

        var reread = JsonSerializer.Deserialize<CompetitionEvent>(node.ToJsonString(), SoarscoreEventJson.Options);

        reread.Should().BeOfType<CapturePolicyConfigured>().Which.Policy.Mode.Should().Be(CapturePolicyMode.CompetitorsOnly);
    }
}
