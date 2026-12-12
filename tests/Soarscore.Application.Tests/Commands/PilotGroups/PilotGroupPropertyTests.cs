// Real handlers: referential containment and owner isolation up to 65 people. No per-competition
// bound on members is asserted: a person joins many groups, so it would be false.

using System.Collections.Concurrent;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Application.Commands.PilotGroups;
using Soarscore.Application.Queries.People;
using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Application.Tests.Auth;
using Soarscore.Application.Tests.Common.People;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Xunit;

namespace Soarscore.Application.Tests.Commands.PilotGroups;

public class PilotGroupPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 17, 9, 0, 0, TimeSpan.Zero);

    private static readonly Gen<int> PoolSize = Gen.Int[1, 65];

    // Mixing seeded and bogus ids exercises both containment acceptance and unknownPerson.
    private static readonly Gen<(bool IsBogus, int Index)> MemberPick =
        from isBogus in Gen.Bool
        from index in Gen.Int[0, 999]
        select (isBogus, index);

    private static PersonId Resolve((bool IsBogus, int Index) pick, PersonId[] pool) =>
        pick.IsBogus ? PersonId.New() : pool[pick.Index % pool.Length];

    // Removes are aimed at present members, since a pool-wide pick would rarely reach the success arm.
    private static PersonId RemoveTarget((bool IsBogus, int Index) pick, PilotGroup target, PersonId[] pool) =>
        !pick.IsBogus && target.DeletedAt is null && target.Members.Length > 0
            ? target.Members[pick.Index % target.Members.Length]
            : Resolve(pick, pool);

    private static (FakeEventStore Store, FakePeopleQuery People) SeedPeople(int poolSize, out PersonId[] pool)
    {
        var store = new FakeEventStore();
        var people = new FakePeopleQuery();
        pool = new PersonId[poolSize];
        foreach (var i in Enumerable.Range(0, poolSize))
        {
            var id = PersonId.New();
            pool[i] = id;
            store.AppendAsync(
                id.Value, ExpectedVersion.NoStream, TestActor.Value,
                [new PersonRegistered(id, $"Pilot {i}", new ContactDetails { Email = $"pilot-pbt-{id.Value}@example.com" }, null, Now)],
                CancellationToken.None).GetAwaiter().GetResult();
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

    private static long StreamVersion(FakeEventStore store, PilotGroupId id) =>
        store.ReadStreamAsync(id.Value, 0, CancellationToken.None).GetAwaiter().GetResult().Value.Count;

    /// <summary>A branch counter, as CsCheck has no Classify: Hit during Sample, then RequireReached
    /// proves the hard cases were exercised.</summary>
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
    public void Create_and_add_sequences_never_let_a_bogus_person_into_any_folded_group()
    {
        // Coverage spans the whole run, since a shrunk sample may refuse every create.
        var coverage = new Coverage();
        (from poolSize in PoolSize
         from creates in (from nameSuffix in Gen.Int[0, 3]
                          from members in MemberPick.Array[0, 65]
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
                    // Existence is checked before the name pre-read, so a bogus member always fails unknownPerson.
                    result.Code.Should().Be("pilotGroup.unknownPerson");
                    coverage.Hit("createBogusRefused");
                }
                else if (takenNames.Contains(name))
                {
                    // The name pre-read runs before the decide, so nameTaken wins over duplicate members.
                    result.Code.Should().Be("pilotGroup.nameTaken");
                    coverage.Hit("createNameTaken");
                }
                else if (!distinct)
                {
                    result.Code.Should().Be("pilotGroup.members.duplicate");
                    coverage.Hit("createDuplicateRefused");
                }
                else
                {
                    result.IsSuccess.Should().BeTrue();
                    takenNames.Add(name);
                    groups.Add(result.Value);
                    MirrorCreate(people, owner, result.Value, name, members);
                    coverage.Hit("created");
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
                    // Invariant 3: no bogus member ever accepted, every bogus
                    // refusal pilotGroup.unknownPerson.
                    result.Code.Should().Be("pilotGroup.unknownPerson");
                    coverage.Hit("addBogusRefused");
                }
                else if (wasPresent)
                {
                    // The Domain decide's duplicate-member refusal.
                    result.Code.Should().Be("pilotGroup.memberAlreadyPresent");
                    coverage.Hit("addAlreadyPresent");
                }
                else
                {
                    result.IsSuccess.Should().BeTrue();
                    coverage.Hit("addAccepted");
                }
            }

            // Every folded member is a real person. A HashSet avoids the array's span Contains overload.
            var known = pool.ToHashSet();
            foreach (var groupId in groups)
            {
                var folded = FoldGroup(store, groupId);
                folded.Members.Should().OnlyContain(m => known.Contains(m));
                folded.Members.Distinct().Count().Should().Be(folded.Members.Length);
            }

        });
        coverage.RequireReached("created", "addAccepted", "addBogusRefused", "addAlreadyPresent");
    }

    [Fact]
    public void Interleaved_commands_from_two_organisers_never_cross_the_owner_boundary()
    {
        var coverage = new Coverage();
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
            var creators = owners.Select((_, i) => new CreatePilotGroupHandler(store, people, users[i], clock)).ToArray();
            var groups = new List<(PilotGroupId Id, PersonId Owner)>();

            foreach (var (actor, kind, target, personPick, nameSuffix) in t.ops)
            {
                var user = users[actor];
                if (kind == 0)
                {
                    var name = $"Group {nameSuffix}";
                    var result = creators[actor]
                        .HandleAsync(new CreatePilotGroup(name, []), CancellationToken.None)
                        .GetAwaiter().GetResult();
                    if (result.IsSuccess)
                    {
                        groups.Add((result.Value, owners[actor]));
                        MirrorCreate(people, owners[actor], result.Value, name, []);
                        coverage.Hit("created");
                    }
                    else
                    {
                        // Cross-owner reuse is legitimate and names are never blank, so only nameTaken is reachable.
                        result.Code.Should().Be("pilotGroup.nameTaken");
                        coverage.Hit("createNameTaken");
                    }

                    continue;
                }

                if (groups.Count == 0)
                {
                    continue;
                }

                var (targetId, targetOwner) = groups[target % groups.Count];
                var isCrossOwner = !Equals(targetOwner, owners[actor]);
                var versionBefore = isCrossOwner ? StreamVersion(store, targetId) : 0L;
                var removeRef = kind == 3 ? RemoveTarget(personPick, FoldGroup(store, targetId), pool) : default;
                var mutation = kind switch
                {
                    1 => new RenamePilotGroupHandler(store, user, clock)
                        .HandleAsync(new RenamePilotGroup(targetId, $"Renamed {nameSuffix}"), CancellationToken.None)
                        .GetAwaiter().GetResult(),
                    2 => new AddPilotGroupMemberHandler(store, user, clock)
                        .HandleAsync(new AddPilotGroupMember(targetId, Resolve(personPick, pool)), CancellationToken.None)
                        .GetAwaiter().GetResult(),
                    3 => new RemovePilotGroupMemberHandler(store, user, clock)
                        .HandleAsync(new RemovePilotGroupMember(targetId, removeRef), CancellationToken.None)
                        .GetAwaiter().GetResult(),
                    _ => new DeletePilotGroupHandler(store, user, clock)
                        .HandleAsync(new DeletePilotGroup(targetId), CancellationToken.None)
                        .GetAwaiter().GetResult(),
                };

                if (isCrossOwner)
                {
                    // The isolation invariant: every cross-owner attempt fails
                    // exactly one way — auth.forbidden — and no append lands.
                    mutation.Code.Should().Be("auth.forbidden");
                    coverage.Hit("crossOwnerRefused");
                    StreamVersion(store, targetId).Should().Be(versionBefore,
                        "no append lands on the target stream after a cross-owner refusal");
                }
                else if (kind == 1 && mutation.IsSuccess)
                {
                    people.MirrorRename(targetId, $"Renamed {nameSuffix}");
                    coverage.Hit("renamed");
                }
                else if (kind == 2 && mutation.IsSuccess)
                {
                    coverage.Hit("addAccepted");
                }
                else if (kind == 3 && mutation.IsSuccess)
                {
                    coverage.Hit("removed");
                }
                else if (kind == 4 && mutation.IsSuccess)
                {
                    coverage.Hit("deleted");
                }
            }

            // Every cross-owner attempt was refused, so each group keeps its creator and only real people.
            var knownOwners = pool.ToHashSet();
            foreach (var (groupId, creator) in groups)
            {
                var folded = FoldGroup(store, groupId);
                folded.Owner.Should().Be(creator);
                folded.Members.Should().OnlyContain(m => knownOwners.Contains(m));
                folded.Members.Distinct().Count().Should().Be(folded.Members.Length);
            }

            // Port-level mirror: neither owner's listing contains the other's rows.
            var readModel = new FakePeopleQuery();
            foreach (var (groupId, _) in groups)
            {
                var folded = FoldGroup(store, groupId);
                readModel.SeedPilotGroup(new PilotGroupSummary(groupId, folded.Owner, folded.Name, folded.Members));
            }

            foreach (var (owner, ownerIndex) in owners.Select((o, i) => (o, i)))
            {
                var listed = readModel
                    .FindPilotGroupsByOwnerAsync(owner, CancellationToken.None)
                    .GetAwaiter().GetResult();
                listed.Select(g => g.Id).Should().BeEquivalentTo(
                    groups.Where(g => Equals(g.Owner, owner)).Select(g => g.Id),
                    "owner {0}'s listing contains none of the other owner's rows", owner);
                var mine = new FindMyPilotGroupsHandler(users[ownerIndex], readModel)
                    .HandleAsync(new FindMyPilotGroups(), CancellationToken.None)
                    .GetAwaiter().GetResult();
                mine.Value.Select(g => g.Id).Should().BeEquivalentTo(
                    groups.Where(g => Equals(g.Owner, owner)).Select(g => g.Id));
            }

        });
        coverage.RequireReached("created", "crossOwnerRefused", "renamed", "addAccepted", "removed", "deleted");
    }
}
