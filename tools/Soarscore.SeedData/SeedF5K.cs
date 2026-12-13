// F5K, RC electric thermal duration multi-task (FAI F5, 5.5.10.x): relative launch
// points, per-launch costs, task cap and raw rounding.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedF5K
{
    // ---- metricSet f5kFlight -----------------------------------------------
    // Demanded: flightTime (5.5.10.6 f), launchAltitude (5.5.10.5 b). Flags are exceptions.
    private static ImmutableArray<MetricDefinition> FlightMetrics =>
    [
        Metric.Number("flightTime", "s", RoundingMode.Truncate, 1, duration: true),                 // 5.5.10.6 f whole seconds, tenths not rounded
        Metric.Number("launchAltitude", "m", RoundingMode.Truncate, 1),             // 5.5.10.4 "the highest altitude reached from launch until 10 seconds
                                                                                //   after the motor is stopped" (also 5.5.10.5 b)
        Metric.Flag("landedInPilotArea", whenNotRecorded: true),                    // 5.5.10.6 h — the outside-the-Pilot-Area −10 is what is recorded;
                                                                                //   absence ⇒ inside it
        Metric.Flag("landedOnField", whenNotRecorded: true),                        // 5.5.10.12 flight penalty b — the off-field flight zero is what is
                                                                                //   recorded; absence ⇒ on the field
        Metric.Flag("overflewLandingWindow", whenNotRecorded: false),               // 5.5.10.12 flight penalty a — the overfly −100 is what is recorded;
                                                                                //   absence ⇒ no overfly
    ];

    // 5.5.10.4 launch points relative to the NLH, shared by A, B, C and E. Bands
    // integrate with sign, so below the NLH the negative first rate is a bonus.
    private static ImmutableArray<Band> LaunchBands =>                         // 5.5.10.4
        Bands.Below(0, -0.5m)
             .UpTo(10, -1.0m)
             .Rest(-3.0m);

    // 5.5.10.4: no bonus under 30 s but penalties apply, so these repeat the table
    // without its bonus band.
    private static ImmutableArray<Band> LaunchPenaltyOnlyBands =>              // 5.5.10.4
        Bands.From(0)
             .UpTo(10, -1.0m)
             .Rest(-3.0m);

    /// <summary>The launch-altitude conditional shared by Tasks A, B and C, guard included.</summary>
    private static ConditionalTerm LaunchAltitude =>
        ScoreTerm.When(Predicate.GreaterThanOrEqual("flightTime", 30),                                         // 5.5.10.4 no bonus for flights shorter than 30 s
               ScoreTerm.Piecewise("launchAltitude", LaunchBands, NumberOrParam.Param("nlh")),
               // Load-bearing `else`: under 30 s the height PENALTIES still apply
               // while the bonus does not (5.5.10.4). It must never be dropped.
               ScoreTerm.Piecewise("launchAltitude", LaunchPenaltyOnlyBands, NumberOrParam.Param("nlh")));

    private static ConditionalTerm PilotAreaDeduction =>
        ScoreTerm.When(Predicate.Is("landedInPilotArea", false), ScoreTerm.Constant(-10));             // 5.5.10.6 h "Landing outside the Pilot Area but within the flying
                                                                                                       //   field results in a 10 points penalty PER LANDING"

    private static ConditionalTerm OverflyDeduction =>
        ScoreTerm.When(Predicate.Is("overflewLandingWindow", true), ScoreTerm.Constant(-100));         // 5.5.10.12 flight penalty a

    // ---- A, the base task: four targets in any order, each only a clamp ----

    private static TaskDefinition TaskA => new()
    {
        Code = "A",
        Name = "1, 2, 3, 4 minute flights in any order",                       // 5.5.10.2
        Metrics = FlightMetrics,
        Flights = new BestNFlights
        {
            Count = 4,
            // GliderScore pairs the longest flights with the longest targets, so rank by
            // flightTime; score ranking (F3K.11.5) mis-pairs when penalties reorder.
            RankByMetric = "flightTime",
            Targets = TargetAssignment.AnyOrder,
            TargetValues = [60, 120, 180, 240],                                // 5.5.10.2
        },
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 600,
            PreparationTime = 300,                                             // 5.5.10 preparation time >= 5 min per round
            MaxLaunches = 4,                                                   // 5.5.10.2
        },
        Group = new() { MinPerGroup = NumberOrParam.Param("minPerGroup") },    // F5K states no group minimum
        Normalise = new()
        {
            Direction = NormalisationDirection.HigherIsBetter,
            WinnerScore = 1000,
            Round = new(RoundingMode.HalfUp, 1),                               // 5.5.10.15 rounded to whole points
        },
        RawScore = new(RoundingMode.Truncate, 1),                              // 5.5.10.15 raw truncated down to whole points (F4b)
        // 5.5.10.1: negative totals are zero per round; the phase (5.5.10.16) is silent.
        FloorAtZero = true,
        // 5.5.10.12 flight penalty b zeroes the whole flight, every term, but leaves it
        // selected, so Task B's last flight stays last.
        FlightValidWhen = Predicate.Is("landedOnField", true),                          // 5.5.10.12 flight penalty b
        Score =
        [
            // 5.5.10.15 1 pt/s, target caps each flight; 5.5.10.2's 9.59 min caps the sum
            // (F4a), not the raw score, as the launch bonus is added after.
            ScoreTerm.Rate("flightTime", 1, cap: 599, capScope: CapScope.PerTask),

            // Cumulative bands read from an origin: at NLH+15 the deduction
            // is 10x1.0 + 5x3.0 = 25.
            LaunchAltitude,
            PilotAreaDeduction,
            OverflyDeduction,
        ],
    };

    // ---- B -----------------------------------------------------------------
    // Only the last flight counts; B's `score` drops A's 599 cap (5.5.10.2 states none).

    private static TaskDefinition TaskB => TaskA with
    {
        Code = "B",
        Name = "Last flight, 5 out of 7 minutes",                              // 5.5.10.2
        Flights = new LastFlight(),
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 420,
            PreparationTime = 300,
            MaxLaunches = 3,
        },
        Score =
        [
            ScoreTerm.Rate("flightTime", 1, cap: 300),                                 // 5.5.10.2 maximum flight time 5 minutes
            LaunchAltitude,

            // 5.5.10.2 Task B: cumulative on the last flight, -20 over three launches.
            // Deliberately not shared with Task E's identical rows.
            ScoreTerm.Lookup(Intrinsic.FlightSequence,                                 // intrinsic ref
                Rows.UpTo(1, 0).ThenUpTo(2, -10).Rest(-20)),

            PilotAreaDeduction,                                                // 5.5.10.6 h
            OverflyDeduction,                                                  // 5.5.10.12 flight penalty a
        ],
    };

    // ---- C -----------------------------------------------------------------

    private static TaskDefinition TaskC => TaskA with
    {
        Code = "C",
        Name = "All up, 4 minutes maximum (3x)",                               // 5.5.10.2
        Flights = new AllFlights(),
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 241,                                                 // 5.5.10.2 working time 4:01 PER launch
            // 5.5.10.14 prep is 5 min or more; 5.5.10.2's 15 s All-up gap has no field.
            PreparationTime = 300,                                             // 5.5.10.14
            MaxLaunches = 3,
        },
        Score =
        [
            ScoreTerm.Rate("flightTime", 1, cap: 240),                                 // 5.5.10.2 maximum measured flight time 4 minutes
            LaunchAltitude,
            PilotAreaDeduction,
            OverflyDeduction,
        ],
    };

    // ---- D -----------------------------------------------------------------
    // D inherits A's score: the 599 cap applies to 180+180+240 s (5.5.10.2).

    private static TaskDefinition TaskD => TaskA with
    {
        Code = "D",
        Name = "3, 3, 4 minute flights in any order",                          // 5.5.10.2
        Flights = new BestNFlights
        {
            Count = 3,
            // Restated: `with` replaces the whole Flights object, whose default is the Poker
            // mis-pairing.
            RankByMetric = "flightTime",
            Targets = TargetAssignment.AnyOrder,
            TargetValues = [180, 180, 240],                                    // 5.5.10.2
        },
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 600,
            PreparationTime = 300,
            MaxLaunches = 3,
        },
    };

    // ---- E -----------------------------------------------------------------
    // Poker, selection `all`: a missed target scores nothing but still pays its launch.

    private static TaskDefinition TaskE => TaskA with
    {
        Code = "E",
        Name = "Poker",                                                        // 5.5.10.2
        Metrics = [.. FlightMetrics,
                   Metric.Number("targetTime", "s", RoundingMode.Truncate, 1, declaredBeforeLaunch: true)],  // 5.5.10.2 announced to, and recorded by, the timekeeper
        Flights = new AllFlights(),
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 600,
            PreparationTime = 300,
            MaxLaunches = 3,
        },
        Score =
        [
            // 5.5.10.2 marked "Y" — the pilot is credited with the target time;
            // landedOnField now gates the whole flight, not this term.
            ScoreTerm.When(Predicate.GreaterThanOrEqual("flightTime", "targetTime"),
                   ScoreTerm.Rate("targetTime", 1, cap: 599)),                         // 5.5.10.2 target and maximum 9:59 per flight

            // Nested: a missed target kills bonus and penalty; under 30 s (5.5.10.4) only bonus.
            ScoreTerm.When(Predicate.GreaterThanOrEqual("flightTime", "targetTime"), LaunchAltitude),

            // Not shared with Task B: B's rows are cumulative (-20), E's are per-launch
            // increments (-30). 5.5.10.2 states the two totals separately.
            ScoreTerm.Lookup(Intrinsic.FlightSequence,                                 // intrinsic ref
                Rows.UpTo(1, 0).ThenUpTo(2, -10).Rest(-20)),                       // 5.5.10.2 Task E: 2nd launch −10, 3rd a further −20,
                                                                               //   −30 total over three launches
            PilotAreaDeduction,
            OverflyDeduction,
        ],
    };

    private static ImmutableArray<TaskDefinition> Catalogue => [TaskA, TaskB, TaskC, TaskD, TaskE];

    // ---- the definition ----------------------------------------------------

    public static ClassDefinition Definition => new()
    {
        Name = "RC Electric Thermal Duration, Multiple-Task",
        FaiDesignation = "F5K",
        Version = "FAI F5 Electric 2026 ed.2",
        FinalRanking = FinalRankingKind.LastPhaseReplaces,                     // 5.5.10.18 "If a fly-off is flown, the points of the previous
                                                                               //   rounds are not considered for the final score"

        Parameters =
        [
            // The NLH (60 m light wind, 70 m moderate) is announced by the CD beforehand. It
            // is every launch band's origin, so `allowed` admits only 5.5.10.3's two values.
            Params.Number("nlh", "m", 60, allowed: [60, 70],
                          boundAt: ParameterBindingPoint.BeforeFlying,
                          label: "Nominal launch height",
                description: "Nominal Launch Height — 60 m in light wind, 70 m in moderate wind; CD announces it the day before from the mean wind (5.5.10.3)."),        // 5.5.10.3
            Params.Number("flyoffSize",
                label: "Fly-off size",
                description: "Pilots promoted to the fly-off (5.5.10 — number not fixed by the rules; CD decides)."),                                       // 5.5.10 — size not fixed by the rules
            Params.Number("minPerGroup",
                label: "Minimum per group",
                description: "Minimum pilots per group (rules state no minimum; CD decides)."),                                      // F5K states no group minimum
            Params.Flag("carryPenalties",
                label: "Carry penalties to fly-off",
                description: "Whether preliminary-round penalties carry into the fly-off (rules silent; CD decides)."),                                     // F5K states nothing
            Params.Number("minRounds",
                label: "Minimum rounds",
                description: "Minimum rounds for a valid contest (5.5.10 states no minimum; CD decides)."),                                        // 5.5.10 states no minimum-rounds rule
        ],

        Reflight = new()
        {
            EntitledScores = ReflightSelection.Replacement,                     // 5.5.10.13
            OthersScore = ReflightSelection.BetterOf,                           // 5.5.10.13
            MinNewGroupSize = 4,                                                // 5.5.10.13
        },

        Penalties =
        [
            new()
            {
                InfractionType = "motorRestartInFlight",
                Effects = [new(PenaltyEffect.ZeroFlight)],                      // 5.5.10.12 flight penalty c
            },
            new()
            {
                InfractionType = "hitPersonOtherThanTimer",
                Effects = [new(PenaltyEffect.ZeroRound)],                       // 5.5.10.12 safety penalty a
            },
            new()
            {
                InfractionType = "safetyZone",
                Effects = [new(PenaltyEffect.DeductPoints, 300)],               // 5.5.10.12 safety penalty b, c "deducted from the final score"
            },
        ],

        // 5.5.10.16 is silent on a total floor; the general rule (a negative score is
        // recorded as zero, penalties stand) applies. 5.5.10.1's round floor is separate.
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
                    TasksPerRound = 1,                                          // 5.5.10.2 one task per round from A-E
                },
                Validity = new() { MinRounds = NumberOrParam.Param("minRounds") },  // 5.5.10 defines no minimum-rounds rule, so the CD decides
                Drops =
                [
                    new()
                    {
                        Dimension = DropDimension.ByRound,
                        DropCount = 1,
                        ApplyWhenRoundsCompletedAtLeast = 7,                    // 5.5.10.16 "if 7 or more rounds are flown"
                    },
                ],
                // 5.5.10.17: best dropped score, then a fly-off. Read as preliminary-scoped, so
                // fly-off ties share.
                TieBreaks = [new BestDroppedScore(), new TieBreakFlyoff()],      // 5.5.10.17
                Tasks = Catalogue,
            },

            // Not class data whether it flies: 5.5.10 mandates a fly-off only for seniors at
            // World and Continental events, which the model cannot express.
            new()
            {
                Ordinal = 2,
                Type = PhaseType.Flyoff,                                        // 5.5.10
                Promotion = new()
                {
                    Kind = PromotionKind.TopN,
                    TopN = NumberOrParam.Param("flyoffSize"),
                    MinGroupSize = NumberOrParam.Param("minPerGroup"),
                    MaxGroupSize = null,                                        // `..unlimited`
                    CarryPenalties = FlagOrParam.Param("carryPenalties"),       // 5.5.10 — F5K is SILENT on carry-over
                },
                Rounds = new()
                {
                    Kind = CompositionKind.ChooseFromCatalogue,
                    TasksPerRound = 1,
                },
                Validity = new() { MinRounds = 3 },                             // 5.5.10 "if fewer than 3 complete, preliminary results stand"
                // no drop; no tie-breaks (5.5.10.17 is preliminary-scoped)
                Tasks = Catalogue,
            },
        ],
    };
}
