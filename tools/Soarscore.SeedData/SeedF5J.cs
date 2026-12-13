// F5J, RC electric thermal duration (FAI Sporting Code F5, 5.5.11.x). Both phases
// share the 5.5.11.7 d 75 m landing gate; the fly-off differs in time and cap.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedF5J
{
    // ---- metricSet f5jFlight -----------------------------------------------

    private static ImmutableArray<MetricDefinition> FlightMetrics =>
    [
        // 5.5.11.12 b/d/i values are demanded. A blank startHeight zeroes the flight (5.5.11.7 e),
        // so it never pends; the other flags are exceptions, absent meaning compliance.
        Metric.Number("flightTime", "s", RoundingMode.Truncate, 1, duration: true),                 // 5.5.11.12 b truncated to the nearest second
        Metric.Number("startHeight", "m", RoundingMode.Truncate, 1),                // 5.5.11.12 d truncated to the nearest metre
        Metric.Number("landingDistance", "m", RoundingMode.Truncate, 0.1m),         // 5.5.11.12 h — no capture precision is
                                                                                //   stated; 0.1 m is chosen, not cited.
        Metric.Number("overflySeconds", "s", RoundingMode.Truncate, 1,
            whenNotRecorded: 0),                                               // 5.5.11.12 g, k — seconds past working time are what the
                                                                                //   timekeeper records; a flight landing within time has none
        Metric.Flag("touchedByCompetitor", whenNotRecorded: false),                 // 5.5.11.12 j — the touch forfeits the bonus; absence ⇒ no touch
        Metric.Flag("landedWithin75m", whenNotRecorded: true),                      // 5.5.11.7 d "nose not at rest within 75 m of the designated
                                                                                 //   landing spot": the zero is recorded, so absence means within
    ];

    // The 5.5.11.12 scoring tables are declared once for both phases, so the fly-off
    // cannot drift from the preliminary.

    private static ImmutableArray<Band> StartHeightBands =>                    // 5.5.11.12 e
        Bands.From(0)
             .UpTo(200, -0.5m)
             .Rest(-3);

    private static ImmutableArray<LookupRow> LandingRows =>                    // 5.5.11.12 h
                                                                               // exact 0 = paper "beyond the tape" → zero landing points (physically impossible reading, reserved)
        Rows.UpTo(0, 0)
            .ThenUpTo(1, 50)
            .ThenUpTo(2, 45)
            .ThenUpTo(3, 40)
            .ThenUpTo(4, 35)
            .ThenUpTo(5, 30)
            .ThenUpTo(6, 25)
            .ThenUpTo(7, 20)
            .ThenUpTo(8, 15)
            .ThenUpTo(9, 10)
            .ThenUpTo(10, 5)
            .Rest(0);

    // ---- the preliminary task ----------------------------------------------

    private static TaskDefinition TaskD => new()
    {
        Code = "D",
        Name = "Duration",
        Metrics = FlightMetrics,
        Flights = new SingleFlight(),                                           // 5.5.11.5 b "only one attempt at each flight"
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 600,                                                 // 5.5.11.8.2 b working time 10 minutes
            PreparationTime = 300,                                             // 5.5.11.8.2 a "competitors are entitled to five (5) minutes preparation time"
            MaxLaunches = 1,                                                   // 5.5.11.5 b — one attempt, enforced at capture
        },
        Group = new() { MinPerGroup = 6, MinEnforcement = MinEnforcement.Should },  // 5.5.11.8.1 a) "should" — SHOULD-level minimum (cf. advisory 5.5.11.14.1 d)-e)): warn, don't refuse
        Normalise = new()
        {
            Direction = NormalisationDirection.HigherIsBetter,
            WinnerScore = 1000,                                                // 5.5.11.12 m states no rounding precision, so none is applied
        },
        // Voids, not term wrappers: the negative height term would otherwise survive a
        // long overfly, where 5.5.11.12 g says "a zero score will be recorded".
        FlightValidWhen = Predicate.All(
            Predicate.LessThanOrEqual("overflySeconds", 60),                                        // 5.5.11.12 g "zero score … for overflying by more than one (1) minute"
            Predicate.IsRecorded("startHeight"),   // 5.5.11.7 e
            Predicate.Is("landedWithin75m", true)),                                    // 5.5.11.7 d

        // 5.5.11.12 f: floor a negative raw at zero before normalising; penalties remain.
        FloorAtZero = true,

        Score =
        [
            ScoreTerm.Rate("flightTime", 1, cap: 599),                                 // 5.5.11.12 c 1 pt per full second, cap at 9:59: a 600 reading is a flyaway

            // Cumulative start-height bands: 220 m deducts 100 + 60 = 160.
            ScoreTerm.Piecewise("startHeight", StartHeightBands),

            // Landing bonus — the coarser 50->0 table, forfeited two ways.
            ScoreTerm.When(Predicate.All(Predicate.Equal("overflySeconds", 0),                            // 5.5.11.12 k
                         Predicate.Is("touchedByCompetitor", false),                  // 5.5.11.12 j
                         Predicate.LessThan("flightTime", 600)),                      // horn: 600 means flyaway → no landing (5.5.11.12 k)
                   ScoreTerm.Lookup("landingDistance", LandingRows)),
        ],
    };

    // Only working time and flight-points cap differ; the restated score block shares
    // the tables declared above.
    private static TaskDefinition FlyoffTaskD => TaskD with
    {
        Name = "Duration (fly-off)",
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 900,                                                 // 5.5.11.13 e "The Working Time for the fly-off rounds will be fifteen (15) minutes"
            PreparationTime = 300,                                             // 5.5.11.8.2 a
            MaxLaunches = 1,                                                   // 5.5.11.5 b — one attempt, enforced at capture
        },
        Score =
        [
            ScoreTerm.Rate("flightTime", 1, cap: 899),                                 // 5.5.11.12 c cap at 14:59 for the fly-off rounds: a 900 reading is a flyaway, never out-scores a landed 14:59
            ScoreTerm.Piecewise("startHeight", StartHeightBands),
            ScoreTerm.When(Predicate.All(Predicate.Equal("overflySeconds", 0),
                         Predicate.Is("touchedByCompetitor", false),
                         Predicate.LessThan("flightTime", 900)),                      // horn: 900 means flyaway → no landing (5.5.11.12 k)
                   ScoreTerm.Lookup("landingDistance", LandingRows)),
        ],
    };

    // ---- the definition ----------------------------------------------------

    public static ClassDefinition Definition => new()
    {
        Name = "RC Electric Powered Thermal Duration Gliders",
        FaiDesignation = "F5J",
        Version = "FAI F5 Electric 2026 ed.2",
        FinalRanking = FinalRankingKind.SplitByPromotion,                      // 5.5.11.13 qualifiers ranked on the fly-off, the rest on qualifying

        Parameters =
        [
            Params.Number("flyoffMaxGroup", @default: 14,
                label: "Fly-off max group",
                description: "Maximum fly-off group size — 14; the CD may set a lower maximum (5.5.11.8)."),                     // 5.5.11.8 max 14; the CD may set a lower maximum

            // 5.5.11.13 d: 3 to 4 fly-off rounds (2 in bad weather); the maximum has no model home.
            Params.Number("flyoffMinRounds", @default: 3, allowed: [2, 3],
                label: "Fly-off minimum rounds",
                description: "Minimum fly-off rounds — 3 normally, 2 in bad weather or poor visibility (5.5.11.13 d)."),    // 5.5.11.13 d
        ],

        Reflight = new()
        {
            EntitledScores = ReflightSelection.Replacement,                     // 5.5.11.6
            OthersScore = ReflightSelection.BetterOf,                           // 5.5.11.6
            MinNewGroupSize = 6,                                                // 5.5.11.6 — 6, not the 4 used by F3J/F3K/F5K
        },

        // 5.5.11.4 a and 5.5.11.12 n deduct from the final score. 5.5.11.10 d and
        // 5.5.11.7 g instead annul an attempt, so act at the raw score.
        Penalties =
        [
            Deduct("wrongLaunchDirection", 100),                                // 5.5.11.10 b
            Deduct("motorBeforeStartSignal", 100),                              // 5.5.11.10 c
            Deduct("launchNotStraightAhead3s", 100),                            // 5.5.11.10 e
            Deduct("wrongLandingDirection", 100),                               // 5.5.11.11 b "A penalty of 100 points will be applied for any
                                                                                //   breach of this rule" (final-approach direction set by the CD)
            new()
            {
                InfractionType = "launchOutsideCorridor",
                // ZeroFlight, not ZeroRound: 5.5.11.10 d annuls "an ATTEMPT", which is a flight.
                Effects = [new(PenaltyEffect.ZeroFlight)],                      // 5.5.11.10 d — a zero score, NOT a 100-point deduction
            },
            new()
            {
                InfractionType = "propellerTurningAfterRun",
                Effects = [new(PenaltyEffect.ZeroFlight)],                      // 5.5.11.7 g
            },
            Deduct("safetyAreaInfringement", 300),                              // 5.5.11.4 c
            Deduct("restsInAccessCorridor", 300),                               // 5.5.11.4 d
            Deduct("contactInAccessCorridor", 1000),                            // 5.5.11.4 e
        ],

        // 5.5.11.12 n and the general rule record a negative total as zero. Owner
        // decision: the floor applies to preliminary and fly-off alike.
        FloorTotalAtZero = true,

        Phases =
        [
            new()
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                Validity = new() { MinRounds = 4 },                             // 5.5.11.5 a "A minimum of four qualification rounds must be
                                                                                //   flown for the competition to be valid"
                Drops =
                [
                    new()
                    {
                        Dimension = DropDimension.ByRound,
                        DropCount = 1,
                        ApplyWhenRoundsCompletedAtLeast = 5,                    // 5.5.11.13 "if more than 4, the lowest round score is dropped"
                    },
                ],
                // no tie-breaks: 5.5.11.13 h covers fly-off placing only — the
                //   qualifying aggregate is silence
                Tasks = [TaskD],
            },

            new()
            {
                Ordinal = 2,
                Type = PhaseType.Flyoff,                                        // 5.5.11.13
                Promotion = new()
                {
                    Kind = PromotionKind.TopPercent,
                    TopPercent = 30,                                            // 5.5.11.13 top 30% rounded down
                    MinGroupSize = 6,                                           // 5.5.11.8 single group 6-14
                    MaxGroupSize = NumberOrParam.Param("flyoffMaxGroup"),
                    CarryPenalties = false,                                     // 5.5.11.12 n — F5J is the one class that STATES it
                },
                Validity = new() { MinRounds = NumberOrParam.Param("flyoffMinRounds") },  // not stated for F5J
                // No drop (5.5.11.13). Tie-break 5.5.11.13 h: qualifying ranking, phase ordinal 1.
                TieBreaks = [new QualifyingPosition { SourcePhaseOrdinal = 1 }],  // 5.5.11.13 h
                Tasks = [FlyoffTaskD],
            },
        ],
    };

    private static PenaltyDefinition Deduct(string infraction, decimal points) => new()
    {
        InfractionType = infraction,
        Effects = [new(PenaltyEffect.DeductPoints, points)],
    };
}
