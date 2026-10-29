// kanban/in-progress/rem_pilot-groups-test-coverage-gaps.md WI-7. Property test
// for named invariant 6 (PolicyMapping): the seven pilot-group messages map
// exactly — five commands → OrganiserPolicy, two queries → AuthenticatedPolicy,
// and no other mapping (nothing maps to None, nothing un-mapped).

using AwesomeAssertions;
using Soarscore.Application;
using Soarscore.Application.Auth;
using Soarscore.Application.Auth.Policies;
using Soarscore.Application.Commands.PilotGroups;
using Soarscore.Application.Queries.PilotGroups;
using Xunit;

namespace Soarscore.Architecture.Tests;

public class PilotGroupPolicyMappingTests
{
    // The real table is one literal entry per message (CommandPolicyTable's own
    // comment) — the theory pins exactly those seven rows: five commands →
    // OrganiserPolicy, two queries → AuthenticatedPolicy.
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
        mapped.Should().NotBeNull($"the table maps {message.Name}");
        mapped!.GetType().Should().Be(policy, "the policy table maps exactly one policy per message");
    }
}
