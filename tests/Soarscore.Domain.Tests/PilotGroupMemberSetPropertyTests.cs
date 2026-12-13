// MemberSetIntegrity at the Domain layer: pool 1-65, create with 0-65 members, 0-100 repeating ops.
// CsCheck has no Classify, so Hit() counts branches and RequireReached() asserts all were reached.

using System.Collections.Concurrent;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Xunit;

namespace Soarscore.Domain.Tests;

public class PilotGroupMemberSetPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 17, 9, 0, 0, TimeSpan.Zero);

    // 1-65 distinct PersonIds; ops draw with repetition, so add-when-present and
    // remove-when-absent occur.
    private static readonly Gen<int> PoolSize = Gen.Int[1, 65];

    // kind 0-3 add, 4-6 remove, 7 rename, 8 delete (mid-sequence; double delete refused).
    // index is reduced modulo the pool size, so repetition is deliberate.
    private static readonly Gen<(int Kind, int Index)> Op =
        from kind in Gen.Int[0, 8]
        from index in Gen.Int[0, 999]
        select (kind, index);

    // Create-time members: a pick per member, from the pool with repetition —
    // the decide's duplicate check must be exercised, not just the empty start.
    private static readonly Gen<int> MemberPick = Gen.Int[0, 999];

    /// <summary>CsCheck has no Classify: counts branches in Sample and asserts all were reached.</summary>
    private sealed class Coverage
    {
        // Sample runs its iterations in parallel: a plain HashSet corrupts
        // under concurrent Add, so the labels go in a thread-safe store.
        private readonly ConcurrentDictionary<string, byte> labels = new();

        public void Hit(string label) => this.labels.TryAdd(label, 0);

        public void RequireReached(params string[] expected) =>
            expected.Where(label => !this.labels.ContainsKey(label)).Should().BeEmpty(
                "branches [{0}] were never reached; hit: [{1}]",
                string.Join(", ", expected), string.Join(", ", this.labels.Keys));
    }

    [Fact]
    public void Random_add_remove_rename_delete_sequences_keep_the_member_set_invariant()
    {
        // Hit() per decide arm, RequireReached() after the run, so coverage is asserted.
        var coverage = new Coverage();
        (from poolSize in PoolSize
             // Half the starts are empty: MemberPick.Array[0, 65] alone would rarely produce one.
         from createMembers in (from isEmpty in Gen.Bool
                                from members in isEmpty
                                    ? Gen.Const<int[]>([])
                                    : MemberPick.Array[1, 65]
                                select members)
         from ops in Op.Array[0, 100]
         select (poolSize, createMembers, ops))
        .Sample(t =>
        {
            var owner = PersonId.New();
            var pool = Enumerable.Range(0, t.poolSize).Select(_ => PersonId.New()).ToArray();
            var memberList = t.createMembers.Select(i => pool[i % t.poolSize]).ToList();

            // Creation also exercises the pilotGroup.members.duplicate refusal.
            var create = PilotGroup.Create(PilotGroupId.New(), owner, "Property Group", memberList, Now);
            if (memberList.Distinct().Count() != memberList.Count)
            {
                create.IsSuccess.Should().BeFalse();
                create.Code.Should().Be("pilotGroup.members.duplicate");
                coverage.Hit("createdDuplicate");
                memberList = [.. memberList.Distinct()];
                create = PilotGroup.Create(PilotGroupId.New(), owner, "Property Group", memberList, Now);
            }

            create.IsSuccess.Should().BeTrue();
            coverage.Hit(memberList.Count == 0 ? "createdEmpty" : "createdWithMembers");
            var group = PilotGroup.Create(create.Value);
            var deleted = false;
            PersonId[] membersAtDelete = [];

            foreach (var (kind, index) in t.ops)
            {
                var person = pool[index % t.poolSize];
                var wasPresent = group.Members.Contains(person);
                var membersBefore = group.Members;

                if (kind <= 3)
                {
                    var result = group.AddMember(person, Now);
                    if (result.IsSuccess)
                    {
                        deleted.Should().BeFalse();
                        wasPresent.Should().BeFalse();
                        group = group.Apply(result.Value);
                        group.Members.Should().Equal(membersBefore.Add(person));
                        coverage.Hit("addSuccess");
                    }
                    else
                    {
                        result.Code.Should().BeOneOf("pilotGroup.memberAlreadyPresent", "pilotGroup.deleted");
                        if (result.Code == "pilotGroup.memberAlreadyPresent")
                        {
                            wasPresent.Should().BeTrue();
                            coverage.Hit("addRefusedPresent");
                        }
                        else
                        {
                            deleted = true;
                            coverage.Hit("addRefusedDeleted");
                        }
                    }
                }
                else if (kind <= 6)
                {
                    var result = group.RemoveMember(person, Now);
                    if (result.IsSuccess)
                    {
                        deleted.Should().BeFalse();
                        wasPresent.Should().BeTrue();
                        group = group.Apply(result.Value);
                        group.Members.Should().Equal(membersBefore.Remove(person));
                        coverage.Hit("removeSuccess");
                    }
                    else
                    {
                        result.Code.Should().BeOneOf("pilotGroup.memberNotFound", "pilotGroup.deleted");
                        if (result.Code == "pilotGroup.memberNotFound")
                        {
                            wasPresent.Should().BeFalse();
                            coverage.Hit("removeRefusedAbsent");
                        }
                        else
                        {
                            deleted = true;
                            coverage.Hit("removeRefusedDeleted");
                        }
                    }
                }
                else if (kind == 7)
                {
                    // Rename leaves members alone and takes the event's name (same name is legal);
                    // a deleted group refuses.
                    var result = group.Rename($"Renamed {index}", Now);
                    if (!deleted)
                    {
                        result.IsSuccess.Should().BeTrue();
                        group = group.Apply(result.Value);
                        group.Members.Should().Equal(membersBefore);
                        group.Name.Should().Be($"Renamed {index}");
                        coverage.Hit("rename");
                    }
                    else
                    {
                        result.IsSuccess.Should().BeFalse();
                        result.Code.Should().Be("pilotGroup.deleted");
                        coverage.Hit("renameRefusedDeleted");
                    }
                }
                else if (kind == 8)
                {
                    // Double delete is refused — the history is kept, the
                    // mutation refused with the same code as the first.
                    var result = group.Delete(Now);
                    if (!deleted)
                    {
                        result.IsSuccess.Should().BeTrue();
                        group = group.Apply(result.Value);
                        deleted = true;
                        membersAtDelete = [.. group.Members];
                        coverage.Hit("deleteSuccess");
                    }
                    else
                    {
                        result.IsSuccess.Should().BeFalse();
                        result.Code.Should().Be("pilotGroup.alreadyDeleted");
                        coverage.Hit("doubleDeleteRefused");
                    }
                }

                // Members stay a set, the owner never moves, and the fold keeps them after delete
                // because the stream is the audit trail.
                group.Members.Distinct().Count().Should().Be(group.Members.Length);
                group.Owner.Should().Be(owner);
                if (deleted)
                {
                    group.Members.Should().Equal(membersAtDelete);
                }
            }
        });
        coverage.RequireReached(
            "createdEmpty",
            "createdWithMembers",
            "createdDuplicate",
            "addSuccess",
            "addRefusedPresent",
            "addRefusedDeleted",
            "removeSuccess",
            "removeRefusedAbsent",
            "removeRefusedDeleted",
            "rename",
            "renameRefusedDeleted",
            "deleteSuccess",
            "doubleDeleteRefused");
    }
}
