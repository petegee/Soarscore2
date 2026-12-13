// F3J, RC thermal duration (FAI Sporting Code F3J.x). Ruled: F3J.2.4 d, F3J.7 d, F3J.8.3
// "final score" governs; F3J.10.10's penalties are the F3J.10.3 −30 overfly score term.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedF3J
{
    // ---- metricSet f3jFlight -----------------------------------------------

    private static ImmutableArray<MetricDefinition> FlightMetrics =>
    [
        // flightTime and landingDistance are demanded (F3J.10.2, F3J.10.6); the other three
        // are recorded exceptions, so absence means compliance.
        Metric.Number("flightTime", "s", RoundingMode.HalfUp, 0.1m, duration: true),                // F3J.10.2 "recorded to one decimal place" — the MODE is not
                                                                                //   stated; HalfUp is chosen, not cited.
        Metric.Number("landingDistance", "m", RoundingMode.Truncate, 0.1m),         // F3J.10.6 — no capture precision stated (chosen, not cited)
        Metric.Number("overflySeconds", "s", RoundingMode.Truncate, 1, whenNotRecorded: 0),  // F3J.10.3, 10.4 — seconds past working time are what the
                                                                                //   timekeeper records; a flight landing within time has none
        Metric.Flag("touchedByCompetitor", whenNotRecorded: false),                 // F3J.10.8 — the touch forfeits the bonus; absence ⇒ no touch
        Metric.Flag("restedWithin75m", whenNotRecorded: true),                      // F3J.5.1 e — the outside-75m cancellation is what is recorded;
                                                                                //   absence ⇒ came to rest within 75 m
    ];

    // The F3J.10.5 landing table, declared once so copies cannot drift. NZ.4.12's NZ
    // gliding landing table is the same, row for row.
    internal static ImmutableArray<LookupRow> LandingRows => // F3J.10.5
                                                             // exact 0 = paper "beyond the tape" → zero landing points (physically impossible reading, reserved)
        Rows.UpTo(0, 0)
            .ThenUpTo(0.2m, 100)
            .ThenUpTo(0.4m, 99)
            .ThenUpTo(0.6m, 98)
            .ThenUpTo(0.8m, 97)
            .ThenUpTo(1.0m, 96)
            .ThenUpTo(1.2m, 95)
            .ThenUpTo(1.4m, 94)
            .ThenUpTo(1.6m, 93)
            .ThenUpTo(1.8m, 92)
            .ThenUpTo(2.0m, 91)
            .ThenUpTo(3.0m, 90)
            .ThenUpTo(4.0m, 85)
            .ThenUpTo(5, 80)
            .ThenUpTo(6, 75)
            .ThenUpTo(7, 70)
            .ThenUpTo(8, 65)
            .ThenUpTo(9, 60)
            .ThenUpTo(10, 55)
            .ThenUpTo(11, 50)
            .ThenUpTo(12, 45)
            .ThenUpTo(13, 40)
            .ThenUpTo(14, 35)
            .ThenUpTo(15, 30)
            .Rest(0);

    // ---- the preliminary task ----------------------------------------------

    private static TaskDefinition TaskD => new()
    {
        Code = "D",
        Name = "Duration",
        Metrics = FlightMetrics,
        Flights = new LastFlight(),
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },    // F3J.6.2 b "exactly ten (10) minutes duration"
        Group = new() { MinPerGroup = 6, MinEnforcement = MinEnforcement.Should },  // F3J.6.1 a) "should" — SHOULD-level minimum (cf. advisory F3J.13.1 c)): warn, don't refuse
        Normalise = new()
        {
            Direction = NormalisationDirection.HigherIsBetter,
            WinnerScore = 1000,
            Round = new(RoundingMode.Truncate, 0.1m),                          // F3J.10.11 "recorded (truncated) to one place after the decimal point"
        },
        // F3J.10.4 and F3J.5.1 zero the flight, not just flight points, so F3J.10.3's −30
        // cannot survive. FlightValidWhen keeps the voided flight selected.
        FlightValidWhen = Predicate.All(
            Predicate.LessThanOrEqual("overflySeconds", 60),                                        // F3J.10.4 "a zero score will be recorded for overflying … by more than one (1) minute"
            Predicate.Is("restedWithin75m", true)),                                    // F3J.5.1 e: zero if part of the model comes to rest
                                                                                       //   more than 75 metres from the landing circle centre
        Score =
        [
            ScoreTerm.Rate("flightTime", 1, cap: 599),                                 // F3J.10 1 pt/s, cap 9:59: a 600 reading is a flyaway; timed to end of working time (F3J.10.1 c)

            // A derived deduction, not a Penalty: it falls out of the measured overfly.
            ScoreTerm.When(Predicate.GreaterThan("overflySeconds", 0), ScoreTerm.Constant(-30)),                // F3J.10.3

            ScoreTerm.When(Predicate.All(Predicate.Equal("overflySeconds", 0),                            // F3J.10.9
                         Predicate.Is("touchedByCompetitor", false),                  // F3J.10.8
                         Predicate.LessThan("flightTime", 600)),                      // horn: 600 means flyaway → no landing (F3J.10.9)
                   ScoreTerm.Lookup("landingDistance", LandingRows)),
        ],
    };

    // Only working time and flight-points cap differ; the restated score block shares
    // the landing table declared above.
    private static TaskDefinition FlyoffTaskD => TaskD with
    {
        Name = "Duration (fly-off)",
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 900 },    // F3J.11.2 "fifteen (15) minutes duration" for fly-off qualifiers
        Score =
        [
            ScoreTerm.Rate("flightTime", 1, cap: 899),                                 // F3J.10 1 pt/s, cap at 14:59 for the fly-off: a 900 reading is a flyaway, never out-scores a landed 14:59
            ScoreTerm.When(Predicate.GreaterThan("overflySeconds", 0), ScoreTerm.Constant(-30)),                // F3J.10.3
            ScoreTerm.When(Predicate.All(Predicate.Equal("overflySeconds", 0),                            // F3J.10.9
                         Predicate.Is("touchedByCompetitor", false),                  // F3J.10.8
                         Predicate.LessThan("flightTime", 900)),                      // horn: 900 means flyaway → no landing (F3J.10.9)
                   ScoreTerm.Lookup("landingDistance", LandingRows)),
        ],
    };

    // ---- the definition ----------------------------------------------------

    public static ClassDefinition Definition => new()
    {
        Name = "RC Thermal Duration Gliders",
        FaiDesignation = "F3J",
        Version = "FAI F3 Soaring 2025 ed.2",
        FinalRanking = FinalRankingKind.SplitByPromotion,                      // F3J.11 qualifiers ranked on the fly-off, the rest on qualifying

        Parameters =
        [
            Params.Number("flyoffSize", @default: 9,
                label: "Fly-off size",
                description: "Pilots promoted to the fly-off — at least 9; the CD may raise the number (F3J.11)."),                          // F3J.11 top >= 9; the CD may raise the number
            Params.Flag("carryPenalties",
                label: "Carry penalties to fly-off",
                description: "Whether preliminary-round penalties carry into the fly-off (rules silent; CD decides)."),                                     // F3J states nothing (silence is a parameter)
            Params.Number("flyoffMinRounds",
                label: "Fly-off minimum rounds",
                description: "Minimum fly-off rounds for a valid fly-off (rules state no minimum; CD decides)."),                                  // F3J.11 states no fly-off minimum
        ],

        Reflight = new()
        {
            EntitledScores = ReflightSelection.Replacement,                     // F3J.4
            OthersScore = ReflightSelection.BetterOf,                           // F3J.4
            MinNewGroupSize = 4,                                                // F3J.4
        },

        Penalties =
        [
            Deduct("towlineNotClearedWithin30s", 100),                          // F3J.8.3
            Deduct("nonConformingWinch", 1000),                                 // F3J.8.2 p
            Deduct("unauthorisedTransmission", 300),                            // F3J.7 d

            // F3J.2.4 c: one penalty per attempt. Reading: governs all of F3J.2.4, so d) joins.
            Excluded("safetyAreaObjectContact", 300),                           // F3J.2.4 a
            Excluded("safetyAreaPersonContact", 1000),                          // F3J.2.4 b
            Excluded("safetySpaceNotLeft", 300),                                // F3J.2.4 d
        ],

        // F3J.11 is silent on a total floor; the general rule ("A score that would go
        // negative is recorded as zero", penalties still stand) applies.
        FloorTotalAtZero = true,

        Phases =
        [
            new()
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                Validity = new() { MinRounds = 4 },                             // F3J.3.1 a
                // no tie-breaks: F3J.11 covers fly-off placing only
                Drops =
                [
                    new()
                    {
                        Dimension = DropDimension.ByRound,
                        DropCount = 1,
                        ApplyWhenRoundsCompletedAtLeast = 8,                    // F3J.3.1 a "if more than 7 qualification rounds are flown"
                    },                                                          //   — the highest threshold of the six
                ],
                Tasks = [TaskD],
            },

            new()
            {
                Ordinal = 2,
                Type = PhaseType.Flyoff,                                        // F3J.11
                Promotion = new()
                {
                    Kind = PromotionKind.TopN,
                    TopN = NumberOrParam.Param("flyoffSize"),
                    MinGroupSize = 9,                                           // F3J.11 top >= 9, a single group
                    MaxGroupSize = null,                                        // `..unlimited`
                    CarryPenalties = FlagOrParam.Param("carryPenalties"),       // F3J states nothing about carry-over, so the CD decides
                },                                                              //   at setup and the choice is logged
                Validity = new() { MinRounds = NumberOrParam.Param("flyoffMinRounds") },  // not stated for F3J
                // No drop (F3J.3.1 a). Tie-break F3J.11.4: qualifying ranking, phase ordinal 1.
                TieBreaks = [new QualifyingPosition { SourcePhaseOrdinal = 1 }],  // F3J.11.4
                Tasks = [FlyoffTaskD],
            },
        ],
    };

    private static PenaltyDefinition Deduct(string infraction, decimal points) => new()
    {
        InfractionType = infraction,
        Effects = [new(PenaltyEffect.DeductPoints, points)],
    };

    private static PenaltyDefinition Excluded(string infraction, decimal points) => new()
    {
        InfractionType = infraction,
        ExclusionGroups = ["safetyRules"],
        Effects = [new(PenaltyEffect.DeductPoints, points)],
    };
}
