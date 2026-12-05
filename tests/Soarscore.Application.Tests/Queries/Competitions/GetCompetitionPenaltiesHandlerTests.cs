// The penalty-list read, driven through fakes: fake event store, entry_index
// and people query, no store, no HTTP. The aliases below disambiguate the doubles
// and the two PenaltyRecorded event types (one per aggregate).
//
// The property test pins the invariants: every penalty of the
// competition stream and of every entry stream is listed exactly once, nothing
// from another competition is listed, the order is append time with ties by
// stream id then version, and each row carries only the fields its penalty has.

using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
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
    public async Task A_declared_penalty_carries_its_competitor_infraction_and_recorder_only()
    {
        var world = await WorldAsync(competitionPenalties: [DeclaredPenalty(1, by: "the contest director")]);

        var listed = await ListAsync(world);

        listed.Should().ContainSingle().Which.Should().Be(
            new CompetitionPenaltyView("Pilot 1 (#1)", PenaltyScope.Competition, null, DeclaredInfraction, null, null, null, "the contest director"));
    }

    [Fact]
    public async Task A_discretionary_points_deduction_carries_its_effect_amount_reason_and_recorder()
    {
        var world = await WorldAsync(competitionPenalties: [DiscretionaryDeduction(2, by: "the contest director")]);

        var listed = await ListAsync(world);

        listed.Should().ContainSingle().Which.Should().Be(new CompetitionPenaltyView(
            "Pilot 2 (#2)", PenaltyScope.Competition, null, null, PenaltyEffect.DeductPoints, 250m,
            "unsporting conduct at the launch point", "the contest director"));
    }

    [Fact]
    public async Task A_flight_penalty_on_an_entry_names_the_entries_competitor_and_its_flight()
    {
        var world = await WorldAsync(entryPenalties: [(2, [FlightPenalty(2)])]);

        var listed = await ListAsync(world);

        listed.Should().ContainSingle().Which.Should().Be(
            new CompetitionPenaltyView("Pilot 2 (#2)", PenaltyScope.Flight, 2, DeclaredInfraction, null, null, null, null));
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

    // The invariants, as one property over generated penalties:
    // exactly-once listing across the competition and entry streams, nothing from
    // another competition, append-time order with ties by stream id (the fake store
    // cannot produce a version tie), and the field rules per row. Pilots are drawn from all three, so single-pilot
    // and empty streams both occur.
    [Fact]
    public void Property_every_penalty_is_listed_once_in_append_time_order_with_only_its_own_fields()
    {
        var gen =
            from competitionPenalties in CompetitionPenaltyShape.Array[0, 4]
            from entryPenalties in EntryPenaltyShape.Array[0, 3].Array[0, 3]
            from otherPenalties in CompetitionPenaltyShape.Array[0, 2]
            select (competitionPenalties, entryPenalties, otherPenalties);

        gen.Sample(generated =>
        {
            var world = WorldAsync(
                competitionPenalties: [.. generated.competitionPenalties.Select(s => Build(s.Kind, s.Pilot, s.Recorder, s.Flight))],
                entryPenalties: [.. generated.entryPenalties.Select((flights, i) =>
                    (Pilot: i + 1, Penalties: flights.Select(f => FlightOrEntry(f.Kind, f.Flight, f.Recorder)).ToArray()))],
                otherCompetitionPenalties: [.. generated.otherPenalties.Select(s => Build(s.Kind, s.Pilot, s.Recorder, s.Flight))]).Result;

            var result = new GetCompetitionPenaltiesHandler(world.Store, world.Entries, world.People)
                .HandleAsync(new GetCompetitionPenalties(world.Id), TestContext.Current.CancellationToken).Result;
            if (result.IsFailure)
            {
                return false;
            }

            // The fake stamps the event at stream index i as epoch + i seconds, so the
            // timeline is each penalty's index in its own stream, after the stream's
            // opening events (CompetitionCreated and the registrations; EntryOpened).
            var expected = new List<(DateTimeOffset At, Guid StreamId, long Version, CompetitionPenaltyView View)>();
            AddExpected(expected, world.Id.Value, openingEvents: 1 + CompetitorIds.Length,
                world.CompetitionPenalties, world.Labels, entryCompetitor: null);
            foreach (var stream in world.EntryStreams)
            {
                AddExpected(expected, stream.Id.Value, openingEvents: 1, stream.Penalties, world.Labels, stream.Competitor);
            }

            var expectedViews = expected
                .OrderBy(e => e.At).ThenBy(e => e.StreamId).ThenBy(e => e.Version)
                .Select(e => e.View)
                .ToList();

            return result.Value.SequenceEqual(expectedViews) && result.Value.All(FieldsMatchTheirPenalty);
        });
    }

    // A row's fields are exactly the ones its penalty has: an infraction row shows no
    // amount, no effect and no reason; the amount appears only on a points deduction;
    // a flight number on every Flight-scoped penalty, on no Entry-scoped or
    // discretionary one; every row names its competitor.
    private static bool FieldsMatchTheirPenalty(CompetitionPenaltyView row)
    {
        if (row.Competitor is null)
        {
            return false;
        }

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
            TaskRound = new TaskRoundCoordinate(0, 1, 1),
            Discretionary = new PenaltyEffectSpec(PenaltyEffect.ZeroRound),
            Reason = "flew outside the working time",
            By = by,
        },
        _ => new Penalty
        {
            InfractionType = DeclaredInfraction,
            Scope = PenaltyScope.Competition,
            CompetitorRef = CompetitorFor(pilot),
            TaskRound = new TaskRoundCoordinate(0, 1, 1),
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
        CompetitorId? entryCompetitor)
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
                    competitor is { } c ? labels[c] : null,
                    penalty.Scope,
                    penalty.FlightSequence,
                    penalty.InfractionType,
                    penalty.Discretionary?.Effect,
                    penalty.Discretionary?.Points,
                    penalty.Reason,
                    penalty.By)));
        }
    }

    private static async Task<ImmutableArray<CompetitionPenaltyView>> ListAsync(World world)
    {
        var result = await new GetCompetitionPenaltiesHandler(world.Store, world.Entries, world.People)
            .HandleAsync(new GetCompetitionPenalties(world.Id), TestContext.Current.CancellationToken);
        result.IsSuccess.Should().BeTrue();
        return [.. result.Value];
    }

    // Writes a competition with three registered pilots, its penalties on the competition
    // stream, and one entry stream per pilot entry given. Another competition's penalties
    // sit on its own stream, which the list must not read.
    private static async Task<World> WorldAsync(
        Penalty[]? competitionPenalties = null,
        (int Pilot, Penalty[] Penalties)[]? entryPenalties = null,
        Penalty[]? otherCompetitionPenalties = null)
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
            people.Seed(new PersonSummary(personRef, $"Pilot {i + 1}", $"pilot{i + 1}@test", null, null, null, []));
            labels[CompetitorIds[i]] = $"Pilot {i + 1} (#{i + 1})";
        }

        var competitionStream = new List<CompetitionEvent>(opening);
        competitionStream.AddRange((competitionPenalties ?? []).Select<Penalty, CompetitionEvent>(p => new CompetitionPenaltyRecorded(p)));
        await store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, competitionStream, TestContext.Current.CancellationToken);

        var entries = new EntryDoubles.FakeEntryQuery();
        var streams = new List<EntryStream>();
        foreach (var (pilot, penalties) in entryPenalties ?? [])
        {
            var entryId = new EntryId(Guid.CreateVersion7());
            var competitor = CompetitorFor(pilot);
            entries.Seed(new EntrySummary(entryId, id, 0, 1, 1, GroupId.New(), competitor, ReflightRole.Original));
            var events = new List<EntryEvent>
            {
                new EntryOpened(entryId, id, 0, 1, 1, GroupId.New(), competitor, ReflightRole.Original, Now),
            };
            events.AddRange(penalties.Select<Penalty, EntryEvent>(p => new EntryPenaltyRecorded(p)));
            await store.AppendAsync(entryId.Value, ExpectedVersion.NoStream, TestActor.Value, events, TestContext.Current.CancellationToken);
            streams.Add(new EntryStream(entryId, competitor, penalties));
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

    private sealed record EntryStream(EntryId Id, CompetitorId Competitor, Penalty[] Penalties);

    private sealed record World(
        CompetitionId Id,
        EntryDoubles.FakeEventStore Store,
        EntryDoubles.FakeEntryQuery Entries,
        PeopleDoubles.FakePeopleQuery People,
        IReadOnlyDictionary<CompetitorId, string> Labels,
        Penalty[] CompetitionPenalties,
        IReadOnlyList<EntryStream> EntryStreams);
}
