// kanban/in-progress/ui_task-round-entries-read.md — the Test plan's unit
// test (D5, corrected 2026-10-26): an Entry the Competition cannot place is a
// data defect. The read fails with taskRoundEntries.inconsistent, carrying a
// Defect that names the EntryId and the missing ref — never a partial list,
// never a guessed order. Each case keeps one well-formed Entry beside the
// defective one, so a handler that silently drops the bad Entry fails too.
//
// The Competition is seeded as events (CompetitionCreated, CompetitorRegistered,
// PhaseDrawn, DrawAccepted) and each Entry as its own stream plus an index row,
// over the same FakeEventStore/FakeEntryQuery the property tests use.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Tests.Common.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Application.Tests.Queries.Entries;

public class GetTaskRoundEntriesHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 26, 9, 0, 0, TimeSpan.Zero);

    private const int Phase = 0;
    private const int Round = 1;
    private const int TaskRound = 1;

    private sealed record Seeded(
        FakeEventStore Store,
        FakeEntryQuery Query,
        CompetitionId CompetitionId,
        GroupId Group1,
        GroupId Round2Group,
        ImmutableArray<CompetitorId> Competitors);

    /// <summary>
    /// A competition with two registered competitors, drawn into one group of
    /// round 1's task-round and one group of round 2's — so a group that
    /// exists elsewhere in the Competition is still foreign to round 1.
    /// </summary>
    private static Seeded SeedCompetition(bool appendCompetitionStream = true)
    {
        var store = new FakeEventStore();
        var query = new FakeEntryQuery();
        var definition = SeedF5J.Definition;
        var competitionId = CompetitionId.New();

        var competitors = Enumerable.Range(1, 2)
            .Select(n => new Competitor
            {
                Id = CompetitorId.New(),
                PersonRef = PersonId.New(),
                CompetitorNumber = n,
                RegisteredAt = Now,
            })
            .ToImmutableArray();
        var ids = competitors.Select(c => c.Id).ToImmutableArray();

        var group1 = new Group { Id = GroupId.New(), Ordinal = 1, CompetitorRefs = ids };
        var round2Group = new Group { Id = GroupId.New(), Ordinal = 1, CompetitorRefs = ids };
        var taskRef = definition.Phases[0].Tasks[0].Code;

        if (appendCompetitionStream)
        {
            var events = new List<IDomainEvent>
            {
                new CompetitionCreated(
                    competitionId, "Defect", "Nowhere", new DateOnly(2026, 10, 26), new DateOnly(2026, 10, 27), "1.0.0",
                    new AdoptedRules
                    {
                        Definition = definition,
                        SourceClassId = "content-hash-defect",
                        SourceVersion = definition.Version,
                        AdoptedAt = Now,
                    },
                    Now),
            };
            events.AddRange(competitors.Select(c => new CompetitorRegistered(c, Now)));
            events.Add(new PhaseDrawn(
                Phase,
                PhaseType.Preliminary,
                new Draw { CreatedAt = Now, Status = "drawn" },
                [
                    new Round
                    {
                        Ordinal = 1,
                        TaskRounds = [new TaskRound { Ordinal = 1, State = TaskRoundState.Drawn, TaskRef = taskRef, Groups = [group1] }],
                    },
                    new Round
                    {
                        Ordinal = 2,
                        TaskRounds = [new TaskRound { Ordinal = 1, State = TaskRoundState.Drawn, TaskRef = taskRef, Groups = [round2Group] }],
                    },
                ],
                Now));
            events.Add(new DrawAccepted(Phase, Now));
            Append(store, competitionId.Value, events);
        }

        return new Seeded(store, query, competitionId, group1.Id, round2Group.Id, ids);
    }

    private static EntryId OpenEntry(
        Seeded seeded, int phase, int round, int taskRound, GroupId groupRef, CompetitorId competitorRef)
    {
        var id = EntryId.New();
        Append(seeded.Store, id.Value,
        [
            new EntryOpened(id, seeded.CompetitionId, phase, round, taskRound, groupRef, competitorRef, ReflightRole.Original, Now),
            new FlightOpened(1, Now),
            new MeasurementCaptured(1, new Measurement { Metric = "flightTime", Value = MeasuredValue.Of(412m), CapturedAt = Now }),
        ]);
        seeded.Query.Seed(new EntrySummary(id, seeded.CompetitionId, phase, round, taskRound, groupRef, competitorRef, ReflightRole.Original));
        return id;
    }

    private static void Append(FakeEventStore store, Guid streamId, IReadOnlyList<IDomainEvent> events) =>
        store.AppendAsync(streamId, ExpectedVersion.NoStream, TestActor.Value, events, TestContext.Current.CancellationToken)
            .GetAwaiter().GetResult().IsSuccess.Should().BeTrue();

    private static async Task<Result<IReadOnlyList<EntryView>>> ReadAsync(Seeded seeded, int phase = Phase, int round = Round, int taskRound = TaskRound) =>
        await new GetTaskRoundEntriesHandler(seeded.Store, seeded.Query).HandleAsync(
            new GetTaskRoundEntries(seeded.CompetitionId, phase, round, taskRound, null),
            TestContext.Current.CancellationToken);

    private static void ShouldBeTheDefect(Result<IReadOnlyList<EntryView>> result, EntryId entryId, string missingRef)
    {
        result.IsFailure.Should().BeTrue("an Entry the Competition cannot place is a defect, not a partial or reordered list");
        result.Code.Should().Be(GetTaskRoundEntriesHandler.InconsistentCode);
        result.Code.Should().Be("taskRoundEntries.inconsistent");
        result.Defects.Should().Contain(
            d => $"{d.Path} {d.Message}".Contains(entryId.ToString(), StringComparison.OrdinalIgnoreCase)
              && $"{d.Path} {d.Message}".Contains(missingRef, StringComparison.OrdinalIgnoreCase),
            "the defect names the Entry and the ref the Competition could not resolve");
    }

    [Fact]
    public async Task An_entry_whose_group_is_not_in_its_task_round_fails_as_inconsistent()
    {
        var seeded = SeedCompetition();
        OpenEntry(seeded, Phase, Round, TaskRound, seeded.Group1, seeded.Competitors[0]);
        var unknownGroup = GroupId.New();
        var defective = OpenEntry(seeded, Phase, Round, TaskRound, unknownGroup, seeded.Competitors[1]);

        var result = await ReadAsync(seeded);

        ShouldBeTheDefect(result, defective, unknownGroup.ToString());
    }

    [Fact]
    public async Task An_entry_whose_group_belongs_to_another_task_round_fails_as_inconsistent()
    {
        // D5 (corrected): each Entry's group is looked up in its OWN task-round,
        // so a group drawn for round 2 cannot place a round-1 Entry.
        var seeded = SeedCompetition();
        OpenEntry(seeded, Phase, Round, TaskRound, seeded.Group1, seeded.Competitors[0]);
        var defective = OpenEntry(seeded, Phase, Round, TaskRound, seeded.Round2Group, seeded.Competitors[1]);

        var result = await ReadAsync(seeded);

        ShouldBeTheDefect(result, defective, seeded.Round2Group.ToString());
    }

    [Fact]
    public async Task An_entry_whose_competitor_is_not_registered_fails_as_inconsistent()
    {
        var seeded = SeedCompetition();
        OpenEntry(seeded, Phase, Round, TaskRound, seeded.Group1, seeded.Competitors[0]);
        var stranger = CompetitorId.New();
        var defective = OpenEntry(seeded, Phase, Round, TaskRound, seeded.Group1, stranger);

        var result = await ReadAsync(seeded);

        ShouldBeTheDefect(result, defective, stranger.ToString());
    }

    [Fact]
    public async Task An_entry_at_a_task_round_the_competition_never_drew_fails_as_inconsistent()
    {
        // The index holds an Entry at round 5, which the Competition never
        // drew: the read matched something, so it cannot be D4's empty list.
        var seeded = SeedCompetition();
        var defective = OpenEntry(seeded, Phase, 5, TaskRound, seeded.Group1, seeded.Competitors[0]);

        var result = await ReadAsync(seeded, round: 5);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be(GetTaskRoundEntriesHandler.InconsistentCode);
        result.Defects.Should().Contain(
            d => $"{d.Path} {d.Message}".Contains(defective.ToString(), StringComparison.OrdinalIgnoreCase),
            "the defect names the Entry the Competition could not place");
    }

    [Fact]
    public async Task Entries_with_no_competition_stream_fail_as_inconsistent()
    {
        var seeded = SeedCompetition(appendCompetitionStream: false);
        var defective = OpenEntry(seeded, Phase, Round, TaskRound, seeded.Group1, seeded.Competitors[0]);

        var result = await ReadAsync(seeded);

        result.IsFailure.Should().BeTrue("Entries exist, so a missing Competition is a defect, not D4's empty list");
        result.Code.Should().Be(GetTaskRoundEntriesHandler.InconsistentCode);
        result.Defects.Should().Contain(
            d => $"{d.Path} {d.Message}".Contains(defective.ToString(), StringComparison.OrdinalIgnoreCase),
            "the defect names the Entry the Competition could not place");
    }

    [Fact]
    public async Task No_entries_and_no_competition_stream_is_an_empty_list_not_a_defect()
    {
        // D5 (corrected): the Competition is loaded only once the index has
        // returned an Entry, so D4's empty list never depends on it existing.
        var seeded = SeedCompetition(appendCompetitionStream: false);

        var result = await ReadAsync(seeded);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }
}
