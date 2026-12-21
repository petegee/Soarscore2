using AwesomeAssertions;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>A protection-group membership is the (competitor, group) pair: removing a pair needs
/// both halves to match, whatever else the competitor or the group holds.</summary>
public class ProtectionGroupMembershipPairTests
{
    private static readonly DateTimeOffset At = TeamsDecideTests.At;

    [Fact]
    public void RemoveProtectionGroupMember_for_a_pair_that_does_not_exist_is_refused_even_when_each_half_is_known()
    {
        var (competition, competitors) = TeamsDecideTests.UndrawnF3J();
        (competition, var helpers) = TeamsDecideTests.WithProtectionGroup(competition);
        (competition, var timers) = TeamsDecideTests.WithProtectionGroup(competition, "Timers");
        competition = competition.Apply(competition.AddProtectionGroupMember(competitors[0], helpers, At).Value);
        competition = competition.Apply(competition.AddProtectionGroupMember(competitors[1], timers, At).Value);

        competition.RemoveProtectionGroupMember(competitors[0], timers, At).Code
            .Should().Be("removeProtectionMember.membershipNotFound", "competitor 0 is only in Helpers");
        competition.RemoveProtectionGroupMember(competitors[1], helpers, At).Code
            .Should().Be("removeProtectionMember.membershipNotFound", "Helpers holds only competitor 0");
        competition.RemoveProtectionGroupMember(competitors[0], helpers, At).IsSuccess.Should().BeTrue();
    }
}
