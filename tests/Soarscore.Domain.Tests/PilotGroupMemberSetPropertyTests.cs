// kanban/in-progress/rem_pilot-groups-test-coverage-gaps.md WI-2. Property
// test for named invariant 2 (MemberSetIntegrity) at the Domain layer —
// the only place the member set is the aggregate's own decision.
//
// Generators widened to the story's named scale: a member pool of 1–65
// PersonIds (the contest scale ceiling), a create with 0–65 generated members
// (so `members.duplicate` and a non-empty start are generated, not just the
// empty start the old generator always produced), and 0–100 ops (add/remove/
// rename/delete) with deliberate repetition.
//
// CsCheck 4.9.1 has no Classify: a private per-run counter Hit()s per branch
// during Sample and RequireReached() after it, which both records the
// generator's coverage and asserts every branch was reached.

using System.Collections.Concurrent;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Xunit;

namespace Soarscore.Domain.Tests;

public class PilotGroupMemberSetPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 17, 9, 0, 0, TimeSpan.Zero);

    // The pool: 1–65 distinct PersonIds — the contest scale ceiling. Ops are
    // drawn from this pool with repetition, so add-when-present and
    // remove-when-absent are generated, not just happy paths.
    private static readonly Gen<int> PoolSize = Gen.Int[1, 65];

    // kind 0-3 add, 4-6 remove, 7-8 rename, 9 delete — adds and removes
    // dominate (the set under test); renames probe projection-independence;
    // deletes land mid-sequence with repetition (double delete is refused,
    // not a second event). index: a wide raw draw reduced modulo the pool
    // size, so repetition is deliberate, not accidental.
    private static readonly Gen<(int Kind, int Index)> Op =
        from kind in Gen.Int[0, 8]
        from index in Gen.Int[0, 999]
        select (kind, index);

    // Create-time members: a pick per member, from the pool with repetition —
    // the decide's duplicate check must be exercised, not just the empty start.
    private static readonly Gen<int> MemberPick = Gen.Int[0, 999];

    /// <summary>
    /// CsCheck 4.9.1 has no Classify: a per-run branch counter, Hit() during
    /// Sample and RequireReached() after it, both records the generator's
    /// coverage and asserts every branch was reached.
    /// </summary>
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
        // CsCheck 4.9.1 has no Classify: one counter for the whole run, Hit()
        // per decide arm inside every sample, RequireReached() after the run —
        // the generator's coverage is asserted, not just commented.
        var coverage = new Coverage();
        (from poolSize in PoolSize
             // A 50/50 split between an empty start and 1–65 members: the empty
             // branch must be reached in every run, which MemberPick.Array[0, 65]
             // (empty ~0.1% of samples) could not guarantee.
         from createMembers in (from isEmpty in Gen.Bool
                                from members in isEmpty
                                    ? Gen.Const<int[]>(Array.Empty<int>())
                                    : MemberPick.Array[1, 65]
                                select members)
         from ops in Op.Array[0, 100]
         select (poolSize, createMembers, ops))
        .Sample(t =>
        {
            var owner = PersonId.New();
            var pool = Enumerable.Range(0, t.poolSize).Select(_ => PersonId.New()).ToArray();
            var memberList = t.createMembers.Select(i => pool[i % t.poolSize]).ToList();

            // The decide refuses duplicate members at creation — the
            // pilotGroup.members.duplicate arm must be exercised, not just
            // the empty start.
            var create = PilotGroup.Create(PilotGroupId.New(), owner, "Property Group", memberList, Now);
            if (memberList.Distinct().Count() != memberList.Count)
            {
                create.IsSuccess.Should().BeFalse();
                create.Code.Should().Be("pilotGroup.members.duplicate");
                coverage.Hit("createdDuplicate");
                memberList = memberList.Distinct().ToList();
                create = PilotGroup.Create(PilotGroupId.New(), owner, "Property Group", memberList, Now);
            }

            create.IsSuccess.Should().BeTrue();
            coverage.Hit(memberList.Count == 0 ? "createdEmpty" : "createdWithMembers");
            var group = PilotGroup.Create(create.Value);
            var deleted = false;
            var membersAtDelete = Array.Empty<PersonId>();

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
                    // Rename invariance: the member set is untouched, the
                    // name becomes the event's name (rename-to-same-name is
                    // legal and lands the same way); a deleted group refuses.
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
