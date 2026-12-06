using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>
/// The NZ Class C (Premier Thermal Duration) seed definition, driven through the
/// public capture, scoring and draw surface. Every expected value comes from
/// <see cref="Oracle"/>, which states the class in words of its own: one point
/// a second to 600 s and one off per second over (NZ.5.3(a), (e)); the gliding
/// landing table of NZ.4.12, 100 within 0.2 m down to 30 within 15 m and
/// nothing beyond; no landing points for a model airborne when the working time
/// ends (NZ.5.3(e)(iii)) or touching a person before rest (NZ.4.10(d)); the
/// last flight counts (NZ.5.3(g)(i)); each group's winner scores 1000
/// (NZ.5.3(j)).
/// </summary>
public class NzCPremierSeedPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 9, 0, 0, TimeSpan.Zero);

    private static ClassDefinition Definition => SeedNzCPremier.Definition;

    private static readonly ImmutableDictionary<string, MeasuredValue> NoBindings =
        ImmutableDictionary<string, MeasuredValue>.Empty;

    private static readonly string[] AnnullingFlags = ["lostPart", "launchDeviceThrown", "annulledForInfraction"];

    private static readonly string[] HundredPointPenalties = ["safetyAreaContact", "winchLineNotRetrieved"];

    // ------------------------------------------------------------ the oracle

    /// <summary>A flight as the timekeeper saw it; a null time or distance is not yet captured.</summary>
    private sealed record Flight(
        decimal? Time,
        decimal? Distance,
        bool Airborne = false,
        bool Touched = false,
        string? Annulled = null,
        bool FlagsRecorded = false)
    {
        public bool Captured => Time is not null && Distance is not null;
    }

    private static class Oracle
    {
        public static decimal FlightPoints(decimal time)
        {
            var seconds = Math.Floor(time);
            return seconds <= 600m ? seconds : 1200m - seconds;
        }

        // NZ.4.12: the bonus by distance from the spot, the distance rounded up
        // to 0.1 m. Exactly 0 is the paper "beyond the tape" entry.
        private static readonly (decimal Within, decimal Points)[] Bands =
        [
            (0.2m, 100m), (0.4m, 99m), (0.6m, 98m), (0.8m, 97m), (1.0m, 96m), (1.2m, 95m), (1.4m, 94m),
            (1.6m, 93m), (1.8m, 92m), (2.0m, 91m), (3m, 90m), (4m, 85m), (5m, 80m), (6m, 75m), (7m, 70m),
            (8m, 65m), (9m, 60m), (10m, 55m), (11m, 50m), (12m, 45m), (13m, 40m), (14m, 35m), (15m, 30m),
        ];

        public static decimal LandingTable(decimal distance)
        {
            var metres = Math.Ceiling(distance * 10m) / 10m;
            return metres <= 0m ? 0m : Bands.FirstOrDefault(b => metres <= b.Within).Points;
        }

        public static decimal Raw(Flight f)
        {
            if (!f.Captured || f.Annulled is not null)
            {
                return 0m;
            }

            var landing = f.Airborne || f.Touched ? 0m : LandingTable(f.Distance!.Value);
            return Math.Max(0m, FlightPoints(f.Time!.Value) + landing);
        }

        /// <summary>The last flight with both observations captured is the one that counts.</summary>
        public static decimal Raw(IEnumerable<Flight> flights) =>
            flights.LastOrDefault(f => f.Captured) is { } last ? Raw(last) : 0m;

        public static decimal Normalised(decimal own, decimal best) => best <= 0m ? 0m : 1000m * own / best;
    }

    // ------------------------------------------------------------ generators
    //
    // Flight times reach 0, the 600 s target and its neighbours (with fractions
    // that truncate down), the 720 s working time and beyond. Distances reach
    // exactly 0, every NZ.4.12 band edge and a centimetre either side of it,
    // the 15 m end of the table and far outside it. Flags reach each forfeit
    // and each annulment, recorded true or explicitly false or left unrecorded.

    private static readonly Gen<decimal> WholeSeconds = Gen.OneOf(
        Gen.Int[0, 720].Select(i => (decimal)i),
        Gen.OneOfConst(0m, 1m, 359m, 360m, 361m, 599m, 600m, 601m, 610m, 719m, 720m));

    private static readonly Gen<decimal> FlightTime =
        from whole in WholeSeconds
        from hundredths in Gen.OneOf(Gen.Const(0), Gen.Int[1, 99])
        select whole + hundredths / 100m;

    private static readonly Gen<decimal> BandEdge = Gen.OneOfConst(
        0m, 0.2m, 0.4m, 0.6m, 0.8m, 1m, 1.2m, 1.4m, 1.6m, 1.8m, 2m,
        3m, 4m, 5m, 6m, 7m, 8m, 9m, 10m, 11m, 12m, 13m, 14m, 15m);

    private static readonly Gen<decimal> AnyDistance = Gen.OneOf(
        Gen.Int[0, 2000].Select(i => i / 100m),
        BandEdge,
        BandEdge.Select(edge => edge + 0.01m),
        BandEdge.Select(edge => Math.Max(0m, edge - 0.01m)),
        Gen.OneOfConst(15.1m, 75m, 80m, 200m));

    private static readonly Gen<decimal> OnTape = Gen.Int[1, 1500].Select(i => i / 100m);

    private static readonly Gen<bool> Rarely = Gen.Int[0, 5].Select(i => i == 0);

    private static readonly Gen<string> AnyAnnulment = Gen.OneOfConst(AnnullingFlags);

    private static readonly Gen<Flight> CapturedFlight =
        from time in FlightTime
        from distance in AnyDistance
        from airborne in Rarely
        from touched in Rarely
        from annulled in Rarely
        from flag in AnyAnnulment
        from recorded in Gen.Bool
        select new Flight(time, distance, airborne, touched, annulled ? flag : null, recorded);

    // A flight with its time, its distance or both still to be captured,
    // flagged or not.
    private static readonly Gen<Flight> PartialFlight =
        from flight in CapturedFlight
        from missing in Gen.Int[0, 2]
        select flight with
        {
            Time = missing == 1 ? flight.Time : null,
            Distance = missing == 0 ? flight.Distance : null,
        };

    // Mostly one flight; sometimes relaunches, with partial flights among them.
    private static readonly Gen<ImmutableArray<Flight>> Attempts = Gen.Frequency(
        (5, CapturedFlight.Select(f => ImmutableArray.Create(f))),
        (2, CapturedFlight.Array[2, 4].Select(f => f.ToImmutableArray())),
        (1, from before in CapturedFlight.Array[0, 3]
            from partial in PartialFlight.Array[1, 2]
            select before.Concat(partial).ToImmutableArray()));

    // Few distinct raw scores (700, 350, 175, 70 and 0), every ratio between
    // them exact in decimal, so equal totals are common.
    private static readonly Gen<Flight> TyingFlight = Gen.OneOfConst(
        new Flight(600m, 0.2m), new Flight(350m, 100m), new Flight(175m, 100m),
        new Flight(70m, 100m), new Flight(0m, 100m), new Flight(600m, 0.2m, Annulled: "lostPart"));

    // Fields of 2 to the 65-pilot ceiling, split into groups from pairs to the
    // whole field; rounds up to the 16-round ceiling. A null flight is a pilot
    // who has no entry in that round, after the first.
    private static readonly Gen<int> FieldSize = Gen.OneOf(Gen.Int[2, 10], Gen.Int[2, 10], Gen.Const(65));

    private static readonly Gen<int> AnyGroupSize = Gen.OneOf(Gen.Int[2, 8], Gen.Const(65));

    private static readonly Gen<int> AnyRoundCount = Gen.OneOf(Gen.Int[1, 8], Gen.OneOfConst(3, 16));

    private sealed record Contest(int Field, int GroupSize, ImmutableArray<ImmutableArray<Flight?>> Rounds);

    private static Gen<Contest> ContestOf(Gen<Flight?> flight) =>
        from field in FieldSize
        from groupSize in AnyGroupSize
        from count in AnyRoundCount
        from flights in flight.Array[field].Array[count]
        select new Contest(field, groupSize, [.. flights.Select((r, i) => Opening(r, i))]);

    // Every pilot has an entry in round 1, so every pilot appears in the result.
    private static ImmutableArray<Flight?> Opening(Flight?[] round, int index) =>
        index > 0 ? [.. round] : [.. round.Select(f => f ?? new Flight(0m, 100m))];

    private static readonly Gen<Flight?> MaybeFlown = Gen.Frequency(
        (9, CapturedFlight.Select(Flight? (f) => f)),
        (1, Gen.Const((Flight?)null)));

    private static readonly Gen<Flight?> MaybeTying = Gen.Frequency(
        (9, TyingFlight.Select(Flight? (f) => f)),
        (1, Gen.Const((Flight?)null)));

    /// <summary>One recorded 100 point penalty against a pilot's task round; indices wrap onto the contest.</summary>
    private sealed record Record(int Pilot, int Round, string Infraction);

    private static readonly Gen<Record> AnyRecord =
        from pilot in Gen.Int[0, 3]
        from round in Gen.Int[0, 15]
        from infraction in Gen.OneOfConst(HundredPointPenalties)
        select new Record(pilot, round, infraction);

    private static ImmutableArray<Record> Fitted(IEnumerable<Record> records, Contest contest) =>
        [.. records.Select(r => r with { Pilot = r.Pilot % contest.Field, Round = r.Round % contest.Rounds.Length })];

    // ------------------------------------------------------------ arrangement

    private static ImmutableArray<ImmutableArray<int>> Groups(int field, int size)
    {
        var chunks = Enumerable.Range(0, field).Chunk(size).Select(c => c.ToList()).ToList();
        if (chunks.Count > 1 && chunks[^1].Count < 2)
        {
            chunks[^2].AddRange(chunks[^1]);
            chunks.RemoveAt(chunks.Count - 1);
        }

        return [.. chunks.Select(c => c.ToImmutableArray())];
    }

    private static (Competition Competition, ImmutableArray<CompetitorId> Pilots) Adopt(int field)
    {
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Premier Duration Property Comp", "Nowhere",
            new DateOnly(2026, 12, 6), new DateOnly(2026, 12, 7), "1.0.0",
            new AdoptedRules
            {
                Definition = Definition,
                SourceClassId = "content-hash-premier",
                SourceVersion = Definition.Version,
                AdoptedAt = Now,
            },
            Now));

        var pilots = Enumerable.Range(0, field).Select(_ => CompetitorId.New()).ToImmutableArray();
        foreach (var pilot in pilots)
        {
            competition = competition.Apply(competition.RegisterCompetitor(pilot, PersonId.New(), Now).Value);
        }

        return (competition, pilots);
    }

    private static Entry Capture(Entry entry, int sequence, string name, MeasuredValue value)
    {
        var captured = entry.CaptureMeasurement(sequence, name, value, Now, Definition.Phases[0].Tasks[0].Metrics);
        captured.IsSuccess.Should().BeTrue($"{name}: {captured.Code} {captured.Message}");
        return entry.Apply(captured.Value);
    }

    private static Entry FlownEntry(Entry entry, IEnumerable<Flight> flights)
    {
        foreach (var (index, flight) in flights.Index())
        {
            var sequence = index + 1;
            entry = entry.Apply(new FlightOpened(sequence, Now));
            if (flight.Time is { } time)
                entry = Capture(entry, sequence, "flightTime", MeasuredValue.Of(time));
            if (flight.Distance is { } distance)
                entry = Capture(entry, sequence, "landingDistance", MeasuredValue.Of(distance));
            // An unrecorded flag is the compliant case.
            if (flight.Airborne || flight.FlagsRecorded)
                entry = Capture(entry, sequence, "airborneAtWorkingTimeEnd", MeasuredValue.Of(flight.Airborne));
            if (flight.Touched || flight.FlagsRecorded)
                entry = Capture(entry, sequence, "touchedByPerson", MeasuredValue.Of(flight.Touched));
            foreach (var flag in AnnullingFlags.Where(f => f == flight.Annulled || flight.FlagsRecorded))
                entry = Capture(entry, sequence, flag, MeasuredValue.Of(flag == flight.Annulled));
        }

        return entry;
    }

    /// <summary>One group through the group grain; results are keyed by index in <paramref name="pilots"/>.</summary>
    private static (GroupResult Group, string[] Keys) ScoreOneGroup(IReadOnlyList<IReadOnlyList<Flight>> pilots)
    {
        var groupRef = GroupId.New();
        var keys = new List<string>();
        var entries = ImmutableDictionary<string, Entry>.Empty;
        foreach (var flights in pilots)
        {
            var pilot = CompetitorId.New();
            var entry = Entry.Create(new EntryOpened(
                EntryId.New(), CompetitionId.New(), 0, 1, 1, groupRef, pilot, ReflightRole.Original, Now));
            keys.Add(pilot.ToString());
            entries = entries.Add(pilot.ToString(), FlownEntry(entry, flights));
        }

        var group = ScoringService.ScoreGroup(
            "group", Definition.Phases[0].Tasks[0], Definition, entries, NoBindings);
        return (group, [.. keys]);
    }

    private static decimal RawOf(params Flight[] flights)
    {
        var (group, keys) = ScoreOneGroup([flights]);
        return group.PreNormalisationScores[keys[0]];
    }

    private static (CompetitionResult Result, ImmutableArray<CompetitorId> Pilots) ScoreContest(
        Contest contest, IReadOnlyList<Record>? records = null)
    {
        var (competition, pilots) = Adopt(contest.Field);
        var groups = Groups(contest.Field, contest.GroupSize);

        var drawn = competition.PrescribeDraw(
            [.. contest.Rounds.Select(_ => new PrescribedRound(
                null, [.. groups.Select(g => new PrescribedGroup([.. g.Select(i => pilots[i])]))]))],
            "cd", Now);
        drawn.IsSuccess.Should().BeTrue($"{drawn.Code} {drawn.Message}");
        competition = competition.Apply(drawn.Value).Apply(new DrawAccepted(0, Now));

        var entries = new Dictionary<EntryId, Entry>();
        foreach (var round in competition.Phases[0].Rounds.ToList())
        {
            var taskRound = round.TaskRounds[0];
            foreach (var group in taskRound.Groups)
            {
                foreach (var pilot in group.CompetitorRefs)
                {
                    if (contest.Rounds[round.Ordinal - 1][pilots.IndexOf(pilot)] is not { } flight)
                        continue;

                    var opened = competition.OpenEntry(
                        EntryId.New(), 0, round.Ordinal, taskRound.Ordinal, group.Id, pilot, ReflightRole.Original, Now);
                    opened.IsSuccess.Should().BeTrue($"{opened.Code} {opened.Message}");
                    var entry = FlownEntry(Entry.Create(opened.Value), [flight]);
                    entries[entry.Id] = entry;
                }
            }
        }

        foreach (var record in records ?? [])
        {
            var recorded = competition.RecordPenalty(new Penalty
            {
                InfractionType = record.Infraction,
                Scope = PenaltyScope.TaskRound,
                CompetitorRef = pilots[record.Pilot],
                TaskRound = new TaskRoundCoordinate(0, record.Round + 1, 1),
                By = "cd",
            });
            recorded.IsSuccess.Should().BeTrue($"{record}: {recorded.Code} {recorded.Message}");
            competition = competition.Apply(recorded.Value);
        }

        var scored = ScoringService.ScoreCompetition(competition, entries);
        scored.IsSuccess.Should().BeTrue($"{scored.Code} {scored.Message}");
        return (scored.Value, pilots);
    }

    /// <summary>Each pilot's round scores, normalised group by group.</summary>
    private static decimal[][] RoundScores(Contest contest)
    {
        var groups = Groups(contest.Field, contest.GroupSize);
        var byPilot = Enumerable.Range(0, contest.Field).Select(_ => new decimal[contest.Rounds.Length]).ToArray();
        static decimal Raw(Flight? flight) => flight is null ? 0m : Oracle.Raw(flight);
        foreach (var (roundIndex, flights) in contest.Rounds.Index())
        {
            foreach (var group in groups)
            {
                var best = group.Max(i => Raw(flights[i]));
                foreach (var i in group)
                {
                    byPilot[i][roundIndex] = Oracle.Normalised(Raw(flights[i]), best);
                }
            }
        }

        return byPilot;
    }

    private static decimal[] Totals(Contest contest, IReadOnlyList<Record> records) =>
        [.. RoundScores(contest).Select((rounds, pilot) =>
            Math.Max(0m, rounds.Sum() - 100m * records.Count(r => r.Pilot == pilot)))];

    private const decimal SumTolerance = 0.000000000000000001m;

    // ------------------------------------------------------------ invariant 1

    [Fact]
    public void Invariant_1_flight_points_are_t_to_600_then_1200_less_t_for_every_whole_second_to_720()
    {
        // A landing far beyond the tape isolates the flight points.
        foreach (var seconds in Enumerable.Range(0, 721).Chunk(65))
        {
            var (group, keys) = ScoreOneGroup([.. seconds.Select(t => (IReadOnlyList<Flight>)[new Flight(t, 100m)])]);

            foreach (var (t, key) in seconds.Zip(keys))
            {
                group.PreNormalisationScores[key].Should().Be(t <= 600 ? t : 1200 - t, $"{t} s");
            }
        }
    }

    // ------------------------------------------------------------ invariant 2

    [Fact]
    public void Invariant_2_captured_flight_time_is_truncated_to_the_whole_second()
    {
        FlightTime.Sample(time =>
        {
            var entry = Entry.Create(new EntryOpened(
                EntryId.New(), CompetitionId.New(), 0, 1, 1, GroupId.New(), CompetitorId.New(), ReflightRole.Original, Now));

            entry = FlownEntry(entry, [new Flight(time, 100m)]);

            entry.Flights[0].Measurements.Single(m => m.Metric == "flightTime").Value.Number
                .Should().Be(Math.Floor(time));
            RawOf(new Flight(time, 100m)).Should().Be(Oracle.FlightPoints(time), $"{time} s");
        });

        RawOf(new Flight(599.99m, 100m)).Should().Be(599m);
        RawOf(new Flight(600.99m, 100m)).Should().Be(600m);
    }

    // ------------------------------------------------------------ invariant 3

    [Fact]
    public void Invariant_3_landing_points_never_rise_with_distance_and_follow_the_NZ_4_12_table()
    {
        static decimal Landing(decimal distance) => RawOf(new Flight(100m, distance)) - 100m;

        Landing(0m).Should().Be(0m, "exactly 0 m is the paper beyond-the-tape entry");
        Landing(0.01m).Should().Be(100m);
        Landing(0.2m).Should().Be(100m);
        Landing(0.21m).Should().Be(99m, "a distance is rounded up to 0.1 m, so it never earns the nearer band");
        Landing(15m).Should().Be(30m);
        Landing(15.01m).Should().Be(0m);
        Landing(200m).Should().Be(0m);

        (from first in AnyDistance.Where(d => d > 0m)
         from second in AnyDistance.Where(d => d > 0m)
         select (near: Math.Min(first, second), far: Math.Max(first, second)))
        .Sample(t =>
        {
            var near = Landing(t.near);
            var far = Landing(t.far);

            near.Should().BeGreaterThanOrEqualTo(far, $"{t.near} m is no further than {t.far} m");
            near.Should().Be(Oracle.LandingTable(t.near), $"{t.near} m");
            far.Should().Be(Oracle.LandingTable(t.far), $"{t.far} m");
        });
    }

    // ------------------------------------------------------------ invariant 4

    [Fact]
    public void Invariant_4_airborne_at_the_end_of_working_time_or_touching_a_person_forfeits_only_the_landing_points()
    {
        // Distances on the tape, so a forfeit that failed to apply would show.
        (from time in FlightTime
         from distance in OnTape
         from airborne in Gen.Bool
         from touched in Gen.Bool
         from recorded in Gen.Bool
         select new Flight(time, distance, airborne, touched, FlagsRecorded: recorded))
        .Sample(flight =>
        {
            var flightPoints = Oracle.FlightPoints(flight.Time!.Value);
            var landing = flight.Airborne || flight.Touched ? 0m : Oracle.LandingTable(flight.Distance!.Value);

            RawOf(flight).Should().Be(flightPoints + landing, $"{flight}");
        });
    }

    // ------------------------------------------------------------ invariant 5

    [Fact]
    public void Invariant_5_among_captured_flights_only_the_last_scores_whatever_came_before()
    {
        // Earlier flights: up to six, better or worse than the last, forfeited,
        // annulled or partly captured. Partly captured flights also follow it.
        var earlier = Gen.OneOf(CapturedFlight, CapturedFlight, PartialFlight).Array[0, 6];

        (from before in earlier
         from last in CapturedFlight
         from trailing in PartialFlight.Array[0, 2]
         from zeroed in Gen.Int[0, 5]
         from flag in AnyAnnulment
         select (before, last, trailing, zeroed, flag))
        .Sample(
            t =>
            {
                var expected = Oracle.Raw(t.last);
                RawOf(t.last).Should().Be(expected, $"{t.last}");

                RawOf([.. t.before, t.last, .. t.trailing]).Should().Be(
                    expected, $"{t.before.Length} earlier flights never change {t.last}");

                if (t.before.Length > 0)
                {
                    var changed = t.before.ToArray();
                    var victim = t.zeroed % changed.Length;
                    changed[victim] = changed[victim] with { Annulled = t.flag };
                    RawOf([.. changed, t.last, .. t.trailing]).Should().Be(
                        expected, $"annulling earlier flight {victim + 1} never changes {t.last}");
                }
            },
            iter: 200);
    }

    // ------------------------------------------------------------ invariant 6

    [Fact]
    public void Invariant_6_an_annulled_last_flight_scores_0_with_no_fall_back()
    {
        var good = from time in Gen.Int[300, 600]
                   from distance in OnTape
                   select new Flight(time, distance);

        // The annulled flight keeps its timed seconds, with 0 m where no
        // landing was measured.
        (from before in good.Array[1, 4]
         from last in CapturedFlight
         from flag in AnyAnnulment
         from unmeasured in Gen.Bool
         select (before, last: last with { Annulled = flag, Distance = unmeasured ? 0m : last.Distance }))
        .Sample(
            t =>
            {
                var (group, keys) = ScoreOneGroup([[.. t.before, t.last], [new Flight(400m, 100m)]]);

                group.PreNormalisationScores[keys[0]].Should().Be(0m, $"{t.last}");
                group.Results[keys[0]].RawScore.Should().Be(0m);
                group.Results[keys[1]].RawScore.Should().Be(1000m);
            },
            iter: 200);
    }

    // NZ.5.3(k)(ii): the annulled flight is the one flagged. Until its time is
    // captured it is not yet the last flight.
    [Theory]
    [InlineData("lostPart")]
    [InlineData("launchDeviceThrown")]
    [InlineData("annulledForInfraction")]
    public void A_flagged_last_flight_with_no_time_captured_leaves_the_earlier_flight_showing_as_provisional(string flag)
    {
        var earlier = new Flight(590m, 4m);
        var untimed = new Flight(null, 0m, Annulled: flag);

        var (pending, keys) = ScoreOneGroup([[earlier, untimed]]);

        pending.PreNormalisationScores[keys[0]].Should().Be(675m);
        pending.Results[keys[0]].AwaitingCapture.Should().ContainSingle()
            .Which.Should().Be(new PendingFlightDiagnostic(2, "flightTime"));

        RawOf(earlier, untimed with { Time = 45m }).Should().Be(0m, "once timed, the annulled flight is the last one");
    }

    // ------------------------------------------------------------ invariant 7

    [Fact]
    public void Invariant_7_each_valid_pilot_scores_1000_times_own_over_best_in_that_order_unrounded()
    {
        // Groups of 2 to 65 pilots, mixing clean, forfeited and annulled
        // flights, relaunches, pilots with nothing captured, and groups where
        // every raw score is 0.
        var noResult = Gen.OneOf(
            Gen.Const(ImmutableArray<Flight>.Empty), PartialFlight.Select(f => ImmutableArray.Create(f)));
        var zero = Gen.OneOfConst(
                new Flight(0m, 100m), new Flight(0m, 0m), new Flight(500m, 1m, Annulled: "lostPart"))
            .Select(f => ImmutableArray.Create(f));
        var anyPilot = Gen.Frequency((8, Attempts), (1, noResult), (1, zero));
        var group = Gen.OneOf(
            anyPilot.Array[2, 8], anyPilot.Array[65], Gen.OneOf(zero, noResult).Array[2, 6]);

        group.Sample(
            pilots =>
            {
                var (scored, keys) = ScoreOneGroup([.. pilots.Select(p => (IReadOnlyList<Flight>)p)]);

                var best = pilots.Max(p => Oracle.Raw(p));
                foreach (var (flights, key) in pilots.Zip(keys))
                {
                    var own = Oracle.Raw(flights);
                    scored.PreNormalisationScores.GetValueOrDefault(key).Should().Be(own);
                    scored.Results[key].RawScore.Should().Be(
                        Oracle.Normalised(own, best), $"own {own}, best {best}");
                }
            },
            iter: 300);
    }

    // ------------------------------------------------------------ invariant 8

    [Fact]
    public void Invariant_8_a_total_is_every_completed_round_less_deductions_floored_at_zero_once_with_no_drop()
    {
        // Records land on any of four pilots' rounds, rounds they scored 0 in
        // or never flew included, in numbers that can pass the whole total.
        (from contest in Gen.OneOf(ContestOf(MaybeFlown), ContestOf(MaybeTying))
         from records in AnyRecord.Array[0, 24]
         select (contest, records: Fitted(records, contest)))
        .Sample(
            t =>
            {
                var (result, pilots) = ScoreContest(t.contest, t.records);

                var expected = Totals(t.contest, t.records);
                foreach (var (i, pilot) in pilots.Index())
                {
                    var score = result.Scores[pilot.ToString()].Score;
                    score.Should().BeApproximately(
                        expected[i], SumTolerance,
                        $"pilot {i}, {t.contest.Rounds.Length} rounds, {t.records.Count(r => r.Pilot == i)} records");
                    score.Should().BeGreaterThanOrEqualTo(0m);
                }
            },
            iter: 60);
    }

    // ------------------------------------------------------------ invariant 9

    [Fact]
    public void Invariant_9_equal_totals_share_a_place_and_no_tie_break_pends()
    {
        (from contest in ContestOf(MaybeTying)
         from records in AnyRecord.Array[0, 8]
         select (contest, records: Fitted(records, contest)))
        .Sample(
            t =>
            {
                var (result, pilots) = ScoreContest(t.contest, t.records);

                var expected = Totals(t.contest, t.records);
                foreach (var (i, pilot) in pilots.Index())
                {
                    result.Scores[pilot.ToString()].Score.Should().Be(expected[i], $"pilot {i}");
                    result.Placings[pilot.ToString()].Should().Be(
                        1 + expected.Count(other => other > expected[i]), $"pilot {i} on {expected[i]}");
                }

                result.PendingTieBreaks.Should().BeEmpty("ties stand as equal places");
            },
            iter: 100);
    }

    // ------------------------------------------------------------ invariant 10

    [Fact]
    public void Invariant_10_each_recorded_hundred_point_penalty_takes_exactly_100_off_that_total_and_nothing_else()
    {
        // One to six records: repeats of one infraction in one round, both
        // infractions together, and records spread over rounds. Pilots 0 to 3
        // are often a group's winner, whose normalised score others hang on.
        (from contest in ContestOf(MaybeFlown)
         from records in Gen.OneOf(
             AnyRecord.Array[1, 6],
             AnyRecord.Select(r => new[] { r, r }),
             AnyRecord.Select(r => new[] { r, r with { Round = r.Round + 1 } }))
         select (contest, records: Fitted(records, contest)))
        .Sample(
            t =>
            {
                var (clean, cleanPilots) = ScoreContest(t.contest);
                var (penalised, pilots) = ScoreContest(t.contest, t.records);

                foreach (var (i, pilot) in pilots.Index())
                {
                    var before = clean.Scores[cleanPilots[i].ToString()].Score;
                    var count = t.records.Count(r => r.Pilot == i);
                    var after = penalised.Scores[pilot.ToString()].Score;

                    if (count == 0)
                    {
                        after.Should().Be(before, $"pilot {i} has no record");
                    }
                    else
                    {
                        after.Should().BeApproximately(
                            Math.Max(0m, before - 100m * count), SumTolerance, $"pilot {i} with {count} records");
                    }
                }
            },
            iter: 60);
    }

    [Theory]
    [InlineData("safetyAreaContact", PenaltyScope.Flight)]
    [InlineData("safetyAreaContact", PenaltyScope.Entry)]
    [InlineData("safetyAreaContact", PenaltyScope.Competition)]
    [InlineData("winchLineNotRetrieved", PenaltyScope.Flight)]
    [InlineData("winchLineNotRetrieved", PenaltyScope.Entry)]
    [InlineData("winchLineNotRetrieved", PenaltyScope.Competition)]
    public void Invariant_10_a_hundred_point_penalty_is_accepted_at_task_round_scope_only(
        string infraction, PenaltyScope scope)
    {
        var definition = Definition;
        var (competition, pilots) = Adopt(2);

        string? code;
        if (scope == PenaltyScope.Competition)
        {
            code = competition.RecordPenalty(new Penalty
            {
                InfractionType = infraction,
                Scope = scope,
                CompetitorRef = pilots[0],
                By = "cd",
            }).Code;
        }
        else
        {
            var entry = FlownEntry(
                Entry.Create(new EntryOpened(
                    EntryId.New(), competition.Id, 0, 1, 1, GroupId.New(), pilots[0], ReflightRole.Original, Now)),
                [new Flight(600m, 1m)]);
            code = entry.RecordPenalty(
                new Penalty
                {
                    InfractionType = infraction,
                    Scope = scope,
                    FlightSequence = scope == PenaltyScope.Flight ? 1 : null,
                },
                definition.Penalties).Code;
        }

        code.Should().Be("recordPenalty.scopeNotAllowed");
    }

    // ------------------------------------------------------------ invariant 13

    [Fact]
    public void Invariant_13_a_group_of_1_is_refused_and_groups_of_2_or_more_are_drawn_without_warning()
    {
        // Group sizes 2 to 8, up to 64 pilots and 16 rounds, the groups moving
        // position between rounds; optionally one group of a single pilot
        // anywhere in the round.
        (from sizes in Gen.Int[2, 8].Array[1, 8]
         from rounds in Gen.OneOf(Gen.Int[1, 4], Gen.Const(16))
         from singleton in Gen.Bool
         from position in Gen.Int[0, 8]
         select (sizes, rounds, singleton, position))
        .Sample(
            t =>
            {
                var sizes = t.sizes.ToList();
                if (t.singleton)
                    sizes.Insert(Math.Min(t.position, sizes.Count), 1);

                var (competition, pilots) = Adopt(sizes.Sum());
                var prescribed = Enumerable.Range(0, t.rounds)
                    .Select(r =>
                    {
                        var skip = 0;
                        var groups = new List<PrescribedGroup>();
                        foreach (var size in r % 2 == 0 ? sizes : [.. Enumerable.Reverse(sizes)])
                        {
                            groups.Add(new PrescribedGroup([.. pilots.Skip(skip).Take(size)]));
                            skip += size;
                        }

                        return new PrescribedRound(null, groups);
                    })
                    .ToList();

                var result = competition.PrescribeDraw(prescribed, "cd", Now);

                if (t.singleton)
                {
                    result.IsFailure.Should().BeTrue("a lone pilot is no group");
                    result.Code.Should().Be("prescribeDraw.groupTooSmall");
                    return;
                }

                result.IsSuccess.Should().BeTrue($"{result.Code} {result.Message}");
                result.Advisories.Should().NotContain(a => a.Code == "prescribeDraw.groupBelowClassMinimum");
            },
            iter: 100);

        Definition.Phases[0].Tasks[0].Group!.MinPerGroup.Should().Be((NumberOrParam)2);
        Definition.Phases[0].Tasks[0].Group!.MinEnforcement.Should().Be(MinEnforcement.Shall);
    }
}
