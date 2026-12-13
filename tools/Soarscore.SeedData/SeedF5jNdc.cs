// NZ F5J NDC format: NZ.2.4(c) carries FAI 5.5.11 (including re-flight 5.5.11.6);
// NZ.2.4(b)/(d) fix 4 rounds summing raw scores, so no 5.5.11.13 fly-off or drop.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedF5JNdc
{
    // ---- metricSet f5jFlight -----------------------------------------------
    // Adds landedWithin75m (NZ.2.4(h)); a blank startHeight zeroes the flight (5.5.11.7 e).

    private static ImmutableArray<MetricDefinition> FlightMetrics =>
    [
        Metric.Number("flightTime", "s", RoundingMode.Truncate, 1, duration: true),                 // 5.5.11.12 b truncated to the nearest second
        Metric.Number("startHeight", "m", RoundingMode.Truncate, 1),                // 5.5.11.12 d truncated to the nearest metre
        Metric.Number("landingDistance", "m", RoundingMode.Truncate, 0.1m),         // 5.5.11.12 i — no capture precision is
                                                                                //   stated; 0.1 m is chosen, not cited.
        Metric.Number("overflySeconds", "s", RoundingMode.Truncate, 1,
            whenNotRecorded: 0),                                               // 5.5.11.12 g, k (carried by NZ.2.4(c)) — seconds past working
                                                                                //   time; a flight landing within time has none
        Metric.Flag("touchedByCompetitor", whenNotRecorded: false),                 // 5.5.11.12 j (carried by NZ.2.4(c)) — the touch forfeits the
                                                                                //   bonus; absence ⇒ no touch
        Metric.Flag("landedWithin75m", whenNotRecorded: true),                      // NZ.2.4(h) "No points if landing more than 75m from the
                                                                                //   landing spot" (as FAI 5.5.11.7 d); absence means within
    ];

    // The 5.5.11.12 tables, per NZ.2.4(f): start height "as per 5.5.11.12.e", landing
    // "max of 50 as per 5.5.11.12.h".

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
        Flights = new SingleFlight(),                                           // 5.5.11.5 b "only one attempt at each flight" (carried by NZ.2.4(c))
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 600,                                                 // 5.5.11.8.2 b working time 10 minutes
            PreparationTime = 300,                                             // 5.5.11.8.2 a "competitors are entitled to five (5) minutes preparation time"
            MaxLaunches = 1,                                                   // 5.5.11.5 b — one attempt, enforced at capture
        },
        Group = new() { MinPerGroup = 6, MinEnforcement = MinEnforcement.Should },  // 5.5.11.8.1 a) "should", via NZ.2.4(c): warns on the DRAW (cf. 5.5.11.14.1 d)-e))
                                                                                    // NO normalise (NZ.2.4(d) disregards 5.5.11.12 l/m); voids zero it (5.5.11.12 g).
        FlightValidWhen = Predicate.All(
            Predicate.LessThanOrEqual("overflySeconds", 60),                                        // 5.5.11.12 g "zero score … for overflying by more than one (1) minute"
            Predicate.IsRecorded("startHeight"),   // 5.5.11.7 e (carried by NZ.2.4(c))
            Predicate.Is("landedWithin75m", true)),                                    // NZ.2.4(h); FAI 5.5.11.7 d

        // 5.5.11.12 f via NZ.2.4(f): floor at zero. NZ.2.4(e)'s strict 10:00 changes no number.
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

    // ---- the definition ----------------------------------------------------

    public static ClassDefinition Definition => new()
    {
        Name = "RC Electric Powered Thermal Duration Gliders (NDC format)",
        FaiDesignation = "F5J",                                                // NZ.2.4(c): this rulebook class IS FAI F5J
        Version = "NZMAA Section 5 Soaring, October 2024 Rev 3.0",
        // SinglePhase: a fly-off (5.5.11.13) would break NZ.2.4's raw sum, so its
        // parameters do not carry; the group minimum is the literal 6 (5.5.11.8).
        Reflight = new()
        {
            EntitledScores = ReflightSelection.Replacement,                     // 5.5.11.6 carries per NZ.2.4(c)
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

        // NZ.2.4(c) carries 5.5.11.12 n: a negative total is recorded as zero (also an
        // owner decision for every class).
        FloorTotalAtZero = true,

        Phases =
        [
            new()
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                Rounds = new()
                {
                    Kind = CompositionKind.FixedSequence,
                    TasksPerRound = 1,
                    MaxRounds = 4,                                             // NZ.2.4(b) "A NDC contest will comprise 4 rounds"
                },
                Validity = new() { MinRounds = 4 },                            // NZ.2.4(b) — the four rounds; no fewer makes the stated sum
                // No drop (NZ.2.4(d)). No tie-break (5.5.11.13 h is fly-off): owner says ties stand.
                TieBreaks = [new EqualPlaces()],                               // Pete 2026-09-04: ties stand equal, every placing
                Tasks = [TaskD],
            },
        ],
    };

    private static PenaltyDefinition Deduct(string infraction, decimal points) => new()
    {
        InfractionType = infraction,
        Effects = [new(PenaltyEffect.DeductPoints, points)],
    };

    // ---- arithmetic check --------------------------------------------------
    // 599 (5.5.11.12 c) + 50 (h) at 0 m (e) = 649, x4 = 2596 (NZ.2.4(d), no 5.5.11.12 m).
}
