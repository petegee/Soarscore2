using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Stringify-then-parse is the identity for <see cref="CompetitorId"/> and
/// <see cref="GroupId"/>, so scoring can speak <see langword="string"/> losslessly.</summary>
public class IdRoundTripPropertyTests
{
    [Fact]
    public void CompetitorId_stringify_then_parse_is_the_identity()
    {
        Gen.Guid.Sample(g =>
        {
            var id = new CompetitorId(g);
            var roundTripped = CompetitorId.Parse(id.ToString(), null);
            roundTripped.Should().Be(id);
        });
    }

    [Fact]
    public void GroupId_stringify_then_parse_is_the_identity()
    {
        Gen.Guid.Sample(g =>
        {
            var id = new GroupId(g);
            var roundTripped = GroupId.Parse(id.ToString(), null);
            roundTripped.Should().Be(id);
        });
    }
}
