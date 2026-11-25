using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Tests.Common.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Application.Tests.Commands.Entries;

/// <summary>
/// Opening an entry for a dummy: the pilot who flies it is not in the dummy's group, may
/// already fly their own group in the same task-round, and the event log names them.
/// </summary>
public class DummyOpenEntryHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 8, 9, 0, 0, TimeSpan.Zero);

    // Group 1 holds pilots 0 and 1; group 2 holds pilot 2 and one dummy. The draw names
    // pilot 0 as the dummy's flyer when drawn, and leaves it open otherwise.
    private static (FakeEventStore Store, CompetitionId CompetitionId, ImmutableArray<CompetitorId> Pilots, Group Own, Group Short)
        Seed(bool drawn)
    {
        var store = new FakeEventStore();
        var id = CompetitionId.New();
        var definition = SeedF3J.Definition;
        var created = new CompetitionCreated(
            id, "Dummy Comp", "Auckland", new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13), "1",
            new AdoptedRules { Definition = definition, SourceClassId = "content-hash-abc123", SourceVersion = definition.Version, AdoptedAt = Now },
            Now);
        var pilots = ImmutableArray.CreateRange(Enumerable.Range(0, 3).Select(_ => CompetitorId.New()));
        List<IDomainEvent> events = [created];
        events.AddRange(pilots.Select((pilot, i) => new CompetitorRegistered(
            new Competitor { Id = pilot, PersonRef = PersonId.New(), CompetitorNumber = i + 1, RegisteredAt = Now }, Now)));
        var own = new Group { Id = GroupId.New(), Ordinal = 1, CompetitorRefs = [pilots[0], pilots[1]] };
        var shortGroup = new Group
        {
            Id = GroupId.New(),
            Ordinal = 2,
            CompetitorRefs = [pilots[2]],
            Dummies = [new DummySlot("Dummy A", drawn ? pilots[0] : null)],
        };
        events.Add(new PhaseDrawn(
            0, PhaseType.Preliminary, new Draw { CreatedAt = Now, Status = "drawn" },
            [new Round { Ordinal = 1, TaskRounds = [new TaskRound { Ordinal = 1, State = TaskRoundState.Drawn, TaskRef = "D", Groups = [own, shortGroup] }] }],
            Now));
        events.Add(new DrawAccepted(0, Now));
        store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, events, TestContext.Current.CancellationToken)
            .GetAwaiter().GetResult().IsSuccess.Should().BeTrue();
        return (store, id, pilots, own, shortGroup);
    }

    private static OpenEntryHandler HandlerFor(FakeEventStore store, FakeEntryQuery entryQuery) =>
        new(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_pilot_who_already_flies_their_own_group_can_fly_the_dummy_and_the_event_names_them(bool drawn)
    {
        var (store, competitionId, pilots, own, shortGroup) = Seed(drawn);
        var entryQuery = new FakeEntryQuery();
        var handler = HandlerFor(store, entryQuery);
        var ownEntry = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 1, 1, own.Id, pilots[0]), TestContext.Current.CancellationToken);
        ownEntry.IsSuccess.Should().BeTrue();
        entryQuery.Seed(new EntrySummary(ownEntry.Value, competitionId, 0, 1, 1, own.Id, pilots[0], ReflightRole.Original));

        var dummyEntry = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 1, 1, shortGroup.Id, pilots[0], DummyLabel: "Dummy A"), TestContext.Current.CancellationToken);

        dummyEntry.IsSuccess.Should().BeTrue(dummyEntry.Message);
        var opened = store.Streams[dummyEntry.Value.Value].Should().ContainSingle().Subject.Should().BeOfType<EntryOpened>().Subject;
        opened.DummyLabel.Should().Be("Dummy A");
        opened.CompetitorRef.Should().Be(pilots[0], "the event log names who flew the dummy");
        opened.GroupRef.Should().Be(shortGroup.Id);
    }
}
