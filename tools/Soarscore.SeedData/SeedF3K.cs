// F3K, RC hand-launch gliders (FAI Sporting Code F3K.x): the heaviest use of
// `like`, selection kinds, target assignment and UntilAllFlightsComplete.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedF3K
{
    // ---- metricSet f3kFlight -----------------------------------------------
    // flightTime is demanded (F3K.7); flags are zero exceptions (F3K.9.3, F3K.7).
    private static ImmutableArray<MetricDefinition> FlightMetrics =>
    [
        Metric.Number("flightTime", "s", RoundingMode.Truncate, 0.1m, duration: true),  // F3K.7 recorded to 0.1 s, truncated
        Metric.Flag("landedWithinWindow", whenNotRecorded: true),       // F3K.9.3 the 30 s landing window — "lands later ⇒ that flight will
                                                                    //   score zero" is what is recorded; absence ⇒ within the window
        Metric.Flag("launchedInWorkingTime", whenNotRecorded: true),    // F3K.7 — the early-launch zero is what is recorded; absence ⇒ in time
    ];

    // ---- A, the task every other one derives from --------------------------

    private static TaskDefinition TaskA => new()
    {
        Code = "A",
        Name = "Last flight",                                                  // F3K.11.1
        Metrics = FlightMetrics,
        Flights = new LastFlight(),                                            // "only the last flight is taken into account"
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = NumberOrParam.Param("workingTime.A") },
        Group = new() { MinPerGroup = 5, MinEnforcement = MinEnforcement.Should },  // F3K.9.1 requires at least 5 in a group; Should records NZ club practice, not the rule
        Normalise = new()
        {
            Direction = NormalisationDirection.HigherIsBetter,
            WinnerScore = 1000,
            Round = new(RoundingMode.HalfUp, 0.1m),                            // F3K.9.1
        },
        // Class-wide voids zero a flight without deselecting it, as F3K.11.1 needs: a
        // late last flight scores zero, not its predecessor.
        FlightValidWhen = Predicate.All(
            Predicate.Is("landedWithinWindow", true),                                  // F3K.9.3 "if a model glider lands later, that flight will score zero"
            Predicate.Is("launchedInWorkingTime", true)),                              // F3K.7
        Score = [ScoreTerm.Rate("flightTime", 1, cap: 300)],                           // F3K.11.1
    };

    private static TaskDefinition TaskB => TaskA with
    {
        Code = "B",
        Name = "Next to last and last flight",                                 // F3K.11.2
        Flights = new LastNFlights(2),
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = NumberOrParam.Param("workingTime.B") },
        Score = [ScoreTerm.Rate("flightTime", 1, cap: NumberOrParam.Param("maxFlight.B"))],
    };

    // The working time IS the sum of the flights ("the aggregate of all 3 (or 5)
    // flight times"), so it is not class data.
    private static TaskDefinition TaskC => TaskA with
    {
        Code = "C",
        Name = "All up, last down",                                            // F3K.11.3
        Metrics = [.. FlightMetrics, Metric.Flag("launchedOnSignal", whenNotRecorded: true)],  // F3K.11.3 — the early/>3 s-late launch zero is what is
                                                                                               //   recorded; absence ⇒ launched on the signal
        Flights = new AllFlights(),
        Timing = new()
        {
            Kind = WorkingTimeKind.UntilAllFlightsComplete,
            PreparationTime = 60,
            MaxLaunches = NumberOrParam.Param("launches.C"),
        },
        // A void, not a term wrapper, which `flights all` would need on every term. The
        // F3K.9.3 prep-time cascade is recorded as the next attempt's landedWithinWindow.
        FlightValidWhen = Predicate.All(
            Predicate.Is("landedWithinWindow", true),                                  // F3K.9.3 3:03-3:33 window for Task C
            Predicate.Is("launchedInWorkingTime", true),                               // F3K.7
            Predicate.Is("launchedOnSignal", true)),                                   // F3K.11.3 early or >3 s late = zero for the flight
        Score = [ScoreTerm.Rate("flightTime", 1, cap: 180)],                           // F3K.11.3 "the maximum measured flight time is 180 seconds"
    };

    // D inherits A's terms: 1 pt/s capped at 300 s is what F3K.11.4 states for D too.
    private static TaskDefinition TaskD => TaskA with
    {
        Code = "D",
        Name = "Two flights",                                                  // F3K.11.4
        Flights = new AllFlights(),
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 600, MaxLaunches = 2 },
    };

    // Poker: an achieved target credits the target; bestN 3 enforces "up to three (3)
    // target times". No rankBy: candidates rank by score.
    private static TaskDefinition TaskE => TaskA with
    {
        Code = "E",
        Name = "Poker — variable target time",                                 // F3K.11.5
        Metrics = [.. FlightMetrics,
                   Metric.Number("targetTime", "s", RoundingMode.Truncate, 1, declaredBeforeLaunch: true)],  // F3K.11.5 announced before release
        Flights = new BestNFlights { Count = 3 },
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = NumberOrParam.Param("workingTime.E") },
        Score = [ScoreTerm.When(Predicate.GreaterThanOrEqual("flightTime", "targetTime"),
                        ScoreTerm.Rate("targetTime", 1))],                             // F3K.11.5 "the target time is credited"
    };

    private static TaskDefinition TaskF => TaskA with
    {
        Code = "F",
        Name = "3 out of 6",                                                   // F3K.11.6
        Flights = new BestNFlights { Count = 3 },
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 600, MaxLaunches = 6 },
        Score = [ScoreTerm.Rate("flightTime", 1, cap: 180)],
    };

    private static TaskDefinition TaskG => TaskA with
    {
        Code = "G",
        Name = "Five longest flights",                                         // F3K.11.7
        Flights = new BestNFlights { Count = 5 },
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
        Score = [ScoreTerm.Rate("flightTime", 1, cap: 120)],
    };

    // The target is the cap. F3K.11.8 targets the four longest flights, so rankBy
    // flightTime. Worked examples: F3K.11.5 -> 142 s, F3K.11.8 -> 569 s.
    private static TaskDefinition TaskH => TaskA with
    {
        Code = "H",
        Name = "1, 2, 3 and 4 minute targets, any order",                      // F3K.11.8
        Flights = new BestNFlights
        {
            Count = 4,
            RankByMetric = "flightTime",
            Targets = TargetAssignment.AnyOrder,
            TargetValues = [60, 120, 180, 240],
        },
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
        Score = [ScoreTerm.Rate("flightTime", 1)],
    };

    private static TaskDefinition TaskI => TaskA with
    {
        Code = "I",
        Name = "Three longest flights",                                        // F3K.11.9
        Flights = new BestNFlights { Count = 3 },
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
        Score = [ScoreTerm.Rate("flightTime", 1, cap: 200)],
    };

    private static TaskDefinition TaskJ => TaskA with
    {
        Code = "J",
        Name = "Three last flights",                                           // F3K.11.10
        Flights = new LastNFlights(3),
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
        Score = [ScoreTerm.Rate("flightTime", 1, cap: 180)],
    };

    // "The competitors do not have to reach or exceed the target times to count
    // each flight time" — so this is a clamp, not a Poker-style conditional.
    private static TaskDefinition TaskK => TaskA with
    {
        Code = "K",
        Name = "Big Ladder — increasing by 30 s",                              // F3K.11.11
        Flights = new ExactlyNInOrder { Count = 5, TargetValues = [60, 90, 120, 150, 180] },
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 600, MaxLaunches = 5 },
        Score = [ScoreTerm.Rate("flightTime", 1)],
    };

    private static TaskDefinition TaskL => TaskA with
    {
        Code = "L",
        Name = "One flight",                                                    // F3K.11.12
        Flights = new SingleFlight(),                                           // F3K.11.12 one launch: one flight, period
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = NumberOrParam.Param("workingTime.L"),
            MaxLaunches = 1,                                                   // F3K.11.12 one launch
        },
        Score = [ScoreTerm.Rate("flightTime", 1, cap: NumberOrParam.Param("maxFlight.L"))],
    };

    private static TaskDefinition TaskN => TaskA with
    {
        Code = "N",
        Name = "Best flight",                                                  // F3K.11.14
        Flights = new BestNFlights { Count = 1 },
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
        Score = [ScoreTerm.Rate("flightTime", 1, cap: 599)],
    };

    // Fly-off only: ladder and working time differ from K; the inherited uncapped
    // rate is right because the target is the cap (F3K.11.13).
    private static TaskDefinition TaskM => TaskK with
    {
        Code = "M",
        Name = "Huge Ladder — increasing by 2 min",                            // F3K.11.13
        Flights = new ExactlyNInOrder { Count = 3, TargetValues = [180, 300, 420] },
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 900, MaxLaunches = 3 },
    };

    private static ImmutableArray<TaskDefinition> Catalogue =>
        [TaskA, TaskB, TaskC, TaskD, TaskE, TaskF, TaskG, TaskH, TaskI, TaskJ, TaskK, TaskL, TaskN];

    // ---- the definition ----------------------------------------------------

    public static ClassDefinition Definition => new()
    {
        Name = "RC Hand-Launch Gliders",
        FaiDesignation = "F3K",
        Version = "FAI F3 Soaring 2025 ed.2",
        FinalRanking = FinalRankingKind.LastPhaseReplaces,                     // F3K.10 "fly-off replaces preliminary scores for its participants"

        // `allowed` marks a stated choice; no default means the rules leave it open.
        Parameters =
        [
            Params.Number("workingTime.A", "s", 600, [420, 600], ParameterBindingPoint.PerRound,
                label: "Task A working time",
                description: "Working time for Task A (Last flight) — 7 or 10 min (F3K.11.1). Set per round."),  // F3K.11.1
            Params.Number("workingTime.B", "s", 600, [420, 600], ParameterBindingPoint.PerRound,
                label: "Task B working time",
                description: "Working time for Task B — 10 min, 7 min for large fields (F3K.11.2). Set per round."),  // F3K.11.2
            Params.Number("maxFlight.B", "s", 240, [180, 240], ParameterBindingPoint.PerRound,
                label: "Task B max flight",
                description: "Maximum scoring flight for Task B — 240 s, 180 s for large fields (F3K.11.2). Set per round."),    // F3K.11.2
            Params.Number("launches.C", @default: 3, allowed: [3, 4, 5],
                label: "Task C launches",
                description: "Launches allowed for Task C (All up, last down) — 3, 4 or 5 (F3K.11.3)."),                          // F3K.11.3
            Params.Number("workingTime.E", "s", 600, [600, 900], ParameterBindingPoint.PerRound,
                label: "Task E working time",
                description: "Working time for Task E (Poker) — 10 or 15 min (F3K.11.5). Set per round."),  // F3K.11.5
            Params.Number("workingTime.L", "s", 600, [420, 600], ParameterBindingPoint.PerRound,
                label: "Task L working time",
                description: "Working time for Task L (One flight) — 7 or 10 min (F3K.11.12). Set per round."),  // F3K.11.12
            Params.Number("maxFlight.L", "s", 599, [419, 599], ParameterBindingPoint.PerRound,
                label: "Task L max flight",
                description: "Maximum scoring flight for Task L — 599 s, 419 s short option (F3K.11.12). Set per round."),    // F3K.11.12
            Params.Number("flyoffSize",
                label: "Fly-off size",
                description: "Pilots promoted to the fly-off (F3K.9.1 — number not fixed by the rules; CD decides)."),                                                           // F3K.9.1 size not fixed by the rules
            Params.Flag("carryPenalties",
                label: "Carry penalties to fly-off",
                description: "Whether preliminary-round penalties carry into the fly-off (rules silent; CD decides)."),                                                         // F3K states nothing
        ],

        Reflight = new()
        {
            EntitledScores = ReflightSelection.Replacement,                     // F3K.9.6 the re-flyer's new attempt is official even if worse
            OthersScore = ReflightSelection.BetterOf,                           // F3K.9.6
            MinNewGroupSize = 4,                                                // F3K.9.6
        },

        Penalties =
        [
            new()
            {
                InfractionType = "unsignedScoreCard",
                Effects = [new(PenaltyEffect.ZeroRound)],                       // F3K.1.2 "the score for the round will be 0"
            },
            new()
            {
                InfractionType = "flewOutsideTestingWindow",
                Effects = [new(PenaltyEffect.DeductPoints, 100)],               // F3K.9.5
            },

            // F3K.4.3: "each flight attempt may only incur a single penalty", the highest, so
            // one exclusion group, largest wins.
            Excluded("safetyAreaObjectContact", 100),                           // F3K.4.3 1) an object, including the ground, inside the safety area
            Excluded("safetyAreaPersonContact", 300),                           // F3K.4.3 2) airborne contact with a person inside the safety area
            Excluded("personContactOutsideSafetyArea", 100),                    // F3K.4.3 3) airborne contact with a person anywhere outside it
            Excluded("landedInSafetyArea", 100),                                // F3K.4.3

            // F3K.4.1 is F3K.4.3's 100 outside the area plus this round zero: two infractions.
            new()
            {
                InfractionType = "personContactAtLaunch",
                Effects = [new(PenaltyEffect.ZeroRound)],                       // F3K.4.1 "in addition … a zero score for the whole round"
            },
        ],

        // F3K.10.1 is silent on a total floor; the general rule ("A score that would go
        // negative is recorded as zero", penalties still stand) applies.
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
                    RequireDistinctTaskPerRound = true,                         // F3K.10 five rounds, each a different task
                },
                Validity = new() { MinRounds = 5 },                             // F3K.10
                Drops =
                [
                    // F3K needs only the first gate.
                    new()
                    {
                        Dimension = DropDimension.ByRound,
                        DropCount = 1,
                        ApplyWhenRoundsCompletedAtLeast = 6,                    // F3K.10 "if 6 or more rounds are flown"
                    },
                ],
                // F3K.10.2: best dropped score, then a fly-off. Read as preliminary-scoped, so
                // fly-off ties share.
                TieBreaks = [new BestDroppedScore(), new TieBreakFlyoff()],      // F3K.10.2
                Tasks = Catalogue,
            },

            // Mandatory only at World and Continental events, which the model cannot express.
            // Under 3 fly-off rounds the preliminary stands: validity plus LastPhaseReplaces.
            new()
            {
                Ordinal = 2,
                Type = PhaseType.Flyoff,                                        // F3K.9.1
                Promotion = new()
                {
                    Kind = PromotionKind.TopN,
                    TopN = NumberOrParam.Param("flyoffSize"),
                    MinGroupSize = 5,
                    MaxGroupSize = null,                                        // `..unlimited`
                    CarryPenalties = FlagOrParam.Param("carryPenalties"),       // F3K.9.1; F3K states nothing about carry-over
                },
                Rounds = new()
                {
                    Kind = CompositionKind.ChooseFromCatalogue,
                    TasksPerRound = 1,
                    MaxRounds = 6,                                              // F3K.10.3 "at least three (3) rounds with a maximum of six (6)"
                },
                Validity = new() { MinRounds = 3 },                             // F3K.10.3
                // no drop; no tie-breaks (F3K.10.2 is preliminary-scoped)
                Tasks = [.. Catalogue, TaskM],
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
