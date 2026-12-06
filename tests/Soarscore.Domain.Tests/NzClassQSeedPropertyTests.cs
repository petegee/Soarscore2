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
/// The NZ Class Q (F5K) standard-format seed, driven through the public draw,
/// capture, scoring and finalisation surface. Every expected value comes from
/// <see cref="Oracle"/>, which states NZ.7.8 in words of its own.
/// </summary>
public class NzClassQSeedPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);

    private static ClassDefinition Definition => SeedNzQf5K.Definition;

    private static readonly Dictionary<string, MeasuredValue> OrganiserValues = new()
    {
        ["minPerGroup"] = MeasuredValue.Of(2m),
        ["flyoffSize"] = MeasuredValue.Of(4m),
        ["flyoffMinRounds"] = MeasuredValue.Of(1m),
    };

    private static readonly string[] TaskCodes = ["A", "B", "C", "D", "E"];

    // ------------------------------------------------------------ the oracle

    private sealed record Flight(
        decimal Time, decimal Altitude = 60m, bool Outside = false, decimal Target = 30m,
        bool Late = false, bool EarlyLaunch = false, bool Touched = false);

    private static class Oracle
    {
        // NZ.7.8(hh)(v)-(vii): free within 2 m of 60 m; 1 s a metre from 2 m to
        // 6 m; 2 s a metre beyond; a bonus below the height, a penalty above.
        public static decimal LaunchAdjustment(decimal altitude)
        {
            var off = Math.Abs(altitude - 60m);
            var seconds = Math.Max(Math.Min(off, 6m) - 2m, 0m) + (2m * Math.Max(off - 6m, 0m));
            return altitude > 60m ? -seconds : seconds;
        }

        // NZ.7.8(ll)(ii), (v): first start free, second 10 s, third 20 s.
        private static decimal StartPenalty(int start) => start switch { 1 => 0m, 2 => -10m, _ => -20m };

        // NZ.7.8(ll)(i), (iv): 1, 2, 3 and 4 minutes; 3, 3 and 4 minutes.
        private static decimal[] Targets(string task) => task == "A" ? [240m, 180m, 120m, 60m] : [240m, 180m, 180m];

        // NZ.7.8(w)(ii) completed seconds; (cc)(ii) whole-second result; (c)(iv) never negative.
        public static decimal TaskResult(string task, IReadOnlyList<Flight> flights)
        {
            var times = flights.Select(f => Math.Floor(f.Time)).ToList();
            var adjustments = flights.Sum(f => LaunchAdjustment(f.Altitude));
            var total = task switch
            {
                // The longest flight takes the longest target; 585 s at most.
                "A" or "D" => Math.Min(585m, times.OrderDescending().Zip(Targets(task), Math.Min).Sum()) + adjustments,
                "B" => Math.Min(times[^1], 300m) + LaunchAdjustment(flights[^1].Altitude) + StartPenalty(flights.Count),
                "C" => times.Sum(t => Math.Min(t, 240m)) + adjustments,
                "E" => flights.Index().Sum(f =>
                    (Math.Floor(f.Item.Time) >= f.Item.Target
                        ? Math.Min(f.Item.Target, 599m) + LaunchAdjustment(f.Item.Altitude)
                        : 0m)
                    + StartPenalty(f.Index + 1)),
                _ => throw new ArgumentOutOfRangeException(nameof(task), task, null),
            };
            return Math.Floor(Math.Max(0m, total));
        }

        // NZ.7.8(cc)(iv)-(v): own over best times 1000, truncated to one decimal.
        public static decimal Normalised(decimal own, decimal best) =>
            best > 0m ? Math.Floor(own * 10000m / best) / 10m : 0m;
    }

    // ------------------------------------------------------------ generators

    private static int MaxLaunches(string task) => task == "A" ? 4 : 3;

    private static readonly Gen<decimal> WholeTime = Gen.OneOf(
        Gen.Int[0, 700].Select(i => (decimal)i),
        Gen.OneOfConst(0m, 59m, 60m, 61m, 120m, 179m, 180m, 181m, 239m, 240m, 241m, 299m, 300m, 301m, 599m));

    private static readonly Gen<decimal> AnyTime = Gen.OneOf(
        WholeTime, Gen.Int[0, 70000].Select(i => i / 100m), Gen.OneOfConst(59.99m, 180.9m, 240.99m, 585.5m));

    // Every band edge of the launch table, oversampled, and the wider range.
    private static readonly Gen<decimal> AnyAltitude = Gen.OneOf(
        Gen.Int[36, 90].Select(i => (decimal)i),
        Gen.OneOfConst(53m, 54m, 55m, 57m, 58m, 59m, 60m, 61m, 62m, 63m, 65m, 66m, 67m));

    private static readonly Gen<decimal> AnyTarget = Gen.OneOfConst(30m, 60m, 120m, 180m, 240m, 599m);

    private static readonly Gen<bool> Rarely = Gen.Int[0, 5].Select(i => i == 0);

    private static readonly Gen<Flight> CleanFlight =
        from time in AnyTime
        from altitude in AnyAltitude
        from target in AnyTarget
        select new Flight(time, altitude, Target: target);

    private static Gen<(string Task, Flight[] Flights)> TaskWith(Gen<Flight> flight) =>
        from task in Gen.OneOfConst(TaskCodes)
        from flights in flight.Array[1, MaxLaunches(task)]
        select (task, flights);

    // ------------------------------------------------------------ arrangement

    private static TaskDefinition TaskOf(ClassDefinition definition, string code)
    {
        var tasks = definition.Phases[0].Tasks;
        tasks.Select(t => t.Code).Should().Contain(code, "NZ.7.8(ll) lists tasks A to E");
        return tasks.Single(t => t.Code == code);
    }

    private static Entry FlownEntry(Entry entry, TaskDefinition task, IReadOnlyList<Flight> flights)
    {
        foreach (var (index, flight) in flights.Index())
        {
            var sequence = index + 1;
            entry = entry.Apply(new FlightOpened(sequence, Now));

            var captures = new List<(string Name, MeasuredValue Value)>();
            if (task.Metrics.Any(m => m.Name == "targetTime"))
                captures.Add(("targetTime", MeasuredValue.Of(flight.Target)));
            captures.Add(("flightTime", MeasuredValue.Of(flight.Time)));
            captures.Add(("launchAltitude", MeasuredValue.Of(flight.Altitude)));
            if (flight.Outside)
                captures.Add(("landedInLandingArea", MeasuredValue.Of(false)));
            if (flight.Late)
                captures.Add(("overflewLandingWindow", MeasuredValue.Of(true)));
            if (flight.EarlyLaunch)
                captures.Add(("launchedInWindow", MeasuredValue.Of(false)));
            if (flight.Touched)
                captures.Add(("touchedBeforeStop", MeasuredValue.Of(true)));

            foreach (var (name, value) in captures)
            {
                var captured = entry.CaptureMeasurement(sequence, name, value, Now, task.Metrics);
                captured.IsSuccess.Should().BeTrue($"{task.Code} {name}: {captured.Code} {captured.Message}");
                entry = entry.Apply(captured.Value);
            }
        }

        return entry;
    }

    /// <summary>One group of one task through the group grain; keys follow the order of <paramref name="pilots"/>.</summary>
    private static (GroupResult Group, string[] Keys) ScoreOneGroup(string code, IReadOnlyList<IReadOnlyList<Flight>> pilots)
    {
        var definition = Definition;
        var task = TaskOf(definition, code);
        var groupRef = GroupId.New();
        var keys = new List<string>();
        var entries = ImmutableDictionary<string, Entry>.Empty;
        foreach (var flights in pilots)
        {
            var pilot = CompetitorId.New();
            var entry = Entry.Create(new EntryOpened(
                EntryId.New(), CompetitionId.New(), 0, 1, 1, groupRef, pilot, ReflightRole.Original, Now));
            keys.Add(pilot.ToString());
            entries = entries.Add(pilot.ToString(), FlownEntry(entry, task, flights));
        }

        var group = ScoringService.ScoreGroup("group", task, definition, entries, OrganiserValues);
        return (group, [.. keys]);
    }

    private static decimal ResultOf(string code, IReadOnlyList<Flight> flights)
    {
        var (group, keys) = ScoreOneGroup(code, [flights]);
        return group.PreNormalisationScores[keys[0]];
    }

    private static (Competition Competition, ImmutableArray<CompetitorId> Pilots) Adopt(int field)
    {
        var definition = Definition;
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Class Q Property Comp", "Nowhere",
            new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 6), "1.0.0",
            new AdoptedRules
            {
                Definition = definition,
                SourceClassId = "content-hash-class-q",
                SourceVersion = definition.Version,
                AdoptedAt = Now,
            },
            Now));

        var pilots = Enumerable.Range(0, field).Select(_ => CompetitorId.New()).ToImmutableArray();
        foreach (var pilot in pilots)
        {
            competition = competition.Apply(competition.RegisterCompetitor(pilot, PersonId.New(), Now).Value);
        }

        foreach (var parameter in definition.Parameters.Where(p => OrganiserValues.ContainsKey(p.Name)))
        {
            var bound = competition.BindParameter(parameter.Name, OrganiserValues[parameter.Name], "cd", Now);
            bound.IsSuccess.Should().BeTrue($"{parameter.Name}: {bound.Code} {bound.Message}");
            competition = competition.Apply(bound.Value);
        }

        return (competition, pilots);
    }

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

    private static Competition Draw(
        Competition competition, ImmutableArray<CompetitorId> pilots, IReadOnlyList<string> tasks, int groupSize)
    {
        var groups = Groups(pilots.Length, groupSize);
        var drawn = competition.PrescribeDraw(
            [.. tasks.Select(task => new PrescribedRound(
                task, [.. groups.Select(g => new PrescribedGroup([.. g.Select(i => pilots[i])]))]))],
            "cd", Now);
        drawn.IsSuccess.Should().BeTrue($"rounds {string.Concat(tasks)}: {drawn.Code} {drawn.Message}");
        return competition.Apply(drawn.Value).Apply(new DrawAccepted(0, Now));
    }

    private sealed record Deduction(int Pilot, string Infraction, PenaltyScope Scope, int RoundOrdinal);

    /// <summary>One round of a contest: its task and each pilot's flights, by pilot index.</summary>
    private sealed record Round(string Task, Flight[][] Flights);

    private static (CompetitionResult Result, ImmutableArray<CompetitorId> Pilots) ScoreContest(
        int field, int groupSize, IReadOnlyList<Round> rounds, IReadOnlyList<Deduction> deductions, int? prescribed = null)
    {
        var (competition, pilots) = Adopt(field);

        // Rounds past the flown ones are drawn but never entered or completed.
        var drawn = rounds.Select(r => r.Task).Concat(Enumerable.Repeat("B", Math.Max(0, (prescribed ?? rounds.Count) - rounds.Count)));
        competition = Draw(competition, pilots, [.. drawn], groupSize);
        var definition = competition.AdoptedRules.Definition;

        var entries = new Dictionary<EntryId, Entry>();
        foreach (var round in competition.Phases[0].Rounds.ToList())
        {
            if (round.Ordinal > rounds.Count)
            {
                continue;
            }

            var taskRound = round.TaskRounds[0];
            var flown = rounds[round.Ordinal - 1];
            foreach (var group in taskRound.Groups)
            {
                foreach (var pilot in group.CompetitorRefs)
                {
                    var opened = competition.OpenEntry(
                        EntryId.New(), 0, round.Ordinal, taskRound.Ordinal, group.Id, pilot, ReflightRole.Original, Now);
                    opened.IsSuccess.Should().BeTrue($"{opened.Code} {opened.Message}");
                    var entry = FlownEntry(
                        Entry.Create(opened.Value), TaskOf(definition, flown.Task), flown.Flights[pilots.IndexOf(pilot)]);
                    entries[entry.Id] = entry;
                }
            }
        }

        foreach (var ordinal in Enumerable.Range(1, rounds.Count))
        {
            competition = competition.Apply(new TaskRoundCompleted(0, ordinal, 1, Now));
        }

        foreach (var deduction in deductions)
        {
            var recorded = competition.RecordPenalty(new Penalty
            {
                InfractionType = deduction.Infraction,
                Scope = deduction.Scope,
                CompetitorRef = pilots[deduction.Pilot],
                TaskRound = new TaskRoundCoordinate(0, deduction.RoundOrdinal, 1),
                By = "cd",
            });
            recorded.IsSuccess.Should().BeTrue($"{deduction}: {recorded.Code} {recorded.Message}");
            competition = competition.Apply(recorded.Value);
        }

        var scored = ScoringService.ScoreCompetition(competition, entries);
        scored.IsSuccess.Should().BeTrue($"{scored.Code} {scored.Message}");
        return (scored.Value, pilots);
    }

    private static decimal[][] RoundScores(int field, int groupSize, IReadOnlyList<Round> rounds)
    {
        var groups = Groups(field, groupSize);
        var byPilot = Enumerable.Range(0, field).Select(_ => new decimal[rounds.Count]).ToArray();
        foreach (var (index, round) in rounds.Index())
        {
            foreach (var group in groups)
            {
                var results = group.ToDictionary(i => i, i => Oracle.TaskResult(round.Task, round.Flights[i]));
                var best = results.Values.Max();
                foreach (var i in group)
                {
                    byPilot[i][index] = Oracle.Normalised(results[i], best);
                }
            }
        }

        return byPilot;
    }

    // ------------------------------------------------------------ launch adjustment

    [Fact]
    public void Launch_adjustment_at_60_m_is_free_from_58_to_62_then_1_a_metre_to_54_and_66_then_2_a_metre()
    {
        // One flight of 55 s fits under every task's maximum, so the task result
        // is 55 plus the adjustment alone. Heights 36-90 cover both outer bands.
        (from task in Gen.OneOfConst(TaskCodes)
         from altitude in AnyAltitude
         select (task, altitude))
        .Sample(t =>
        {
            // Task E credits the target, so the pilot calls the 55 s flown.
            var flight = new Flight(55m, t.altitude, Target: 55m);

            ResultOf(t.task, [flight]).Should().Be(
                55m + Oracle.LaunchAdjustment(t.altitude), $"task {t.task} launched to {t.altitude} m");
        });
    }

    // ------------------------------------------------------------ landing outside

    private static Gen<int> TimesNoTargetCanClamp(string task) => Gen.Int[0, task switch { "A" => 60, "D" => 180, _ => 320 }];

    [Fact]
    public void A_flight_landed_outside_the_launch_and_landing_area_contributes_neither_time_nor_height()
    {
        // Tasks A-E, one to the maximum launches, at least one flight outside,
        // including every flight outside and Task B's last flight outside. In A
        // and D every time is within the smallest target, so which target any
        // flight takes cannot matter.
        (from task in Gen.OneOfConst(TaskCodes)
         from count in Gen.Int[1, MaxLaunches(task)]
         from flights in (from time in TimesNoTargetCanClamp(task)
                          from altitude in AnyAltitude
                          from target in AnyTarget
                          from outside in Gen.Bool
                          select new Flight(time, altitude, outside, target)).Array[count]
         from forced in Gen.Int[0, count - 1]
         from otherTime in Gen.Int[0, 60]
         from otherAltitude in AnyAltitude
         select (task, flights, forced, otherTime, otherAltitude))
        .Sample(t =>
        {
            var flights = t.flights.Select((f, i) => i == t.forced ? f with { Outside = true } : f).ToList();

            var result = ResultOf(t.task, flights);

            var changed = flights
                .Select(f => f.Outside ? f with { Time = t.otherTime, Altitude = t.otherAltitude } : f)
                .ToList();
            result.Should().Be(
                ResultOf(t.task, changed), $"task {t.task}: what a flight outside the area flew cannot matter");

            var inside = flights.Where(f => !f.Outside).ToList();
            decimal? expected = t.task switch
            {
                "A" or "C" or "D" => Oracle.TaskResult(t.task, inside),
                "B" => flights[^1].Outside ? 0m : Oracle.TaskResult("B", flights),
                _ => inside.Count == 0 ? 0m : null,
            };
            if (expected is { } value)
                result.Should().Be(value, $"task {t.task}: {string.Join("; ", flights)}");
        });
    }

    // ------------------------------------------------------------ task result

    [Fact]
    public void A_task_result_is_a_whole_number_and_never_negative()
    {
        // All tasks; fractional times; launches far above 60 m on short flights,
        // so sums go below zero; every zeroing flag.
        var flight =
            from clean in CleanFlight
            from high in Rarely
            from outside in Rarely
            from late in Rarely
            from early in Rarely
            from touched in Rarely
            select clean with
            {
                Altitude = high ? 150m : clean.Altitude,
                Outside = outside,
                Late = late,
                EarlyLaunch = early,
                Touched = touched,
            };

        TaskWith(flight).Sample(t =>
        {
            var result = ResultOf(t.Task, t.Flights);

            result.Should().BeGreaterThanOrEqualTo(0m, $"task {t.Task}");
            (result % 1m).Should().Be(0m, $"task {t.Task}: {string.Join("; ", t.Flights.AsEnumerable())}");
        });

        // Completed seconds per flight: 10.9 s and 10.9 s are 20, not 21.
        (from times in Gen.Int[0, 23999].Select(i => i / 100m).Array[1, 3]
         select times.Select(time => new Flight(time)).ToArray())
        .Sample(flights =>
            ResultOf("C", flights).Should().Be(
                Oracle.TaskResult("C", flights), string.Join("; ", flights.AsEnumerable())));
    }

    // ------------------------------------------------------------ normalisation

    [Fact]
    public void A_normalised_score_is_truncated_to_one_decimal_and_a_scoring_groups_best_is_1000()
    {
        // Groups of 1 to 65, ratios with long decimal tails, ties at the top,
        // and groups where every result is 0.
        var zero = Gen.Const<Flight[]>([new Flight(0m)]);
        var flights = CleanFlight.Array[1, 3];
        var pilot = Gen.Frequency((6, flights), (1, zero));

        (from task in Gen.OneOfConst(TaskCodes)
         from pilots in Gen.OneOf(pilot.Array[1, 8], pilot.Array[65], zero.Array[2, 5])
         select (task, pilots))
        .Sample(
            t =>
            {
                var (group, keys) = ScoreOneGroup(t.task, t.pilots);

                var results = t.pilots.Select(f => Oracle.TaskResult(t.task, f)).ToList();
                var best = results.Max();
                var scores = keys.Select(k => group.Results[k].RawScore).ToList();
                scores.Should().Equal(results.Select(r => Oracle.Normalised(r, best)), $"task {t.task}, best {best}");
                if (best > 0m)
                    scores.Max().Should().Be(1000m);
            },
            iter: 150);
    }

    // ------------------------------------------------------------ drop and penalties

    private static readonly string[] SafetyInfractions =
        ["safetyAreaObjectContact", "safetyAreaPersonContact", "personContactOutsideSafetyArea"];

    private static decimal SafetyPoints(string infraction) => infraction == "safetyAreaPersonContact" ? 300m : 100m;

    private static readonly Gen<Flight> ContestFlight =
        from time in Gen.OneOfConst(0m, 45m, 59m, 120m, 181m, 240m, 300m, 420m)
        from altitude in Gen.OneOfConst(51m, 58m, 60m, 63m, 70m)
        from target in Gen.OneOfConst(30m, 120m, 240m)
        select new Flight(time, altitude, Target: target);

    private static Gen<Round> RoundOf(int field) =>
        from task in Gen.OneOfConst(TaskCodes)
        from flights in ContestFlight.Array[1, MaxLaunches(task)].Array[field]
        select new Round(task, flights);

    [Fact]
    public void Five_or_fewer_rounds_sum_all_scores_six_or_more_drop_the_lowest_and_safety_deductions_always_come_off()
    {
        // Fields of 2 to 12 and of 65, 1 to 16 rounds with 5 and 6 oversampled,
        // tasks repeating freely; one to three safety deductions on some pilots, on
        // distinct rounds (their lowest included) or against the competition, on
        // totals that they take to and below zero.
        (from field in Gen.OneOf(Gen.Int[2, 12], Gen.Int[2, 12], Gen.Const(65))
         from groupSize in Gen.OneOf(Gen.Int[2, 8], Gen.Const(65))
         from count in Gen.OneOf(Gen.Int[1, 8], Gen.OneOfConst(5, 6, 16))
         from rounds in RoundOf(field).Array[count]
         from idle in Gen.Bool
         from deductions in
             (from pilot in Gen.Int[0, field - 1]
              from infraction in Gen.OneOfConst(SafetyInfractions)
              from scope in Gen.OneOfConst(PenaltyScope.TaskRound, PenaltyScope.Competition)
              from round in Gen.Int[0, count]
              select (pilot, infraction, scope, round)).Array[0, 12]
         select (field, groupSize, rounds, idle, deductions))
        .Sample(
            t =>
            {
                // An idle first pilot scores nothing, so a deduction meets a zero total.
                var rounds = t.idle
                    ? [.. t.rounds.Select(r => r with { Flights = [.. r.Flights.Select((f, i) => i == 0 ? [new Flight(0m)] : f)] })]
                    : t.rounds;
                var scores = RoundScores(t.field, t.groupSize, rounds);

                // Round 0 stands for the pilot's own lowest round.
                var deductions = t.deductions
                    .Select(d => new Deduction(
                        d.pilot, d.infraction, d.scope,
                        d.round > 0 ? d.round : Array.IndexOf(scores[d.pilot], scores[d.pilot].Min()) + 1))
                    .DistinctBy(d => (d.Pilot, d.RoundOrdinal))
                    .GroupBy(d => d.Pilot)
                    .SelectMany(g => g.Take(3))
                    .ToList();

                var (result, pilots) = ScoreContest(t.field, t.groupSize, rounds, deductions);

                foreach (var (i, pilot) in pilots.Index())
                {
                    var kept = scores[i].Sum() - (rounds.Length >= 6 ? scores[i].Min() : 0m);
                    var off = deductions.Where(d => d.Pilot == i).Sum(d => SafetyPoints(d.Infraction));
                    result.Scores[pilot.ToString()].Score.Should().Be(
                        Math.Max(0m, kept - off),
                        $"pilot {i}, {rounds.Length} rounds {string.Join(", ", scores[i])}, deducted {off}");
                }
            },
            iter: 40);
    }

    [Fact]
    public void The_drop_counts_rounds_flown_not_rounds_prescribed()
    {
        // 8, 10 and 16 rounds prescribed, 1 to 16 flown with 5 and 6 oversampled:
        // one score drops once six rounds are flown, however many were drawn.
        (from prescribed in Gen.OneOfConst(8, 10, 16)
         from flown in Gen.OneOf(Gen.Int[1, prescribed], Gen.OneOfConst(5, 6))
         from rounds in RoundOf(3).Array[flown]
         select (prescribed, rounds))
        .Sample(
            t =>
            {
                var scores = RoundScores(3, 3, t.rounds);

                var (result, pilots) = ScoreContest(3, 3, t.rounds, [], t.prescribed);

                foreach (var (i, pilot) in pilots.Index())
                {
                    var kept = scores[i].Sum() - (t.rounds.Length >= 6 ? scores[i].Min() : 0m);
                    result.Scores[pilot.ToString()].Score.Should().Be(
                        kept, $"pilot {i}: {t.rounds.Length} of {t.prescribed} rounds flown");
                }
            },
            iter: 40);
    }

    [Fact]
    public void A_safety_deduction_cannot_be_recorded_against_a_flight()
    {
        (from infraction in Gen.OneOfConst(SafetyInfractions)
         from task in Gen.OneOfConst("A", "B", "C", "E")
         from scope in Gen.OneOfConst(PenaltyScope.Flight, PenaltyScope.Entry)
         select (infraction, task, scope))
        .Sample(
            t =>
            {
                var definition = Definition;
                var entry = FlownEntry(
                    Entry.Create(new EntryOpened(
                        EntryId.New(), CompetitionId.New(), 0, 1, 1, GroupId.New(), CompetitorId.New(),
                        ReflightRole.Original, Now)),
                    TaskOf(definition, t.task),
                    [new Flight(100m)]);

                var recorded = entry.RecordPenalty(
                    new Penalty
                    {
                        InfractionType = t.infraction,
                        Scope = t.scope,
                        FlightSequence = t.scope == PenaltyScope.Flight ? 1 : null,
                    },
                    definition.Penalties);

                recorded.IsFailure.Should().BeTrue(
                    $"{t.infraction} is deducted from the final score, so a dropped round must not remove it ({t.scope})");
                recorded.Code.Should().Be("recordPenalty.scopeNotAllowed");
            },
            iter: 50);
    }

    // ------------------------------------------------------------ tasks A and D

    [Fact]
    public void In_tasks_A_and_D_the_longest_flight_takes_the_longest_target_and_flight_time_caps_at_585()
    {
        // No flight is zeroed. Fewer flights than targets, equal times, times on
        // and past each target, totals either side of 585 s, any flying order.
        var longFlight =
            from time in Gen.OneOfConst(180m, 190m, 235m, 240m, 300m)
            from altitude in AnyAltitude
            select new Flight(time, altitude);

        (from task in Gen.OneOfConst("A", "D")
         from flights in Gen.OneOf(CleanFlight, longFlight).Array[1, MaxLaunches(task)]
         from order in Gen.Int[0, 1000].Array[flights.Length]
         select (task, flights, order))
        .Sample(t =>
        {
            var expected = Oracle.TaskResult(t.task, t.flights);
            var reordered = t.flights.Zip(t.order).OrderBy(p => p.Second).Select(p => p.First).ToList();

            ResultOf(t.task, t.flights).Should().Be(
                expected, $"task {t.task}: {string.Join("; ", t.flights.AsEnumerable())}");
            ResultOf(t.task, reordered).Should().Be(expected, $"task {t.task} flown in another order");
        });
    }

    [Fact]
    public void The_rule_books_task_D_example_totals_499()
    {
        // NZ.7.8(ll)(iv) example: 145 s at 56 m, 160 s at 70 m and 205 s at 63 m give 147 + 148 + 204.
        ResultOf("D", [new Flight(145m, 56m), new Flight(160m, 70m), new Flight(205m, 63m)]).Should().Be(499m);
    }

    // ------------------------------------------------------------ validity

    private enum Outcome { Drawn, Complete, Annulled }

    private static readonly string[] TwoTasks = ["A", "B"];

    private static readonly string[] ThreeTasks = ["C", "D", "E"];

    [Fact]
    public void Finalising_is_refused_while_fewer_than_three_rounds_of_three_different_tasks_are_fully_flown()
    {
        // 1 to 8 rounds and 16, tasks repeating (often only two distinct, so
        // the task gate bites with enough rounds), each round drawn, complete
        // or annulled.
        (from count in Gen.OneOf(Gen.Int[1, 8], Gen.Const(16))
         from pool in Gen.OneOfConst(TwoTasks, ThreeTasks, TaskCodes)
         from tasks in Gen.OneOfConst(pool).Array[count]
         from outcomes in Gen.OneOfConst(Outcome.Complete, Outcome.Complete, Outcome.Drawn, Outcome.Annulled).Array[count]
         select (tasks, outcomes))
        .Sample(
            t =>
            {
                var (competition, pilots) = Adopt(3);
                competition = Draw(competition, pilots, t.tasks, 3);
                foreach (var (index, outcome) in t.outcomes.Index())
                {
                    competition = outcome switch
                    {
                        Outcome.Complete => competition.Apply(new TaskRoundCompleted(0, index + 1, 1, Now)),
                        Outcome.Annulled => competition.Apply(new TaskRoundAnnulled(0, index + 1, 1, "weather", Now)),
                        _ => competition,
                    };
                }

                var flown = t.tasks.Zip(t.outcomes).Where(r => r.Second == Outcome.Complete).Select(r => r.First).ToList();
                var result = competition.Finalise(
                    [new DeclaredResult { CompetitorRef = pilots[0], Aggregate = 1000m, Placing = 1, Promoted = false }],
                    [], "CD", Now);

                var valid = flown.Count >= 3 && flown.Distinct().Count() >= 3;
                result.IsSuccess.Should().Be(
                    valid, $"flown {string.Concat(flown)}: {(result.IsFailure ? result.Code : "finalised")}");
                if (flown.Count < 3)
                    result.Code.Should().Be("finalise.notEnoughRounds");
                else if (!valid)
                    result.Code.Should().Be("finalise.notEnoughTasks");
            },
            iter: 150);
    }

    // ------------------------------------------------------------ ties

    // A pacer flies 300 s every round, so against it these times normalise to
    // 0, 250, 500, 800 and 900 exactly.
    private static readonly Gen<int> Level = Gen.OneOfConst(0, 75, 150, 240, 270);

    private static Gen<(int[][] Pilots, int Penalised)> TyingField(int rounds) =>
        from shared in Gen.OneOfConst(150, 240, 270).Array[rounds - 1]
        from lows in Gen.OneOfConst(0, 75, 150).Array[2, 6]
        from orders in Gen.Int[0, 1000].Array[rounds].Array[lows.Length]
        from others in Gen.OneOf(Level.Array[rounds].Array[0, 4], Level.Array[rounds].Array[58])
        from penalise in Gen.Bool
        let contenders = lows.Zip(orders)
            .Select(c => shared.Append(c.First).Zip(c.Second).OrderBy(p => p.Second).Select(p => p.First).ToArray())
            .ToArray()
        // A penalised contender flies one round 100 points better and has 100
        // deducted: level on total with the others again.
        let penalised = penalise ? Array.IndexOf(contenders[0], 240) : -1
        select (
            (int[][])
            [
                [.. Enumerable.Repeat(300, rounds)],
                .. contenders.Select((c, i) =>
                    i == 0 && penalised >= 0 ? [.. c.Select((v, r) => r == penalised ? 270 : v)] : c),
                .. others,
            ],
            penalised >= 0 ? 1 : -1);

    [Fact]
    public void Pilots_level_on_total_rank_by_the_better_dropped_score_and_otherwise_await_a_tie_break_fly_off()
    {
        // 3 to 8 rounds and 16: below six nothing is dropped. Contenders share
        // all but their lowest round, flown in any order, so pairs are level on
        // total with equal or different dropped scores; some carry a deduction;
        // the field reaches 65.
        (from rounds in Gen.OneOfConst(3, 4, 5, 6, 7, 8, 16)
         from field in TyingField(rounds)
         select (rounds, field))
        .Sample(
            t =>
            {
                var (times, penalised) = t.field;
                var contest = Enumerable.Range(0, t.rounds)
                    .Select(r => new Round("B", [.. times.Select(Flight[] (p) => [new(p[r])])]))
                    .ToList();
                List<Deduction> deductions = penalised < 0
                    ? []
                    : [new Deduction(penalised, "safetyAreaObjectContact", PenaltyScope.Competition, 1)];

                var (result, pilots) = ScoreContest(times.Length, times.Length, contest, deductions);

                var standing = times.Select((rounds, i) =>
                {
                    var scores = rounds.Select(time => time * 1000m / 300m).ToList();
                    var dropped = t.rounds >= 6 ? scores.Min() : 0m;
                    var total = Math.Max(0m, scores.Sum() - dropped - (i == penalised ? 100m : 0m));
                    return (Total: total, Dropped: dropped);
                }).ToList();

                foreach (var (i, pilot) in pilots.Index())
                {
                    result.Scores[pilot.ToString()].Score.Should().Be(standing[i].Total, $"pilot {i}");
                    result.Placings[pilot.ToString()].Should().Be(
                        1 + standing.Count(o => o.CompareTo(standing[i]) > 0),
                        $"pilot {i} on {standing[i].Total}, dropped {standing[i].Dropped}");
                }

                var awaiting = standing.Index()
                    .GroupBy(s => s.Item)
                    .Where(g => g.Count() > 1)
                    .Select(g => string.Join(',', g.Select(s => pilots[s.Index].ToString()).Order()))
                    .ToList();
                result.PendingTieBreaks.Select(p => string.Join(',', p.CompetitorRefs.Order()))
                    .Should().BeEquivalentTo(awaiting);
                result.PendingTieBreaks.Should().OnlyContain(p => p.Directive is TieBreakFlyoff);
            },
            iter: 100);
    }

    // ------------------------------------------------------------ the fly-off

    [Fact]
    public void The_published_definition_declares_an_organiser_sized_fly_off_that_replaces_the_preliminary()
    {
        var definition = Definition;

        definition.Phases.Select(p => p.Type).Should().Equal(PhaseType.Preliminary, PhaseType.Flyoff);
        // NZ.7.8(ff)(ii): earlier points and penalties are not considered.
        definition.FinalRanking.Should().Be(FinalRankingKind.LastPhaseReplaces);
        definition.Parameters.Select(p => p.Name).Should().Contain(["flyoffSize", "flyoffMinRounds"]);
        var flyoff = definition.Phases[1];
        flyoff.Promotion.Should().NotBeNull();
        flyoff.Promotion!.TopN.Should().Be(NumberOrParam.Param("flyoffSize"));
        flyoff.Promotion.CarryPenalties.Should().Be((FlagOrParam)false);
        flyoff.Validity.MinRounds.Should().Be(NumberOrParam.Param("flyoffMinRounds"));
        flyoff.Drops.Should().BeEmpty();
        flyoff.TieBreaks.Should().NotContain(d => d is BestDroppedScore);

        // Any size the organiser names is accepted.
        Gen.Int[1, 65].Sample(size =>
        {
            var (competition, _) = Adopt(2);

            var bound = competition.BindParameter("flyoffSize", MeasuredValue.Of(size), "cd", Now);

            bound.IsSuccess.Should().BeTrue($"{size}: {bound.Code} {bound.Message}");
        });
    }
}
