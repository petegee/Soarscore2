// kanban/completed/pilot-groups.md WI-5. Handler-level companion to WI-2
// and the analogue of register-competitor-steel-thread-plan.md WI-4: drives
// the real async handlers (not just the decides), so these prove the
// cross-aggregate reads compose with the domain checks into invariants 3
// (referential containment) and 4 (owner isolation).
//
// Owner-scoped name uniqueness is NOT asserted here either — cross-stream,
// WI-3/WI-6 territory (WI-2's header says the same). Nor is any
// per-competition `Length <= N` bound: one person belongs to many groups —
// the protection-group many-to-many shape — so total distinct members across
// an owner's groups legitimately exceeds N, and asserting the bound would be
// false. Stated here so nobody "fixes" it in.

using AwesomeAssertions;
using CsCheck;
using Soarscore.Application.Commands.PilotGroups;
using Soarscore.Application.Queries.People;
using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Application.Tests.Auth;
using Soarscore.Application.Tests.Common.People;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Xunit;

namespace Soarscore.Application.Tests.Commands.PilotGroups;

public class PilotGroupPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 17, 9, 0, 0, TimeSpan.Zero);

    private static readonly Gen<int> PoolSize = Gen.Int[1, 8];
    private static readonly int[] OwnerIndexes = [0, 1];

    // A member pick: either a real seeded PersonId (by pool index) or a
    // freshly-minted bogus one — the mix exercises both the containment
    // acceptance and the unknownPerson refusal across the run.
    private static readonly Gen<(bool IsBogus, int Index)> MemberPick =
        from isBogus in Gen.Bool
        from index in Gen.Int[0, 999]
        select (isBogus, index);

    private static PersonId Resolve((bool IsBogus, int Index) pick, PersonId[] pool) =>
        pick.IsBogus ? PersonId.New() : pool[pick.Index % pool.Length];

    private static (FakeEventStore Store, FakePeopleQuery People) SeedPeople(int poolSize, out PersonId[] pool)
    {
        var store = new FakeEventStore();
        var people = new FakePeopleQuery();
        pool = new PersonId[poolSize];
        for (var i = 0; i < poolSize; i++)
        {
            var id = PersonId.New();
            pool[i] = id;
            store.AppendAsync(
                id.Value, ExpectedVersion.NoStream, TestActor.Value,
                [new PersonRegistered(id, $"Pilot {i}", new ContactDetails { Email = $"pilot-pbt-{id.Value}@example.com" }, null, Now)])
                .GetAwaiter().GetResult();
            people.Seed(new PersonSummary(id, $"Pilot {i}", $"pilot-pbt-{id.Value}@example.com", null, null, null, []));
        }

        return (store, people);
    }

    private static void MirrorCreate(FakePeopleQuery people, PersonId owner, PilotGroupId id, string name, IReadOnlyList<PersonId> members) =>
        people.SeedPilotGroup(new PilotGroupSummary(id, owner, name, members));

    private static PilotGroup FoldGroup(FakeEventStore store, PilotGroupId id)
    {
        var events = store.ReadStreamAsync(id.Value, 0, CancellationToken.None).GetAwaiter().GetResult().Value;
        return events.Select(r => r.Event).Aggregate((PilotGroup?)null, (current, e) => PilotGroup.Apply(current, (PilotGroupEvent)e))!;
    }

    [Fact]
    public void Create_and_add_sequences_never_let_a_bogus_person_into_any_folded_group()
    {
        (from poolSize in PoolSize
         from creates in (from nameSuffix in Gen.Int[0, 3]
                          from members in MemberPick.Array[0, 3]
                          select (nameSuffix, members)).Array[0, 12]
         from adds in MemberPick.Array[0, 30]
         select (poolSize, creates, adds))
        .Sample(t =>
        {
            var (store, people) = SeedPeople(t.poolSize, out var pool);
            var owner = PersonId.New();
            var user = new FakeCurrentUser(IsAuthenticated: true, PersonId: owner);
            var clock = new FakeClock(Now);
            var createHandler = new CreatePilotGroupHandler(store, people, user, clock);
            var addHandler = new AddPilotGroupMemberHandler(store, user, clock);
            var groups = new List<PilotGroupId>();
            var takenNames = new HashSet<string>();

            foreach (var (nameSuffix, memberPicks) in t.creates)
            {
                var name = $"Group {nameSuffix}";
                var members = memberPicks.Select(p => Resolve(p, pool)).ToList();
                var result = createHandler
                    .HandleAsync(new CreatePilotGroup(name, members), CancellationToken.None)
                    .GetAwaiter().GetResult();

                var anyBogus = memberPicks.Any(p => p.IsBogus);
                var distinct = members.Distinct().Count() == members.Count;
                if (anyBogus)
                {
                    // Existence is checked before the name pre-read and the
                    // decide: a bogus member fails unknownPerson however else
                    // the request looks.
                    result.Code.Should().Be("pilotGroup.unknownPerson");
                }
                else if (takenNames.Contains(name))
                {
                    // The owner-list pre-read runs before the decide: a taken
                    // name fails nameTaken even when the members would also
                    // fail the decide's duplicate check.
                    result.Code.Should().Be("pilotGroup.nameTaken");
                }
                else if (!distinct)
                {
                    result.Code.Should().Be("pilotGroup.members.duplicate");
                }
                else
                {
                    result.IsSuccess.Should().BeTrue();
                    takenNames.Add(name);
                    groups.Add(result.Value);
                    MirrorCreate(people, owner, result.Value, name, members);
                }
            }

            foreach (var pick in t.adds)
            {
                if (groups.Count == 0)
                {
                    continue;
                }

                // Adds target real groups only here — unknown-group handling
                // is unit-tested; this test is about member integrity.
                var target = groups[pick.Index % groups.Count];
                var personRef = Resolve(pick, pool);
                var before = FoldGroup(store, target);
                var wasPresent = before.Members.Contains(personRef);
                var result = addHandler
                    .HandleAsync(new AddPilotGroupMember(target, personRef), CancellationToken.None)
                    .GetAwaiter().GetResult();

                if (pick.IsBogus)
                {
                    result.Code.Should().Be("pilotGroup.unknownPerson");
                }
                else if (wasPresent)
                {
                    result.Code.Should().Be("pilotGroup.memberAlreadyPresent");
                }
                else
                {
                    result.IsSuccess.Should().BeTrue();
                }
            }

            // The invariant: no folded group ever holds a bogus member, and
            // every member is one of the N real people — while the same person
            // may appear in many groups (no Length <= N bound here).
            foreach (var groupId in groups)
            {
                var folded = FoldGroup(store, groupId);
                folded.Members.Should().OnlyContain(m => pool.Contains(m));
                folded.Members.Distinct().Count().Should().Be(folded.Members.Length);
            }
        });
    }

    [Fact]
    public void Interleaved_commands_from_two_organisers_never_cross_the_owner_boundary()
    {
        (from poolSize in PoolSize
         from ops in (from actor in Gen.Int[0, 1]
                      from kind in Gen.Int[0, 4]
                      from target in Gen.Int[0, 999]
                      from person in MemberPick
                      from nameSuffix in Gen.Int[0, 2]
                      select (actor, kind, target, person, nameSuffix)).Array[0, 40]
         select (poolSize, ops))
        .Sample(t =>
        {
            var (store, people) = SeedPeople(t.poolSize, out var pool);
            var owners = new[] { PersonId.New(), PersonId.New() };
            var users = owners.Select(o => new FakeCurrentUser(IsAuthenticated: true, PersonId: o)).ToArray();
            var clock = new FakeClock(Now);
            var creators = owners.Select(o =>
                new CreatePilotGroupHandler(store, people, users[o == owners[0] ? 0 : 1], clock)).ToArray();
            var groups = new List<(PilotGroupId Id, PersonId Owner)>();

            foreach (var (actor, kind, target, personPick, nameSuffix) in t.ops)
            {
                var user = users[actor];
                if (kind == 0)
                {
                    var name = $"Group {nameSuffix}";
                    var handler = creators[actor];
                    var result = handler
                        .HandleAsync(new CreatePilotGroup(name, []), CancellationToken.None)
                        .GetAwaiter().GetResult();
                    if (result.IsSuccess)
                    {
                        groups.Add((result.Value, owners[actor]));
                        MirrorCreate(people, owners[actor], result.Value, name, []);
                    }
                    else
                    {
                        // Same owner, same small name pool: collisions refuse
                        // nameTaken. Cross-owner reuse is legitimate (names
                        // are owner-scoped), so no other code is reachable
                        // here — blank names are never generated.
                        result.Code.Should().Be("pilotGroup.nameTaken");
                    }

                    continue;
                }

                if (groups.Count == 0)
                {
                    continue;
                }

                var (targetId, targetOwner) = groups[target % groups.Count];
                var personRef = Resolve(personPick, pool);
                Result<PilotGroupId> mutation = kind switch
                {
                    1 => new RenamePilotGroupHandler(store, user, clock)
                        .HandleAsync(new RenamePilotGroup(targetId, $"Renamed {nameSuffix}"), CancellationToken.None)
                        .GetAwaiter().GetResult(),
                    2 => new AddPilotGroupMemberHandler(store, user, clock)
                        .HandleAsync(new AddPilotGroupMember(targetId, personRef), CancellationToken.None)
                        .GetAwaiter().GetResult(),
                    3 => new RemovePilotGroupMemberHandler(store, user, clock)
                        .HandleAsync(new RemovePilotGroupMember(targetId, personRef), CancellationToken.None)
                        .GetAwaiter().GetResult(),
                    _ => new DeletePilotGroupHandler(store, user, clock)
                        .HandleAsync(new DeletePilotGroup(targetId), CancellationToken.None)
                        .GetAwaiter().GetResult(),
                };

                if (!Equals(targetOwner, owners[actor]))
                {
                    // The isolation invariant: every cross-owner attempt fails
                    // exactly one way — nothing fails a third way, and nothing
                    // succeeds.
                    mutation.Code.Should().Be("auth.forbidden");
                }
            }

            // End-state: every folded group still belongs to its creator, holds
            // only real people as a set — B's commands never altered A's
            // groups because every attempt was refused above.
            foreach (var (groupId, creator) in groups)
            {
                var folded = FoldGroup(store, groupId);
                folded.Owner.Should().Be(creator);
                folded.Members.Should().OnlyContain(m => pool.Contains(m));
                folded.Members.Distinct().Count().Should().Be(folded.Members.Length);
            }

            // The port-level mirror: rebuild the read model from the final
            // folds into a fresh fake, and neither owner's listing contains
            // the other's rows.
            var readModel = new FakePeopleQuery();
            foreach (var (groupId, _) in groups)
            {
                var folded = FoldGroup(store, groupId);
                readModel.SeedPilotGroup(new PilotGroupSummary(groupId, folded.Owner, folded.Name, folded.Members));
            }

            foreach (var ownerIndex in OwnerIndexes)
            {
                var listed = readModel
                    .FindPilotGroupsByOwnerAsync(owners[ownerIndex], CancellationToken.None)
                    .GetAwaiter().GetResult();
                listed.Select(g => g.Id).Should()
                    .BeEquivalentTo(groups.Where(g => Equals(g.Owner, owners[ownerIndex])).Select(g => g.Id));
                var mine = new FindMyPilotGroupsHandler(users[ownerIndex], readModel)
                    .HandleAsync(new FindMyPilotGroups(), CancellationToken.None)
                    .GetAwaiter().GetResult();
                mine.IsSuccess.Should().BeTrue();
                mine.Value.Select(g => g.Id).Should()
                    .BeEquivalentTo(groups.Where(g => Equals(g.Owner, owners[ownerIndex])).Select(g => g.Id));
            }
        });
    }
}
