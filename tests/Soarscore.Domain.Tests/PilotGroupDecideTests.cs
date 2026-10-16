// kanban/in-progress/pilot-groups.md WI-1. Decide-function tests for the
// PilotGroup aggregate: happy path for all five decides, every failure code,
// and the deleted-stream refusal on every instance decide.

using AwesomeAssertions;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Xunit;

namespace Soarscore.Domain.Tests;

public class PilotGroupDecideTests
{
    private static PilotGroup CreatedGroup(
        string name = "NZ Pilots",
        IReadOnlyList<PersonId>? members = null,
        PersonId? owner = null)
    {
        var create = PilotGroup.Create(
            PilotGroupId.New(), owner ?? PersonId.New(), name, members ?? [], DateTimeOffset.UtcNow);
        create.IsSuccess.Should().BeTrue();
        return PilotGroup.Create(create.Value);
    }

    [Fact]
    public void Create_with_valid_input_succeeds_with_the_expected_event()
    {
        var id = PilotGroupId.New();
        var owner = PersonId.New();
        var members = new[] { PersonId.New(), PersonId.New() };
        var at = DateTimeOffset.UtcNow;

        var result = PilotGroup.Create(id, owner, "NZ Pilots", members, at);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new PilotGroupCreated(id, owner, "NZ Pilots", members, at));
    }

    [Fact]
    public void Create_with_no_members_succeeds_empty_groups_are_valid()
    {
        var result = PilotGroup.Create(PilotGroupId.New(), PersonId.New(), "Later", [], DateTimeOffset.UtcNow);

        result.IsSuccess.Should().BeTrue();
        result.Value.Members.Should().BeEmpty();
    }

    [Fact]
    public void Create_folds_distinct_initial_members_in_order()
    {
        var members = new[] { PersonId.New(), PersonId.New(), PersonId.New() };

        var group = CreatedGroup(members: members);

        group.Members.Should().Equal(members);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_with_a_blank_name_fails_with_a_stable_code(string blankName)
    {
        var result = PilotGroup.Create(PilotGroupId.New(), PersonId.New(), blankName, [], DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.name.blank");
    }

    [Fact]
    public void Create_with_duplicate_initial_members_is_refused()
    {
        var person = PersonId.New();

        var result = PilotGroup.Create(
            PilotGroupId.New(), PersonId.New(), "NZ Pilots", [person, person], DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.members.duplicate");
    }

    [Fact]
    public void Rename_with_a_new_name_succeeds()
    {
        var group = CreatedGroup();
        var at = DateTimeOffset.UtcNow;

        var result = group.Rename("Canterbury Pilots", at);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new PilotGroupRenamed("Canterbury Pilots", at));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Rename_with_a_blank_name_fails_with_a_stable_code(string blankName)
    {
        var result = CreatedGroup().Rename(blankName, DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.name.blank");
    }

    [Fact]
    public void AddMember_of_a_new_person_succeeds()
    {
        var group = CreatedGroup();
        var person = PersonId.New();
        var at = DateTimeOffset.UtcNow;

        var result = group.AddMember(person, at);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new PilotGroupMemberAdded(person, at));
    }

    [Fact]
    public void AddMember_then_add_again_is_refused()
    {
        var person = PersonId.New();
        var group = CreatedGroup(members: [person]);

        var result = group.AddMember(person, DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.memberAlreadyPresent");
    }

    [Fact]
    public void RemoveMember_of_a_present_member_succeeds()
    {
        var person = PersonId.New();
        var group = CreatedGroup(members: [person]);
        var at = DateTimeOffset.UtcNow;

        var result = group.RemoveMember(person, at);

        result.IsFailure.Should().BeFalse();
        result.Value.Should().Be(new PilotGroupMemberRemoved(person, at));
    }

    [Fact]
    public void RemoveMember_then_remove_again_is_refused()
    {
        var person = PersonId.New();
        var added = CreatedGroup().AddMember(person, DateTimeOffset.UtcNow);
        added.IsSuccess.Should().BeTrue();
        var group = CreatedGroup().Apply(added.Value);
        var removed = group.RemoveMember(person, DateTimeOffset.UtcNow);
        removed.IsSuccess.Should().BeTrue();
        group = group.Apply(removed.Value);

        var result = group.RemoveMember(person, DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.memberNotFound");
    }

    [Fact]
    public void RemoveMember_of_a_never_present_person_is_refused()
    {
        var result = CreatedGroup().RemoveMember(PersonId.New(), DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.memberNotFound");
    }

    [Fact]
    public void Delete_succeeds_with_the_expected_event()
    {
        var group = CreatedGroup(members: [PersonId.New()]);
        var at = DateTimeOffset.UtcNow;

        var result = group.Delete(at);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new PilotGroupDeleted(at));
    }

    [Fact]
    public void Delete_then_delete_again_is_refused_as_already_deleted()
    {
        var deleted = CreatedGroup().Delete(DateTimeOffset.UtcNow);
        deleted.IsSuccess.Should().BeTrue();
        var group = CreatedGroup().Apply(deleted.Value);

        var result = group.Delete(DateTimeOffset.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("pilotGroup.alreadyDeleted");
    }

    [Fact]
    public void Every_instance_decide_against_a_deleted_group_is_refused()
    {
        var deleted = CreatedGroup(members: [PersonId.New()]).Delete(DateTimeOffset.UtcNow);
        deleted.IsSuccess.Should().BeTrue();

        // Fold deletion onto a group carrying the same member so the
        // add/remove probes below are meaningful (present/absent in the fold).
        var member = PersonId.New();
        var group = CreatedGroup(members: [member]).Apply(deleted.Value);

        group.Rename("Resurrected", DateTimeOffset.UtcNow).Code.Should().Be("pilotGroup.deleted");
        group.AddMember(PersonId.New(), DateTimeOffset.UtcNow).Code.Should().Be("pilotGroup.deleted");
        group.RemoveMember(member, DateTimeOffset.UtcNow).Code.Should().Be("pilotGroup.deleted");
    }

    [Fact]
    public void Fold_of_a_duplicate_add_is_tolerant_the_decide_still_refuses_it()
    {
        var person = PersonId.New();
        var group = CreatedGroup(members: [person]);

        // Replay tolerance: folding the same add twice is no change, never a
        // second entry — the decide above is what refuses it.
        var folded = group.Apply(new PilotGroupMemberAdded(person, DateTimeOffset.UtcNow));

        folded.Members.Should().Equal([person]);
        group.AddMember(person, DateTimeOffset.UtcNow).Code.Should().Be("pilotGroup.memberAlreadyPresent");
    }

    [Fact]
    public void Change_event_folded_with_no_current_projection_throws()
    {
        var act = () => PilotGroup.Apply(null, new PilotGroupRenamed("Late", DateTimeOffset.UtcNow));

        act.Should().Throw<ArgumentException>();
    }
}
