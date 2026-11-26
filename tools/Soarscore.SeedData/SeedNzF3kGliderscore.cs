// NZ F3K — RC Hand-Launch Gliders, GliderScore task table
// Rule refs: FAI Sporting Code Volume F3 Soaring 2025 ed.2 (F3K.x) for every
//            task whose arithmetic is FAI's.
//
// NZ club practice as GliderScore implements it, not a rulebook class: its task
// codes are GliderScore's (A(1), B(2), C(3) ...). Each task is the FAI F3K task of
// that letter with the window, cap or launch count GliderScore states, written as
// a literal. Two tasks are GliderScore's own: the ladder D and the five-flight
// poker E. Everything else (metrics, penalties, reflight, normalisation, drop,
// tie-breaks) is carried from the FAI F3K class; GliderScore's own settings for
// these are per-competition and may differ.
// Not carried: the user tasks U10 and U15, and the no-task placeholder X.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedNzF3KGliderscore
{
    private static ImmutableArray<MetricDefinition> FlightMetrics =>
    [
        Metric.Number("flightTime", "s", RoundingMode.Truncate, 0.1m, duration: true),  // F3K.7 flight time is recorded to 0.1 s, truncated
        Metric.Flag("landedWithinWindow", whenNotRecorded: true),  // F3K.9.3 a model landing after the 30 s landing window scores zero
        Metric.Flag("launchedInWorkingTime", whenNotRecorded: true),  // F3K.7 a launch before the working time scores zero
    ];

    // ---- base tasks: the FAI F3K tasks, arithmetic only ---------------------

    private static TaskDefinition Fixed(TaskDefinition task, decimal window, int? launches = null) => task with
    {
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = window, MaxLaunches = launches },
    };

    private static TaskDefinition TaskA => new()
    {
        Code = "A",
        Name = "Last flight",  // F3K.11.1 only the last flight counts
        Metrics = FlightMetrics,
        Flights = new LastFlight(),
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
        // F3K.9.1 says a group has at least 5 competitors; Should records NZ club practice
        // (GliderScore flew smaller groups; a smaller group warns, not refuses), not the rule.
        Group = new() { MinPerGroup = 5, MinEnforcement = MinEnforcement.Should },
        Normalise = new()
        {
            Direction = NormalisationDirection.HigherIsBetter,
            WinnerScore = 1000,
            Round = new(RoundingMode.HalfUp, 0.1m),  // F3K.9.1 normalised scores round to 0.1 point
        },
        // A late-landing or early-launched flight scores zero without being
        // deselected, so a late last flight does not promote its predecessor.
        FlightValidWhen = Predicate.All(
            Predicate.Is("landedWithinWindow", true),
            Predicate.Is("launchedInWorkingTime", true)),
        Score = [ScoreTerm.Rate("flightTime", 1, cap: 300)],  // F3K.11.1 maximum flight time is 300 s
    };

    private static TaskDefinition TaskB => TaskA with
    {
        Flights = new LastNFlights(2),  // F3K.11.2 the next-to-last and last flights count
        Score = [ScoreTerm.Rate("flightTime", 1, cap: 240)],
    };

    // The working time is the sum of the flights, so no window is class data.
    private static TaskDefinition TaskC => TaskA with
    {
        Metrics = [.. FlightMetrics, Metric.Flag("launchedOnSignal", whenNotRecorded: true)],  // F3K.11.3 a launch before or over 3 s after the signal scores zero
        Flights = new AllFlights(),
        Timing = new() { Kind = WorkingTimeKind.UntilAllFlightsComplete, PreparationTime = 60 },
        FlightValidWhen = Predicate.All(
            Predicate.Is("landedWithinWindow", true),
            Predicate.Is("launchedInWorkingTime", true),
            Predicate.Is("launchedOnSignal", true)),
        Score = [ScoreTerm.Rate("flightTime", 1, cap: 180)],  // F3K.11.3 maximum measured flight time is 180 s
    };

    private static TaskDefinition TaskD => Fixed(TaskA with { Flights = new AllFlights() }, 600, 2);  // F3K.11.4 two flights of up to 300 s each, summed

    // Poker: an achieved target credits the target, a missed one nothing.
    private static TaskDefinition TaskE => TaskA with
    {
        Metrics = [.. FlightMetrics,
                   Metric.Number("targetTime", "s", RoundingMode.Truncate, 1, declaredBeforeLaunch: true)],  // F3K.11.5 the target is announced before the first launch
        Flights = new BestNFlights { Count = 3 },  // F3K.11.5 up to three target times
        Score = [ScoreTerm.When(Predicate.GreaterThanOrEqual("flightTime", "targetTime"),
                        ScoreTerm.Rate("targetTime", 1))],  // F3K.11.5 an achieved target time is credited
    };

    private static TaskDefinition TaskBest(int count, decimal cap, int? launches = null) => Fixed(TaskA with
    {
        Flights = new BestNFlights { Count = count },
        Score = [ScoreTerm.Rate("flightTime", 1, cap: cap)],
    }, 600, launches);

    private static TaskDefinition TaskH => Fixed(TaskA with
    {
        Flights = new BestNFlights
        {
            Count = 4,
            RankByMetric = "flightTime",  // targets go to the four longest flights, so ranking by score would be circular
            Targets = TargetAssignment.AnyOrder,
            TargetValues = [60, 120, 180, 240],  // F3K.11.8 the four longest flights take 1, 2, 3 and 4 minute targets in any order
        },
        Score = [ScoreTerm.Rate("flightTime", 1)],  // the assigned target is the cap
    }, 600);

    private static TaskDefinition TaskJ => Fixed(TaskA with
    {
        Flights = new LastNFlights(3),  // F3K.11.10 the last three flights count
        Score = [ScoreTerm.Rate("flightTime", 1, cap: 180)],
    }, 600);

    // Each flight is clamped to its rung and need not reach it.
    private static TaskDefinition Ladder(int count, decimal[] targets, decimal window) => Fixed(TaskA with
    {
        Flights = new ExactlyNInOrder { Count = count, TargetValues = [.. targets] },
        Score = [ScoreTerm.Rate("flightTime", 1)],
    }, window, count);

    private static TaskDefinition OneFlight(decimal cap, decimal window) => Fixed(TaskA with
    {
        Flights = new SingleFlight(),  // F3K.11.12 a single launch, one flight
        Score = [ScoreTerm.Rate("flightTime", 1, cap: cap)],
    }, window, 1);

    // ---- the GliderScore catalogue ------------------------------------------

    private static ImmutableArray<TaskDefinition> Catalogue =>
    [
        Fixed(TaskA, 600) with { Code = "A(1)", Name = "A(1) Last flight, 5 min max, 10 min window" },
        Fixed(TaskA, 420) with { Code = "A(2)", Name = "A(2) Last flight, 5 min max, 7 min window" },
        Fixed(TaskB, 600) with { Code = "B(1)", Name = "B(1) Last 2 flights, 4 min max, 10 min window" },
        Fixed(TaskB with { Score = [ScoreTerm.Rate("flightTime", 1, cap: 180)] }, 420) with
        {
            Code = "B(2)",
            Name = "B(2) Last 2 flights, 3 min max, 7 min window",
        },
        TaskC with { Code = "C(1)", Name = "C(1) All up, last down, 3 flights", Timing = TaskC.Timing with { MaxLaunches = 3 } },
        TaskC with { Code = "C(2)", Name = "C(2) All up, last down, 4 flights", Timing = TaskC.Timing with { MaxLaunches = 4 } },
        TaskC with { Code = "C(3)", Name = "C(3) All up, last down, 5 flights", Timing = TaskC.Timing with { MaxLaunches = 5 } },

        // The ladder is GliderScore practice, not FAI: the target starts at 30 s and
        // rises 15 s each time a flight reaches it; up to seven flights score.
        Fixed(TaskA with
        {
            Flights = new LadderFlights { StartTarget = 30, Step = 15, Count = 7 },
            Score = [ScoreTerm.Rate("flightTime", 1)],
        }, 600) with { Code = "D", Name = "D Ladder, 30 s first target, 10 min window" },
        TaskD with { Code = "D(1)", Name = "D(1) Two flights, 5 min max, 10 min window" },

        // Five flights counting is GliderScore practice, not F3K.11.5 (three).
        Fixed(TaskE with { Flights = new BestNFlights { Count = 5 } }, 600) with { Code = "E", Name = "E Poker, up to 5 flights, 10 min window" },
        Fixed(TaskE, 600) with { Code = "E(1)", Name = "E(1) Poker, up to 3 flights, 10 min window" },
        Fixed(TaskE, 900) with { Code = "E(2)", Name = "E(2) Poker, up to 3 flights, 15 min window" },

        TaskBest(3, 180, 6) with { Code = "F", Name = "F 3 out of 6 flights" },  // F3K.11.6 best 3 of up to 6 flights, 180 s each
        TaskBest(5, 120) with { Code = "G", Name = "G Five longest flights" },  // F3K.11.7 the five longest flights, 120 s each
        TaskH with { Code = "H", Name = "H 1, 2, 3 and 4 minute targets, any order" },
        TaskBest(3, 200) with { Code = "I", Name = "I Three longest flights" },  // F3K.11.9 the three longest flights, 200 s each
        TaskJ with { Code = "J", Name = "J Three last flights" },
        Ladder(5, [60, 90, 120, 150, 180], 600) with { Code = "K", Name = "K Big ladder, increasing by 30 s" },  // F3K.11.11 five flights in order to 60, 90, 120, 150 and 180 s
        OneFlight(599, 600) with { Code = "L", Name = "L One flight, 9:59 max, 10 min window" },  // F3K.11.12 one flight, 599 s maximum
        OneFlight(419, 420) with { Code = "L(1)", Name = "L(1) One flight, 6:59 max, 7 min window" },  // F3K.11.12 one flight, 419 s maximum
        Ladder(3, [180, 300, 420], 900) with { Code = "M", Name = "M Huge ladder, 3, 5 and 7 min in order, 15 min window" },  // F3K.11.13 three flights in order to 180, 300 and 420 s
        TaskBest(1, 599) with { Code = "N", Name = "N Best flight" },  // F3K.11.14 only the best flight counts, 599 s maximum
    ];

    // ---- the definition ----------------------------------------------------

    public static ClassDefinition Definition => new()
    {
        Name = "RC Hand-Launch Gliders (GliderScore F3K task table)",
        FaiDesignation = "F3K",
        Version = "GliderScore F3K task table, NZ club practice (not NZMAA or FAI)",

        Reflight = new()
        {
            EntitledScores = ReflightSelection.Replacement,  // F3K.9.6 the re-flyer's new attempt counts even if worse
            OthersScore = ReflightSelection.BetterOf,  // F3K.9.6 the other pilots score the better of their two results
            MinNewGroupSize = 4,  // F3K.9.6 a new re-flight group has at least 4 re-flyers
        },

        Penalties =
        [
            new()
            {
                InfractionType = "unsignedScoreCard",
                Effects = [new(PenaltyEffect.ZeroRound)],  // F3K.1.2 an unsigned score card scores 0 for the round
            },
            new()
            {
                InfractionType = "flewOutsideTestingWindow",
                Effects = [new(PenaltyEffect.DeductPoints, 100)],  // F3K.9.5 flying outside the assigned testing window costs 100 points
            },

            // F3K.4.3 only the highest penalty applies per flight attempt: one exclusion group, largest wins.
            Excluded("safetyAreaObjectContact", 100),  // F3K.4.3 1) contact with an object, including the ground, inside a safety area
            Excluded("safetyAreaPersonContact", 300),  // F3K.4.3 2) airborne contact with a person inside a safety area
            Excluded("personContactOutsideSafetyArea", 100),  // F3K.4.3 3) airborne contact with a person anywhere outside a safety area
            Excluded("landedInSafetyArea", 100),

            // F3K.4.1 adds a round zero on top of the F3K.4.3 deduction; the deduction is recorded
            // separately as personContactOutsideSafetyArea, since an exclusion group holds only deductions.
            new()
            {
                InfractionType = "personContactAtLaunch",
                Effects = [new(PenaltyEffect.ZeroRound)],  // F3K.4.1 a contact at the launch also scores 0 for the whole round
            },
        ],

        // A competition total that would go negative is recorded as zero (general
        // rules section 6; penalties still stand).
        FloorTotalAtZero = true,

        Phases =
        [
            new()
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                Rounds = new()
                {
                    Kind = CompositionKind.ChooseFromCatalogue,
                    TasksPerRound = 1,
                    RequireDistinctTaskPerRound = false,  // GliderScore competitions repeat a task across rounds
                },
                Validity = new() { MinRounds = 5 },  // F3K.10 a contest needs at least 5 rounds
                Drops =
                [
                    new()
                    {
                        Dimension = DropDimension.ByRound,
                        DropCount = 1,
                        ApplyWhenRoundsCompletedAtLeast = 6,  // F3K.10 the lowest round score is dropped when 6 or more rounds are flown
                    },
                ],
                TieBreaks = [new BestDroppedScore(), new TieBreakFlyoff()],  // F3K.10 a tie is decided by the best dropped score, then a fly-off
                Tasks = Catalogue,
            },
        ],
    };

    private static PenaltyDefinition Excluded(string infraction, decimal points) => new()
    {
        InfractionType = infraction,
        ExclusionGroups = ["safetyInfraction"],
        Effects = [new(PenaltyEffect.DeductPoints, points)],
    };
}
