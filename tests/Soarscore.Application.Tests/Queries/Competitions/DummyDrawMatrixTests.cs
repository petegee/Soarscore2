using AwesomeAssertions;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Tests.Common.CompetitionClasses;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;
using FakeEventStore = Soarscore.Application.Tests.Common.Competitions.FakeEventStore;

namespace Soarscore.Application.Tests.Queries.Competitions;

public class DummyDrawMatrixTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 30, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task A_dummy_flyer_never_counts_as_having_flown_with_the_groups_pilots()
    {
        var definition = ClassDefinitionFixtures.Minimal();
        var id = CompetitionId.New();
        var pilots = Enumerable.Range(0, 3).Select(_ => CompetitorId.New()).ToArray();
        List<IDomainEvent> events =
        [
            new CompetitionCreated(id, "Matrix Comp", "Auckland", new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13), "1",
                new AdoptedRules { Definition = definition, SourceClassId = "content-hash-synthetic", SourceVersion = definition.Version, AdoptedAt = Now }, Now),
            .. pilots.Select((p, i) => new CompetitorRegistered(
                new Competitor { Id = p, PersonRef = PersonId.New(), CompetitorNumber = i + 1, RegisteredAt = Now }, Now)),
            new PhaseDrawn(0, PhaseType.Preliminary, new Draw { CreatedAt = Now, Status = "drawn" },
            [
                new Round
                {
                    Ordinal = 1,
                    TaskRounds =
                    [
                        new TaskRound
                        {
                            Ordinal = 1,
                            State = TaskRoundState.Drawn,
                            TaskRef = "A",
                            Groups =
                            [
                                new Group { Id = GroupId.New(), Ordinal = 1, CompetitorRefs = [pilots[0]] },
                                new Group { Id = GroupId.New(), Ordinal = 2, CompetitorRefs = [pilots[1], pilots[2]], Dummies = [new DummySlot("Dummy A", pilots[0])] },
                            ],
                        },
                    ],
                },
            ], Now),
        ];
        var store = new FakeEventStore();
        (await store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, events, TestContext.Current.CancellationToken)).IsSuccess.Should().BeTrue();

        var result = await new GetDrawMatrixHandler(store).HandleAsync(new GetDrawMatrix(id), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value.Entries.Select(e => (e.CompetitorA, e.CompetitorB, e.Count)).Should().Equal((pilots[1], pilots[2], 1));
    }
}
