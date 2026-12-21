// OpenEntryHandler against fakes, on a hand-built draw. OpenEntry appends with NoStream, so no
// read version can go stale; the alreadyOpen read is advisory and its race is accepted.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Tests.Common;
using Soarscore.Application.Tests.Common.Entries;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;
namespace Soarscore.Application.Tests.Commands.Entries;

public class OpenEntryHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 8, 9, 0, 0, TimeSpan.Zero);
    private static readonly ClassDefinition F3J = SeedF3J.Definition; // TaskD: Fixed WorkingTime = 600 s literal

    private static AdoptedRules SampleAdoptedRules() =>
        new()
        {
            Definition = F3J,
            SourceClassId = "content-hash-abc123",
            SourceVersion = F3J.Version,
            AdoptedAt = Now,
        };

    private static (FakeEventStore Store, CompetitionId CompetitionId, ImmutableArray<CompetitorId> Competitors, ImmutableArray<GroupId> RoundGroupRefs)
        SeedCompetition(int competitorCount = 2, int roundCount = 1)
    {
        var store = new FakeEventStore();
        var id = CompetitionId.New();
        var created = new CompetitionCreated(
            id, "Club Champs 2026", "Auckland", new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13),
            "1", SampleAdoptedRules(), Now);
        store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, [created], TestContext.Current.CancellationToken).GetAwaiter().GetResult();

        var competitors = ImmutableArray.CreateBuilder<CompetitorId>();
        var version = 1L;
        foreach (var i in Enumerable.Range(0, competitorCount))
        {
            var competitor = new Competitor
            {
                Id = CompetitorId.New(),
                PersonRef = PersonId.New(),
                CompetitorNumber = i + 1,
                RegisteredAt = Now,
            };
            store.AppendAsync(id.Value, ExpectedVersion.Exact(version), TestActor.Value, [new CompetitorRegistered(competitor, Now)], TestContext.Current.CancellationToken).GetAwaiter().GetResult();
            competitors.Add(competitor.Id);
            version++;
        }

        // One task-round of task "D" per round, each with one group holding competitors[0].
        var roundGroupRefs = ImmutableArray.CreateBuilder<GroupId>();
        var rounds = ImmutableArray.CreateBuilder<Round>();
        foreach (var ordinal in Enumerable.Range(1, roundCount - 1 + 1))
        {
            var groupRef = GroupId.New();
            var group = new Group { Id = groupRef, Ordinal = 1, CompetitorRefs = [competitors[0]] };
            var taskRound = new TaskRound { Ordinal = 1, State = TaskRoundState.Drawn, TaskRef = "D", Groups = [group] };
            rounds.Add(new Round { Ordinal = ordinal, TaskRounds = [taskRound] });
            roundGroupRefs.Add(groupRef);
        }

        var draw = new Draw { CreatedAt = Now, Status = "drawn" };
        store.AppendAsync(id.Value, ExpectedVersion.Exact(version), TestActor.Value,
            [new PhaseDrawn(0, PhaseType.Preliminary, draw, rounds.ToImmutable(), Now), new DrawAccepted(0, Now)], TestContext.Current.CancellationToken).GetAwaiter().GetResult();

        return (store, id, competitors.ToImmutable(), roundGroupRefs.ToImmutable());
    }

    private static (FakeEventStore Store, CompetitionId CompetitionId, ImmutableArray<CompetitorId> Competitors, GroupId GroupRef)
        SeedDrawnCompetition(int competitorCount = 2)
    {
        var (store, id, competitors, roundGroups) = SeedCompetition(competitorCount, roundCount: 1);
        return (store, id, competitors, roundGroups[0]);
    }

    [Fact]
    public async Task Opening_an_entry_for_a_drawn_competitor_succeeds_and_appends_EntryOpened_to_a_new_stream()
    {
        var (store, competitionId, competitors, groupRef) = SeedDrawnCompetition();
        var entryQuery = new FakeEntryQuery();
        var handler = new OpenEntryHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 1, 1, groupRef, competitors[0]), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        var stream = store.Streams[result.Value.Value];
        stream.Should().ContainSingle();
        var opened = stream[0].Should().BeOfType<EntryOpened>().Subject;
        opened.CompetitionRef.Should().Be(competitionId);
        opened.PhaseOrdinal.Should().Be(0);
        opened.RoundOrdinal.Should().Be(1);
        opened.TaskRoundOrdinal.Should().Be(1);
        opened.GroupRef.Should().Be(groupRef);
        opened.CompetitorRef.Should().Be(competitors[0]);
        opened.Role.Should().Be(ReflightRole.Original);
    }

    [Fact]
    public async Task Opening_against_an_unknown_competition_fails_with_competition_notFound()
    {
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var handler = new OpenEntryHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new OpenEntry(CompetitionId.New(), 0, 1, 1, GroupId.New(), CompetitorId.New()), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.notFound");
    }

    [Fact]
    public async Task Opening_against_a_group_that_does_not_exist_fails_with_the_domain_code_surfaced_unchanged()
    {
        var (store, competitionId, competitors, _) = SeedDrawnCompetition();
        var entryQuery = new FakeEntryQuery();
        var handler = new OpenEntryHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 1, 1, GroupId.New(), competitors[0]), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("openEntry.groupNotFound");
    }

    [Fact]
    public async Task Opening_a_second_entry_for_the_same_competitor_and_task_round_fails_with_openEntry_alreadyOpen()
    {
        var (store, competitionId, competitors, groupRef) = SeedDrawnCompetition();
        var existingId = EntryId.New();
        // The index reports an Original entry, and its stream holds a live
        // (non-annulled) EntryOpened — so a new open is refused.
        var entryQuery = new FakeEntryQuery();
        entryQuery.Seed(new EntrySummary(
            existingId, competitionId, 0, 1, 1, groupRef, competitors[0], ReflightRole.Original));
        await store.AppendAsync(existingId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new EntryOpened(existingId, competitionId, 0, 1, 1, groupRef, competitors[0], ReflightRole.Original, Now)],
            TestContext.Current.CancellationToken);
        var handler = new OpenEntryHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 1, 1, groupRef, competitors[0]), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("openEntry.alreadyOpen");
        // The message must not imply the rules forbid a second entry: a re-flight legitimately opens one.
        result.Message.Should().NotContain("rule");
    }

    [Fact]
    public async Task An_annulled_original_entry_does_not_block_a_new_open()
    {
        // The F3F.1.5 provisional re-flight: first attempt annulled, then a second Original entry opens.
        var (store, competitionId, competitors, groupRef) = SeedDrawnCompetition();
        var existingId = EntryId.New();
        var entryQuery = new FakeEntryQuery();
        entryQuery.Seed(new EntrySummary(
            existingId, competitionId, 0, 1, 1, groupRef, competitors[0], ReflightRole.Original));
        await store.AppendAsync(existingId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new EntryOpened(existingId, competitionId, 0, 1, 1, groupRef, competitors[0], ReflightRole.Original, Now)],
            TestContext.Current.CancellationToken);
        await store.AppendAsync(existingId.Value, ExpectedVersion.Exact(1), TestActor.Value,
            [new EntryAnnulled(new Annulment { Reason = "protest", By = "the jury", At = Now })],
            TestContext.Current.CancellationToken);
        var handler = new OpenEntryHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 1, 1, groupRef, competitors[0]), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task A_live_Filler_entry_blocks_a_new_Original_open()
    {
        // Any live entry of any role blocks an Original open.
        var (store, competitionId, competitors, groupRef) = SeedDrawnCompetition();
        var existingId = EntryId.New();
        var entryQuery = new FakeEntryQuery();
        entryQuery.Seed(new EntrySummary(
            existingId, competitionId, 0, 1, 1, groupRef, competitors[0], ReflightRole.Filler));
        await store.AppendAsync(existingId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new EntryOpened(existingId, competitionId, 0, 1, 1, groupRef, competitors[0], ReflightRole.Filler, Now)],
            TestContext.Current.CancellationToken);
        var handler = new OpenEntryHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 1, 1, groupRef, competitors[0]), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("openEntry.alreadyOpen");
    }

    [Fact]
    public async Task A_live_Original_does_not_block_an_Entitled_open()
    {
        // The reflight shape: the entitled competitor holds a live Original
        // and opens their Entitled re-flight against it.
        var (store, competitionId, competitors, groupRef) = SeedDrawnCompetition();
        var existingId = EntryId.New();
        var entryQuery = new FakeEntryQuery();
        entryQuery.Seed(new EntrySummary(
            existingId, competitionId, 0, 1, 1, groupRef, competitors[0], ReflightRole.Original));
        await store.AppendAsync(existingId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new EntryOpened(existingId, competitionId, 0, 1, 1, groupRef, competitors[0], ReflightRole.Original, Now)],
            TestContext.Current.CancellationToken);
        var handler = new OpenEntryHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 1, 1, groupRef, competitors[0], ReflightRole.Entitled),
            TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task A_second_live_Entitled_entry_is_blocked_with_reflightAlreadyOpen()
    {
        var (store, competitionId, competitors, groupRef) = SeedDrawnCompetition();
        var existingId = EntryId.New();
        var entryQuery = new FakeEntryQuery();
        entryQuery.Seed(new EntrySummary(
            existingId, competitionId, 0, 1, 1, groupRef, competitors[0], ReflightRole.Entitled));
        await store.AppendAsync(existingId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new EntryOpened(existingId, competitionId, 0, 1, 1, groupRef, competitors[0], ReflightRole.Entitled, Now)],
            TestContext.Current.CancellationToken);
        var handler = new OpenEntryHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 1, 1, groupRef, competitors[0], ReflightRole.Entitled),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("openEntry.reflightAlreadyOpen");
    }

    [Fact]
    public async Task An_annulled_Entitled_entry_does_not_block_a_new_Entitled_open()
    {
        var (store, competitionId, competitors, groupRef) = SeedDrawnCompetition();
        var existingId = EntryId.New();
        var entryQuery = new FakeEntryQuery();
        entryQuery.Seed(new EntrySummary(
            existingId, competitionId, 0, 1, 1, groupRef, competitors[0], ReflightRole.Entitled));
        await store.AppendAsync(existingId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new EntryOpened(existingId, competitionId, 0, 1, 1, groupRef, competitors[0], ReflightRole.Entitled, Now)],
            TestContext.Current.CancellationToken);
        await store.AppendAsync(existingId.Value, ExpectedVersion.Exact(1), TestActor.Value,
            [new EntryAnnulled(new Annulment { Reason = "withdrawn ruling", By = "the jury", At = Now })],
            TestContext.Current.CancellationToken);
        var handler = new OpenEntryHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 1, 1, groupRef, competitors[0], ReflightRole.Entitled),
            TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Two_concurrent_opens_can_both_succeed_because_the_alreadyOpen_check_is_advisory_not_a_concurrency_arbiter()
    {
        // FakeEntryQuery stands in for a projection that has not seen the first open: the accepted race
        // of two simultaneous opens for one pilot.
        var (store, competitionId, competitors, groupRef) = SeedDrawnCompetition();
        var entryQuery = new FakeEntryQuery();
        var handler = new OpenEntryHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var first = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 1, 1, groupRef, competitors[0]), TestContext.Current.CancellationToken);
        var second = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 1, 1, groupRef, competitors[0]), TestContext.Current.CancellationToken);

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        second.Value.Should().NotBe(first.Value);
    }

    [Fact]
    public void Appended_EntryOpened_folds_idempotently_when_applied_twice()
    {
        var (_, competitionId, competitors, groupRef) = SeedDrawnCompetition();
        var opened = new EntryOpened(
            EntryId.New(),
            competitionId, 0, 1, 1, groupRef, competitors[0], ReflightRole.Original, Now);

        var first = EntryProjection.Apply(null, opened);
        var second = EntryProjection.Apply(first, opened);

        second.Should().Be(first);
    }

    // Make-up facts: the duplicate guard compares destination rounds and checks destination conflicts.

    [Fact]
    public async Task A_second_live_Entitled_entry_for_the_same_destination_is_blocked_with_reflightAlreadyOpen()
    {
        // Only the same destination blocks (null counts-for means the entry's own round); message names it.
        var (store, competitionId, competitors, roundGroups) = SeedCompetition(competitorCount: 2, roundCount: 2);
        var existingId = EntryId.New();
        var entryQuery = new FakeEntryQuery();
        entryQuery.Seed(new EntrySummary(
            existingId, competitionId, 0, 2, 1, roundGroups[1], competitors[0], ReflightRole.Entitled));
        await store.AppendAsync(existingId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new EntryOpened(existingId, competitionId, 0, 2, 1, roundGroups[1], competitors[0], ReflightRole.Entitled, Now, 1, "Missed round 1")],
            TestContext.Current.CancellationToken);
        var handler = new OpenEntryHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 2, 1, roundGroups[1], competitors[0],
                ReflightRole.Entitled, CountsForRoundOrdinal: 1, Reason: "Missed round 1 again"),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("openEntry.reflightAlreadyOpen");
        result.Message.Should().Contain("round 1");
    }

    [Fact]
    public async Task Two_make_ups_with_distinct_destinations_in_one_task_round_are_allowed()
    {
        // A second reflight-role open for a different destination does not block, and reaches the event.
        var (store, competitionId, competitors, roundGroups) = SeedCompetition(competitorCount: 2, roundCount: 3);
        var existingId = EntryId.New();
        var entryQuery = new FakeEntryQuery();
        entryQuery.Seed(new EntrySummary(
            existingId, competitionId, 0, 3, 1, roundGroups[2], competitors[0], ReflightRole.Entitled));
        await store.AppendAsync(existingId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new EntryOpened(existingId, competitionId, 0, 3, 1, roundGroups[2], competitors[0], ReflightRole.Entitled, Now, 1, "Missed round 1")],
            TestContext.Current.CancellationToken);
        var handler = new OpenEntryHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 3, 1, roundGroups[2], competitors[0],
                ReflightRole.Entitled, CountsForRoundOrdinal: 2, Reason: "Missed round 2"),
            TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        var opened = store.Streams[result.Value.Value][0].Should().BeOfType<EntryOpened>().Subject;
        opened.Role.Should().Be(ReflightRole.Entitled);
        opened.CountsForRoundOrdinal.Should().Be(2);
        opened.Reason.Should().Be("Missed round 2");
    }

    [Fact]
    public async Task A_make_up_does_not_unlock_an_Original_open_for_the_same_task_round()
    {
        // A live reflight-role entry blocks a new Original open, so a make-up never precedes it.
        var (store, competitionId, competitors, roundGroups) = SeedCompetition(competitorCount: 2, roundCount: 2);
        var existingId = EntryId.New();
        var entryQuery = new FakeEntryQuery();
        entryQuery.Seed(new EntrySummary(
            existingId, competitionId, 0, 2, 1, roundGroups[1], competitors[0], ReflightRole.Entitled));
        await store.AppendAsync(existingId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new EntryOpened(existingId, competitionId, 0, 2, 1, roundGroups[1], competitors[0], ReflightRole.Entitled, Now, 1, "Missed round 1")],
            TestContext.Current.CancellationToken);
        var handler = new OpenEntryHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 2, 1, roundGroups[1], competitors[0]),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("openEntry.alreadyOpen");
    }

    [Fact]
    public async Task A_make_up_for_a_round_the_competitor_also_flew_is_refused_with_reflightDestinationTaken()
    {
        // A live entry in the destination round refuses the make-up: the pilot also flew that round.
        var (store, competitionId, competitors, roundGroups) = SeedCompetition(competitorCount: 2, roundCount: 2);
        var flownRound1 = EntryId.New();
        var entryQuery = new FakeEntryQuery();
        entryQuery.Seed(new EntrySummary(
            flownRound1, competitionId, 0, 1, 1, roundGroups[0], competitors[0], ReflightRole.Original));
        await store.AppendAsync(flownRound1.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new EntryOpened(flownRound1, competitionId, 0, 1, 1, roundGroups[0], competitors[0], ReflightRole.Original, Now)],
            TestContext.Current.CancellationToken);
        var handler = new OpenEntryHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 2, 1, roundGroups[1], competitors[0],
                ReflightRole.Entitled, CountsForRoundOrdinal: 1, Reason: "Missed round 1"),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("openEntry.reflightDestinationTaken");
    }

    [Fact]
    public async Task An_annulled_entry_in_the_destination_round_does_not_block_the_make_up()
    {
        // Annulled entries do not block; only the stream load knows annulment, not the index.
        var (store, competitionId, competitors, roundGroups) = SeedCompetition(competitorCount: 2, roundCount: 2);
        var flownRound1 = EntryId.New();
        var entryQuery = new FakeEntryQuery();
        entryQuery.Seed(new EntrySummary(
            flownRound1, competitionId, 0, 1, 1, roundGroups[0], competitors[0], ReflightRole.Original));
        await store.AppendAsync(flownRound1.Value, ExpectedVersion.NoStream, TestActor.Value,
            [new EntryOpened(flownRound1, competitionId, 0, 1, 1, roundGroups[0], competitors[0], ReflightRole.Original, Now)],
            TestContext.Current.CancellationToken);
        await store.AppendAsync(flownRound1.Value, ExpectedVersion.Exact(1), TestActor.Value,
            [new EntryAnnulled(new Annulment { Reason = "protest upheld", By = "the jury", At = Now })],
            TestContext.Current.CancellationToken);
        var handler = new OpenEntryHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 2, 1, roundGroups[1], competitors[0],
                ReflightRole.Entitled, CountsForRoundOrdinal: 1, Reason: "Missed round 1"),
            TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task A_make_up_without_a_reason_surfaces_the_domain_reasonRequired_code()
    {
        // The decide's refusal surfaces unchanged once the handler's own guard passes.
        var (store, competitionId, competitors, roundGroups) = SeedCompetition(competitorCount: 2, roundCount: 2);
        var entryQuery = new FakeEntryQuery();
        var handler = new OpenEntryHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 2, 1, roundGroups[1], competitors[0],
                ReflightRole.Entitled, CountsForRoundOrdinal: 1),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("openEntry.reasonRequired");
    }

    [Fact]
    public async Task Opening_an_entry_surfaces_a_refused_append()
    {
        var (store, competitionId, competitors, groupRef) = SeedDrawnCompetition();
        var handler = new OpenEntryHandler(new AppendFailingEventStore(store), new FakeEntryQuery(), new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new OpenEntry(competitionId, 0, 1, 1, groupRef, competitors[0]), TestContext.Current.CancellationToken);

        (result.IsFailure, result.Code).Should().Be((true, AppendFailingEventStore.DefaultCode));
    }
}
