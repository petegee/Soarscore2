// Pins the runtime table to the documented policy per command, so a flipped row fails here
// before the pipeline property test sweeps principal states.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application.Auth.Policies;
using Xunit;

namespace Soarscore.Application.Tests.Auth;

public class CommandPolicyTableTests
{
    // O = Organiser, A = Authenticated, S = SelfOrOrganiser, C = CapturePolicy, K = ContactDetails.
    private static readonly IReadOnlyDictionary<Type, string> Expected = DocumentedPolicyTable.Expected;

    private static string Kind(ICommandPolicy policy) => policy switch
    {
        OrganiserPolicy => "O",
        AuthenticatedPolicy => "A",
        SelfOrOrganiserPolicy => "S",
        CapturePolicyPolicy => "C",
        ContactDetailsPolicy => "K",
        _ => "?",
    };

    // ---- The table must match the documented table exactly -------------------

    [Fact]
    public void The_table_matches_the_documented_per_command_policy_table()
    {
        var missing = Expected.Keys.Where(t => !CommandPolicyTable.Table.ContainsKey(t)).ToList();
        missing.Should().BeEmpty(
            "every documented message must have a row — a missing row fails closed with auth.policyMissing");

        var flipped = Expected
            .Where(kvp => CommandPolicyTable.Table.TryGetValue(kvp.Key, out var policy) && Kind(policy) != kvp.Value)
            .ToList();
        flipped.Should().BeEmpty(
            "every documented message must map to the policy kind the documentation names — a flipped row is a " +
            "privilege change (an Organiser row flipped to Authenticated hands the command to any signed-in user)");
    }

    [Fact]
    public void The_table_carries_no_extra_rows()
    {
        var extra = CommandPolicyTable.Table.Keys.Where(t => !Expected.ContainsKey(t)).ToList();
        extra.Should().BeEmpty(
            "a row the documentation does not name has no documented policy kind — a regression is a silent change");
    }
}
