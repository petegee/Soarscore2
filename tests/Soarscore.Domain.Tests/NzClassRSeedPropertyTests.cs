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
/// The NZ Class R (E-RES 2M) seed definitions, Class R and its National
/// Decentralised Competition format, driven through the public scoring and
/// draw surface. Every expected value comes from <see cref="Oracle"/>, which
/// states NZ.7.9 in words of its own: one point a second to 300 s and one off
/// per second over (NZ.7.9(f)(ii)); landing 50 within 1 m and 5 less per
/// further metre to 10 m, the distance rounded up (NZ.7.9(h)(ii), NZ.4.13(a));
/// no landing points at 330 s or on contact with a person (NZ.7.9(h)(iv),
/// NZ.4.10(d)).
/// </summary>
public class NzClassRSeedPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);

    private const string ClassR = "R";
    private const string Ndc = "NDC";

    private static ClassDefinition DefinitionOf(string variant) =>
        variant == ClassR ? SeedNzREres2M.Definition : SeedNzRNdc.Definition;

    private static readonly Dictionary<string, MeasuredValue> Bindings =
        new()
        {
            ["roundDuration"] = MeasuredValue.Of(600m),
            ["minNewGroup"] = MeasuredValue.Of(4m),
        };

    // ------------------------------------------------------------ the oracle

    private enum Cause { None, LaunchOutsideBuzzerWindow, LandedOutsideFieldBounds, LostPart }

    private sealed record Flight(
        decimal Time, decimal Distance, bool Touched = false, bool Within75 = true,
        bool FlagsRecorded = false, Cause Cause = Cause.None,
        PenaltyScope Scope = PenaltyScope.Entry);

    private static class Oracle
    {
        public static decimal FlightPoints(decimal time)
        {
            var seconds = Math.Floor(time);
            return seconds <= 300m ? seconds : 600m - seconds;
        }

        public static decimal LandingTable(decimal distance)
        {
            var metres = Math.Ceiling(distance);
            return metres is > 0m and <= 10m ? 55m - 5m * metres : 0m;
        }

        private static decimal LandingPoints(Flight f) =>
            Math.Floor(f.Time) >= 330m || f.Touched ? 0m : LandingTable(f.Distance);

        public static decimal Raw(Flight f) =>
            !f.Within75 || f.Cause != Cause.None
                ? 0m
                : Math.Max(0m, FlightPoints(f.Time) + LandingPoints(f));

        private static bool Zeroed(Flight f) => f.Cause != Cause.None;

        // NZ.7.9(f)(iv): each group normalised to 1000, no rounding stated.
        public static decimal Normalised(Flight own, decimal best) =>
            Zeroed(own) || best <= 0m ? 0m : 1000m * Raw(own) / best;
    }

    // ------------------------------------------------------------ generators
    //
    // Flight times reach 0, the 300 s target and its neighbours, the 330 s
    // forfeit and its neighbours (with fractions that truncate down to 329),
    // 600 s (flight points 0) and beyond (negative before the floor).
    // Distances reach exactly 0, every metre edge and a centimetre past it,
    // the 10 m end of the table and far outside it.

    private static readonly Gen<decimal> WholeSeconds = Gen.OneOf(
        Gen.Int[0, 1200].Select(i => (decimal)i),
        Gen.OneOfConst(0m, 1m, 299m, 300m, 301m, 329m, 330m, 331m, 350m, 599m, 600m, 601m, 650m));

    private static readonly Gen<decimal> FlightTime =
        from whole in WholeSeconds
        from hundredths in Gen.OneOf(Gen.Const(0), Gen.Int[1, 99])
        select whole + hundredths / 100m;

    private static readonly Gen<decimal> AnyDistance = Gen.OneOf(
        Gen.Int[0, 2500].Select(i => i / 100m),
        Gen.Int[0, 11].Select(i => (decimal)i),
        Gen.Int[0, 11].Select(i => i + 0.01m),
        Gen.OneOfConst(0m, 75m, 80m, 200m));

    private static readonly Gen<bool> Rarely = Gen.Int[0, 7].Select(i => i == 0);

    private static readonly Gen<Flight> CleanFlight =
        from time in FlightTime
        from distance in AnyDistance
        from touched in Rarely
        from beyond75 in Rarely
        from recorded in Gen.Bool
        select new Flight(time, distance, touched, !beyond75, recorded);

    private static readonly Gen<Cause> AnyCause =
        Gen.OneOfConst(Cause.LaunchOutsideBuzzerWindow, Cause.LandedOutsideFieldBounds, Cause.LostPart);

    private static readonly Gen<PenaltyScope> AnyScope =
        Gen.OneOfConst(PenaltyScope.Entry, PenaltyScope.Flight, PenaltyScope.TaskRound);

    private static readonly Gen<Flight> AnyFlight =
        from flight in CleanFlight
        from penalised in Rarely
        from cause in AnyCause
        from scope in AnyScope
        select penalised ? flight with { Cause = cause, Scope = scope } : flight;

    // Few distinct raw scores, so equal totals are common, and every ratio
    // between them is exact in decimal: 320, 160, 80, 40 and 0.
    private static readonly Gen<Flight> TyingFlight = Gen.OneOfConst(
        new Flight(270m, 0.5m), new Flight(160m, 100m), new Flight(80m, 100m),
        new Flight(40m, 100m), new Flight(0m, 100m), new Flight(700m, 100m));

    // Fields of 2 to the 65-pilot ceiling, split into groups from pairs to the
    // whole field; rounds up to the 16-round ceiling.
    private static readonly Gen<int> FieldSize = Gen.OneOf(Gen.Int[2, 12], Gen.Int[2, 12], Gen.Const(65));

    private static readonly Gen<int> AnyGroupSize = Gen.OneOf(Gen.Int[2, 8], Gen.Const(65));

    private sealed record Contest(int Field, int GroupSize, ImmutableArray<ImmutableArray<Flight>> Rounds);

    private static Gen<Contest> ContestOf(Gen<int> rounds, Gen<Flight> flight) =>
        from field in FieldSize
        from groupSize in AnyGroupSize
        from count in rounds
        from flights in flight.Array[field].Array[count]
        select new Contest(field, groupSize, [.. flights.Select(r => r.ToImmutableArray())]);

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

    private static (Competition Competition, ImmutableArray<CompetitorId> Pilots) Adopt(
        ClassDefinition definition, int field)
    {
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "E-RES Property Comp", "Nowhere",
            new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 6), "1.0.0",
            new AdoptedRules
            {
                Definition = definition,
                SourceClassId = "content-hash-eres",
                SourceVersion = definition.Version,
                AdoptedAt = Now,
            },
            Now));

        var pilots = Enumerable.Range(0, field).Select(_ => CompetitorId.New()).ToImmutableArray();
        foreach (var pilot in pilots)
        {
            competition = competition.Apply(competition.RegisterCompetitor(pilot, PersonId.New(), Now).Value);
        }

        foreach (var parameter in definition.Parameters.Where(p => p.Name == "roundDuration"))
        {
            var bound = competition.BindParameter(parameter.Name, Bindings[parameter.Name], "cd", Now);
            bound.IsSuccess.Should().BeTrue($"{bound.Code} {bound.Message}");
            competition = competition.Apply(bound.Value);
        }

        return (competition, pilots);
    }

    private static Entry FlownEntry(Entry entry, ClassDefinition definition, Flight flight)
    {
        var metrics = definition.Phases[0].Tasks[0].Metrics;
        entry = entry.Apply(new FlightOpened(1, Now));

        var captures = new List<(string Name, MeasuredValue Value)>
        {
            ("flightTime", MeasuredValue.Of(flight.Time)),
            ("landingDistance", MeasuredValue.Of(flight.Distance)),
        };
        // An unrecorded flag is the compliant case: nobody touched the model,
        // and it came to rest within 75 m.
        if (flight.Touched || flight.FlagsRecorded)
            captures.Add(("touchedByPerson", MeasuredValue.Of(flight.Touched)));
        if (!flight.Within75 || flight.FlagsRecorded)
            captures.Add(("landedWithin75m", MeasuredValue.Of(flight.Within75)));

        foreach (var (name, value) in captures)
        {
            var captured = entry.CaptureMeasurement(1, name, value, Now, metrics);
            captured.IsSuccess.Should().BeTrue($"{name}: {captured.Code} {captured.Message}");
            entry = entry.Apply(captured.Value);
        }

        if (flight.Cause != Cause.None && flight.Scope != PenaltyScope.TaskRound)
        {
            var recorded = entry.RecordPenalty(
                new Penalty
                {
                    InfractionType = Infraction(flight.Cause),
                    Scope = flight.Scope,
                    FlightSequence = flight.Scope == PenaltyScope.Flight ? 1 : null,
                },
                definition.Penalties);
            recorded.IsSuccess.Should().BeTrue($"{flight.Cause}: {recorded.Code} {recorded.Message}");
            entry = entry.Apply(recorded.Value);
        }

        return entry;
    }

    private static string Infraction(Cause cause) => cause switch
    {
        Cause.LaunchOutsideBuzzerWindow => "launchOutsideBuzzerWindow",
        Cause.LandedOutsideFieldBounds => "landedOutsideFieldBounds",
        Cause.LostPart => "lostPart",
        _ => throw new ArgumentOutOfRangeException(nameof(cause), cause, null),
    };

    /// <summary>One group through the group grain; results are keyed by index in <paramref name="flights"/>.</summary>
    private static (GroupResult Group, string[] Keys) ScoreOneGroup(
        ClassDefinition definition, IReadOnlyList<Flight?> flights)
    {
        var groupRef = GroupId.New();
        var keys = new List<string>();
        var entries = ImmutableDictionary<string, Entry>.Empty;
        foreach (var flight in flights)
        {
            var pilot = CompetitorId.New();
            var entry = Entry.Create(new EntryOpened(
                EntryId.New(), CompetitionId.New(), 0, 1, 1, groupRef, pilot, ReflightRole.Original, Now));
            // A null flight is a pilot with an opened flight and nothing recorded.
            entry = flight is null ? entry.Apply(new FlightOpened(1, Now)) : FlownEntry(entry, definition, flight);
            keys.Add(pilot.ToString());
            entries = entries.Add(pilot.ToString(), entry);
        }

        var group = ScoringService.ScoreGroup(
            "group", definition.Phases[0].Tasks[0], definition, entries, Bindings);
        return (group, [.. keys]);
    }

    private static (CompetitionResult Result, ImmutableArray<CompetitorId> Pilots) ScoreContest(
        ClassDefinition definition, Contest contest, IReadOnlyDictionary<int, decimal>? deductions = null)
    {
        var (competition, pilots) = Adopt(definition, contest.Field);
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
                    var flight = contest.Rounds[round.Ordinal - 1][pilots.IndexOf(pilot)];
                    var opened = competition.OpenEntry(
                        EntryId.New(), 0, round.Ordinal, taskRound.Ordinal, group.Id, pilot, ReflightRole.Original, Now);
                    opened.IsSuccess.Should().BeTrue($"{opened.Code} {opened.Message}");
                    var entry = FlownEntry(Entry.Create(opened.Value), definition, flight);
                    entries[entry.Id] = entry;

                    if (flight.Cause != Cause.None && flight.Scope == PenaltyScope.TaskRound)
                    {
                        var recorded = competition.RecordPenalty(new Penalty
                        {
                            InfractionType = Infraction(flight.Cause),
                            Scope = PenaltyScope.TaskRound,
                            CompetitorRef = pilot,
                            TaskRound = new TaskRoundCoordinate(0, round.Ordinal, taskRound.Ordinal),
                            By = "cd",
                        });
                        recorded.IsSuccess.Should().BeTrue($"{recorded.Code} {recorded.Message}");
                        competition = competition.Apply(recorded.Value);
                    }
                }
            }
        }

        foreach (var (pilotIndex, points) in deductions ?? ImmutableDictionary<int, decimal>.Empty)
        {
            var recorded = competition.RecordDiscretionaryPenalty(
                pilots[pilotIndex], null, new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points), "CD ruling", "cd");
            recorded.IsSuccess.Should().BeTrue($"{recorded.Code} {recorded.Message}");
            competition = competition.Apply(recorded.Value);
        }

        var scored = ScoringService.ScoreCompetition(competition, entries);
        scored.IsSuccess.Should().BeTrue($"{scored.Code} {scored.Message}");
        return (scored.Value, pilots);
    }

    /// <summary>Each pilot's Class R round scores, normalised group by group.</summary>
    private static decimal[][] ClassRRoundScores(Contest contest)
    {
        var groups = Groups(contest.Field, contest.GroupSize);
        var byPilot = Enumerable.Range(0, contest.Field).Select(_ => new decimal[contest.Rounds.Length]).ToArray();
        foreach (var (roundIndex, flights) in contest.Rounds.Index())
        {
            foreach (var group in groups)
            {
                var best = group.Max(i => Oracle.Raw(flights[i]));
                foreach (var i in group)
                {
                    byPilot[i][roundIndex] = Oracle.Normalised(flights[i], best);
                }
            }
        }

        return byPilot;
    }

    // NZ.7.9(f)(v): with five or more rounds flown the lowest score is discarded.
    private static decimal WithDrop(decimal[] rounds) =>
        rounds.Sum() - (rounds.Length >= 5 ? rounds.Min() : 0m);

    private const decimal SumTolerance = 0.000000000000000001m;

    // ------------------------------------------------------------ invariant 1

    [Theory]
    [InlineData(ClassR)]
    [InlineData(Ndc)]
    public void Invariant_1_flight_points_are_t_to_300_then_600_less_t_and_the_raw_score_stays_within_0_and_350(string variant)
    {
        var definition = DefinitionOf(variant);
        var task = ParameterResolver.ResolveTask(definition.Phases[0].Tasks[0], Bindings, definition.Parameters);

        // Whole seconds at the flight grain; the fractions of FlightTime go
        // through capture below, where they truncate.
        WholeSeconds.Sample(time =>
        {
            // A landing far beyond the tape isolates the flight points.
            var interpreted = FlightInterpreter.Interpret(task, 1, new Dictionary<string, MeasuredValue>
            {
                ["flightTime"] = MeasuredValue.Of(time),
                ["landingDistance"] = MeasuredValue.Of(100m),
                ["touchedByPerson"] = MeasuredValue.Of(false),
                ["landedWithin75m"] = MeasuredValue.Of(true),
            });

            interpreted.Score.Should().Be(Oracle.FlightPoints(time), $"{variant}: {time} s");
        });

        AnyFlight.Where(f => f.Scope != PenaltyScope.TaskRound).Array[1, 6].Sample(flights =>
        {
            var (group, keys) = ScoreOneGroup(definition, flights);

            foreach (var (flight, key) in flights.Zip(keys))
            {
                var raw = group.PreNormalisationScores[key];
                raw.Should().Be(Oracle.Raw(flight), $"{variant}: {flight}");
                raw.Should().BeInRange(0m, 350m);
            }
        });
    }

    // ------------------------------------------------------------ invariant 2

    [Theory]
    [InlineData(ClassR)]
    [InlineData(Ndc)]
    public void Invariant_2_landing_points_step_down_by_5_per_metre_rounded_up_and_exact_0_scores_0(string variant)
    {
        var definition = DefinitionOf(variant);
        decimal Landing(decimal distance)
        {
            var (group, keys) = ScoreOneGroup(definition, [new Flight(100m, distance)]);
            return group.PreNormalisationScores[keys[0]] - 100m;
        }

        Landing(0m).Should().Be(0m, "exactly 0 m is the paper beyond-the-tape entry");
        Landing(0.01m).Should().Be(50m);

        (from first in AnyDistance.Where(d => d > 0m)
         from second in AnyDistance.Where(d => d > 0m)
         select (near: Math.Min(first, second), far: Math.Max(first, second)))
        .Sample(t =>
        {
            var near = Landing(t.near);
            var far = Landing(t.far);

            new[] { near, far }.Should().OnlyContain(p => p >= 0m && p <= 50m && p % 5m == 0m);
            near.Should().BeGreaterThanOrEqualTo(far, $"{t.near} m is no further than {t.far} m");
            near.Should().Be(Landing(Math.Ceiling(t.near)), $"{t.near} m reads as the next full metre");
            near.Should().Be(Oracle.LandingTable(t.near), $"{variant}: {t.near} m");
            far.Should().Be(Oracle.LandingTable(t.far), $"{variant}: {t.far} m");
        });
    }

    // ------------------------------------------------------------ invariant 3

    [Theory]
    [InlineData(ClassR)]
    [InlineData(Ndc)]
    public void Invariant_3_a_330_second_flight_or_a_touched_model_keeps_flight_points_and_earns_no_landing(string variant)
    {
        var definition = DefinitionOf(variant);
        var time = Gen.OneOf(
            FlightTime, Gen.OneOfConst(329m, 329.99m, 330m, 330.01m, 331m));
        var onTape = Gen.Int[1, 1000].Select(i => i / 100m);

        (from t in time
         from distance in onTape
         from touched in Gen.Bool
         from recorded in Gen.Bool
         select new Flight(t, distance, touched, FlagsRecorded: recorded))
        .Sample(flight =>
        {
            var (group, keys) = ScoreOneGroup(definition, [flight]);

            var forfeited = Math.Floor(flight.Time) >= 330m || flight.Touched;
            var flightPoints = Oracle.FlightPoints(flight.Time);
            var expected = Math.Max(0m, flightPoints + (forfeited ? 0m : Oracle.LandingTable(flight.Distance)));
            group.PreNormalisationScores[keys[0]].Should().Be(expected, $"{variant}: {flight}");
        });
    }

    // ------------------------------------------------------------ invariant 4

    private enum Annulment { OutsideField, LaunchedLate, LostPart, BeyondSeventyFiveMetres }

    [Theory]
    [InlineData(ClassR)]
    [InlineData(Ndc)]
    public void Invariant_4_outside_the_field_launched_late_a_lost_part_or_beyond_75m_scores_0_for_that_round(string variant)
    {
        var definition = DefinitionOf(variant);

        // Four pilots, two rounds: pilot 0's first flight is annulled by one
        // cause, recorded at entry, flight or task-round scope; every other
        // flight, pilot 0's second included, scores as flown.
        (from annulment in Gen.OneOfConst(
             Annulment.OutsideField, Annulment.LaunchedLate, Annulment.LostPart, Annulment.BeyondSeventyFiveMetres)
         from scope in AnyScope
         from flights in CleanFlight.Array[4].Array[2]
         from time in Gen.Int[100, 300]
         select (annulment, scope, flights, time))
        .Sample(
            t =>
            {
                var subject = new Flight(t.time, 0.5m);
                var annulled = t.annulment switch
                {
                    Annulment.OutsideField => subject with { Cause = Cause.LandedOutsideFieldBounds, Scope = t.scope },
                    Annulment.LaunchedLate => subject with { Cause = Cause.LaunchOutsideBuzzerWindow, Scope = t.scope },
                    Annulment.LostPart => subject with { Cause = Cause.LostPart, Scope = t.scope },
                    _ => subject with { Within75 = false, Distance = 80m },
                };
                var contest = new Contest(4, 4,
                    [
                        [annulled, .. t.flights[0].Skip(1)],
                        [subject, .. t.flights[1].Skip(1)],
                    ]);

                var (result, pilots) = ScoreContest(definition, contest);

                var expected = variant == ClassR
                    ? ClassRRoundScores(contest).Select(r => r.Sum()).ToArray()
                    : [.. Enumerable.Range(0, 4).Select(i => contest.Rounds.Sum(r => Oracle.Raw(r[i])))];
                foreach (var (i, pilot) in pilots.Index())
                {
                    result.Scores[pilot.ToString()].Score.Should().BeApproximately(
                        expected[i], SumTolerance, $"{variant} {t.annulment} at {t.scope}: pilot {i}");
                }
            },
            iter: 200);
    }

    // ------------------------------------------------------------ invariant 5

    [Fact]
    public void Invariant_5_class_R_scores_1000_times_own_over_best_in_that_order_unrounded()
    {
        var definition = SeedNzREres2M.Definition;

        // Groups of one to 65 pilots, mixing clean flights, annulled ones,
        // pilots with nothing recorded, and groups where every raw score is 0.
        var noScore = Gen.OneOfConst(
            new Flight(0m, 100m), new Flight(600m, 100m), new Flight(200m, 1m, Within75: false), null,
            new Flight(200m, 1m, Cause: Cause.LostPart));
        var anyPilot = Gen.Frequency(
            (6, AnyFlight.Where(f => f.Scope != PenaltyScope.TaskRound).Select(Flight? (f) => f)),
            (1, noScore));
        var group = Gen.OneOf(anyPilot.Array[1, 8], anyPilot.Array[65], noScore.Array[2, 6]);

        group.Sample(
            flights =>
            {
                var (scored, keys) = ScoreOneGroup(definition, flights);

                var best = flights.Max(f => f is null ? 0m : Oracle.Raw(f));
                foreach (var (flight, key) in flights.Zip(keys))
                {
                    var expected = flight is null ? 0m : Oracle.Normalised(flight, best);
                    scored.Results[key].RawScore.Should().Be(expected, $"best {best}: {flight}");
                }
            },
            iter: 300);
    }

    // ------------------------------------------------------------ invariant 6

    [Fact]
    public void Invariant_6_class_R_drops_nothing_below_five_rounds_and_exactly_one_lowest_from_five()
    {
        var definition = SeedNzREres2M.Definition;
        var rounds = Gen.OneOf(Gen.Int[1, 8], Gen.OneOfConst(4, 5, 16));

        // Tying flights make a pilot's lowest score repeat across rounds, where
        // one of the equal cells goes and the others stay.
        Gen.OneOf(ContestOf(rounds, AnyFlight), ContestOf(rounds, TyingFlight))
        .Sample(
            contest =>
            {
                var (result, pilots) = ScoreContest(definition, contest);
                var roundScores = ClassRRoundScores(contest);

                foreach (var (i, pilot) in pilots.Index())
                {
                    var score = result.Scores[pilot.ToString()];
                    score.PreDropScore.Should().BeApproximately(roundScores[i].Sum(), SumTolerance);
                    score.Score.Should().BeApproximately(
                        WithDrop(roundScores[i]), SumTolerance,
                        $"pilot {i} flew {contest.Rounds.Length} rounds: {string.Join(", ", roundScores[i])}");
                }
            },
            iter: 60);
    }

    // ------------------------------------------------------------ invariant 7

    [Fact]
    public void Invariant_7_an_NDC_total_is_the_sum_of_the_four_raw_scores_whoever_else_flew()
    {
        var definition = SeedNzRNdc.Definition;

        ContestOf(Gen.Const(4), AnyFlight).Sample(
            contest =>
            {
                var (result, pilots) = ScoreContest(definition, contest);

                foreach (var (i, pilot) in pilots.Index())
                {
                    var own = contest.Rounds.Sum(r => Oracle.Raw(r[i]));
                    result.Scores[pilot.ToString()].Score.Should().Be(own, $"pilot {i}");
                    result.Scores[pilot.ToString()].PreDropScore.Should().Be(own, "NDC drops no round");
                }
            },
            iter: 60);
    }

    [Fact]
    public void Invariant_7_four_perfect_NDC_rounds_total_1400()
    {
        // NZ.7.9(j)(iv)-(v): at most 350 a round and 1400 for the competition.
        var contest = new Contest(2, 2,
            [.. Enumerable.Repeat(ImmutableArray.Create(new Flight(300m, 0.5m), new Flight(120m, 100m)), 4)]);

        var (result, pilots) = ScoreContest(SeedNzRNdc.Definition, contest);

        result.Scores[pilots[0].ToString()].Score.Should().Be(1400m);
        result.Scores[pilots[1].ToString()].Score.Should().Be(480m);
    }

    // ------------------------------------------------------------ invariant 8

    [Theory]
    [InlineData(ClassR)]
    [InlineData(Ndc)]
    public void Invariant_8_no_total_is_negative_equal_totals_share_a_place_and_no_tie_break_pends(string variant)
    {
        var definition = DefinitionOf(variant);
        var rounds = variant == ClassR ? Gen.Int[4, 8] : Gen.Const(4);

        // Few distinct scores force equal totals, including Class R pairs level
        // after the drop but not before it. Deductions of 100 and 100000 take
        // some totals to and past zero.
        (from contest in ContestOf(rounds, TyingFlight)
         from deducted in Gen.Int[0, 11].Array[0, 4]
         from points in Gen.OneOfConst(100m, 100_000m)
         select (contest, deducted, points))
        .Sample(
            t =>
            {
                var deductions = t.deducted
                    .Where(i => i < t.contest.Field)
                    .Distinct()
                    .ToDictionary(i => i, _ => t.points);

                var (result, pilots) = ScoreContest(definition, t.contest, deductions);

                var roundScores = variant == ClassR
                    ? ClassRRoundScores(t.contest)
                    : [.. Enumerable.Range(0, t.contest.Field)
                        .Select(i => t.contest.Rounds.Select(r => Oracle.Raw(r[i])).ToArray())];
                var expected = Enumerable.Range(0, t.contest.Field)
                    .Select(i => Math.Max(
                        0m,
                        (variant == ClassR ? WithDrop(roundScores[i]) : roundScores[i].Sum())
                        - deductions.GetValueOrDefault(i)))
                    .ToArray();

                foreach (var (i, pilot) in pilots.Index())
                {
                    result.Scores[pilot.ToString()].Score.Should().Be(expected[i], $"pilot {i}");
                    result.Scores[pilot.ToString()].Score.Should().BeGreaterThanOrEqualTo(0m);
                    result.Placings[pilot.ToString()].Should().Be(
                        1 + expected.Count(other => other > expected[i]), $"pilot {i} on {expected[i]}");
                }

                result.PendingTieBreaks.Should().BeEmpty("ties stand as equal places");
            },
            iter: 100);
    }

    // ------------------------------------------------------------ invariant 9

    [Fact]
    public void Invariant_9_a_class_R_group_of_2_or_3_warns_once_each_and_a_group_of_1_is_refused()
    {
        (ClassDefinition Definition, bool HasMinimum)[] variants =
            [(SeedNzREres2M.Definition, true), (SeedNzRNdc.Definition, false)];

        // Group sizes 2 to 8 (so short, exact and large groups mix), up to 64
        // pilots and 16 rounds, the short groups moving position between
        // rounds; optionally one group of a single pilot anywhere.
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

                foreach (var (definition, hasMinimum) in variants)
                {
                    var (competition, pilots) = Adopt(definition, sizes.Sum());
                    var rounds = Enumerable.Range(0, hasMinimum ? t.rounds : 4)
                        .Select(r => r % 2 == 0 ? sizes : [.. Enumerable.Reverse(sizes)])
                        .ToList();
                    var prescribed = rounds
                        .Select(round =>
                        {
                            var skip = 0;
                            var groups = new List<PrescribedGroup>();
                            foreach (var size in round)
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
                        continue;
                    }

                    result.IsSuccess.Should().BeTrue($"a short group is never refused: {result.Code} {result.Message}");
                    var shortGroups = rounds
                        .Index()
                        .SelectMany(r => r.Item.Index()
                            .Where(g => hasMinimum && g.Item < 4)
                            .Select(g => (Round: r.Index + 1, Group: g.Index + 1, Size: g.Item)))
                        .ToList();
                    result.Value.Warnings.Should().Equal(result.Advisories);
                    // A whole field under 4 also carries the schedule's own
                    // field-level advisory; no other advisory is ever raised.
                    result.Advisories
                        .Where(a => a.Code != "prescribeDraw.groupBelowClassMinimum")
                        .Should().OnlyContain(a => hasMinimum && pilots.Length < 4 && a.Code == "prescribeDraw.fieldTooSmall");
                    var groupWarnings = result.Advisories
                        .Where(a => a.Code == "prescribeDraw.groupBelowClassMinimum")
                        .ToList();
                    groupWarnings.Should().HaveCount(shortGroups.Count);
                    foreach (var (warning, expected) in groupWarnings.Zip(shortGroups))
                    {
                        warning.Message.Should().StartWith($"Round {expected.Round}, group {expected.Group}:");
                        warning.Message.Should().Contain($"{expected.Size} member(s)");
                        warning.Message.Should().Contain("(4)");
                    }
                }
            },
            iter: 100);
    }
}
