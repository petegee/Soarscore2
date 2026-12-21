// The penalty list read against fakes: every competition and entry penalty once, nothing from
// another competition, ordered by append time, stream id and version.

using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Application.Auth;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Queries.People;
using Soarscore.Application.Tests.Common;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;
using CompetitionPenaltyRecorded = Soarscore.Domain.Competitions.PenaltyRecorded;
using EntryDoubles = Soarscore.Application.Tests.Common.Entries;
using EntryPenaltyRecorded = Soarscore.Domain.Entries.PenaltyRecorded;
using PeopleDoubles = Soarscore.Application.Tests.Common.People;

namespace Soarscore.Application.Tests.Queries.Competitions;

public class GetCompetitionPenaltiesHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 11, 9, 0, 0, TimeSpan.Zero);

    private const string DeclaredInfraction = "safetyAreaObjectContact";

    // Three registered pilots, numbered 1 to 3. Pilot n's competitor id is CompetitorIds[n - 1].
    private static readonly CompetitorId[] CompetitorIds = [CompetitorId.New(), CompetitorId.New(), CompetitorId.New()];

    [Fact]
    public async Task An_unknown_competition_fails_with_competition_notFound()
    {
        var handler = new GetCompetitionPenaltiesHandler(
            new EntryDoubles.FakeEventStore(), new EntryDoubles.FakeEntryQuery(), new PeopleDoubles.FakePeopleQuery());

        var result = await handler.HandleAsync(new GetCompetitionPenalties(CompetitionId.New()), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.notFound");
    }

    [Fact]
    public async Task A_declared_penalty_carries_its_competitor_infraction_and_recorder_with_a_null_task_round()
    {
        var world = await WorldAsync(competitionPenalties: [DeclaredPenalty(1, by: "the contest director")]);

        var listed = await ListAsync(world);

        listed.Should().ContainSingle().Which.Should().Be(
            new CompetitionPenaltyView(
                CompetitorFor(1), "Pilot 1 (#1)", PenaltyScope.Competition, null, DeclaredInfraction, null, null, null, "the contest director", null));
        listed.Single().TaskRound.Should().BeNull();
    }

    [Fact]
    public async Task A_discretionary_points_deduction_carries_its_effect_amount_reason_and_recorder()
    {
        var world = await WorldAsync(competitionPenalties: [DiscretionaryDeduction(2, by: "the contest director")]);

        var listed = await ListAsync(world);

        listed.Should().ContainSingle().Which.Should().Be(new CompetitionPenaltyView(
            CompetitorFor(2), "Pilot 2 (#2)", PenaltyScope.Competition, null, null, PenaltyEffect.DeductPoints, 250m,
            "unsporting conduct at the launch point", "the contest director", null));
    }

    [Fact]
    public async Task A_flight_penalty_on_an_entry_names_the_entries_competitor_and_its_flight()
    {
        var world = await WorldAsync(entryPenalties: [(2, [FlightPenalty(2)], new TaskRoundCoordinate(1, 3, 2))]);

        var listed = await ListAsync(world);

        listed.Should().ContainSingle().Which.Should().Be(
            new CompetitionPenaltyView(
                CompetitorFor(2), "Pilot 2 (#2)", PenaltyScope.Flight, 2, DeclaredInfraction, null, null, null, null, new TaskRoundCoordinate(1, 3, 2)));
    }

    [Fact]
    public async Task Penalties_of_another_competition_are_not_listed()
    {
        var world = await WorldAsync(
            competitionPenalties: [DeclaredPenalty(1, by: null)],
            otherCompetitionPenalties: [DeclaredPenalty(3, by: null)]);

        var listed = await ListAsync(world);

        listed.Should().ContainSingle().Which.Competitor.Should().Be("Pilot 1 (#1)");
    }

    [Fact]
    public async Task Two_pilots_with_the_same_name_are_told_apart_by_competitor_ref()
    {
        var world = await WorldAsync(
            competitionPenalties: [DeclaredPenalty(3, by: null)],
            entryPenalties: [(1, [FlightPenalty(1)], new TaskRoundCoordinate(0, 1, 1))],
            sameName: true);

        var listed = await ListAsync(world);

        listed.Select(r => r.Competitor).Should().BeEquivalentTo("Sam Smith (#1)", "Sam Smith (#3)");
        listed.Select(r => r.CompetitorRef).ToHashSet().Should().BeEquivalentTo(new HashSet<CompetitorId> { CompetitorFor(1), CompetitorFor(3) });
    }

    // Penalties appended in one batch share a store time, so the stream id and then the version order them.
    [Fact]
    public async Task Penalties_recorded_at_the_same_instant_list_by_stream_id_then_version()
    {
        var world = await WorldAsync(
            competitionPenalties: [DeclaredPenalty(1, by: null), DeclaredPenalty(2, by: null)],
            entryPenalties:
            [
                (3, [FlightPenalty(1), FlightPenalty(2)], new TaskRoundCoordinate(0, 1, 1)),
                (3, [FlightPenalty(3), FlightPenalty(4)], new TaskRoundCoordinate(0, 2, 1)),
            ]);
        (Guid StreamId, (string Competitor, int? Flight)[] Rows)[] streams =
        [
            (world.Id.Value, [("Pilot 1 (#1)", null), ("Pilot 2 (#2)", null)]),
            (world.EntryStreams[0].Id.Value, [("Pilot 3 (#3)", 1), ("Pilot 3 (#3)", 2)]),
            (world.EntryStreams[1].Id.Value, [("Pilot 3 (#3)", 3), ("Pilot 3 (#3)", 4)]),
        ];

        var result = await new GetCompetitionPenaltiesHandler(new SameInstantEventStore(world.Store), world.Entries, world.People)
            .HandleAsync(new GetCompetitionPenalties(world.Id), TestContext.Current.CancellationToken);

        result.Value.Select(r => (r.Competitor, r.FlightSequence))
            .Should().Equal(streams.OrderBy(s => s.StreamId).SelectMany(s => s.Rows));
    }

    // Reads every event as appended at one instant, as a store batch does.
    private sealed class SameInstantEventStore(IEventStore inner) : IEventStore
    {
        public Task<Result<long>> AppendAsync(
            Guid streamId, ExpectedVersion expected, Actor actor, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken = default) =>
            inner.AppendAsync(streamId, expected, actor, events, cancellationToken);

        public async Task<Result<IReadOnlyList<RecordedEvent>>> ReadStreamAsync(
            Guid streamId, long fromVersion, CancellationToken cancellationToken = default)
        {
            var read = await inner.ReadStreamAsync(streamId, fromVersion, cancellationToken);
            return read.IsFailure
                ? read
                : Result<IReadOnlyList<RecordedEvent>>.Success([.. read.Value.Select(e => e with { RecordedAt = DateTimeOffset.UnixEpoch })]);
        }

        public Task<Result<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>> ReadStreamsAsync(
            IReadOnlyCollection<Guid> streamIds, CancellationToken cancellationToken = default) =>
            inner.ReadStreamsAsync(streamIds, cancellationToken);

        public Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
            long fromPosition, int batchSize, CancellationToken cancellationToken = default) =>
            inner.ReadAllAsync(fromPosition, batchSize, cancellationToken);
    }

    // Property over generated penalties: the listing, order and row fields. Pilots are drawn from
    // all three, so single-pilot and empty streams occur.
    [Fact]
    public void Property_every_penalty_is_listed_once_in_append_time_order_with_only_its_own_fields()
    {
        var gen =
            from competitionPenalties in CompetitionPenaltyShape.Array[0, 4]
            from entryPenalties in EntryPenaltyShape.Array[0, 3].Array[0, 3]
            from entryCoordinates in DistinctEntryCoordinates
            from otherPenalties in CompetitionPenaltyShape.Array[0, 2]
            select (competitionPenalties, entryPenalties, entryCoordinates, otherPenalties);

        gen.Sample(generated =>
        {
            var world = WorldAsync(
                competitionPenalties: [.. generated.competitionPenalties.Select(s => Build(s.Kind, s.Pilot, s.Recorder, s.Flight))],
                entryPenalties: [.. generated.entryPenalties.Select((flights, i) =>
                    (Pilot: i + 1, Penalties: flights.Select(f => FlightOrEntry(f.Kind, f.Flight, f.Recorder)).ToArray(),
                        At: generated.entryCoordinates[i]))],
                otherCompetitionPenalties: [.. generated.otherPenalties.Select(s => Build(s.Kind, s.Pilot, s.Recorder, s.Flight))]).Result;

            var result = new GetCompetitionPenaltiesHandler(world.Store, world.Entries, world.People)
                .HandleAsync(new GetCompetitionPenalties(world.Id), TestContext.Current.CancellationToken).Result;
            if (result.IsFailure)
            {
                return false;
            }

            // The fake stamps stream index i as epoch + i seconds, counted after the opening events.
            var expected = new List<(DateTimeOffset At, Guid StreamId, long Version, CompetitionPenaltyView View)>();
            AddExpected(expected, world.Id.Value, openingEvents: 1 + CompetitorIds.Length,
                world.CompetitionPenalties, world.Labels, entryCompetitor: null, entryTaskRound: null);
            foreach (var stream in world.EntryStreams)
            {
                AddExpected(expected, stream.Id.Value, openingEvents: 1, stream.Penalties, world.Labels, stream.Competitor, stream.At);
            }

            var expectedViews = expected
                .OrderBy(e => e.At).ThenBy(e => e.StreamId).ThenBy(e => e.Version)
                .Select(e => e.View)
                .ToList();

            return result.Value.SequenceEqual(expectedViews) && result.Value.All(FieldsMatchTheirPenalty) && result.Value.All(r => TaskRoundsAreNeverMixedUp(r, world));
        });
    }

    // Entry rows carry their entry's own coordinate; competition rows carry only the one their
    // penalty names, which is never a coordinate an entry has.
    private static bool TaskRoundsAreNeverMixedUp(CompetitionPenaltyView row, World world) =>
        world.EntryStreams.Any(s => s.At == row.TaskRound && s.Competitor == row.CompetitorRef)
        || row.TaskRound is null
        || row.TaskRound == CompetitionTaskRound;

    // A row has only its penalty's fields: amount only on a points deduction, flight number only on
    // Flight scope, always a competitor.
    private static bool FieldsMatchTheirPenalty(CompetitionPenaltyView row)
    {
        if (row.InfractionType is not null && (row.Effect is not null || row.Amount is not null || row.Reason is not null))
        {
            return false;
        }

        if (row.Amount is not null && row.Effect is not PenaltyEffect.DeductPoints)
        {
            return false;
        }

        if (row.Effect is not null && row.Reason is null)
        {
            return false;
        }

        return row.Scope switch
        {
            PenaltyScope.Flight => row.FlightSequence is not null,
            PenaltyScope.Entry => row.FlightSequence is null,
            _ => row.FlightSequence is null || row.InfractionType is not null,
        };
    }

    private static Penalty DeclaredPenalty(int pilot, string? by) => new()
    {
        InfractionType = DeclaredInfraction,
        Scope = PenaltyScope.Competition,
        CompetitorRef = CompetitorFor(pilot),
        By = by,
    };

    private static Penalty DiscretionaryDeduction(int pilot, string? by) => new()
    {
        Scope = PenaltyScope.Competition,
        CompetitorRef = CompetitorFor(pilot),
        Discretionary = new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 250m),
        Reason = "unsporting conduct at the launch point",
        By = by,
    };

    private static Penalty FlightPenalty(int flight) => new()
    {
        InfractionType = DeclaredInfraction,
        Scope = PenaltyScope.Flight,
        FlightSequence = flight,
    };

    private static CompetitorId CompetitorFor(int pilot) => CompetitorIds[pilot - 1];

    private static readonly Gen<(int Pilot, int Kind, string? Recorder, int? Flight)> CompetitionPenaltyShape =
        from pilot in Gen.Int[1, 3]
        from kind in Gen.Int[0, 3]
        from recorded in Gen.Bool
        from flight in Gen.Int[0, 3]
        select (pilot, kind, Recorder: recorded ? "the contest director" : null, Flight: flight == 0 ? (int?)null : flight);

    // Entries sit in phase 0-1, rounds 1-3 and task-rounds 1-2.
    private static readonly TaskRoundCoordinate[] AllEntryCoordinates =
    [
        .. from phase in Enumerable.Range(0, 2)
           from round in Enumerable.Range(1, 3)
           from taskRound in Enumerable.Range(1, 2)
           select new TaskRoundCoordinate(phase, round, taskRound),
    ];

    // Three distinct coordinates, so no two entries share a task-round.
    private static readonly Gen<TaskRoundCoordinate[]> DistinctEntryCoordinates =
        Gen.Shuffle(AllEntryCoordinates, 3);

    // Round 5 is outside every entry's rounds, so a mix-up cannot go unseen.
    private static readonly TaskRoundCoordinate CompetitionTaskRound = new(1, 5, 3);

    private static readonly Gen<(int Kind, int Flight, string? Recorder)> EntryPenaltyShape =
        from kind in Gen.Int[0, 1]
        from flight in Gen.Int[1, 3]
        from recorded in Gen.Bool
        select (kind, flight, Recorder: recorded ? "the contest director" : null);

    // Kinds 0-2 are discretionary (points, disqualification, round zero); 3 is declared,
    // naming a task-round and sometimes a flight.
    private static Penalty Build(int kind, int pilot, string? by, int? flight) => kind switch
    {
        0 => new Penalty
        {
            Scope = PenaltyScope.Competition,
            CompetitorRef = CompetitorFor(pilot),
            Discretionary = new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 250m),
            Reason = "unsporting conduct at the launch point",
            By = by,
        },
        1 => new Penalty
        {
            Scope = PenaltyScope.Competition,
            CompetitorRef = CompetitorFor(pilot),
            Discretionary = new PenaltyEffectSpec(PenaltyEffect.Disqualify),
            Reason = "prohibited telemetry in the flight box",
            By = by,
        },
        2 => new Penalty
        {
            Scope = PenaltyScope.TaskRound,
            CompetitorRef = CompetitorFor(pilot),
            TaskRound = CompetitionTaskRound,
            Discretionary = new PenaltyEffectSpec(PenaltyEffect.ZeroRound),
            Reason = "flew outside the working time",
            By = by,
        },
        _ => new Penalty
        {
            InfractionType = DeclaredInfraction,
            Scope = PenaltyScope.Competition,
            CompetitorRef = CompetitorFor(pilot),
            TaskRound = CompetitionTaskRound,
            FlightSequence = flight,
            By = by,
        },
    };

    private static Penalty FlightOrEntry(int kind, int flight, string? by) => kind == 0
        ? new Penalty { InfractionType = DeclaredInfraction, Scope = PenaltyScope.Flight, FlightSequence = flight, By = by }
        : new Penalty { InfractionType = DeclaredInfraction, Scope = PenaltyScope.Entry, By = by };

    private static void AddExpected(
        List<(DateTimeOffset At, Guid StreamId, long Version, CompetitionPenaltyView View)> expected,
        Guid streamId,
        int openingEvents,
        Penalty[] penalties,
        IReadOnlyDictionary<CompetitorId, string> labels,
        CompetitorId? entryCompetitor,
        TaskRoundCoordinate? entryTaskRound)
    {
        foreach (var i in Enumerable.Range(0, penalties.Length))
        {
            var penalty = penalties[i];
            var index = openingEvents + i;
            var competitor = penalty.CompetitorRef ?? entryCompetitor;
            expected.Add((
                FakeRecordedAt.Of(index),
                streamId,
                index + 1,
                new CompetitionPenaltyView(
                    competitor!.Value,
                    labels[competitor.Value],
                    penalty.Scope,
                    penalty.FlightSequence,
                    penalty.InfractionType,
                    penalty.Discretionary?.Effect,
                    penalty.Discretionary?.Points,
                    penalty.Reason,
                    penalty.By,
                    entryTaskRound ?? penalty.TaskRound)));
        }
    }

    private static async Task<ImmutableArray<CompetitionPenaltyView>> ListAsync(World world)
    {
        var result = await new GetCompetitionPenaltiesHandler(world.Store, world.Entries, world.People)
            .HandleAsync(new GetCompetitionPenalties(world.Id), TestContext.Current.CancellationToken);
        result.IsSuccess.Should().BeTrue();
        return [.. result.Value];
    }

    // Three registered pilots with penalties on the competition stream and one stream per entry.
    // Another competition's penalties sit on its own stream, which must not be read.
    private static async Task<World> WorldAsync(
        Penalty[]? competitionPenalties = null,
        (int Pilot, Penalty[] Penalties, TaskRoundCoordinate At)[]? entryPenalties = null,
        Penalty[]? otherCompetitionPenalties = null,
        bool sameName = false)
    {
        var id = CompetitionId.New();
        var store = new EntryDoubles.FakeEventStore();
        var people = new PeopleDoubles.FakePeopleQuery();
        var labels = new Dictionary<CompetitorId, string>();

        var opening = new List<CompetitionEvent> { Created(id) };
        foreach (var i in Enumerable.Range(0, CompetitorIds.Length))
        {
            var personRef = PersonId.New();
            opening.Add(new CompetitorRegistered(
                new Competitor { Id = CompetitorIds[i], PersonRef = personRef, CompetitorNumber = i + 1, RegisteredAt = Now }, Now));
            var name = sameName ? "Sam Smith" : $"Pilot {i + 1}";
            people.Seed(new PersonSummary(personRef, name, $"pilot{i + 1}@test", null, null, null, []));
            labels[CompetitorIds[i]] = $"{name} (#{i + 1})";
        }

        var competitionStream = new List<CompetitionEvent>(opening);
        competitionStream.AddRange((competitionPenalties ?? []).Select<Penalty, CompetitionEvent>(p => new CompetitionPenaltyRecorded(p)));
        await store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, competitionStream, TestContext.Current.CancellationToken);

        var entries = new EntryDoubles.FakeEntryQuery();
        var streams = new List<EntryStream>();
        foreach (var (pilot, penalties, at) in entryPenalties ?? [])
        {
            var entryId = new EntryId(Guid.CreateVersion7());
            var competitor = CompetitorFor(pilot);
            entries.Seed(new EntrySummary(entryId, id, at.PhaseOrdinal, at.RoundOrdinal, at.TaskRoundOrdinal, GroupId.New(), competitor, ReflightRole.Original));
            var events = new List<EntryEvent>
            {
                new EntryOpened(entryId, id, at.PhaseOrdinal, at.RoundOrdinal, at.TaskRoundOrdinal, GroupId.New(), competitor, ReflightRole.Original, Now),
            };
            events.AddRange(penalties.Select<Penalty, EntryEvent>(p => new EntryPenaltyRecorded(p)));
            await store.AppendAsync(entryId.Value, ExpectedVersion.NoStream, TestActor.Value, events, TestContext.Current.CancellationToken);
            streams.Add(new EntryStream(entryId, competitor, penalties, at));
        }

        var otherId = CompetitionId.New();
        var otherStream = new List<CompetitionEvent> { Created(otherId) };
        otherStream.AddRange((otherCompetitionPenalties ?? []).Select<Penalty, CompetitionEvent>(p => new CompetitionPenaltyRecorded(p)));
        await store.AppendAsync(otherId.Value, ExpectedVersion.NoStream, TestActor.Value, otherStream, TestContext.Current.CancellationToken);

        return new World(id, store, entries, people, labels, competitionPenalties ?? [], streams);
    }

    private static CompetitionCreated Created(CompetitionId id) => new(
        id, "Nationals", "Taupo", new DateOnly(2026, 11, 11), new DateOnly(2026, 11, 12), "1", BuildAdoptedRules(), Now);

    private static AdoptedRules BuildAdoptedRules() =>
        new()
        {
            Definition = Common.CompetitionClasses.ClassDefinitionFixtures.Minimal(),
            SourceClassId = "test-hash",
            SourceVersion = "v1",
            AdoptedAt = Now,
        };

    private sealed record EntryStream(EntryId Id, CompetitorId Competitor, Penalty[] Penalties, TaskRoundCoordinate At);

    private sealed record World(
        CompetitionId Id,
        EntryDoubles.FakeEventStore Store,
        EntryDoubles.FakeEntryQuery Entries,
        PeopleDoubles.FakePeopleQuery People,
        IReadOnlyDictionary<CompetitorId, string> Labels,
        Penalty[] CompetitionPenalties,
        IReadOnlyList<EntryStream> EntryStreams);
}
