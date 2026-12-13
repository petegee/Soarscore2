// The Entry write path and entry_index against a real store, on both backends.
// With no GetEntry query, a folded Entry is read from its raw stream.

using AwesomeAssertions;
using Soarscore.Application;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public abstract class EntryCaptureEventStoreTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    // F5J: Fixed timing, literal MinPerGroup 6 and one fixed task per phase, the
    // shape DrawPhase requires.
    private static readonly ClassDefinition F5JDefinition = Corpus.All.Single(c => c.FileName == "30-f5j").Definition;

    // NZ Class M ALES 200: UntilAllFlightsComplete timing, and groupSize is a bound
    // parameter with no default.
    private static readonly ClassDefinition NzMAles200Definition = Corpus.All.Single(c => c.FileName == "80-nz-m-ales200").Definition;

    private static async Task<CompetitionId> CreateCompetitionAsync(IStoreFixture fixture, ClassDefinition definition, string name)
    {
        var publishHandler = new PublishClassDefinitionHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var published = await publishHandler.HandleAsync(new PublishClassDefinition(definition), TestContext.Current.CancellationToken);
        published.IsSuccess.Should().BeTrue();

        var createHandler = new CreateCompetitionHandler(fixture.EventStore, TimeProvider.System, new SystemCurrentUser());
        var created = await createHandler.HandleAsync(
            new CreateCompetition(name, "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), published.Value),
            TestContext.Current.CancellationToken);
        created.IsSuccess.Should().BeTrue();

        return created.Value;
    }

    private static async Task<PersonId> RegisterPersonAsync(IStoreFixture fixture, string email)
    {
        var registerHandler = new RegisterPersonHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var registered = await registerHandler.HandleAsync(
            new RegisterPerson("Test Pilot", new ContactDetails { Email = email }, Club: null),
            TestContext.Current.CancellationToken);
        registered.IsSuccess.Should().BeTrue();

        return registered.Value;
    }

    private static async Task<CompetitorId> RegisterCompetitorAsync(IStoreFixture fixture, CompetitionId competitionId, string email)
    {
        var personId = await RegisterPersonAsync(fixture, email);
        var registerHandler = new RegisterCompetitorHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var registered = await registerHandler.HandleAsync(
            new RegisterCompetitor(competitionId, personId), TestContext.Current.CancellationToken);
        registered.IsSuccess.Should().BeTrue();

        return registered.Value;
    }

    /// <summary>An entry cannot open against an unaccepted draw, so accept right after drawing.</summary>
    private static async Task AcceptDrawAsync(IStoreFixture fixture, CompetitionId competitionId)
    {
        var accepted = await new AcceptDrawHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser)
            .HandleAsync(new AcceptDraw(competitionId), TestContext.Current.CancellationToken);
        accepted.IsSuccess.Should().BeTrue($"{accepted.Code}: {accepted.Message}");
    }

    /// <summary>
    /// Reads the raw Entry stream and folds it with <see cref="Entry.Apply(Entry?, EntryEvent)"/>,
    /// as Application's internal EntryLoader does, which is not visible here.
    /// </summary>
    private static async Task<Entry> LoadEntryAsync(IStoreFixture fixture, EntryId id)
    {
        var read = await fixture.EventStore.ReadStreamAsync(id.Value, 0, TestContext.Current.CancellationToken);
        read.IsSuccess.Should().BeTrue();
        return read.Value.Select(r => r.Event).Aggregate((Entry?)null, (current, e) => Entry.Apply(current, (EntryEvent)e))!;
    }

    // ---- 1. An Entry stream round-trips through PostgreSQL ------------------

    [Fact]
    public async Task EntryStream_open_three_flights_measurements_on_each_round_trips_and_folds_back_identical()
    {
        var entryId = EntryId.New();
        var competitionRef = CompetitionId.New();
        var groupRef = GroupId.New();
        var competitorRef = CompetitorId.New();
        var openedAt = new DateTimeOffset(2026, 1, 10, 9, 0, 0, TimeSpan.Zero);

        var opened = new EntryOpened(
            entryId,
            competitionRef,
            1,
            1,
            1,
            groupRef,
            competitorRef,
            ReflightRole.Original,
            openedAt);

        var openAppend = await fixture.EventStore.AppendAsync(
            entryId.Value, ExpectedVersion.NoStream, TestActor.Value, [opened], TestContext.Current.CancellationToken);
        openAppend.IsSuccess.Should().BeTrue();

        var flight1 = new FlightOpened(1, openedAt.AddMinutes(1));
        var measurement1 = new MeasurementCaptured(
            1, new Measurement { Metric = "flightTime", Value = MeasuredValue.Of(180m), CapturedAt = openedAt.AddMinutes(2) });
        var flight2 = new FlightOpened(2, openedAt.AddMinutes(3));
        var measurement2 = new MeasurementCaptured(
            2, new Measurement { Metric = "flightTime", Value = MeasuredValue.Of(210m), CapturedAt = openedAt.AddMinutes(5) });
        var flight3 = new FlightOpened(3, openedAt.AddMinutes(6));
        var measurement3 = new MeasurementCaptured(
            3, new Measurement { Metric = "flightTime", Value = MeasuredValue.Of(240m), CapturedAt = openedAt.AddMinutes(8) });

        var restAppend = await fixture.EventStore.AppendAsync(
            entryId.Value,
            ExpectedVersion.Exact(1), TestActor.Value,
            [flight1, measurement1, flight2, measurement2, flight3, measurement3],
            TestContext.Current.CancellationToken);
        restAppend.IsSuccess.Should().BeTrue();

        var read = await fixture.EventStore.ReadStreamAsync(entryId.Value, 0, TestContext.Current.CancellationToken);
        read.IsSuccess.Should().BeTrue();
        read.Value.Select(r => r.Event).Should().Equal(opened, flight1, measurement1, flight2, measurement2, flight3, measurement3);

        var entry = await LoadEntryAsync(fixture, entryId);
        entry.Id.Should().Be(entryId);
        entry.CompetitionRef.Should().Be(competitionRef);
        entry.GroupRef.Should().Be(groupRef);
        entry.CompetitorRef.Should().Be(competitorRef);
        entry.Role.Should().Be(ReflightRole.Original);
        entry.Annulment.Should().BeNull();

        entry.Flights.Should().HaveCount(3);
        entry.Flights.Select(f => f.Sequence).Should().Equal(1, 2, 3);

        foreach (var flight in entry.Flights)
        {
            flight.Measurements.Should().ContainSingle(m => m.Metric == "flightTime");
        }

        entry.Flights[0].Measurements[0].Value.Should().Be(MeasuredValue.Of(180m));
        entry.Flights[1].Measurements[0].Value.Should().Be(MeasuredValue.Of(210m));
        entry.Flights[2].Measurements[0].Value.Should().Be(MeasuredValue.Of(240m));
    }

    // ---- 2. entry_index queryable by every filter IEntryQuery exposes -------

    [Fact]
    public async Task EntryIndex_is_populated_inline_and_queryable_by_every_filter_combination()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F5JDefinition, "Entry Index Filters");

        foreach (var i in Enumerable.Range(0, 12))
        {
            await RegisterCompetitorAsync(fixture, competitionId, $"pilot-index-{i}@example.com");
        }

        var drawHandler = new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var drawn = await drawHandler.HandleAsync(new DrawPhase(competitionId, 2), TestContext.Current.CancellationToken);
        drawn.IsSuccess.Should().BeTrue();
        await AcceptDrawAsync(fixture, competitionId);

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();

        var rounds = fetched.Value.Competition.Phases.Single().Rounds;
        var round1 = rounds.Single(r => r.Ordinal == 1);
        var round2 = rounds.Single(r => r.Ordinal == 2);
        var round1Group1 = round1.TaskRounds.Single().Groups.Single(g => g.Ordinal == 1);
        var round1Group2 = round1.TaskRounds.Single().Groups.Single(g => g.Ordinal == 2);
        var round2Group1 = round2.TaskRounds.Single().Groups.Single(g => g.Ordinal == 1);

        var openEntryHandler = new OpenEntryHandler(fixture.EventStore, fixture.EntryQuery, TimeProvider.System, TestActor.CurrentUser);

        // Rounds are drawn independently, so pick a round 2 competitor other than
        // entryA's and entryB's; otherwise filtering by competitor alone is ambiguous.
        var entryACompetitor = round1Group1.CompetitorRefs[0];
        var entryBCompetitor = round1Group2.CompetitorRefs[0];
        var entryCCompetitor = round2Group1.CompetitorRefs.First(c => c != entryACompetitor && c != entryBCompetitor);

        // A phase ordinal is Phases.Length at draw time, so the first phase is 0, unlike
        // the 1-based Round, TaskRound and Group ordinals.
        var entryA = await openEntryHandler.HandleAsync(
            new OpenEntry(competitionId, 0, 1, 1, round1Group1.Id, entryACompetitor), TestContext.Current.CancellationToken);
        entryA.IsSuccess.Should().BeTrue($"{entryA.Code}: {entryA.Message}");

        var entryB = await openEntryHandler.HandleAsync(
            new OpenEntry(competitionId, 0, 1, 1, round1Group2.Id, entryBCompetitor), TestContext.Current.CancellationToken);
        entryB.IsSuccess.Should().BeTrue();

        var entryC = await openEntryHandler.HandleAsync(
            new OpenEntry(competitionId, 0, 2, 1, round2Group1.Id, entryCCompetitor), TestContext.Current.CancellationToken);
        entryC.IsSuccess.Should().BeTrue();

        // CompetitionId only — every entry opened under this competition.
        var all = await fixture.EntryQuery.FindAsync(competitionId, null, null, null, null, null, cancellationToken: TestContext.Current.CancellationToken);
        all.Select(e => e.Id).Should().BeEquivalentTo([entryA.Value, entryB.Value, entryC.Value]);

        // + phaseOrdinal — every entry is in phase 0, so still all three.
        var byPhase = await fixture.EntryQuery.FindAsync(competitionId, 0, null, null, null, null, cancellationToken: TestContext.Current.CancellationToken);
        byPhase.Select(e => e.Id).Should().BeEquivalentTo([entryA.Value, entryB.Value, entryC.Value]);

        // + roundOrdinal — narrows to round 1's two entries.
        var byRound = await fixture.EntryQuery.FindAsync(competitionId, 0, 1, null, null, null, cancellationToken: TestContext.Current.CancellationToken);
        byRound.Select(e => e.Id).Should().BeEquivalentTo([entryA.Value, entryB.Value]);

        // + taskRoundOrdinal on top of phase/round — same two, proves the filter is honoured.
        var byTaskRound = await fixture.EntryQuery.FindAsync(competitionId, 0, 1, 1, null, null, cancellationToken: TestContext.Current.CancellationToken);
        byTaskRound.Select(e => e.Id).Should().BeEquivalentTo([entryA.Value, entryB.Value]);

        // roundOrdinal alone (no phase) — round 2's single entry.
        var byRoundOnly = await fixture.EntryQuery.FindAsync(competitionId, null, 2, null, null, null, cancellationToken: TestContext.Current.CancellationToken);
        byRoundOnly.Select(e => e.Id).Should().BeEquivalentTo([entryC.Value]);

        // + groupRef, fully coordinate-qualified — exactly entry A.
        var byGroup = await fixture.EntryQuery.FindAsync(
            competitionId, 0, 1, 1, round1Group1.Id, null, cancellationToken: TestContext.Current.CancellationToken);
        byGroup.Select(e => e.Id).Should().BeEquivalentTo([entryA.Value]);

        // groupRef alone (no phase/round/taskRound) — still exactly entry B.
        var byGroupOnly = await fixture.EntryQuery.FindAsync(
            competitionId, null, null, null, round1Group2.Id, null, cancellationToken: TestContext.Current.CancellationToken);
        byGroupOnly.Select(e => e.Id).Should().BeEquivalentTo([entryB.Value]);

        // + competitorRef alone — exactly the entry opened for that competitor.
        var byCompetitor = await fixture.EntryQuery.FindAsync(
            competitionId, null, null, null, null, entryCCompetitor, cancellationToken: TestContext.Current.CancellationToken);
        byCompetitor.Select(e => e.Id).Should().BeEquivalentTo([entryC.Value]);

        // Every filter set at once — the shape OpenEntryHandler's own
        // openEntry.alreadyOpen check uses.
        var fullyQualified = await fixture.EntryQuery.FindAsync(
            competitionId, 0, 1, 1, round1Group1.Id, entryACompetitor, cancellationToken: TestContext.Current.CancellationToken);
        fullyQualified.Select(e => e.Id).Should().BeEquivalentTo([entryA.Value]);

        // Exclude all three opened competitors, since the two rounds' independent draws
        // may reuse one.
        var openedCompetitors = new HashSet<CompetitorId> { entryACompetitor, entryBCompetitor, entryCCompetitor };
        var neverOpenedCompetitor = round1Group1.CompetitorRefs
            .Concat(round1Group2.CompetitorRefs)
            .First(c => !openedCompetitors.Contains(c));
        var none = await fixture.EntryQuery.FindAsync(
            competitionId, null, null, null, null, neverOpenedCompetitor, cancellationToken: TestContext.Current.CancellationToken);
        none.Should().BeEmpty();
    }

    // ---- 3 & 4. The payoff test, run under Fixed timing and under NZ-M -----

    /// <summary>
    /// Adopt, register, draw, open group 1's entries and capture a flightTime each.
    /// <paramref name="bindGroupSizeTo"/> is non-null only where groupSize has no default.
    /// </summary>
    private static async Task RunPayoffCaptureScenarioAsync(
        IStoreFixture fixture,
        ClassDefinition definition,
        string competitionName,
        decimal? bindGroupSizeTo)
    {
        var competitionId = await CreateCompetitionAsync(fixture, definition, competitionName);

        if (bindGroupSizeTo is { } groupSize)
        {
            var bindHandler = new BindParameterHandler(fixture.EventStore, fixture.EntryQuery, TimeProvider.System, TestActor.CurrentUser);
            var bound = await bindHandler.HandleAsync(
                new BindParameter(competitionId, "groupSize", MeasuredValue.Of(groupSize), "CD Jane"),
                TestContext.Current.CancellationToken);
            bound.IsSuccess.Should().BeTrue();
        }

        var competitorIds = new List<CompetitorId>();
        foreach (var i in Enumerable.Range(0, 6))
        {
            competitorIds.Add(await RegisterCompetitorAsync(fixture, competitionId, $"pilot-payoff-{competitionName.Replace(' ', '-')}-{i}@example.com"));
        }

        var drawHandler = new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var drawn = await drawHandler.HandleAsync(new DrawPhase(competitionId, 1), TestContext.Current.CancellationToken);
        drawn.IsSuccess.Should().BeTrue();
        await AcceptDrawAsync(fixture, competitionId);

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();

        var taskRound = fetched.Value.Competition.Phases.Single().Rounds.Single().TaskRounds.Single();
        var group1 = taskRound.Groups.Single(g => g.Ordinal == 1);
        group1.CompetitorRefs.Should().HaveCount(6);
        group1.CompetitorRefs.Should().BeEquivalentTo(competitorIds);

        var openEntryHandler = new OpenEntryHandler(fixture.EventStore, fixture.EntryQuery, TimeProvider.System, TestActor.CurrentUser);
        var openFlightHandler = new OpenFlightHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var captureHandler = new CaptureMeasurementHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);

        foreach (var competitorRef in group1.CompetitorRefs)
        {
            // A phase ordinal is Phases.Length at draw time, so the first phase is 0.
            var opened = await openEntryHandler.HandleAsync(
                new OpenEntry(competitionId, 0, 1, 1, group1.Id, competitorRef), TestContext.Current.CancellationToken);
            opened.IsSuccess.Should().BeTrue($"{opened.Code}: {opened.Message}");
            var entryId = opened.Value;

            var openedFlight = await openFlightHandler.HandleAsync(
                new OpenFlight(entryId), TestContext.Current.CancellationToken);
            openedFlight.IsSuccess.Should().BeTrue();

            // Both classes truncate flightTime to the whole second, so 412.9 proves
            // capture-time rounding is applied.
            var captured = await captureHandler.HandleAsync(
                new CaptureMeasurement(entryId, 1, "flightTime", MeasuredValue.Of(412.9m)),
                TestContext.Current.CancellationToken);
            captured.IsSuccess.Should().BeTrue();

            var entry = await LoadEntryAsync(fixture, entryId);
            entry.CompetitorRef.Should().Be(competitorRef);
            entry.Flights.Should().ContainSingle();
            entry.Flights[0].Measurements.Should().ContainSingle(m => m.Metric == "flightTime");
            entry.Flights[0].Measurements[0].Value.Should().Be(MeasuredValue.Of(412m));

            var indexed = await fixture.EntryQuery.FindAsync(
                competitionId, 0, 1, 1, group1.Id, competitorRef, cancellationToken: TestContext.Current.CancellationToken);
            indexed.Should().ContainSingle(e => e.Id == entryId);
        }
    }

    [Fact]
    public async Task Payoff_capture_end_to_end_under_Fixed_timing_F5J()
    {
        await RunPayoffCaptureScenarioAsync(
            fixture, F5JDefinition, "Payoff F5J", bindGroupSizeTo: null);
    }

    [Fact]
    public async Task Payoff_capture_end_to_end_under_NZ_Class_M_ALES_200_UntilAllFlightsComplete_and_parameter_bound()
    {
        await RunPayoffCaptureScenarioAsync(
            fixture, NzMAles200Definition, "Payoff NZ M", bindGroupSizeTo: 6m);
    }

    // ---- 5. entry_index dropped and fully replayed lands identical ---------

    [Fact]
    public async Task EntryIndex_dropped_and_fully_replayed_lands_identical()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F5JDefinition, "Entry Index Replay");

        foreach (var i in Enumerable.Range(0, 6))
        {
            await RegisterCompetitorAsync(fixture, competitionId, $"pilot-replay-index-{i}@example.com");
        }

        var drawHandler = new DrawPhaseHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var drawn = await drawHandler.HandleAsync(new DrawPhase(competitionId, 1), TestContext.Current.CancellationToken);
        drawn.IsSuccess.Should().BeTrue();
        await AcceptDrawAsync(fixture, competitionId);

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();
        var group1 = fetched.Value.Competition.Phases.Single().Rounds.Single().TaskRounds.Single().Groups.Single(g => g.Ordinal == 1);

        var openEntryHandler = new OpenEntryHandler(fixture.EventStore, fixture.EntryQuery, TimeProvider.System, TestActor.CurrentUser);
        var openedIds = new List<EntryId>();
        foreach (var competitorRef in group1.CompetitorRefs)
        {
            var opened = await openEntryHandler.HandleAsync(
                new OpenEntry(competitionId, 0, 1, 1, group1.Id, competitorRef), TestContext.Current.CancellationToken);
            opened.IsSuccess.Should().BeTrue($"{opened.Code}: {opened.Message}");
            openedIds.Add(opened.Value);
        }

        var before = await fixture.EntryQuery.FindAsync(competitionId, null, null, null, null, null, cancellationToken: TestContext.Current.CancellationToken);
        before.Select(e => e.Id).Should().BeEquivalentTo(openedIds);

        // Drop the read model's data only — the event log, and therefore a
        // fresh fold of any Entry stream, is untouched (LADR-0001 §4.10).
        await fixture.DropDocumentsAsync<EntrySummary>(TestContext.Current.CancellationToken);

        var afterDrop = await fixture.EntryQuery.FindAsync(competitionId, null, null, null, null, null, cancellationToken: TestContext.Current.CancellationToken);
        afterDrop.Should().BeEmpty();

        // Replay the whole log through the same Inline projection, on demand
        // — never the continuously-running async daemon (LADR-0001 §2).
        await fixture.RebuildProjectionAsync("EntryIndexProjection", TestContext.Current.CancellationToken);

        var afterRebuild = await fixture.EntryQuery.FindAsync(competitionId, null, null, null, null, null, cancellationToken: TestContext.Current.CancellationToken);
        afterRebuild.Should().BeEquivalentTo(before);

        // The replay only touched entry_index, never the log, so each Entry stream
        // folds to the same state.
        foreach (var entryId in openedIds)
        {
            var entry = await LoadEntryAsync(fixture, entryId);
            entry.Id.Should().Be(entryId);
            entry.CompetitionRef.Should().Be(competitionId);
        }
    }
}

[Trait("Category", "Storage")]
public sealed class PostgresEntryCaptureEventStoreTests(PostgresFixture fixture) : EntryCaptureEventStoreTests<PostgresFixture>(fixture);

public sealed class SqliteEntryCaptureEventStoreTests(SqliteFixture fixture) : EntryCaptureEventStoreTests<SqliteFixture>(fixture);
