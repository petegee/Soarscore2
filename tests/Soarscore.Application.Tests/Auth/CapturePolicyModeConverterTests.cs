using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Xunit;

namespace Soarscore.Application.Tests.Auth;

public class CapturePolicyModeConverterTests
{
    [Theory]
    [InlineData("CompetitorsOnly", CapturePolicyMode.CompetitorsOnly)]
    [InlineData("ownEntryOnly", CapturePolicyMode.OwnEntryOnly)]
    [InlineData("ALLOWLIST", CapturePolicyMode.AllowList)]
    public void A_known_mode_name_reads_as_that_mode_whatever_its_case(string name, CapturePolicyMode expected)
    {
        JsonSerializer.Deserialize<CapturePolicyMode>($"\"{name}\"", SoarscoreEventJson.Options).Should().Be(expected);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("true")]
    [InlineData("\"7\"")]
    public void A_token_that_is_not_a_mode_name_reads_as_organisers_only(string token)
    {
        JsonSerializer.Deserialize<CapturePolicyMode>(token, SoarscoreEventJson.Options).Should().Be(CapturePolicyMode.OrganisersOnly);
    }

    [Fact]
    public void A_mode_is_written_as_its_name()
    {
        JsonSerializer.Serialize(CapturePolicyMode.OwnEntryOnly, SoarscoreEventJson.Options).Should().Be("\"OwnEntryOnly\"");
    }
}
