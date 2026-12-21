// ScoreTaskRoundHandler over the real scoring pipeline. PreNormalisationScore is the
// engine-input raw while RawScore stays post-normalisation: the two coexist on purpose.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Application.Tests.Common.CompetitionClasses;
// Shared/Competitions has a FakeEventStore of its own (BindParameterHandler
// Tests.cs's precedent) — alias the Entries copy this file seeds with.
using Soarscore.Application.Tests.Common.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;
using FakeEventStore = Soarscore.Application.Tests.Common.Entries.FakeEventStore;
// The file imports both Domain.Competitions and Domain.Scoring; TaskRoundState
// exists in both, so the alias picks the state the TaskRound carries.
using TaskRoundState = Soarscore.Domain.Competitions.TaskRoundState;

namespace Soarscore.Application.Tests.Queries.Scoring;

public class ScoreTaskRoundHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 27, 9, 0, 0, TimeSpan.Zero);

    // camelCase — the Api's response shape; cached so repeated serialisations reuse one options instance.
    private static readonly System.Text.Json.JsonSerializerOptions CamelCaseOptions = new()
    {
        PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
    };

    private const int PhaseOrdinal = 0;
    private const int RoundOrdinal = 1;
    private const int TaskRoundOrdinal = 1;

    /// <summary>Minimal's task "A", HigherIsBetter normalised to 1000 in whole points,
    /// so raws 600 and 500 score exactly 1000 and 833.</summary>
    private static ClassDefinition NormalisedDefinition() => ClassDefinitionFixtures.WithSingleTask(
        ClassDefinitionFixtures.Minimal(),
        new TaskDefinition
        {
            Code = "A",
            Name = "Task A",
            Metrics = [new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" }],
            Flights = new LastFlight(),
            Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
            Score = [new RateTerm { MetricRef = "flightTime", Rate = 1 }],
            Normalise = new Normalisation
            {
                Direction = NormalisationDirection.HigherIsBetter,
                WinnerScore = 1000,
                Round = new Rounding(RoundingMode.HalfUp, 1m),
            },
        });

    /// <summary>Builds a one-group competition through its decide functions, appends the events
    /// and returns the folded aggregate. Entries and flights are the caller's job.</summary>
    private static (
        Competition Competition,
        CompetitionId CompetitionId,
        Group Group,
        ImmutableArray<CompetitorId> Competitors)
        SeedDrawnGroup(
            FakeEventStore store,
            ClassDefinition definition,
            int competitorCount)
    {
        var adoptedRules = new AdoptedRules
        {
            Definition = definition,
            SourceClassId = "content-hash-synthetic",
            SourceVersion = definition.Version,
            AdoptedAt = Now,
        };

        var competitionId = CompetitionId.New();
        var created = new CompetitionCreated(
            competitionId, "Pre-Normalisation View Comp", "Nowhere",
            new DateOnly(2026, 8, 27), new DateOnly(2026, 8, 28),
            "1.0.0", adoptedRules, Now);

        var competition = Competition.Create(created);
        var competitionEvents = new List<IDomainEvent> { created };

        var competitors = ImmutableArray.CreateBuilder<CompetitorId>(competitorCount);
        foreach (var _ in Enumerable.Range(0, competitorCount))
        {
            var competitorId = CompetitorId.New();
            var registered = competition.RegisterCompetitor(competitorId, PersonId.New(), Now);
            registered.IsSuccess.Should().BeTrue();
            competitionEvents.Add(registered.Value);
            competition = competition.Apply(registered.Value);
            competitors.Add(competitorId);
        }

        // task.Group is null (whole-field, one group), so DrawPhase needs no
        // parameter binding — see Competition.DrawPhase's minPerGroup default.
        var drawn = competition.DrawPhase(1, [], Now);
        drawn.IsSuccess.Should().BeTrue();
        competitionEvents.Add(drawn.Value);
        competition = competition.Apply(drawn.Value);

        // Entries open only against an accepted draw (D4).
        var accepted = competition.AcceptDraw(Now);
        accepted.IsSuccess.Should().BeTrue();
        competitionEvents.Add(accepted.Value);
        competition = competition.Apply(accepted.Value);

        var group = competition.Phases[PhaseOrdinal].Rounds[0].TaskRounds[0].Groups.Single();

        store.AppendAsync(competitionId.Value, ExpectedVersion.NoStream, TestActor.Value, competitionEvents, TestContext.Current.CancellationToken).GetAwaiter().GetResult().IsSuccess.Should().BeTrue();

        return (competition, competitionId, group, competitors.MoveToImmutable());
    }

    /// <summary>Opens an Entry with one flight for the competitor, captures the given
    /// (metric, value) pairs, appends the stream and seeds the entry read model.</summary>
    private static void OpenFlownEntry(
        FakeEventStore store,
        FakeEntryQuery entryQuery,
        ClassDefinition definition,
        Competition competition,
        CompetitionId competitionId,
        Group group,
        CompetitorId competitorRef,
        IReadOnlyList<(string Metric, MeasuredValue Value)> captures)
    {
        var taskDefinition = definition.Phases[0].Tasks[0];

        var opened = competition.OpenEntry(
            EntryId.New(), PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal,
            group.Id, competitorRef, ReflightRole.Original, Now);
        opened.IsSuccess.Should().BeTrue();

        var entry = Entry.Create(opened.Value);

        var flightOpened = entry.OpenFlight(1, null, Now);
        flightOpened.IsSuccess.Should().BeTrue();
        var entryEvents = new List<IDomainEvent> { opened.Value, flightOpened.Value };
        entry = entry.Apply(flightOpened.Value);

        foreach (var (metric, value) in captures)
        {
            var captured = entry.CaptureMeasurement(
                1, metric, value, Now, taskDefinition.Metrics);
            captured.IsSuccess.Should().BeTrue();
            entryEvents.Add(captured.Value);
            entry = entry.Apply(captured.Value);
        }

        store.AppendAsync(entry.Id.Value, ExpectedVersion.NoStream, TestActor.Value, entryEvents, TestContext.Current.CancellationToken)
            .GetAwaiter().GetResult().IsSuccess.Should().BeTrue();

        entryQuery.Seed(new EntrySummary(
            entry.Id, competitionId, PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal,
            group.Id, competitorRef, ReflightRole.Original));
    }

    /// <summary>The one-competition seeding plus one flown Entry per competitor,
    /// capturing the flightTime at the matching position of flightTimes.</summary>
    private static (
        CompetitionId CompetitionId,
        GroupId GroupRef,
        ImmutableArray<CompetitorId> Competitors)
        SeedScoredGroup(
            FakeEventStore store,
            FakeEntryQuery entryQuery,
            ClassDefinition definition,
            params decimal[] flightTimes)
    {
        return SeedGroupWithCaptures(
            store, entryQuery, definition,
            [.. flightTimes.Select(t => new[] { ("flightTime", MeasuredValue.Of(t)) })]);
    }

    /// <summary>The one-competition seeding plus one flown Entry per competitor,
    /// each capturing its own (metric, value) pairs.</summary>
    private static (
        CompetitionId CompetitionId,
        GroupId GroupRef,
        ImmutableArray<CompetitorId> Competitors)
        SeedGroupWithCaptures(
            FakeEventStore store,
            FakeEntryQuery entryQuery,
            ClassDefinition definition,
            IReadOnlyList<IReadOnlyList<(string Metric, MeasuredValue Value)>> capturesPerCompetitor)
    {
        var (competition, competitionId, group, competitors) =
            SeedDrawnGroup(store, definition, capturesPerCompetitor.Count);

        foreach (var i in Enumerable.Range(0, competitors.Length))
        {
            OpenFlownEntry(store, entryQuery, definition, competition, competitionId, group, competitors[i], capturesPerCompetitor[i]);
        }

        return (competitionId, group.Id, competitors);
    }

    private static async Task<IReadOnlyList<GroupScoreView>> ScoreSeededGroup(
        FakeEventStore store, FakeEntryQuery entryQuery, CompetitionId competitionId)
    {
        var handler = new ScoreTaskRoundHandler(store, entryQuery);

        var result = await handler.HandleAsync(
            new ScoreTaskRound(competitionId, PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal, null),
            TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }

    [Fact]
    public async Task A_normalised_group_exposes_the_engine_input_raws_alongside_the_post_normalisation_scores()
    {
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var (competitionId, groupRef, competitors) =
            SeedScoredGroup(store, entryQuery, NormalisedDefinition(), 600m, 500m);

        var views = await ScoreSeededGroup(store, entryQuery, competitionId);

        var view = views.Should().ContainSingle().Subject;
        view.GroupRef.Should().Be(groupRef);
        view.WinnerRef.Should().Be(competitors[0]);
        view.ValidCount.Should().Be(2);
        view.IsAnnulled.Should().BeFalse();

        view.Results.Should().HaveCount(2);

        var winner = view.Results.Single(r => r.CompetitorRef == competitors[0]);
        winner.State.Should().Be(TaskResultState.Valid);
        winner.Role.Should().Be(ReflightRole.Original);
        winner.PreNormalisationScore.Should().Be(600m);
        winner.RawScore.Should().Be(1000m);

        var runnerUp = view.Results.Single(r => r.CompetitorRef == competitors[1]);
        runnerUp.State.Should().Be(TaskResultState.Valid);
        runnerUp.PreNormalisationScore.Should().Be(500m);
        // 1000 * 500 / 600 = 833.333…, rounded HalfUp to whole points by the
        // task's Normalisation.Round.
        runnerUp.RawScore.Should().Be(833m);
    }

    [Fact]
    public async Task A_pass_through_task_reports_identical_pre_and_post_normalisation_scores()
    {
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var (competitionId, groupRef, competitors) =
            SeedScoredGroup(store, entryQuery, ClassDefinitionFixtures.Minimal(), 600m, 500m);

        var views = await ScoreSeededGroup(store, entryQuery, competitionId);

        var view = views.Should().ContainSingle().Subject;
        view.GroupRef.Should().Be(groupRef);
        view.ValidCount.Should().Be(2);
        // The pass-through branch names no winner.
        view.WinnerRef.Should().BeNull();

        var first = view.Results.Single(r => r.CompetitorRef == competitors[0]);
        first.PreNormalisationScore.Should().Be(600m);
        first.RawScore.Should().Be(600m);

        var second = view.Results.Single(r => r.CompetitorRef == competitors[1]);
        second.PreNormalisationScore.Should().Be(500m);
        second.RawScore.Should().Be(500m);
    }

    [Fact]
    public async Task A_flight_missing_an_unassumed_metric_carries_the_awaited_metric_on_its_row()
    {
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();

        // Competitor 0 records the time only; landedOut resolves to its assumed value, nothing awaited.
        // Competitor 1 records landedOut only; flightTime has no assumption, so the flight pends.
        var (competitionId, _, competitors) = SeedGroupWithCaptures(
            store, entryQuery, ClassDefinitionFixtures.AbsenceSemantics(),
            [
                [("flightTime", MeasuredValue.Of(600m))],
                [("landedOut", MeasuredValue.Of(true))],
            ]);

        var views = await ScoreSeededGroup(store, entryQuery, competitionId);

        var view = views.Should().ContainSingle().Subject;
        // The pending flight is not selectable — score what it can.
        view.ValidCount.Should().Be(1);

        var clean = view.Results.Single(r => r.CompetitorRef == competitors[0]);
        clean.State.Should().Be(TaskResultState.Valid);
        // landedOut IS missing on this flight — assumed, so not awaited.
        clean.AwaitingCapture.Should().BeEmpty();

        var awaiting = view.Results.Single(r => r.CompetitorRef == competitors[1]);
        awaiting.State.Should().Be(TaskResultState.NoResult);
        awaiting.RawScore.Should().Be(0m);
        awaiting.AwaitingCapture.Should().Equal(new PendingFlightDiagnostic(1, "flightTime"));
    }

    [Fact]
    public async Task An_entry_without_flights_renders_an_empty_awaitingCapture_that_serialises()
    {
        // The no-flight NoResult path leaves AwaitingCapture a default ImmutableArray, which cannot
        // be enumerated and would break serialisation: the view must hand out a real empty array.
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var (competition, competitionId, group, competitors) =
            SeedDrawnGroup(store, ClassDefinitionFixtures.Minimal(), 1);

        var opened = competition.OpenEntry(
            EntryId.New(), PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal,
            group.Id, competitors[0], ReflightRole.Original, Now);
        opened.IsSuccess.Should().BeTrue();
        var entry = Entry.Create(opened.Value);
        (await store.AppendAsync(entry.Id.Value, ExpectedVersion.NoStream, TestActor.Value, [opened.Value], TestContext.Current.CancellationToken))
            .IsSuccess.Should().BeTrue();
        entryQuery.Seed(new EntrySummary(
            entry.Id, competitionId, PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal,
            group.Id, competitors[0], ReflightRole.Original));

        var views = await ScoreSeededGroup(store, entryQuery, competitionId);

        var row = views.Should().ContainSingle().Subject
            .Results.Should().ContainSingle().Subject;
        row.State.Should().Be(TaskResultState.NoResult);
        row.AwaitingCapture.IsEmpty.Should().BeTrue();

        // The actual failure mode was serialisation, not the view itself —
        // camelCase, the Api's response shape.
        var camelCase = CamelCaseOptions;
        System.Text.Json.JsonSerializer.Serialize(views, camelCase)
            .Should().Contain("\"awaitingCapture\":[]");
    }

    // Per-term breakdown: the view carries the engine's own per-term awards per flight,
    // verbatim, so the client never does its own reading-to-points lookup.

    private static ClassDefinition RatePlusLandingDefinition() => ClassDefinitionFixtures.WithSingleTask(
        ClassDefinitionFixtures.Minimal(),
        new TaskDefinition
        {
            Code = "A",
            Name = "Task A",
            Metrics =
            [
                new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" },
                new MetricDefinition { Name = "landingDistance", Kind = MeasuredKind.Number, Unit = "m" },
            ],
            Flights = new LastFlight(),
            Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
            Score =
            [
                new RateTerm { MetricRef = "flightTime", Rate = 1 },
                new LookupTerm
                {
                    MetricRef = "landingDistance",
                    Rows = [new LookupRow(5, 50), new LookupRow(10, 25), new LookupRow(null, 0)],
                },
            ],
        });

    private static ClassDefinition GatedLandingDefinition() => ClassDefinitionFixtures.WithSingleTask(
        ClassDefinitionFixtures.Minimal(),
        new TaskDefinition
        {
            Code = "A",
            Name = "Task A",
            Metrics =
            [
                new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" },
                new MetricDefinition { Name = "overflySeconds", Kind = MeasuredKind.Number, Unit = "s" },
                new MetricDefinition { Name = "landingDistance", Kind = MeasuredKind.Number, Unit = "m" },
            ],
            Flights = new LastFlight(),
            Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
            Score =
            [
                new RateTerm { MetricRef = "flightTime", Rate = 1 },
                // F3J.10.9 in miniature: the landing lookup is awarded only when nothing overflew;
                // otherwise there is no Else and the closed gate contributes 0.
                new ConditionalTerm
                {
                    When = new Comparison
                    {
                        LeftMetricRef = "overflySeconds",
                        Op = Comparator.EqualTo,
                        RightValue = MeasuredValue.Of(0m),
                    },
                    Then = new LookupTerm
                    {
                        MetricRef = "landingDistance",
                        Rows = [new LookupRow(5, 50), new LookupRow(null, 0)],
                    },
                },
            ],
        });

    /// <summary>Opens one Entry with a capture plan per flight, the multi-flight companion to
    /// <see cref="OpenFlownEntry"/> (flight sequences are 1-based, in list order).</summary>
    private static void OpenMultiFlightEntry(
        FakeEventStore store,
        FakeEntryQuery entryQuery,
        ClassDefinition definition,
        Competition competition,
        CompetitionId competitionId,
        Group group,
        CompetitorId competitorRef,
        IReadOnlyList<IReadOnlyList<(string Metric, MeasuredValue Value)>> capturesPerFlight)
    {
        var taskDefinition = definition.Phases[0].Tasks[0];

        var opened = competition.OpenEntry(
            EntryId.New(), PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal,
            group.Id, competitorRef, ReflightRole.Original, Now);
        opened.IsSuccess.Should().BeTrue();

        var entry = Entry.Create(opened.Value);
        var entryEvents = new List<IDomainEvent> { opened.Value };

        foreach (var f in Enumerable.Range(0, capturesPerFlight.Count))
        {
            var flightOpened = entry.OpenFlight(f + 1, null, Now);
            flightOpened.IsSuccess.Should().BeTrue();
            entryEvents.Add(flightOpened.Value);
            entry = entry.Apply(flightOpened.Value);

            foreach (var (metric, value) in capturesPerFlight[f])
            {
                var captured = entry.CaptureMeasurement(
                    f + 1, metric, value, Now, taskDefinition.Metrics);
                captured.IsSuccess.Should().BeTrue();
                entryEvents.Add(captured.Value);
                entry = entry.Apply(captured.Value);
            }
        }

        store.AppendAsync(entry.Id.Value, ExpectedVersion.NoStream, TestActor.Value, entryEvents, TestContext.Current.CancellationToken)
            .GetAwaiter().GetResult().IsSuccess.Should().BeTrue();

        entryQuery.Seed(new EntrySummary(
            entry.Id, competitionId, PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal,
            group.Id, competitorRef, ReflightRole.Original));
    }

    [Fact]
    public async Task Per_term_breakdown_surfaces_each_terms_verbatim_award_per_flight()
    {
        // Single-flight landing: the term's Points is the engine's lookup award, keyed by
        // metricRef, beside the flight's sequence (not a selection rank).
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var (competitionId, _, competitors) = SeedGroupWithCaptures(
            store, entryQuery, RatePlusLandingDefinition(),
            [[("flightTime", MeasuredValue.Of(300m)), ("landingDistance", MeasuredValue.Of(7m))]]);

        var views = await ScoreSeededGroup(store, entryQuery, competitionId);

        var row = views.Should().ContainSingle().Subject
            .Results.Should().ContainSingle().Subject;
        row.CompetitorRef.Should().Be(competitors[0]);
        row.State.Should().Be(TaskResultState.Valid);
        row.RawScore.Should().Be(325m);
        row.PreNormalisationScore.Should().Be(325m);

        var flight = row.Flights.Should().ContainSingle().Subject;
        flight.Sequence.Should().Be(1);
        flight.Terms.Should().HaveCount(2);

        var time = flight.Terms.Single(t => t.TermIndex == 0);
        time.MetricRef.Should().Be("flightTime");
        time.MetricConsumed.Should().Be(300m);
        time.Points.Should().Be(300m);

        var landing = flight.Terms.Single(t => t.TermIndex == 1);
        landing.MetricRef.Should().Be("landingDistance");
        landing.MetricConsumed.Should().Be(7m);
        landing.Points.Should().Be(25m);

        // The pre-cap, pre-rounding sum relationship the record docs state.
        flight.Terms.Sum(t => t.Points).Should().Be(325m);
    }

    [Fact]
    public async Task Per_term_breakdown_carries_the_tape_composed_award_verbatim()
    {
        // A mark-mode landing's value is the composed award: reading 22 on the test tape denotes
        // (5, 10], which the class table awards 25. As a distance, 22m would score 0.
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var definition = RatePlusLandingDefinition();
        var (competition, competitionId, group, competitors) =
            SeedDrawnGroup(store, definition, 1);

        var declared = new DeclaredInstrument
        {
            Instrument = "test-tape",
            Metric = "landingDistance",
            Scale = new ReadingScale
            {
                Unit = "m",
                Marks = [new ScaleMark(5, 11), new ScaleMark(10, 22)],
                OffScaleReading = 0,
            },
        };
        var declaredResult = competition.DeclareInstruments([declared], "cd", Now);
        declaredResult.IsSuccess.Should().BeTrue();
        competition = competition.Apply(declaredResult.Value);
        (await store.AppendAsync(
            competitionId.Value,
            ExpectedVersion.Exact(store.Streams[competitionId.Value].Count), TestActor.Value,
            [declaredResult.Value],
            TestContext.Current.CancellationToken))
            .IsSuccess.Should().BeTrue();

        var taskDefinition = definition.Phases[0].Tasks[0];
        var opened = competition.OpenEntry(
            EntryId.New(), PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal,
            group.Id, competitors[0], ReflightRole.Original, Now);
        opened.IsSuccess.Should().BeTrue();
        var entry = Entry.Create(opened.Value);
        var entryEvents = new List<IDomainEvent> { opened.Value };

        var flightOpened = entry.OpenFlight(1, null, Now);
        flightOpened.IsSuccess.Should().BeTrue();
        entryEvents.Add(flightOpened.Value);
        entry = entry.Apply(flightOpened.Value);

        var timed = entry.CaptureMeasurement(
            1, "flightTime", MeasuredValue.Of(300m), Now, taskDefinition.Metrics);
        timed.IsSuccess.Should().BeTrue();
        entryEvents.Add(timed.Value);
        entry = entry.Apply(timed.Value);

        var marked = entry.CaptureMeasurement(
            1, "landingDistance", MeasuredValue.Of(22m), Now, taskDefinition.Metrics,
            instrument: "test-tape", declaredInstruments: [declared]);
        marked.IsSuccess.Should().BeTrue();
        entryEvents.Add(marked.Value);
        entry = entry.Apply(marked.Value);

        (await store.AppendAsync(entry.Id.Value, ExpectedVersion.NoStream, TestActor.Value, entryEvents, TestContext.Current.CancellationToken))
            .IsSuccess.Should().BeTrue();
        entryQuery.Seed(new EntrySummary(
            entry.Id, competitionId, PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal,
            group.Id, competitors[0], ReflightRole.Original));

        var views = await ScoreSeededGroup(store, entryQuery, competitionId);

        var row = views.Should().ContainSingle().Subject
            .Results.Should().ContainSingle().Subject;
        row.State.Should().Be(TaskResultState.Valid);
        row.RawScore.Should().Be(325m);

        var landing = row.Flights.Should().ContainSingle().Subject
            .Terms.Single(t => t.TermIndex == 1);
        landing.MetricRef.Should().Be("landingDistance");
        // The contribution consumes the READING, and the award is the class table's
        // for the denoted band, never a distance fallback.
        landing.MetricConsumed.Should().Be(22m);
        landing.Points.Should().Be(25m);
    }

    [Fact]
    public async Task Per_term_breakdown_unwraps_a_conditional_landing_gate()
    {
        // F3J-style touch/overfly gate: open awards the lookup; closed contributes
        // 0 (no Else) while the term keeps the branch metric's identity.
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var (competitionId, _, competitors) = SeedGroupWithCaptures(
            store, entryQuery, GatedLandingDefinition(),
            [
                [("flightTime", MeasuredValue.Of(300m)), ("overflySeconds", MeasuredValue.Of(0m)), ("landingDistance", MeasuredValue.Of(3m))],
                [("flightTime", MeasuredValue.Of(300m)), ("overflySeconds", MeasuredValue.Of(5m)), ("landingDistance", MeasuredValue.Of(3m))],
            ]);

        var views = await ScoreSeededGroup(store, entryQuery, competitionId);
        var view = views.Should().ContainSingle().Subject;

        var open = view.Results.Single(r => r.CompetitorRef == competitors[0]);
        open.State.Should().Be(TaskResultState.Valid);
        open.RawScore.Should().Be(350m);
        var openLanding = open.Flights.Should().ContainSingle().Subject
            .Terms.Single(t => t.TermIndex == 1);
        openLanding.MetricRef.Should().Be("landingDistance");
        openLanding.MetricConsumed.Should().Be(3m);
        openLanding.Points.Should().Be(50m);

        var closed = view.Results.Single(r => r.CompetitorRef == competitors[1]);
        closed.State.Should().Be(TaskResultState.Valid);
        closed.RawScore.Should().Be(300m);
        var closedLanding = closed.Flights.Should().ContainSingle().Subject
            .Terms.Single(t => t.TermIndex == 1);
        closedLanding.MetricRef.Should().Be("landingDistance");
        closedLanding.Points.Should().Be(0m);
    }

    [Fact]
    public async Task Per_term_breakdown_reports_one_entry_per_flight_for_multi_flight_rows()
    {
        // Multi-flight "all" shape (F3K/F5K): one breakdown per flight with its sequence.
        // RawScore is the server-side sum; the client never adds.
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var definition = ClassDefinitionFixtures.WithSingleTask(
            ClassDefinitionFixtures.Minimal(),
            new TaskDefinition
            {
                Code = "A",
                Name = "Task A",
                Metrics = [new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" }],
                Flights = new AllFlights(),
                Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
                Score = [new RateTerm { MetricRef = "flightTime", Rate = 1 }],
            });

        var (competition, competitionId, group, competitors) =
            SeedDrawnGroup(store, definition, 1);
        OpenMultiFlightEntry(
            store, entryQuery, definition, competition, competitionId, group, competitors[0],
            [[("flightTime", MeasuredValue.Of(120m))], [("flightTime", MeasuredValue.Of(200m))]]);

        var views = await ScoreSeededGroup(store, entryQuery, competitionId);

        var row = views.Should().ContainSingle().Subject
            .Results.Should().ContainSingle().Subject;
        row.State.Should().Be(TaskResultState.Valid);
        row.RawScore.Should().Be(320m);

        row.Flights.Should().HaveCount(2);
        row.Flights.Select(f => f.Sequence).Should().Equal(1, 2);
        row.Flights.Select(f => f.Terms.Should().ContainSingle().Subject.Points)
            .Should().Equal(120m, 200m);
        row.Flights.Select(f => f.Terms.Single().MetricRef).Should().OnlyContain(r => r == "flightTime");
    }

    [Fact]
    public async Task Per_term_breakdown_carries_absence_never_zero()
    {
        // NoResult rows carry an empty breakdown, never a zero; pending flights are omitted;
        // gate-zeroed flights are present with empty terms.
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var definition = ClassDefinitionFixtures.AbsenceSemantics();

        var (competition, competitionId, group, competitors) =
            SeedDrawnGroup(store, definition, 3);

        // Competitor 0: the pending shape — the exception only, so flightTime
        // is awaited (tier 2) and the row is NoResult.
        OpenFlownEntry(store, entryQuery, definition, competition, competitionId, group, competitors[0],
            [("landedOut", MeasuredValue.Of(true))]);
        // Competitor 1: gate-zeroed — full capture, but landed out, so the
        // flight stays selected at 0 with the interpreter's empty terms.
        OpenFlownEntry(store, entryQuery, definition, competition, competitionId, group, competitors[1],
            [("flightTime", MeasuredValue.Of(600m)), ("landedOut", MeasuredValue.Of(true))]);
        // Competitor 2: clean.
        OpenFlownEntry(store, entryQuery, definition, competition, competitionId, group, competitors[2],
            [("flightTime", MeasuredValue.Of(600m))]);

        var views = await ScoreSeededGroup(store, entryQuery, competitionId);
        var view = views.Should().ContainSingle().Subject;

        var awaiting = view.Results.Single(r => r.CompetitorRef == competitors[0]);
        awaiting.State.Should().Be(TaskResultState.NoResult);
        awaiting.Flights.Should().BeEmpty();
        awaiting.AwaitingCapture.Should().Equal(new PendingFlightDiagnostic(1, "flightTime"));

        var zeroed = view.Results.Single(r => r.CompetitorRef == competitors[1]);
        zeroed.State.Should().Be(TaskResultState.Valid);
        zeroed.RawScore.Should().Be(0m);
        var zeroedFlight = zeroed.Flights.Should().ContainSingle().Subject;
        zeroedFlight.Sequence.Should().Be(1);
        zeroedFlight.Terms.Should().BeEmpty();

        var clean = view.Results.Single(r => r.CompetitorRef == competitors[2]);
        clean.State.Should().Be(TaskResultState.Valid);
        clean.AwaitingCapture.Should().BeEmpty();
        var cleanTerm = clean.Flights.Should().ContainSingle().Subject
            .Terms.Should().ContainSingle().Subject;
        cleanTerm.MetricRef.Should().Be("flightTime");
        cleanTerm.Points.Should().Be(600m);

        // The wire stays additive and serialisable: the NoResult row renders
        // an empty flights array, never null.
        var camelCase = CamelCaseOptions;
        System.Text.Json.JsonSerializer.Serialize(views, camelCase)
            .Should().Contain("\"flights\":[]");
    }

    // Turn-around and window warnings: the view carries the engine's per-entry warnings
    // (code and message) verbatim, scores untouched.

    private static ClassDefinition TaskDShapeDefinition() => ClassDefinitionFixtures.WithSingleTask(
        ClassDefinitionFixtures.Minimal(),
        new TaskDefinition
        {
            Code = "D",
            Name = "Task D",
            Metrics = [new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s", Duration = true }],
            Flights = new BestNFlights { Count = 2, RankByMetric = "flightTime" },
            Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
            Score = [new RateTerm { MetricRef = "flightTime", Rate = 1 }],
        });

    [Fact]
    public async Task A_task_D_shaped_group_flags_the_expected_rows_with_scores_unchanged()
    {
        // W = 600, n = 2: clean 300+298 = 598 (at cap), cap-only 598.5, window 600.
        // With no Normalisation RawScore equals the sums: warnings annotate, never alter.
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var definition = TaskDShapeDefinition();
        var (competition, competitionId, group, competitors) =
            SeedDrawnGroup(store, definition, 3);
        OpenMultiFlightEntry(
            store, entryQuery, definition, competition, competitionId, group, competitors[0],
            [[("flightTime", MeasuredValue.Of(300m))], [("flightTime", MeasuredValue.Of(298m))]]);
        OpenMultiFlightEntry(
            store, entryQuery, definition, competition, competitionId, group, competitors[1],
            [[("flightTime", MeasuredValue.Of(299.5m))], [("flightTime", MeasuredValue.Of(299m))]]);
        OpenMultiFlightEntry(
            store, entryQuery, definition, competition, competitionId, group, competitors[2],
            [[("flightTime", MeasuredValue.Of(300m))], [("flightTime", MeasuredValue.Of(300m))]]);

        var views = await ScoreSeededGroup(store, entryQuery, competitionId);
        var view = views.Should().ContainSingle().Subject;
        view.ValidCount.Should().Be(3);

        var clean = view.Results.Single(r => r.CompetitorRef == competitors[0]);
        clean.State.Should().Be(TaskResultState.Valid);
        clean.RawScore.Should().Be(598m);
        clean.PreNormalisationScore.Should().Be(598m);

        var capOnly = view.Results.Single(r => r.CompetitorRef == competitors[1]);
        capOnly.State.Should().Be(TaskResultState.Valid);
        capOnly.RawScore.Should().Be(598.5m);
        capOnly.PreNormalisationScore.Should().Be(598.5m);

        var window = view.Results.Single(r => r.CompetitorRef == competitors[2]);
        window.State.Should().Be(TaskResultState.Valid);
        window.RawScore.Should().Be(600m);
        window.PreNormalisationScore.Should().Be(600m);

        // Clean carries no warning; cap-only carries turn-around and window carries
        // the window flag, exactly one each.
        clean.Warnings.Should().BeEmpty();

        var capWarning = capOnly.Warnings.Should().ContainSingle().Subject;
        capWarning.Code.Should().Be("score.turnaroundCapExceeded");
        capWarning.Message.Should().NotBeNullOrWhiteSpace();

        var windowWarning = window.Warnings.Should().ContainSingle().Subject;
        windowWarning.Code.Should().Be("score.windowSumExceeded");
        windowWarning.Message.Should().NotBeNullOrWhiteSpace();

        // Clean groups serialise warnings: [] — never null, never absent.
        var camelCase = CamelCaseOptions;
        var json = System.Text.Json.JsonSerializer.Serialize(views, camelCase);
        json.Should().Contain("\"warnings\":[]");
        json.Should().Contain("\"code\":\"score.turnaroundCapExceeded\"");
        json.Should().Contain("\"code\":\"score.windowSumExceeded\"");
    }

    [Theory]
    [InlineData("entry-1", false)]
    [InlineData("missing-entry", true)]
    public void ProjectWarnings_returns_verbatim_or_empty_without_throwing(string key, bool expectEmpty)
    {
        var warning = new ScoreWarning(
            "score.windowSumExceeded",
            "Entry c in group g: flight-time sum 600s reaches the 600s working time (task D)");
        var map = new Dictionary<string, ImmutableArray<ScoreWarning>>
        {
            ["entry-1"] = [warning],
        };

        var projected = ScoreTaskRoundHandler.ProjectWarnings(map, key);

        if (expectEmpty)
            projected.Should().BeEmpty();
        else
            projected.Should().Equal(new ScoreWarningView(warning.Code, warning.Message));
    }

    [Fact]
    public void ProjectWarnings_treats_a_null_map_and_a_default_array_as_empty()
    {
        ScoreTaskRoundHandler.ProjectWarnings(null, "entry-1").Should().BeEmpty();
        ScoreTaskRoundHandler.ProjectWarnings(
            new Dictionary<string, ImmutableArray<ScoreWarning>> { ["entry-1"] = default },
            "entry-1").IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void Warning_rows_round_trip_and_old_payloads_without_the_array_still_read()
    {
        // New payload: a flagged row serialises its warnings beside the scores.
        var row = new CompetitorTaskResultView(
            CompetitorId.New(), ReflightRole.Original, TaskResultState.Valid,
            600m, 600m,
            [],
            [],
            [new ScoreWarningView("score.windowSumExceeded", "Entry c in group g: flight-time sum 600s reaches the 600s working time (task D)")]);

        var options = new System.Text.Json.JsonSerializerOptions
        {
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
        };
        var json = System.Text.Json.JsonSerializer.Serialize(row, options);
        json.Should().Contain("\"warnings\":[{");

        // Record == on ImmutableArray fields compares references, so assert field by field.
        var roundTripped = System.Text.Json.JsonSerializer.Deserialize<CompetitorTaskResultView>(json, options);
        roundTripped.Should().NotBeNull();
        roundTripped.CompetitorRef.Should().Be(row.CompetitorRef);
        roundTripped.Role.Should().Be(row.Role);
        roundTripped.State.Should().Be(row.State);
        roundTripped.RawScore.Should().Be(600m);
        roundTripped.PreNormalisationScore.Should().Be(600m);
        roundTripped.AwaitingCapture.Should().BeEmpty();
        roundTripped.Flights.Should().BeEmpty();
        roundTripped.Warnings.Should().Equal(row.Warnings);

        // Old payload (pre-story, no warnings array) still reads — default,
        // never throws; IsDefaultOrEmpty treats it as empty at the boundary.
        var cleanJson = System.Text.Json.JsonSerializer.Serialize(
            row with { Warnings = [] }, options);
        var node = System.Text.Json.Nodes.JsonNode.Parse(cleanJson)!.AsObject();
        node.Remove("warnings").Should().BeTrue();
        var oldJson = node.ToJsonString();
        oldJson.Should().NotContain("warnings");
        var oldRow = System.Text.Json.JsonSerializer.Deserialize<CompetitorTaskResultView>(oldJson, options);
        oldRow.Should().NotBeNull();
        oldRow.Warnings.IsDefaultOrEmpty.Should().BeTrue();
        oldRow.RawScore.Should().Be(600m);
        oldRow.PreNormalisationScore.Should().Be(600m);
    }

    // Normalised-term breakdown through the real ScoringService.ScoreGroup. ALES 200 landing
    // table (NZ.4.13): 1 m awards 50, added after normalising (NZ.7.4(b)(v)).
    private static readonly ImmutableArray<LookupRow> AlesLandingRows =
    [
        new(0, 0),
        new(1, 50),
        new(2, 45),
        new(3, 40),
        new(4, 35),
        new(5, 30),
        new(6, 25),
        new(7, 20),
        new(8, 15),
        new(9, 10),
        new(10, 5),
        new(null, 0),
    ];

    /// <summary>ALES-shaped task D: raw is a rate on flightTime; the landing lookup is added
    /// AFTER normalising, gated on no damage and no touch (NZ.7.4(c)(iv)–(v)).</summary>
    private static ClassDefinition NormalisedLandingDefinition() => ClassDefinitionFixtures.WithSingleTask(
        ClassDefinitionFixtures.Minimal(),
        new TaskDefinition
        {
            Code = "A",
            Name = "Task A",
            Metrics =
            [
                new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" },
                new MetricDefinition { Name = "landingDistance", Kind = MeasuredKind.Number, Unit = "m" },
                new MetricDefinition { Name = "damagedAndNotSafelyFlyable", Kind = MeasuredKind.Flag, WhenNotRecorded = MeasuredValue.Of(false) },
                new MetricDefinition { Name = "touchedByCompetitor", Kind = MeasuredKind.Flag, WhenNotRecorded = MeasuredValue.Of(false) },
            ],
            Flights = new SingleFlight(),
            Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
            Score = [new RateTerm { MetricRef = "flightTime", Rate = 1 }],
            Normalise = new Normalisation { Direction = NormalisationDirection.HigherIsBetter, WinnerScore = 1000 },
            ScoreNormalised =
            [
                new ConditionalTerm
                {
                    When = new AllOf
                    {
                        Children =
                        [
                            new Comparison
                            {
                                LeftMetricRef = "damagedAndNotSafelyFlyable",
                                Op = Comparator.EqualTo,
                                RightValue = MeasuredValue.Of(false),
                            },
                            new Comparison
                            {
                                LeftMetricRef = "touchedByCompetitor",
                                Op = Comparator.EqualTo,
                                RightValue = MeasuredValue.Of(false),
                            },
                        ],
                    },
                    Then = new LookupTerm { MetricRef = "landingDistance", Rows = AlesLandingRows },
                },
            ],
        });

    [Fact]
    public async Task Normalised_terms_surface_the_landing_award_per_flight_keyed_by_metric_ref()
    {
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var (competitionId, _, competitors) = SeedGroupWithCaptures(
            store, entryQuery, NormalisedLandingDefinition(),
            [
                [
                    ("flightTime", MeasuredValue.Of(300m)),
                    ("landingDistance", MeasuredValue.Of(1m)),
                    ("damagedAndNotSafelyFlyable", MeasuredValue.Of(false)),
                    ("touchedByCompetitor", MeasuredValue.Of(false)),
                ],
            ]);

        var views = await ScoreSeededGroup(store, entryQuery, competitionId);

        var row = views.Should().ContainSingle().Subject
            .Results.Should().ContainSingle().Subject;
        row.CompetitorRef.Should().Be(competitors[0]);
        row.State.Should().Be(TaskResultState.Valid);
        row.PreNormalisationScore.Should().Be(300m);
        row.RawScore.Should().Be(1050m);   // 1000 (best raw) + 50 (1 m landing)

        var flight = row.Flights.Should().ContainSingle().Subject;
        var landing = flight.NormalisedTerms.Should().ContainSingle().Subject;
        landing.TermIndex.Should().Be(0);
        landing.MetricRef.Should().Be("landingDistance");
        landing.MetricConsumed.Should().Be(1m);
        landing.Points.Should().Be(50m);

        // The two term lists are separate fields: the landing is only on the
        // normalised side, so no value is counted twice.
        flight.Terms.Should().ContainSingle(t => t.MetricRef == "flightTime");
        flight.Terms.Should().NotContain(t => t.MetricRef == "landingDistance");
    }

    [Fact]
    public async Task A_no_result_row_carries_no_normalised_terms()
    {
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var (competitionId, _, competitors) = SeedGroupWithCaptures(
            store, entryQuery, NormalisedLandingDefinition(),
            [
                // Competitor 0 records the landing only: flightTime has no assumption, so the flight
                // pends and the row is NoResult, never a synthesised zero.
                [("landingDistance", MeasuredValue.Of(1m))],
                [
                    ("flightTime", MeasuredValue.Of(300m)),
                    ("landingDistance", MeasuredValue.Of(1m)),
                    ("damagedAndNotSafelyFlyable", MeasuredValue.Of(false)),
                    ("touchedByCompetitor", MeasuredValue.Of(false)),
                ],
            ]);

        var views = await ScoreSeededGroup(store, entryQuery, competitionId);
        var view = views.Should().ContainSingle().Subject;

        var noResult = view.Results.Single(r => r.CompetitorRef == competitors[0]);
        noResult.State.Should().Be(TaskResultState.NoResult);
        noResult.Flights.Should().BeEmpty();
        noResult.AwaitingCapture.Should().Equal(new PendingFlightDiagnostic(1, "flightTime"));

        var winner = view.Results.Single(r => r.CompetitorRef == competitors[1]);
        winner.Flights.Should().ContainSingle()
            .Which.NormalisedTerms.Should().ContainSingle();
    }

    [Fact]
    public async Task Normalised_terms_serialise_in_camel_case_on_each_flight()
    {
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var (competitionId, _, _) = SeedGroupWithCaptures(
            store, entryQuery, NormalisedLandingDefinition(),
            [
                [
                    ("flightTime", MeasuredValue.Of(300m)),
                    ("landingDistance", MeasuredValue.Of(1m)),
                    ("damagedAndNotSafelyFlyable", MeasuredValue.Of(false)),
                    ("touchedByCompetitor", MeasuredValue.Of(false)),
                ],
            ]);

        var views = await ScoreSeededGroup(store, entryQuery, competitionId);

        var json = System.Text.Json.JsonSerializer.Serialize(views, CamelCaseOptions);
        json.Should().Contain("\"normalisedTerms\":[{");
        json.Should().Contain("\"metricRef\":\"landingDistance\"");
        json.Should().Contain("\"points\":50");
    }

    /// <summary>Normalised terms in order: Rate, Lookup, Piecewise, Constant, Conditional naming
    /// Then's metric, Conditional falling back to Else, Conditional naming no metric.</summary>
    private static ClassDefinition NormalisedShapeDefinition() => ClassDefinitionFixtures.WithSingleTask(
        ClassDefinitionFixtures.Minimal(),
        new TaskDefinition
        {
            Code = "A",
            Name = "Task A",
            Metrics =
            [
                new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" },
                new MetricDefinition { Name = "landingDistance", Kind = MeasuredKind.Number, Unit = "m" },
                new MetricDefinition { Name = "damagedAndNotSafelyFlyable", Kind = MeasuredKind.Flag, WhenNotRecorded = MeasuredValue.Of(false) },
                new MetricDefinition { Name = "touchedByCompetitor", Kind = MeasuredKind.Flag, WhenNotRecorded = MeasuredValue.Of(false) },
            ],
            Flights = new SingleFlight(),
            Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
            Score = [new RateTerm { MetricRef = "flightTime", Rate = 1 }],
            Normalise = new Normalisation { Direction = NormalisationDirection.HigherIsBetter, WinnerScore = 1000 },
            ScoreNormalised =
            [
                new RateTerm { MetricRef = "flightTime", Rate = 1 },
                new LookupTerm { MetricRef = "landingDistance", Rows = [new LookupRow(5, 50), new LookupRow(null, 0)] },
                new PiecewiseTerm
                {
                    MetricRef = "flightTime",
                    Bands =
                    [
                        new Band(null, NumberOrParam.FromInt32(0), 1),
                        new Band(NumberOrParam.FromInt32(0), null, 1),
                    ],
                },
                new ConstantTerm { Value = 5 },
                new ConditionalTerm
                {
                    When = new Comparison
                    {
                        LeftMetricRef = "damagedAndNotSafelyFlyable",
                        Op = Comparator.EqualTo,
                        RightValue = MeasuredValue.Of(false),
                    },
                    Then = new LookupTerm { MetricRef = "landingDistance", Rows = [new LookupRow(null, 0)] },
                },
                new ConditionalTerm
                {
                    When = new Comparison
                    {
                        LeftMetricRef = "touchedByCompetitor",
                        Op = Comparator.EqualTo,
                        RightValue = MeasuredValue.Of(true),
                    },
                    Then = new ConstantTerm { Value = -30 },
                    Else = new RateTerm { MetricRef = "flightTime", Rate = 1 },
                },
                new ConditionalTerm
                {
                    When = new Comparison
                    {
                        LeftMetricRef = "touchedByCompetitor",
                        Op = Comparator.EqualTo,
                        RightValue = MeasuredValue.Of(true),
                    },
                    Then = new ConstantTerm { Value = -30 },
                },
            ],
        });

    // The surfaced MetricRef is a function of the term definition alone
    // (GetTermMetricRef), never a class- or landing-specific value.
    [Fact]
    public async Task NormalisedMetricRefIsTheSurfacedShape()
    {
        var definition = NormalisedShapeDefinition();
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var (competitionId, _, _) = SeedGroupWithCaptures(
            store, entryQuery, definition,
            [
                [
                    ("flightTime", MeasuredValue.Of(300m)),
                    ("landingDistance", MeasuredValue.Of(7m)),
                    ("damagedAndNotSafelyFlyable", MeasuredValue.Of(false)),
                    ("touchedByCompetitor", MeasuredValue.Of(true)),
                ],
            ]);

        var views = await ScoreSeededGroup(store, entryQuery, competitionId);

        var flight = views.Should().ContainSingle().Subject
            .Results.Should().ContainSingle().Subject
            .Flights.Should().ContainSingle().Subject;

        flight.NormalisedTerms.Select(t => t.MetricRef).Should().Equal(
            "flightTime", "landingDistance", "flightTime", null, "landingDistance", "flightTime", null);
        flight.NormalisedTerms.Select(t => t.TermIndex).Should().Equal(0, 1, 2, 3, 4, 5, 6);

        // ...and the surfaced refs are exactly the shared unwrap's, term for term.
        flight.NormalisedTerms.Select(t => t.MetricRef).Should()
            .Equal(definition.Phases[0].Tasks[0].ScoreNormalised.Select(ScoreTermRefs.GetTermMetricRef));
    }

    // A query naming a coordinate the drawn schedule lacks refuses: an empty list would read as
    // "no one flew". taskNotDeclared is only reachable through a fabricated PhaseDrawn.

    [Fact]
    public async Task A_phase_ordinal_outside_the_drawn_schedule_refuses_taskRoundNotFound()
    {
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var (competitionId, _, _) = SeedScoredGroup(store, entryQuery, NormalisedDefinition(), 600m, 500m);

        var result = await new ScoreTaskRoundHandler(store, entryQuery).HandleAsync(
            new ScoreTaskRound(competitionId, PhaseOrdinal: 5, RoundOrdinal, TaskRoundOrdinal, GroupRef: null),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("scoreTaskRound.taskRoundNotFound");
        result.Message.Should().Contain("5");
    }

    [Fact]
    public async Task A_round_ordinal_outside_the_drawn_schedule_refuses_taskRoundNotFound()
    {
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var (competitionId, _, _) = SeedScoredGroup(store, entryQuery, NormalisedDefinition(), 600m, 500m);

        var result = await new ScoreTaskRoundHandler(store, entryQuery).HandleAsync(
            new ScoreTaskRound(competitionId, PhaseOrdinal, RoundOrdinal: 9, TaskRoundOrdinal, GroupRef: null),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("scoreTaskRound.taskRoundNotFound");
        result.Message.Should().Contain("ordinal 9");
    }

    [Fact]
    public async Task A_task_round_ordinal_outside_the_drawn_schedule_refuses_taskRoundNotFound()
    {
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var (competitionId, _, _) = SeedScoredGroup(store, entryQuery, NormalisedDefinition(), 600m, 500m);

        var result = await new ScoreTaskRoundHandler(store, entryQuery).HandleAsync(
            new ScoreTaskRound(competitionId, PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal: 7, GroupRef: null),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("scoreTaskRound.taskRoundNotFound");
        result.Message.Should().Contain("ordinal 7");
    }

    [Fact]
    public async Task A_group_ref_that_is_not_in_the_task_round_refuses_groupNotFound()
    {
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var (competitionId, _, _) = SeedScoredGroup(store, entryQuery, NormalisedDefinition(), 600m, 500m);

        var result = await new ScoreTaskRoundHandler(store, entryQuery).HandleAsync(
            new ScoreTaskRound(competitionId, PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal, GroupId.New()),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("scoreTaskRound.groupNotFound");
    }

    [Fact]
    public async Task A_task_round_referencing_an_undeclared_task_refuses_taskNotDeclared()
    {
        // Only a fabricated PhaseDrawn reaches this branch, as the draw refuses undeclared codes.
        // Pinned so the guard cannot become a silent success that reads as "no one flew".
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var competitionId = SeedUndeclaredTaskRound(store);

        var result = await new ScoreTaskRoundHandler(store, entryQuery).HandleAsync(
            new ScoreTaskRound(competitionId, PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal, GroupRef: null),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("scoreTaskRound.taskNotDeclared");
        result.Message.Should().Contain("'D'");
    }

    /// <summary>Folds a CompetitionCreated and a hand-built PhaseDrawn whose task-round
    /// references task "D", which the adopted definition does not declare.</summary>
    private static CompetitionId SeedUndeclaredTaskRound(FakeEventStore store)
    {
        var definition = NormalisedDefinition();
        var adoptedRules = new AdoptedRules
        {
            Definition = definition,
            SourceClassId = "content-hash-synthetic",
            SourceVersion = definition.Version,
            AdoptedAt = Now,
        };

        var competitionId = CompetitionId.New();
        var created = new CompetitionCreated(
            competitionId, "Undeclared Task Ref Comp", "Nowhere",
            new DateOnly(2026, 8, 27), new DateOnly(2026, 8, 28),
            "1.0.0", adoptedRules, Now);

        var fabricated = new PhaseDrawn(
            PhaseOrdinal: 0,
            PhaseType.Preliminary,
            new Draw { CreatedAt = Now, Status = "accepted" },
            [new Round
            {
                Ordinal = RoundOrdinal,
                TaskRounds = [new TaskRound
                {
                    Ordinal = TaskRoundOrdinal,
                    State = TaskRoundState.Drawn,
                    TaskRef = "D",
                    Groups = [new Group { Id = GroupId.New(), Ordinal = 1, CompetitorRefs = [] }],
                }],
            }],
            At: Now);

        store.AppendAsync(
            competitionId.Value, ExpectedVersion.NoStream, TestActor.Value,
            [created, fabricated], TestContext.Current.CancellationToken)
            .GetAwaiter().GetResult().IsSuccess.Should().BeTrue();

        return competitionId;
    }

    private static ClassDefinition LastFlightDefinition(ImmutableArray<Parameter> parameters = default, NumberOrParam? cap = null) =>
        ClassDefinitionFixtures.WithSingleTask(
            ClassDefinitionFixtures.Minimal() with { Parameters = parameters.IsDefault ? [] : parameters },
            new TaskDefinition
            {
                Code = "A",
                Name = "Task A",
                Metrics = [new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" }],
                Flights = new LastFlight(),
                Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
                Score = [new RateTerm { MetricRef = "flightTime", Rate = 1, Cap = cap }],
            });

    [Fact]
    public async Task A_selected_flight_reports_its_own_sequence_not_its_place_in_the_selection()
    {
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var definition = LastFlightDefinition();
        var (competition, competitionId, group, competitors) = SeedDrawnGroup(store, definition, 1);
        OpenMultiFlightEntry(
            store, entryQuery, definition, competition, competitionId, group, competitors[0],
            [[("flightTime", MeasuredValue.Of(120m))], [("flightTime", MeasuredValue.Of(200m))]]);

        var views = await ScoreSeededGroup(store, entryQuery, competitionId);

        var row = views.Should().ContainSingle().Subject.Results.Should().ContainSingle().Subject;
        row.RawScore.Should().Be(200m);
        row.Flights.Should().ContainSingle().Which.Sequence.Should().Be(2);
    }

    [Fact]
    public async Task A_parameter_nobody_bound_fails_the_score_with_parameterUnbound()
    {
        var store = new FakeEventStore();
        var entryQuery = new FakeEntryQuery();
        var definition = LastFlightDefinition([new Parameter { Name = "cap", Unit = "s" }], NumberOrParam.Param("cap"));
        var (competitionId, _, _) = SeedGroupWithCaptures(store, entryQuery, definition, [[("flightTime", MeasuredValue.Of(100m))]]);

        var result = await new ScoreTaskRoundHandler(store, entryQuery).HandleAsync(
            new ScoreTaskRound(competitionId, PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal, null), TestContext.Current.CancellationToken);

        (result.IsFailure, result.Code).Should().Be((true, "scoreTaskRound.parameterUnbound"));
    }
}
