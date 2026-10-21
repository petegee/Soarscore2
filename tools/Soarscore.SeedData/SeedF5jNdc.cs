// NZ F5J — RC Electric Powered Thermal Duration Gliders, NDC format
// Rule refs: NZMAA Flying Rules, Section 5: Soaring, October 2024 Rev 3.0
//            (NZ.2.4);
//            FAI Sporting Code Volume F5 Electric 2026 ed.2 (5.5.11.x), carried
//            wholesale by NZ.2.4(c) "Contest rules as per FAI Section 4 –
//            Aeromodelling Volume F5 Radio Control Electric Powered Model Aircraft".
//
// NZ.2.4 varies the scoring frame, not the tasks: the task, its metrics, the two
// scoring tables of 5.5.11.12 (NZ.2.4(f) restates both numbers), the re-flight rule
// (5.5.11.6) and the penalty schedule all carry per NZ.2.4(c). What changes is the
// pipeline — NZ.2.4(b) fixes the contest at 4 rounds, NZ.2.4(d) disregards
// 5.5.11.12.m (normalisation) and scores "the sum of the Raw Scores from the four
// rounds", and the FAI fly-off (5.5.11.13) is varied away: it would nullify the
// stated raw-sum total, so there is no second phase, no promotion and no drop.
// NZ.2.4(e) demands the 10:00 working time be "strictly and accurately enforced" —
// an operational duty on the contest, not a different number, so the task's 600 s
// stands. NZ.2.4(h) "No points if landing more than 75m from the landing spot"
// restates FAI 5.5.11.7 d; SeedF5J does not encode it, so this definition makes it
// explicit.
//
// That is a different pipeline, not a different number, so it is a different
// CompetitionClass — same reasoning as SeedNzMNdc / SeedNzF3kNdc.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedF5JNdc
{
    // ---- metricSet f5jFlight -----------------------------------------------
    // SeedF5J's flight metrics verbatim, plus landedWithin75m (NZ.2.4(h)).
    // flightTime, startHeight and landingDistance are demanded observations —
    // no assumption. startHeight stays a demanded Number with NO assumption:
    // with the flight gate reading its recordedness (Predicate.IsRecorded) it
    // can no longer pend — its only absence path is the gate, which zeroes the
    // flight per 5.5.11.7 e (carried by NZ.2.4(c)). Blank ⇒ zero, typed ⇒ valid:
    // ONE input. The rejected second-input encoding — a startHeightRecorded
    // demanded Flag the organiser had to tick alongside the height — is gone
    // (kanban/completed/add-recorded-predicate.md).
    // overflySeconds, touchedByCompetitor and landedWithin75m are the rulebook's
    // recorded EXCEPTIONS, so absence resolves to compliance.

    private static ImmutableArray<MetricDefinition> FlightMetrics =>
    [
        Metric.Number("flightTime", "s", RoundingMode.Truncate, 1),                 // 5.5.11.12 b truncated to the nearest second
        Metric.Number("startHeight", "m", RoundingMode.Truncate, 1),                // 5.5.11.12 d truncated to the nearest metre
        Metric.Number("landingDistance", "m", RoundingMode.Truncate, 0.1m),         // 5.5.11.12 i — the rules state no capture precision, and a
                                                                                //   MetricDefinition precision is not coverable by a Parameter
                                                                                //   (F12 residual). Chosen, not cited.
        Metric.Number("overflySeconds", "s", RoundingMode.Truncate, 1,
            whenNotRecorded: 0),                                               // 5.5.11.12 g, k (carried by NZ.2.4(c)) — seconds past working
                                                                                //   time are what the timekeeper records; a flight landing
                                                                                //   within time has none
        Metric.Flag("touchedByCompetitor", whenNotRecorded: false),                 // 5.5.11.12 j (carried by NZ.2.4(c)) — the touch forfeits the
                                                                                //   bonus; absence ⇒ no touch
        Metric.Flag("landedWithin75m", whenNotRecorded: true),                      // NZ.2.4(h) "No points if landing more than 75m from the
                                                                                //   landing spot"; FAI 5.5.11.7 d — the FAI seed omits it
                                                                                //   (2.4(h) restates 5.5.11.7 d for the NDC, so it is
                                                                                //   encoded here); the outside-75m zero is what is recorded,
                                                                                //   absence ⇒ within
    ];

    // The two scoring tables of 5.5.11.12, carried per NZ.2.4(c) and restated by
    // NZ.2.4(f): start height "as per 5.5.11.12.e", landing "max of 50 as per
    // 5.5.11.12.h" (notation §7.1). Declared once, used by the one task.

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
        Group = new() { MinPerGroup = 6, MinEnforcement = MinEnforcement.Should },  // 5.5.11.8.1 a) "should" carries per NZ.2.4(c) and governs the DRAW only — SHOULD-level minimum (cf. advisory 5.5.11.14.1 d)-e)): warn, don't refuse
                                                                                    //   its normalisation sentences (5.5.11.12 l/m) are
                                                                                    //   superseded by NZ.2.4(d)'s raw-sum total
                                                                                    // NO normalise (F25): NZ.2.4(d) "Disregard 5.5.11.12.m and score the sum
                                                                                    //   of the Raw Scores from the four rounds" — there is no normalisation
                                                                                    //   scale anywhere in this class.
                                                                                    // All three conditions zero THE FLIGHT, not one term (F17). Written as
                                                                                    // term wrappers they had to be repeated on all three score terms, and the
                                                                                    // start-height deduction below is negative — so a long overfly scored 0
                                                                                    // flight points, 0 landing bonus and a NEGATIVE height deduction, where
                                                                                    // 5.5.11.12 g says "a zero score will be recorded".
        FlightValidWhen = Predicate.All(
            Predicate.LessThanOrEqual("overflySeconds", 60),                                        // 5.5.11.12 g "zero score … for overflying by more than one (1) minute"
            Predicate.IsRecorded("startHeight"),   // 5.5.11.7 e (carried by NZ.2.4(c))
            Predicate.Is("landedWithin75m", true)),                                    // NZ.2.4(h); FAI 5.5.11.7 d

        // 5.5.11.12 f via NZ.2.4(f) "Scoring as per 5.5.11.12": "Where the score
        //   is negative (below zero), a zero score will be recorded. Note that
        //   any penalty points applied in the round will remain effective."
        //   Task-round grain — one flight per round in this class, so the
        //   per-round and per-launch readings coincide
        //   (kanban/completed/minimum-score-floor.md WI-3).
        FloorAtZero = true,

        Score =
        [
            ScoreTerm.Rate("flightTime", 1, cap: 599),                                 // 5.5.11.12 c 1 pt per full second, cap at 9:59: a 600 reading is a flyaway, never out-scores a landed 9:59

            // Start-height deduction. Cumulative bands: 0.5/m for the first 200 m
            // and 3/m thereafter, so 220 m deducts 100 + 60 = 160, not 660.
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
        // no finalRanking: NZ.2.4(b) + d fix the contest at four rounds scored as
        //   their raw sum; the FAI fly-off (5.5.11.13) would nullify that and is
        //   varied away — one phase, so SinglePhase

        // No parameters: the fly-off parameters (flyoffMaxGroup, flyoffMinRounds)
        //   do not carry — there is no fly-off — and the group minimum is the
        //   literal 6 (5.5.11.8), not a binding.
        Reflight = new()
        {
            EntitledScores = ReflightSelection.Replacement,                     // 5.5.11.6 carries per NZ.2.4(c)
            OthersScore = ReflightSelection.BetterOf,                           // 5.5.11.6
            MinNewGroupSize = 6,                                                // 5.5.11.6 — 6, not the 4 used by F3J/F3K/F5K
        },

        // 5.5.11.4 a: all safety penalties are deducted from the final score and
        // listed on the round's score sheet; 5.5.11.12 n makes them cumulative and
        // deducted at the end of the preliminary rounds. Both are `deduct`, and a
        // deduction lands at the final aggregate by definition — F5J is where that
        // is most explicitly stated. The counter-cases are 5.5.11.10 d and
        // 5.5.11.7 g, which annul an ATTEMPT and so can only act at the raw score,
        // where a flight is still a distinguishable thing to zero.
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
                // ZeroFlight, not ZeroRound: 5.5.11.10 d says "An ATTEMPT is
                // annulled and recorded as zero", and an attempt is a flight. In
                // F5J the two coincide numerically — one task, one scoring flight
                // per round — but they are not the same statement, and the
                // difference would bite the moment a round held two tasks.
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

        // Competition-total floor, class-level: NZ.2.4(c) carries FAI 5.5.11.12 n
        //   whole (NZ.2.4(d) disregards only m) — "In case the total score after
        //   deduction of the penalties is negative, a zero (0) score will be
        //   recorded" — plus owner decision 2026-09-30 (universal corpus-wide
        //   application).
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
                // no drop: NZ.2.4(d) "the sum of the Raw Scores from the four
                //   rounds" — a dropped round would contradict it
                // no tie-breaks: 5.5.11.13 h covers fly-off placing only and
                //   there is no fly-off here; the NZ rules state none anywhere
                //   (docs/rules/nz/00-nz-general-rules.md:117), and Pete's
                //   2026-09-04 ruling fixes what that silence left open:
                //   ties are never broken — equal places ("1st equal") at
                //   every placing
                TieBreaks = [new EqualPlaces()],                               // Pete 2026-09-04: ties stand equal, every placing
                                                                                //   encoding: kanban/completed/tie-break-policy-in-class-definition.md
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
    // Per-round max: 599 flight (5.5.11.12 c, capped at 9:59 — a 600 reading is
    //   a flyaway, never a landed 10:00) + 50 landing (5.5.11.12 h) - 0
    //   start-height deduction at a 0 m launch (5.5.11.12 e) = 649. NZ.2.4(d)
    //   scores the raw sum of the four rounds: 4 x 649 = 2596.
    // Realistically a perfect round is not launched at 0 m: a 200 m launch costs
    //   100 (0.5/m to 200 m), so a perfect 200 m-launch round scores 550.
    // Any evaluator that normalises (per 5.5.11.12 m) or drops a round does not
    //   produce these.
}
