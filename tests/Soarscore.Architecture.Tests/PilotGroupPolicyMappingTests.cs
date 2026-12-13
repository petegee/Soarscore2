// The seven pilot-group messages map exactly: five commands to OrganiserPolicy
// and two queries to AuthenticatedPolicy, nothing to None and none unmapped.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application.Auth.Policies;
using Soarscore.Application.Commands.PilotGroups;
using Soarscore.Application.Queries.PilotGroups;
using Xunit;

namespace Soarscore.Architecture.Tests;

public class PilotGroupPolicyMappingTests
{
    // The real table is one literal entry per message; the theory pins exactly these seven rows.
    [Theory]
    [InlineData(typeof(CreatePilotGroup), typeof(OrganiserPolicy))]
    [InlineData(typeof(RenamePilotGroup), typeof(OrganiserPolicy))]
    [InlineData(typeof(AddPilotGroupMember), typeof(OrganiserPolicy))]
    [InlineData(typeof(RemovePilotGroupMember), typeof(OrganiserPolicy))]
    [InlineData(typeof(DeletePilotGroup), typeof(OrganiserPolicy))]
    [InlineData(typeof(GetPilotGroup), typeof(AuthenticatedPolicy))]
    [InlineData(typeof(FindMyPilotGroups), typeof(AuthenticatedPolicy))]
    public void Every_pilot_group_message_maps_to_the_expected_policy(Type message, Type policy)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(policy);
        var mapped = CommandPolicyTable.Table.GetValueOrDefault(message);
        mapped.Should().BeOfType(policy, "the policy table maps exactly one policy per message — a missing row or a None mapping fails here");
    }
}
