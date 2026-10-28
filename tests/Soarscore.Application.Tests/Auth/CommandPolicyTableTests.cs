// authentication-and-authorisation.md WI-10 — the companion unit test for the
// enforcement-totality property: the table's mapping is pinned against the
// documented §Per-command policy table, so a flipped row (e.g. an Organiser
// row flipped to Authenticated) fails here before the property test's
// principal-state sweep gets a chance. The property remains the totality
// oracle over the pipeline; this test is the *mapping* oracle over the table.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application.Auth.Policies;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Commands.PilotGroups;
using Soarscore.Application.Queries.CompetitionClasses;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Queries.People;
using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Application.Queries.Tapes;
using Xunit;

namespace Soarscore.Application.Tests.Auth;

public class CommandPolicyTableTests
{
    // The documented §Per-command policy table — "O" = OrganiserPolicy,
    // "A" = AuthenticatedPolicy, "S" = SelfOrOrganiserPolicy,
    // "C" = CapturePolicyPolicy, "K" = ContactDetailsPolicy.
    // The documented §Per-command policy table lives in DocumentedPolicyTable —
    // the one oracle both the mapping test and the enforcement-totality
    // property read (rem_auth-test-coverage-gaps WI-1/I1).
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
