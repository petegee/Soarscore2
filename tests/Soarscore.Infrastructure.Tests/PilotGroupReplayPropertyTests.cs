// Replayed pilot-group rows equal each history's final state. Histories use fixed
// seeds and share one rebuild, since a rebuild is a whole-log operation.

using AwesomeAssertions;
using CsCheck;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Commands.PilotGroups;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Soarscore.Infrastructure.People;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public abstract class PilotGroupReplayPropertyTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    // A local ICurrentUser carrying only the PersonId used for owner attribution.
    private sealed record ReplayUser(PersonId? PersonId) : ICurrentUser
    {
        public bool IsAuthenticated => PersonId is not null;

        public string? Provider => null;

        public string? Subject => null;

        public string? Email => null;

        public string? Name => null;

        public bool EmailVerified => true;

        public IReadOnlyList<PersonRole> Roles => [];

        public bool HasRole(PersonRole role) => false;

        public Actor Actor => PersonId is null
            ? Actor.Anonymous
            : Actor.ForPerson(PersonId, "test", "test");
    }

    // The generated history shape: how many renames, how many member adds and
    // removes, and whether the group is deleted (freeing its name for reuse).
    private const int HistoryCount = 8;

    // Renames, member operations, delete and name reuse; fixed seeds, since every
    // append is a real store round trip.
    private static readonly Gen<(int Renames, int MemberOps, bool DeleteAndReuse)> HistoryShapeGen =
        from renames in Gen.Int[0, 2]
        from memberOps in Gen.Int[0, 3]
        from deleteAndReuse in Gen.Bool
        select (renames, memberOps, deleteAndReuse);

    // Fixed seeds, so the drawn shape mix is deterministic run to run; the
    // coverage assertions below pin that every shape branch is reached.
    private static readonly uint[] ShapeSeeds = [0x9E3779B9u, 0x85EBCA6Bu, 0xC2B2AE35u];

    private async Task<PersonId> RegisterPersonAsync(string email)
    {
        var registerHandler = new RegisterPersonHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var registered = await registerHandler.HandleAsync(
            new RegisterPerson("Replay Pilot", new ContactDetails { Email = email }, Club: null),
            TestContext.Current.CancellationToken);
        registered.IsSuccess.Should().BeTrue();

        return registered.Value;
    }

    [Fact]
    public async Task Generated_histories_replay_to_the_final_folded_state()
    {
        // The member pool: registered once, shared by every history — people
        // are never deleted, so the containment reads stay sound throughout.
        var pool = new List<PersonId>();
        foreach (var i in Enumerable.Range(0, 2))
        {
            pool.Add(await RegisterPersonAsync($"pilot-group-replay-{i}@example.com"));
        }

        // Three seeds by eight histories: deterministic and bounded.
        var shapes = new List<(int Renames, int MemberOps, bool DeleteAndReuse)>();
        foreach (var seed in ShapeSeeds)
        {
            var pcg = new PCG(seed);
            var size = new Size(50ul);
            foreach (var _ in Enumerable.Range(0, HistoryCount))
            {
                shapes.Add(HistoryShapeGen.Generate(pcg, size, out size));
            }
        }

        shapes.Should().Contain(s => s.Renames > 0, "the generator must reach renamed histories");
        shapes.Should().Contain(s => s.MemberOps > 0, "the generator must reach edited histories");
        shapes.Should().Contain(s => s.DeleteAndReuse, "the generator must reach deleted-and-reused histories");
        shapes.Should().Contain(s => !s.DeleteAndReuse, "the generator must reach surviving histories");

        var clock = TimeProvider.System;
        var finalStates = new List<(PilotGroupId Id, PilotGroupId FinalId, PersonId Owner, string Name, IReadOnlyList<PersonId> MemberSet, bool Deleted)>();

        foreach (var (renames, memberOps, deleteAndReuse) in shapes)
        {
            var owner = PersonId.New();
            var user = new ReplayUser(owner);
            var name = $"Replay {finalStates.Count}";
            var memberSet = new List<PersonId>();

            var createHandler = new CreatePilotGroupHandler(fixture.EventStore, fixture.PeopleQuery, user, clock);
            var created = await createHandler.HandleAsync(
                new CreatePilotGroup(name, []), TestContext.Current.CancellationToken);
            created.IsSuccess.Should().BeTrue();
            var id = created.Value;
            var finalId = id;

            foreach (var r in Enumerable.Range(0, renames))
            {
                name = $"{name}.r{r}";
                var renamed = await new RenamePilotGroupHandler(fixture.EventStore, user, clock)
                    .HandleAsync(new RenamePilotGroup(id, name), TestContext.Current.CancellationToken);
                renamed.IsSuccess.Should().BeTrue();
            }

            foreach (var m in Enumerable.Range(0, memberOps))
            {
                if (m % 2 == 0)
                {
                    var candidate = pool[m % pool.Count];
                    if (memberSet.Contains(candidate))
                    {
                        continue;
                    }

                    var added = await new AddPilotGroupMemberHandler(fixture.EventStore, user, clock)
                        .HandleAsync(new AddPilotGroupMember(id, candidate), TestContext.Current.CancellationToken);
                    added.IsSuccess.Should().BeTrue();
                    memberSet.Add(candidate);
                }
                else if (memberSet.Count > 0)
                {
                    var removed = await new RemovePilotGroupMemberHandler(fixture.EventStore, user, clock)
                        .HandleAsync(new RemovePilotGroupMember(id, memberSet[0]), TestContext.Current.CancellationToken);
                    removed.IsSuccess.Should().BeTrue();
                    memberSet.RemoveAt(0);
                }
            }

            if (deleteAndReuse)
            {
                var deleted = await new DeletePilotGroupHandler(fixture.EventStore, user, clock)
                    .HandleAsync(new DeletePilotGroup(id), TestContext.Current.CancellationToken);
                deleted.IsSuccess.Should().BeTrue();

                // The deleted group's membership is gone with it: the reused
                // group starts empty, so the recorded member set resets too.
                memberSet.Clear();

                // The deleted name's index row is freed: the same owner takes
                // the name back on a fresh stream.
                var reuse = await createHandler.HandleAsync(
                    new CreatePilotGroup(name, []), TestContext.Current.CancellationToken);
                reuse.IsSuccess.Should().BeTrue("the deleted group's name is freed for reuse");
                finalId = reuse.Value;
            }

            // Live read-your-own-writes: the Inline projections already
            // reflect every append, so the folded state is observable now.
            var listed = await fixture.PeopleQuery.FindPilotGroupsByOwnerAsync(owner, TestContext.Current.CancellationToken);
            var liveRow = listed.Single(g => g.Id == finalId);
            liveRow.Name.Should().Be(name);
            liveRow.Members.Should().Equal(memberSet);

            finalStates.Add((id, finalId, owner, name, memberSet, deleteAndReuse));
        }

        // Drop the read model and replay the whole log: every accumulated
        // final folded state must be reconstructed exactly.
        await fixture.DropDocumentsAsync<PilotGroupSummaryDocument>(TestContext.Current.CancellationToken);
        await fixture.RebuildProjectionAsync("PilotGroupSummaryProjection", TestContext.Current.CancellationToken);

        foreach (var (id, finalId, owner, name, memberSet, deleted) in finalStates)
        {
            var listed = await fixture.PeopleQuery.FindPilotGroupsByOwnerAsync(owner, TestContext.Current.CancellationToken);
            if (deleted)
            {
                listed.Should().NotContain(g => g.Id == id, "the deleted group's row stays absent after replay");

                var reused = listed.Single(g => g.Id == finalId);
                reused.Name.Should().Be(name);
                reused.Members.Should().BeEmpty();
            }
            else
            {
                var replayed = listed.Single(g => g.Id == finalId);
                replayed.Name.Should().Be(name);
                replayed.Members.Should().Equal(memberSet);
            }
        }
    }
}

[Trait("Category", "Storage")]
public sealed class PostgresPilotGroupReplayPropertyTests(PostgresFixture fixture) : PilotGroupReplayPropertyTests<PostgresFixture>(fixture);

public sealed class SqlitePilotGroupReplayPropertyTests(SqliteFixture fixture) : PilotGroupReplayPropertyTests<SqliteFixture>(fixture);
