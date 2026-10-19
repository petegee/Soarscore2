// kanban/completed/ss_multi-task-round-draws.md WI-5 — the store-backed
// payoff tests for multi-task round draws (F3B, tasksPerRound: 3), against a
// real PostgreSQL via Testcontainers or SQLite via Fisher. Same style as
// CatalogueDrawEventStoreTests.cs / PrescribeDrawEventStoreTests.cs: the real
// handlers are called directly against fixture.EventStore/fixture.EntryQuery.
//
// kanban/completed/multi-backend-deployment.md WI-6 made these generic over
// the fixture; the Postgres subclass keeps Trait("Category", "Storage") and
// EventStoreTests.cs's header says why.
//
// F3B (20-f3b) throughout: FixedSequence, three tasks flown in definition
// order every round (A Duration, B Distance, C Speed), each with its own
// Group.MinPerGroup literal (5, 3, 8). A 12-pilot field therefore yields
// 2, 4 and 1 groups per task-round respectively: max(1, 12 / min).

using AwesomeAssertions;
using Soarscore.Application;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Infrastructure;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public abstract class MultiTaskDrawEventStoreTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    private static readonly ClassDefinition F3BDefinition = Corpus.All.Single(c => c.FileName == "20-f3b").Definition;

    private const int FieldSize = 12;
    private const int RoundCount = 2;

    // Definition order (20-f3b.json:98,313,374) and each task's own literal
    // Group.MinPerGroup (20-f3b.json:157,344,414).
    private static readonly (string TaskRef, int MinPerGroup)[] Tasks = [("A", 5), ("B", 3), ("C", 8)];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // ----------------------------------------------------------------- setup

    private static async Task<CompetitionId> CreateCompetitionAsync(IStoreFixture fixture, string name)
    {
        var published = await new PublishClassDefinitionHandler(fixture.EventStore, new SystemClock(), TestActor.CurrentUser)
            .HandleAsync(new PublishClassDefinition(F3BDefinition), Ct);
        published.IsSuccess.Should().BeTrue($"{published.Code}: {published.Message}");

        var created = await new CreateCompetitionHandler(fixture.EventStore, new SystemClock(), new SystemCurrentUser())
            .HandleAsync(new CreateCompetition(name, "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), published.Value), Ct);
        created.IsSuccess.Should().BeTrue($"{created.Code}: {created.Message}");

        return created.Value;
    }

    private static async Task<CompetitorId> RegisterCompetitorAsync(IStoreFixture fixture, CompetitionId competitionId, string email)
    {
        var person = await new RegisterPersonHandler(fixture.EventStore, new SystemClock(), TestActor.CurrentUser)
            .HandleAsync(new RegisterPerson("Test Pilot", new ContactDetails { Email = email }, Club: null), Ct);
        person.IsSuccess.Should().BeTrue($"{person.Code}: {person.Message}");

        var competitor = await new RegisterCompetitorHandler(fixture.EventStore, new SystemClock(), TestActor.CurrentUser)
            .HandleAsync(new RegisterCompetitor(competitionId, person.Value), Ct);
        competitor.IsSuccess.Should().BeTrue($"{competitor.Code}: {competitor.Message}");

        return competitor.Value;
    }

    private static async Task<List<CompetitorId>> RegisterFieldAsync(IStoreFixture fixture, CompetitionId competitionId, string tag, int count)
    {
        var competitorIds = new List<CompetitorId>();
        for (var i = 0; i < count; i++)
        {
            competitorIds.Add(await RegisterCompetitorAsync(fixture, competitionId, $"pilot-{tag}-{i}@example.com"));
        }

        return competitorIds;
    }

    private static async Task<Competition> LoadAsync(IStoreFixture fixture, CompetitionId competitionId)
    {
        var fetched = await new GetCompetitionHandler(fixture.EventStore).HandleAsync(new GetCompetition(competitionId), Ct);
        fetched.IsSuccess.Should().BeTrue($"{fetched.Code}: {fetched.Message}");
        return fetched.Value.Competition;
    }

    private static IReadOnlyList<Round> OrderedRounds(Competition competition) =>
        competition.Phases.Single().Rounds.OrderBy(r => r.Ordinal).ToList();

    private static IReadOnlyList<TaskRound> OrderedTaskRounds(Round round) =>
        round.TaskRounds.OrderBy(t => t.Ordinal).ToList();

    // ---- shape assertions shared by the generated and prescribed legs -------

    /// <summary>
    /// Each round holds three task-rounds in A/B/C definition order, and each
    /// task-round's group count and sizes follow that task's own minimum.
    /// </summary>
    private static void AssertMultiTaskShape(Competition competition, IReadOnlyList<CompetitorId> competitorIds)
    {
        var rounds = OrderedRounds(competition);
        rounds.Should().HaveCount(RoundCount);

        foreach (var round in rounds)
        {
            var taskRounds = OrderedTaskRounds(round);
            taskRounds.Select(t => t.Ordinal).Should().Equal(1, 2, 3);
            taskRounds.Select(t => t.TaskRef).Should().Equal(Tasks.Select(t => t.TaskRef));

            for (var t = 0; t < Tasks.Length; t++)
            {
                var (taskRef, minPerGroup) = Tasks[t];
                var expectedGroupCount = Math.Max(1, FieldSize / minPerGroup);
                var taskRound = taskRounds[t];

                taskRound.Groups.Should().HaveCount(expectedGroupCount, $"round {round.Ordinal} task {taskRef}");
                taskRound.Groups.Should().OnlyContain(g => g.CompetitorRefs.Length >= minPerGroup);

                var placed = taskRound.Groups.SelectMany(g => g.CompetitorRefs).ToList();
                placed.Should().HaveCount(FieldSize);
                placed.Should().OnlyHaveUniqueItems();
                placed.Should().BeEquivalentTo(competitorIds);
            }
        }
    }

    // Sizes and counts only, for comparing two different fields (generated vs
    // prescribed) without comparing their member identities.
    private static IReadOnlyList<string> GroupSizeShape(Competition competition) =>
        OrderedRounds(competition)
            .SelectMany(OrderedTaskRounds)
            .Select(t => string.Join(",", t.Groups.Select(g => g.CompetitorRefs.Length)))
            .ToList();

    // ---- capture helpers --------------------------------------------------

    private static async Task CaptureAsync(IStoreFixture fixture, EntryId entryId, string metric, MeasuredValue value)
    {
        var captured = await new CaptureMeasurementHandler(fixture.EventStore, new SystemClock(), TestActor.CurrentUser)
            .HandleAsync(new CaptureMeasurement(entryId, 1, metric, value), Ct);
        captured.IsSuccess.Should().BeTrue($"{metric}: {captured.Code}: {captured.Message}");
    }

    /// <summary>
    /// Captures every metric the given F3B task references (20-f3b.json),
    /// varying by competitor index so the scores are not all identical.
    /// </summary>
    private static async Task CaptureTaskAsync(IStoreFixture fixture, EntryId entryId, string taskRef, int index)
    {
        switch (taskRef)
        {
            case "A":
                await CaptureAsync(fixture, entryId, "flightTime", MeasuredValue.Of(300m + index * 10m));
                await CaptureAsync(fixture, entryId, "landingDistance", MeasuredValue.Of(2m + index));
                await CaptureAsync(fixture, entryId, "landedInDefinedArea", MeasuredValue.Of(true));
                await CaptureAsync(fixture, entryId, "atRestBy12Min", MeasuredValue.Of(true));
                await CaptureAsync(fixture, entryId, "touchedByCompetitor", MeasuredValue.Of(false));
                break;
            case "B":
                await CaptureAsync(fixture, entryId, "legs", MeasuredValue.Of(10m + index));
                await CaptureAsync(fixture, entryId, "landedInDefinedArea", MeasuredValue.Of(true));
                break;
            case "C":
                await CaptureAsync(fixture, entryId, "courseTime", MeasuredValue.Of(40m + index));
                await CaptureAsync(fixture, entryId, "courseCompleted", MeasuredValue.Of(true));
                await CaptureAsync(fixture, entryId, "landedInDefinedArea", MeasuredValue.Of(true));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(taskRef), taskRef, "Not an F3B task.");
        }
    }

    // ---- 1. The F3B payoff ------------------------------------------------

    [Fact]
    public async Task DrawPhase_real_corpus_F3B_with_an_empty_selection_draws_three_task_rounds_per_round_in_definition_order()
    {
        var competitionId = await CreateCompetitionAsync(fixture, "F3B Multi-Task Payoff");
        var competitorIds = await RegisterFieldAsync(fixture, competitionId, "f3b-payoff", FieldSize);

        var drawn = await new DrawPhaseHandler(fixture.EventStore, new SystemClock(), TestActor.CurrentUser)
            .HandleAsync(new DrawPhase(competitionId, RoundCount), Ct);
        drawn.IsSuccess.Should().BeTrue($"{drawn.Code}: {drawn.Message}");

        var competition = await LoadAsync(fixture, competitionId);
        AssertMultiTaskShape(competition, competitorIds);
    }

    // ---- 2. Replay: every TaskRef and grouping survives a drop and rebuild ---

    [Fact]
    public async Task Competitions_read_model_dropped_and_replayed_with_a_multi_task_draw_lands_identical_including_every_task_round()
    {
        var competitionId = await CreateCompetitionAsync(fixture, "F3B Multi-Task Replay");
        await RegisterFieldAsync(fixture, competitionId, "f3b-replay", FieldSize);

        var drawn = await new DrawPhaseHandler(fixture.EventStore, new SystemClock(), TestActor.CurrentUser)
            .HandleAsync(new DrawPhase(competitionId, RoundCount), Ct);
        drawn.IsSuccess.Should().BeTrue($"{drawn.Code}: {drawn.Message}");

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var before = await getHandler.HandleAsync(new GetCompetition(competitionId), Ct);
        before.IsSuccess.Should().BeTrue();

        // Drop the read model's data only — the event log, and therefore
        // GetCompetition's fold, is untouched (LADR-0001 §4.10).
        await fixture.DropDocumentsAsync<CompetitionSummary>(Ct);
        await fixture.RebuildProjectionAsync("CompetitionSummaryProjection", Ct);

        var after = await getHandler.HandleAsync(new GetCompetition(competitionId), Ct);
        after.IsSuccess.Should().BeTrue();
        after.Value.Should().BeEquivalentTo(before.Value);

        var rounds = OrderedRounds(after.Value.Competition);
        rounds.Should().HaveCount(RoundCount);
        foreach (var round in rounds)
        {
            OrderedTaskRounds(round).Select(t => t.TaskRef).Should().Equal(Tasks.Select(t => t.TaskRef));
        }
    }

    // ---- 3. Capture -> complete -> ScoreCompetition through a multi-task phase

    [Fact]
    public async Task Capturing_completing_and_scoring_two_rounds_of_three_different_tasks_succeeds_end_to_end()
    {
        var competitionId = await CreateCompetitionAsync(fixture, "F3B Multi-Task Capture");
        var competitorIds = await RegisterFieldAsync(fixture, competitionId, "f3b-capture", FieldSize);

        var drawn = await new DrawPhaseHandler(fixture.EventStore, new SystemClock(), TestActor.CurrentUser)
            .HandleAsync(new DrawPhase(competitionId, RoundCount), Ct);
        drawn.IsSuccess.Should().BeTrue($"{drawn.Code}: {drawn.Message}");

        // Entries need an accepted draw (D4, kanban/completed/draw-acceptance-redraw.md).
        var accepted = await new AcceptDrawHandler(fixture.EventStore, new SystemClock(), TestActor.CurrentUser)
            .HandleAsync(new AcceptDraw(competitionId), Ct);
        accepted.IsSuccess.Should().BeTrue($"{accepted.Code}: {accepted.Message}");

        var competition = await LoadAsync(fixture, competitionId);
        var openEntryHandler = new OpenEntryHandler(fixture.EventStore, fixture.EntryQuery, new SystemClock(), TestActor.CurrentUser);
        var openFlightHandler = new OpenFlightHandler(fixture.EventStore, new SystemClock(), TestActor.CurrentUser);

        // Fly every task-round of every round. Each task-round is captured
        // against its own task's metric set, so a wrong dispatch on task
        // would surface as a capture rejection rather than a silent zero.
        foreach (var round in OrderedRounds(competition))
        {
            foreach (var taskRound in OrderedTaskRounds(round))
            {
                foreach (var group in taskRound.Groups)
                {
                    for (var i = 0; i < group.CompetitorRefs.Length; i++)
                    {
                        var opened = await openEntryHandler.HandleAsync(
                            new OpenEntry(competitionId, 0, round.Ordinal, taskRound.Ordinal, group.Id, group.CompetitorRefs[i]),
                            Ct);
                        opened.IsSuccess.Should().BeTrue($"{opened.Code}: {opened.Message}");

                        var flight = await openFlightHandler.HandleAsync(new OpenFlight(opened.Value), Ct);
                        flight.IsSuccess.Should().BeTrue($"{flight.Code}: {flight.Message}");

                        await CaptureTaskAsync(fixture, opened.Value, taskRound.TaskRef, i);
                    }
                }
            }
        }

        // Complete all three task-rounds of each round before scoring.
        var completeHandler = new CompleteTaskRoundHandler(fixture.EventStore, new SystemClock(), TestActor.CurrentUser);
        foreach (var round in OrderedRounds(competition))
        {
            foreach (var taskRound in OrderedTaskRounds(round))
            {
                var completed = await completeHandler.HandleAsync(
                    new CompleteTaskRound(competitionId, 0, round.Ordinal, taskRound.Ordinal), Ct);
                completed.IsSuccess.Should().BeTrue($"{completed.Code}: {completed.Message}");
            }
        }

        // The per-task-round path is real: each task-round scores its own
        // field through TaskResolver/ScoringService, and the views cover all
        // twelve pilots — not merely that ScoreCompetition returns something.
        var scoreTaskRound = new ScoreTaskRoundHandler(fixture.EventStore, fixture.EntryQuery);
        foreach (var round in OrderedRounds(competition))
        {
            foreach (var taskRound in OrderedTaskRounds(round))
            {
                var views = await scoreTaskRound.HandleAsync(
                    new ScoreTaskRound(competitionId, 0, round.Ordinal, taskRound.Ordinal, null), Ct);
                views.IsSuccess.Should().BeTrue($"{views.Code}: {views.Message}");

                views.Value.Should().HaveCount(taskRound.Groups.Length);
                views.Value.Sum(v => v.ValidCount).Should().Be(FieldSize);
                views.Value.Should().OnlyContain(v => !v.IsAnnulled);
            }
        }

        var scored = await new ScoreCompetitionHandler(fixture.EventStore, fixture.EntryQuery)
            .HandleAsync(new ScoreCompetition(competitionId), Ct);
        scored.IsSuccess.Should().BeTrue($"{scored.Code}: {scored.Message}");

        scored.Value.Scores.Should().HaveCount(FieldSize);
        scored.Value.Scores.Select(s => s.CompetitorRef).Should().BeEquivalentTo(competitorIds);
        scored.Value.Scores.Should().OnlyContain(s => !s.Disqualified && s.Placing != null);
    }

    // ---- 4. Prescription twin: the same shape through the TaskRounds arm ----

    [Fact]
    public async Task PrescribeDraw_with_the_same_F3B_shape_through_the_task_rounds_arm_reads_back_identically_to_the_generated_draw()
    {
        var generatedId = await CreateCompetitionAsync(fixture, "F3B Generated Twin");
        await RegisterFieldAsync(fixture, generatedId, "f3b-generated", FieldSize);
        var generated = await new DrawPhaseHandler(fixture.EventStore, new SystemClock(), TestActor.CurrentUser)
            .HandleAsync(new DrawPhase(generatedId, RoundCount), Ct);
        generated.IsSuccess.Should().BeTrue($"{generated.Code}: {generated.Message}");

        var prescribedId = await CreateCompetitionAsync(fixture, "F3B Prescribed Twin");
        var competitorIds = await RegisterFieldAsync(fixture, prescribedId, "f3b-prescribed", FieldSize);

        // Each task-round partitions the eligible field exactly once, into the
        // group count and sizes the generated draw produces for that task's
        // minimum. Rotating the field per task-round and per round keeps the
        // memberships varied, not identical across task-rounds.
        var rounds = new List<PrescribedRound>();
        for (var r = 0; r < RoundCount; r++)
        {
            var taskRounds = new List<PrescribedTaskRound>();
            for (var t = 0; t < Tasks.Length; t++)
            {
                var (_, minPerGroup) = Tasks[t];
                var groupCount = Math.Max(1, FieldSize / minPerGroup);
                var groupSize = FieldSize / groupCount;
                var order = Rotate(competitorIds, r * Tasks.Length + t);

                var groups = order
                    .Chunk(groupSize)
                    .Select(chunk => new PrescribedGroup(chunk))
                    .ToList();
                taskRounds.Add(new PrescribedTaskRound(groups));
            }

            rounds.Add(new PrescribedRound(null, [], taskRounds));
        }

        var prescribed = await new PrescribeDrawHandler(fixture.EventStore, new SystemClock(), TestActor.CurrentUser)
            .HandleAsync(new PrescribeDraw(prescribedId, rounds, "cd"), Ct);
        prescribed.IsSuccess.Should().BeTrue($"{prescribed.Code}: {prescribed.Message}");

        var generatedCompetition = await LoadAsync(fixture, generatedId);
        var prescribedCompetition = await LoadAsync(fixture, prescribedId);

        AssertMultiTaskShape(prescribedCompetition, competitorIds);
        GroupSizeShape(prescribedCompetition).Should().Equal(GroupSizeShape(generatedCompetition));
    }

    private static List<CompetitorId> Rotate(IReadOnlyList<CompetitorId> source, int by) =>
        source.Skip(by % source.Count).Concat(source.Take(by % source.Count)).ToList();
}

[Trait("Category", "Storage")]
public sealed class PostgresMultiTaskDrawEventStoreTests(PostgresFixture fixture)
    : MultiTaskDrawEventStoreTests<PostgresFixture>(fixture);

public sealed class SqliteMultiTaskDrawEventStoreTests(SqliteFixture fixture)
    : MultiTaskDrawEventStoreTests<SqliteFixture>(fixture);
