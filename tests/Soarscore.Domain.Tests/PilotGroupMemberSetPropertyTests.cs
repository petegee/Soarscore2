// kanban/in-progress/pilot-groups.md WI-2. Property test for named invariant 2
// (member-set integrity): members are always a set, rejections name the true
// present/absent state, deletion keeps history while refusing mutation, and
// renames never touch the member set or the owner.
//
// In the model-based style CompetitionFieldPropertyTests establishes: a small
// pool (1..8 PersonIds) drawn from *with repetition* over a long op sequence
// (0..40), so duplicate adds and absent removes are frequent rather than rare.
//
// Owner-scoped name uniqueness is NOT asserted here — it is cross-stream and
// belongs to WI-3's pre-read (friendly failure) and WI-6's unique index
// (arbiter). Likewise the per-competition `Length <= N` bound does not
// transfer anywhere in this file: a group is one organiser's working set, not
// a competition field.

using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Xunit;

namespace Soarscore.Domain.Tests;

public class PilotGroupMemberSetPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 17, 9, 0, 0, TimeSpan.Zero);

    private static readonly Gen<int> PoolSize = Gen.Int[1, 8];

    // kind: 0-3 add, 4-6 remove, 7-8 rename, 9 delete — adds and removes
    // dominate (the set under test); renames probe projection-independence;
    // deletes land mid-sequence with repetition (double delete is refused, not
    // a second event). index: a wide raw draw reduced modulo the pool size, so
    // repetition is deliberate, not accidental.
    private static readonly Gen<(int Kind, int Index)> Op =
        from kind in Gen.Int[0, 9]
        from index in Gen.Int[0, 999]
        select (kind, index);

    [Fact]
    public void Random_add_remove_rename_delete_sequences_keep_the_member_set_invariant()
    {
        (from poolSize in PoolSize
         from ops in Op.Array[0, 40]
         select (poolSize, ops))
        .Sample(t =>
        {
            var owner = PersonId.New();
            var pool = Enumerable.Range(0, t.poolSize).Select(_ => PersonId.New()).ToArray();
            var create = PilotGroup.Create(PilotGroupId.New(), owner, "Property Group", [], Now);
            create.IsSuccess.Should().BeTrue();
            var group = PilotGroup.Create(create.Value);
            var deleted = false;
            var membersAtDelete = Array.Empty<PersonId>();

            foreach (var (kind, index) in t.ops)
            {
                var personRef = pool[index % t.poolSize];
                var wasPresent = group.Members.Contains(personRef);
                var membersBefore = group.Members;
                var ownerBefore = group.Owner;

                if (kind <= 3)
                {
                    var result = group.AddMember(personRef, Now);
                    if (result.IsSuccess)
                    {
                        deleted.Should().BeFalse("a mutation succeeding after deletion would resurrect the group");
                        wasPresent.Should().BeFalse();
                        group = group.Apply(result.Value);
                        group.Members.Should().Equal(membersBefore.Add(personRef));
                    }
                    else
                    {
                        result.Code.Should().BeOneOf(
                            "pilotGroup.memberAlreadyPresent", "pilotGroup.deleted");
                        if (result.Code == "pilotGroup.memberAlreadyPresent")
                        {
                            wasPresent.Should().BeTrue("the refusal must name the true state");
                            deleted.Should().BeFalse();
                        }
                        else
                        {
                            deleted.Should().BeTrue();
                        }
                    }
                }
                else if (kind <= 6)
                {
                    var result = group.RemoveMember(personRef, Now);
                    if (result.IsSuccess)
                    {
                        deleted.Should().BeFalse("a mutation succeeding after deletion would resurrect the group");
                        wasPresent.Should().BeTrue();
                        group = group.Apply(result.Value);
                        group.Members.Should().Equal(membersBefore.Remove(personRef));
                    }
                    else
                    {
                        result.Code.Should().BeOneOf(
                            "pilotGroup.memberNotFound", "pilotGroup.deleted");
                        if (result.Code == "pilotGroup.memberNotFound")
                        {
                            wasPresent.Should().BeFalse("the refusal must name the true state");
                            deleted.Should().BeFalse();
                        }
                        else
                        {
                            deleted.Should().BeTrue();
                        }
                    }
                }
                else if (kind <= 8)
                {
                    var result = group.Rename($"Rename {index}", Now);
                    if (result.IsSuccess)
                    {
                        deleted.Should().BeFalse("a mutation succeeding after deletion would resurrect the group");
                        group = group.Apply(result.Value);
                        group.Name.Should().Be($"Rename {index}");
                    }
                    else
                    {
                        result.Code.Should().Be("pilotGroup.deleted");
                        deleted.Should().BeTrue();
                    }

                    // Projection-independence: the member set is invariant
                    // under renames — accepted or refused, Members and Owner
                    // never move.
                    group.Members.Should().Equal(membersBefore);
                    group.Owner.Should().Be(ownerBefore);
                }
                else
                {
                    var result = group.Delete(Now);
                    if (result.IsSuccess)
                    {
                        deleted.Should().BeFalse("only the first delete appends");
                        deleted = true;
                        membersAtDelete = [.. group.Members];
                        group = group.Apply(result.Value);
                        group.DeletedAt.Should().Be(Now);
                    }
                    else
                    {
                        result.Code.Should().BeOneOf(
                            "pilotGroup.alreadyDeleted", "pilotGroup.deleted");
                        deleted.Should().BeTrue();
                    }
                }

                // After every step: members are always a set; the owner never
                // moves; post-delete the fold still carries the full member
                // list (history is kept — the stream is the audit trail).
                group.Members.Distinct().Count().Should().Be(group.Members.Length);
                group.Owner.Should().Be(owner);
                if (deleted)
                {
                    group.Members.Should().Equal(membersAtDelete);
                }
            }
        });
    }
}
