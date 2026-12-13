// No owner holds two live groups with the same exact name; case-different names coexist. A
// colliding create fails pilotGroup.nameTaken, a rename eventStore.uniqueConstraintViolation.

using System.Collections.Concurrent;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Application.Commands.PilotGroups;
using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Application.Tests.Auth;
using Soarscore.Application.Tests.Common.People;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Xunit;

namespace Soarscore.Application.Tests.Commands.PilotGroups;

public class PilotGroupUniqueNamePropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 17, 9, 0, 0, TimeSpan.Zero);

    // A small alphabet makes exact collisions frequent; the case-twin arm lowercases a pick.
    private static readonly string[] NameAlphabet = ["Alpha", "Bravo", "Charlie", "Delta"];

    // Kind 0 creates, 1 renames one of the owner's live groups.
    private static readonly Gen<(int Kind, int OwnerIndex, bool IsCaseTwin, int NameIndex, int TargetIndex)> Op =
        from kind in Gen.Int[0, 1]
        from ownerIndex in Gen.Int[0, 1]
        from isCaseTwin in Gen.Bool
        from nameIndex in Gen.Int[0, NameAlphabet.Length - 1]
        from targetIndex in Gen.Int[0, 9]
        select (kind, ownerIndex, isCaseTwin, nameIndex, targetIndex);

    /// <summary>
    /// CsCheck 4.9.1 has no Classify: a per-run branch counter, Hit() during
    /// Sample and RequireReached() after it.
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
    public void UniqueNamePerOwner()
    {
        var coverage = new Coverage();

        Op.Array[0, 100].Sample(ops =>
        {
            var store = new IndexSimulatingEventStore();
            var people = new FakePeopleQuery();
            var owners = new[] { PersonId.New(), PersonId.New() };
            var clock = new FakeClock(Now);

            // One handler pair per owner — the owner comes from ICurrentUser.
            var createHandlers = owners.Select(o => new CreatePilotGroupHandler(
                store, people, new FakeCurrentUser(IsAuthenticated: true, PersonId: o), clock)).ToArray();
            var renameHandlers = owners.Select(o => new RenamePilotGroupHandler(
                store, new FakeCurrentUser(IsAuthenticated: true, PersonId: o), clock)).ToArray();

            // The model: per owner, live name → id. Case matters — the keys
            // are exact names, so a case-different twin is a different entry.
            var live = owners.ToDictionary(o => o, _ => new Dictionary<string, PilotGroupId>());

            foreach (var (kind, ownerIndex, isCaseTwin, nameIndex, targetIndex) in ops)
            {
                var owner = owners[ownerIndex];
                var ownerGroups = live[owner];
                var name = isCaseTwin ? NameAlphabet[nameIndex].ToUpperInvariant() : NameAlphabet[nameIndex];
                if (isCaseTwin)
                {
                    coverage.Hit("caseDifferentRequested");
                }
                else
                {
                    coverage.Hit("exactNameRequested");
                }

                if (kind == 0)
                {
                    // Create: the handler's owner-list pre-read refuses a
                    // collision with the friendly pilotGroup.nameTaken.
                    var result = createHandlers[ownerIndex]
                        .HandleAsync(new CreatePilotGroup(name, []), CancellationToken.None)
                        .GetAwaiter().GetResult();
                    if (ownerGroups.ContainsKey(name))
                    {
                        result.IsSuccess.Should().BeFalse();
                        result.Code.Should().Be("pilotGroup.nameTaken",
                            "the create pre-read refuses a collision with the friendly code");
                        coverage.Hit("createCollision");
                    }
                    else
                    {
                        result.IsSuccess.Should().BeTrue();
                        coverage.Hit("created");
                        ownerGroups[name] = result.Value;
                        people.SeedPilotGroup(new PilotGroupSummary(result.Value, owner, name, []));
                    }
                }
                else
                {
                    if (ownerGroups.Count == 0)
                    {
                        continue;
                    }

                    // Same-name renames are skipped: they are always allowed and are not a collision.
                    var (oldName, targetId) = ownerGroups
                        .First(kv => kv.Value == ownerGroups.Values.ElementAt(targetIndex % ownerGroups.Count));
                    if (oldName == name)
                    {
                        continue;
                    }

                    var result = renameHandlers[ownerIndex]
                        .HandleAsync(new RenamePilotGroup(targetId, name), CancellationToken.None)
                        .GetAwaiter().GetResult();
                    if (ownerGroups.ContainsKey(name))
                    {
                        // The decide cannot see the other stream — the
                        // (Owner, Name) index is the arbiter.
                        result.IsSuccess.Should().BeFalse();
                        result.Code.Should().Be("eventStore.uniqueConstraintViolation",
                            "the (Owner, Name) index refuses a rename onto a taken name");
                        coverage.Hit("renameCollision");
                        ownerGroups[oldName].Should().Be(targetId, "a refused rename leaves the group's name untouched");
                        people.FindPilotGroupsByOwnerAsync(owner, CancellationToken.None).GetAwaiter().GetResult()
                            .Select(g => g.Name).Should().Contain(oldName,
                            "the read model still lists the old name after a refused rename");
                    }
                    else
                    {
                        result.IsSuccess.Should().BeTrue();
                        coverage.Hit("renamed");
                        ownerGroups.Remove(oldName);
                        ownerGroups[name] = targetId;
                        people.MirrorRename(targetId, name);
                    }
                }
            }

            // The invariant against the log: fold every stream, and no owner
            // ever holds two live groups with the same exact name.
            var rows = store.LiveRowsAsync(CancellationToken.None).GetAwaiter().GetResult();
            foreach (var ownerRows in rows.GroupBy(r => r.Owner))
            {
                ownerRows.Select(r => r.Name).Should().OnlyHaveUniqueItems(
                    "invariant 1: owner {0} never holds two live groups with the same exact name", ownerRows.Key);
            }

            // The model and the store agree on every live (Owner, Name) row.
            rows.Select(r => $"{r.Owner.Value}:{r.Name}").Order().Should().BeEquivalentTo(
                live.SelectMany(kv => kv.Value.Keys.Select(n => $"{kv.Key.Value}:{n}")).Order(),
                "the model mirrors the store's live rows after every op");
        });
        // Branches are asserted over the whole run: one sample may be too short to collide on rename.
        coverage.RequireReached("exactNameRequested", "caseDifferentRequested", "created", "createCollision", "renamed", "renameCollision");
    }
}
