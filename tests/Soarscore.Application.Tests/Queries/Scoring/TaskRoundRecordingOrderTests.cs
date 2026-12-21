// The recording view lists a group's gaps by entry id and its spots by spot number, whatever
// order they were opened or assigned in.

using AwesomeAssertions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Application.Tests.Common.CompetitionClasses;
using Soarscore.Application.Tests.Common.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Xunit;
using FakeEventStore = Soarscore.Application.Tests.Common.Entries.FakeEventStore;

namespace Soarscore.Application.Tests.Queries.Scoring;

public class TaskRoundRecordingOrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 6, 9, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    private static EntryId IdOf(int first) => new(new Guid(first, 0, 0, new byte[8]));

    [Fact]
    public async Task Gaps_are_listed_by_ascending_entry_id_and_spots_by_ascending_spot_number()
    {
        var definition = ClassDefinitionFixtures.Minimal();
        var created = new CompetitionCreated(
            CompetitionId.New(), "Order Comp", "Nowhere", new DateOnly(2026, 9, 6), new DateOnly(2026, 9, 7), "1.0.0",
            new AdoptedRules { Definition = definition, SourceClassId = "hash", SourceVersion = definition.Version, AdoptedAt = Now }, Now);
        var competition = Competition.Create(created);
        List<IDomainEvent> events = [created];
        foreach (var _ in Enumerable.Range(0, 2))
        {
            var pilot = CompetitorId.New();
            var registered = competition.RegisterCompetitor(pilot, PersonId.New(), Now).Value;
            competition = competition.Apply(registered);
            events.Add(registered);
        }

        var drawn = competition.DrawPhase(1, [], Now).Value;
        competition = competition.Apply(drawn);
        var accepted = competition.AcceptDraw(Now).Value;
        competition = competition.Apply(accepted);
        var group = competition.Phases[0].Rounds[0].TaskRounds[0].Groups.Single();
        var spots = competition.AssignGroupSpots(0, 1, 1, group.Id, [new GroupSpot(group.CompetitorRefs[0], 2), new GroupSpot(group.CompetitorRefs[1], 1)], Now).Value;
        events.AddRange([drawn, accepted, spots]);

        var store = new FakeEventStore();
        await store.AppendAsync(created.Id.Value, ExpectedVersion.NoStream, TestActor.Value, events, Ct);

        // The first pilot in the draw gets the larger entry id, so id order and draw order disagree.
        var entries = new FakeEntryQuery();
        foreach (var (pilot, id) in group.CompetitorRefs.Zip([IdOf(2), IdOf(1)]))
        {
            var opened = competition.OpenEntry(id, 0, 1, 1, group.Id, pilot, ReflightRole.Original, Now).Value;
            await store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, [opened, new FlightOpened(1, Now)], Ct);
            entries.Seed(new EntrySummary(id, created.Id, 0, 1, 1, group.Id, pilot, ReflightRole.Original));
        }

        var result = await new GetTaskRoundRecordingHandler(store, entries).HandleAsync(
            new GetTaskRoundRecording(created.Id, 0, 1, 1, null), Ct);

        result.IsSuccess.Should().BeTrue();
        var view = result.Value.Groups.Should().ContainSingle().Subject;
        view.MetricGaps.Select(g => g.EntryRef).Should().Equal(IdOf(1), IdOf(2));
        view.Spots.Select(s => s.Spot).Should().Equal(1, 2);
    }
}
