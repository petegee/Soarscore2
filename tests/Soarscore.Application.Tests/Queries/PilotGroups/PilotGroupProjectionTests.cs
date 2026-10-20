// kanban/completed/pilot-groups.md WI-4. Fold tests for the pilot-group
// rows of the `people` read model: create → add ×2 → duplicate-add replay →
// remove → rename → delete-returns-null, plus change-against-null throws.

using AwesomeAssertions;
using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Xunit;

namespace Soarscore.Application.Tests.Queries.PilotGroups;

public class PilotGroupProjectionTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 17, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Full_lifecycle_folds_create_adds_duplicate_replay_remove_rename_delete_to_null()
    {
        var id = PilotGroupId.New();
        var owner = PersonId.New();
        var alice = PersonId.New();
        var bob = PersonId.New();

        PilotGroupSummary? current = PilotGroupProjection.Apply(
            null, new PilotGroupCreated(id, owner, "NZ Pilots", [], Now));
        current!.Id.Should().Be(id);
        current.Owner.Should().Be(owner);
        current.Name.Should().Be("NZ Pilots");
        current.Members.Should().BeEmpty();

        current = PilotGroupProjection.Apply(current, new PilotGroupMemberAdded(alice, Now));
        current = PilotGroupProjection.Apply(current, new PilotGroupMemberAdded(bob, Now));
        current!.Members.Should().Equal([alice, bob]);

        // Duplicate-add replay folds to no change — the decide's refusal, not
        // the fold's (PilotGroup.cs's Apply precedent).
        current = PilotGroupProjection.Apply(current, new PilotGroupMemberAdded(alice, Now));
        current!.Members.Should().Equal([alice, bob]);

        current = PilotGroupProjection.Apply(current, new PilotGroupMemberRemoved(alice, Now));
        current!.Members.Should().Equal([bob]);

        // Removing an absent member folds to no change — same tolerance.
        current = PilotGroupProjection.Apply(current, new PilotGroupMemberRemoved(alice, Now));
        current!.Members.Should().Equal([bob]);

        current = PilotGroupProjection.Apply(current, new PilotGroupRenamed("Canterbury", Now));
        current!.Id.Should().Be(id);
        current.Owner.Should().Be(owner);
        current.Name.Should().Be("Canterbury");
        current.Members.Should().Equal([bob]);

        // Deleted returns null — the fold-level "row absent" signal while the
        // stream keeps the history. Null alone removes nothing on either
        // backend; WI-6's explicit per-store document delete translates it.
        current = PilotGroupProjection.Apply(current, new PilotGroupDeleted(Now));
        current.Should().BeNull();
    }

    [Fact]
    public void Create_carries_the_initial_members_in_order()
    {
        var members = new[] { PersonId.New(), PersonId.New() };

        var row = PilotGroupProjection.Apply(
            null, new PilotGroupCreated(PilotGroupId.New(), PersonId.New(), "NZ Pilots", members, Now));

        row!.Members.Should().Equal(members);
    }

    [Theory]
    [InlineData(typeof(PilotGroupRenamed))]
    [InlineData(typeof(PilotGroupMemberAdded))]
    [InlineData(typeof(PilotGroupMemberRemoved))]
    [InlineData(typeof(PilotGroupDeleted))]
    public void Change_against_nothing_throws_the_Require_rule(Type eventType)
    {
        ArgumentNullException.ThrowIfNull(eventType);
        PilotGroupEvent @event = eventType.Name switch
        {
            nameof(PilotGroupRenamed) => new PilotGroupRenamed("Late", Now),
            nameof(PilotGroupMemberAdded) => new PilotGroupMemberAdded(PersonId.New(), Now),
            nameof(PilotGroupMemberRemoved) => new PilotGroupMemberRemoved(PersonId.New(), Now),
            _ => new PilotGroupDeleted(Now),
        };

        var act = () => PilotGroupProjection.Apply(null, @event);

        act.Should().Throw<ArgumentException>();
    }
}
