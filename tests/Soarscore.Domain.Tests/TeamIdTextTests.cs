using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Team and protection-group ids print as their bare Guid, not in record syntax.</summary>
public class TeamIdTextTests
{
    [Fact]
    public void ScoringTeamId_prints_as_its_guid() =>
        Gen.Guid.Sample(g => new ScoringTeamId(g).ToString().Should().Be(g.ToString()));

    [Fact]
    public void ProtectionGroupId_prints_as_its_guid() =>
        Gen.Guid.Sample(g => new ProtectionGroupId(g).ToString().Should().Be(g.ToString()));
}
