// A ruling where the class rulebook is silent (F5L) appends ReflightRulingRecorded; a refused
// append surfaces as the store's own code.

using AwesomeAssertions;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Tests.Common;
using Soarscore.Application.Tests.Common.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Application.Tests.Commands.Competitions;

public class RecordReflightRulingHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 24, 9, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    private static (FakeEventStore Store, CompetitionId Id, CompetitorId Competitor) SeedDrawnCompetition()
    {
        var definition = SeedF5L.Definition;
        var store = new FakeEventStore();
        var id = CompetitionId.New();
        var created = new CompetitionCreated(
            id, "Club Champs", "Auckland", new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13), "1",
            new AdoptedRules { Definition = definition, SourceClassId = "hash", SourceVersion = definition.Version, AdoptedAt = Now }, Now);
        var competitor = new Competitor { Id = CompetitorId.New(), PersonRef = PersonId.New(), CompetitorNumber = 1, RegisteredAt = Now };
        var group = new Group { Id = GroupId.New(), Ordinal = 1, CompetitorRefs = [competitor.Id] };
        var taskRound = new TaskRound { Ordinal = 1, State = TaskRoundState.Drawn, TaskRef = definition.Phases[0].Tasks[0].Code, Groups = [group] };
        var drawn = new PhaseDrawn(
            0, PhaseType.Preliminary, new Draw { CreatedAt = Now, Status = "drawn" }, [new Round { Ordinal = 1, TaskRounds = [taskRound] }], Now);
        store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, [created, new CompetitorRegistered(competitor, Now), drawn], Ct)
            .GetAwaiter().GetResult();
        return (store, id, competitor.Id);
    }

    private static RecordReflightRuling Ruling(CompetitionId id, CompetitorId competitor) =>
        new(id, 0, 1, 1, competitor, ReflightSelection.BetterOf, "The rulebook is silent here", "the contest director");

    [Fact]
    public async Task A_ruling_appends_ReflightRulingRecorded_and_returns_the_competition()
    {
        var (store, id, competitor) = SeedDrawnCompetition();
        var handler = new RecordReflightRulingHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(Ruling(id, competitor), Ct);

        (result.IsSuccess, result.Value).Should().Be((true, id));
        var recorded = store.Streams[id.Value][^1].Should().BeOfType<ReflightRulingRecorded>().Subject;
        (recorded.Ruling.CompetitorRef, recorded.Ruling.Selection).Should().Be((competitor, ReflightSelection.BetterOf));
    }

    [Fact]
    public async Task A_ruling_surfaces_a_refused_append()
    {
        var (store, id, competitor) = SeedDrawnCompetition();
        var handler = new RecordReflightRulingHandler(new AppendFailingEventStore(store), new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(Ruling(id, competitor), Ct);

        (result.IsFailure, result.Code).Should().Be((true, AppendFailingEventStore.DefaultCode));
        store.Streams[id.Value].Should().HaveCount(3);
    }
}
