// A make-up's destination is found by task, not by position: the matching task-round can sit at
// a different ordinal in another round, and a pilot who flew it there blocks the make-up.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Tests.Common.Entries;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Application.Tests.Commands.Entries;

public class OpenEntryDestinationTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 8, 9, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    private static TaskRound TaskRoundOf(int ordinal, string task, Group group) =>
        new() { Ordinal = ordinal, State = TaskRoundState.Drawn, TaskRef = task, Groups = [group] };

    [Fact]
    public async Task A_make_up_is_refused_when_the_pilot_flew_the_same_task_at_another_task_round_ordinal_of_the_destination_round()
    {
        var store = new FakeEventStore();
        var id = CompetitionId.New();
        var definition = SeedF3K.Definition;
        var pilot = new Competitor { Id = CompetitorId.New(), PersonRef = PersonId.New(), CompetitorNumber = 1, RegisteredAt = Now };
        Group GroupOf(int ordinal) => new() { Id = GroupId.New(), Ordinal = ordinal, CompetitorRefs = [pilot.Id] };
        var (r1TaskB, r1TaskA, r2TaskA) = (GroupOf(1), GroupOf(1), GroupOf(1));
        // Round 1 flies B then A; round 2 flies A. The pilot flew A in round 1, task-round 2.
        ImmutableArray<Round> rounds =
        [
            new() { Ordinal = 1, TaskRounds = [TaskRoundOf(1, "B", r1TaskB), TaskRoundOf(2, "A", r1TaskA)] },
            new() { Ordinal = 2, TaskRounds = [TaskRoundOf(1, "A", r2TaskA)] },
        ];
        await store.AppendAsync(
            id.Value, ExpectedVersion.NoStream, TestActor.Value,
            [
                new CompetitionCreated(
                    id, "Make-up", "Auckland", new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13), "1",
                    new AdoptedRules { Definition = definition, SourceClassId = "hash", SourceVersion = definition.Version, AdoptedAt = Now }, Now),
                new CompetitorRegistered(pilot, Now),
                new PhaseDrawn(0, PhaseType.Preliminary, new Draw { CreatedAt = Now, Status = "drawn" }, rounds, Now),
                new DrawAccepted(0, Now),
            ],
            Ct);
        var flown = EntryId.New();
        await store.AppendAsync(
            flown.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new EntryOpened(flown, id, 0, 1, 2, r1TaskA.Id, pilot.Id, ReflightRole.Original, Now)], Ct);
        var entries = new FakeEntryQuery();
        entries.Seed(new EntrySummary(flown, id, 0, 1, 2, r1TaskA.Id, pilot.Id, ReflightRole.Original));
        var handler = new OpenEntryHandler(store, entries, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new OpenEntry(id, 0, 2, 1, r2TaskA.Id, pilot.Id, ReflightRole.Entitled, CountsForRoundOrdinal: 1, Reason: "Missed round 1"), Ct);

        (result.IsFailure, result.Code).Should().Be((true, "openEntry.reflightDestinationTaken"));
    }
}
