// NZ F5K (NZ Class Q), NDC format NZ.7.8(mm): 4 rounds, Tasks A, B, C, E, raw sums.
// Not FAI F5K: fixed NLH 60 m (NZ.7.8(hh)(ii)), overflying window zeroes (NZ.7.8(z)(ii)).

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedF5KNdc
{
    // ---- metricSet nzF5kFlight ---------------------------------------------
    // Demanded: flightTime, launchAltitude (NZ.7.8(hh)(iii)). Flags are exceptions.
    internal static ImmutableArray<MetricDefinition> FlightMetricsAt(decimal timePrecision) =>
    [
        // Rounding mode is unstated; Truncate is chosen, following FAI 5.5.10.6 f
        // ("59.99 seconds is recorded at 59.9 seconds").
        Metric.Number("flightTime", "s", RoundingMode.Truncate, timePrecision, duration: true),
        Metric.Number("launchAltitude", "m", RoundingMode.Truncate, 1),             // NZ.7.8(hh)(iii): recorded in the AMRT, measured during the
                                                                                //   10 s after motor stop; whole metres (the worked table)
        Metric.Flag("landedInLandingArea", whenNotRecorded: true),                  // NZ.7.8(l)(iii)/(iv)/(v) — landing outside the Launch and Landing
                                                                                //   Area ⇒ the flight zero is what is recorded; absence ⇒ inside
        Metric.Flag("overflewLandingWindow", whenNotRecorded: false),               // NZ.7.8(z)(ii) — landing after the 15 s window ⇒ the flight
                                                                                //   zero is what is recorded; absence ⇒ within it
        Metric.Flag("launchedInWindow", whenNotRecorded: true),                     // NZ.7.8(w)(iv) — the early launch zero is
                                                                                //   recorded; absence means in window (Task A, and B/C/E's 3 s window)
        Metric.Flag("touchedBeforeStop", whenNotRecorded: false),                   // NZ.7.8(l)(ii) — the touch (flight continues until grounded and
                                                                                //   stopped, then zero) is what is recorded; absence ⇒ no touch
    ];

    // Shared by all four tasks. NZ.7.8(z)(ii) zeroes where FAI 5.5.10.12 a deducts 100;
    // landing outside the area zeroes (NZ.7.8(l)(iv)), with no -10 tier.
    internal static AllOf FlightValidWhen =>
        Predicate.All(
            Predicate.Is("landedInLandingArea", true),                                 // NZ.7.8(l)(iii)/(iv)
            Predicate.Is("overflewLandingWindow", false),                              // NZ.7.8(z)(ii)
            Predicate.Is("launchedInWindow", true),                                    // NZ.7.8(w)(iv) (Task A); 3 s mass-launch window (B/C/E)
            Predicate.Is("touchedBeforeStop", false));                                 // NZ.7.8(l)(ii)

    // NZ.7.8(hh)(v)–(vii) adjustment, signed integral as 5.5.10.4: 41 m = +30, 70 m = -12.
    internal static PiecewiseTerm LaunchAdjustment =>                       // NZ.7.8(hh)(v)–(vii)
        ScoreTerm.Piecewise("launchAltitude",
            Bands.Below(-6, -2).UpTo(-2, -1).UpTo(2, 0).UpTo(6, -1).Rest(-2),
            60);                                                           // NLH fixed 60 — NZ.7.8(hh)(ii) (FAI's is a choice, 5.5.10.3)

    // ---- Task A, the base: four targets in any order, each only a clamp ----

    internal static TaskDefinition TaskA => new()
    {
        Code = "A",
        Name = "1, 2, 3, 4 minute flights in any order",                       // NZ.7.8(ll)(i)
        Metrics = FlightMetricsAt(0.1m),                                       // NZ.7.8(mm)(iv): NDC timing is to 0.1 s
        Flights = new BestNFlights
        {
            Count = 4,
            // The target clamps the time (NZ.7.8(ll)(i)), so ranking by score would be
            // circular: rank by raw flight time.
            RankByMetric = "flightTime",
            Targets = TargetAssignment.AnyOrder,
            TargetValues = [60, 120, 180, 240],                                // NZ.7.8(ll)(i)
        },
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 600,                                                 // NZ.7.8(ll)(i): four launches max within a 10 min window
            PreparationTime = 180,                                             // NZ.7.8(aa)(i) "at least 3 minutes" — the stated floor
            MaxLaunches = 4,                                                   // NZ.7.8(ll)(i)
        },
        Group = new() { MinPerGroup = NumberOrParam.Param("minPerGroup") },    // NZ.7.8(y) states no group minimum; draw only
                                                                               // NO normalise: NZ.7.8(mm)(iii) "Do NOT Normalize scores"
        RawScore = new(RoundingMode.Truncate, 0.1m),                           // chosen, not cited: raw-score rounding unstated; 0.1 s per NZ.7.8(mm)(iv)
        FlightValidWhen = FlightValidWhen,                                     // NZ.7.8(l)(ii)/(iv); 7.8(z)(ii); 7.8(w)(iv)

        // NZ.7.8(c)(iv): floor negatives at zero per task-round, as 5.5.10.15 (owner decision).
        FloorAtZero = true,

        Score =
        [
            // NZ.7.8(ll)(i) "9.45 min" is read as 9:45 = 585 s, like 5.5.10.2's "9.59 min";
            // 600 s of targets less three 5 s turnarounds agrees.
            ScoreTerm.Rate("flightTime", 1, cap: 585, capScope: CapScope.PerTask),     // NZ.7.8(ll)(i)

            LaunchAdjustment,                                                  // NZ.7.8(hh)(v)–(vii)
        ],
    };

    // ---- B -----------------------------------------------------------------
    // Only the last flight counts; B's `score` drops A's PerTask cap.

    internal static TaskDefinition TaskB => TaskA with
    {
        Code = "B",
        Name = "Last flight",                                                  // NZ.7.8(ll)(ii)
        Flights = new LastFlight(),                                            // NZ.7.8(ll)(ii): the last flight counts; max flight 5 min
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 420,                                                 // NZ.7.8(ll)(ii): three launches max within a 7 min window
            PreparationTime = 180,                                             // NZ.7.8(aa)(i) — the stated floor
            MaxLaunches = 3,                                                   // NZ.7.8(ll)(ii)
        },
        Score =
        [
            ScoreTerm.Rate("flightTime", 1, cap: 300),                                 // NZ.7.8(ll)(ii): max flight 5 minutes

            // NZ.7.8(ll)(ii): cumulative on the last flight; deliberately not Task E's list.
            ScoreTerm.Lookup(Intrinsic.FlightSequence,                                 // intrinsic ref
                Rows.UpTo(1, 0).ThenUpTo(2, -10).Rest(-20)),                       // NZ.7.8(ll)(ii)

            LaunchAdjustment,                                                  // NZ.7.8(hh)(v)–(vii)
        ],
    };

    // ---- C -----------------------------------------------------------------

    internal static TaskDefinition TaskC => TaskA with
    {
        Code = "C",
        Name = "All up, Last down, 4 minutes maximum (3x)",                    // NZ.7.8(ll)(iii)
        Flights = new AllFlights(),                                            // NZ.7.8(ll)(iii): 3 flights total, all count
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            // NZ.7.8(ll)(iii) "No working time is necessary"; 258 s is the NZ.7.8(z)(iii)
            // per-attempt window (3 s launch, 240 s flight, 15 s landing).
            WorkingTime = 258,
            PreparationTime = 180,                                             // NZ.7.8(aa)(i) — the stated floor
            MaxLaunches = 3,                                                   // NZ.7.8(ll)(iii): 3 flights
        },
        Score =
        [
            // Max measured flight time 240 s; the time stops at landing or at
            // the 4-minute acoustic signal (NZ.7.8(ll)(iii)).
            ScoreTerm.Rate("flightTime", 1, cap: 240),                                 // NZ.7.8(ll)(iii)

            LaunchAdjustment,                                                  // NZ.7.8(hh)(v)–(vii)
        ],
    };

    // ---- E -----------------------------------------------------------------
    // Poker (NZ.7.8(ll)(v), no 30 s rule unlike 5.5.10.2); every launch is penalised.

    internal static TaskDefinition TaskE => TaskA with
    {
        Code = "E",
        Name = "Poker",                                                        // NZ.7.8(ll)(v)
        Metrics = [.. FlightMetricsAt(0.1m),
                   Metric.Number("targetTime", "s", RoundingMode.Truncate, 0.1m,
                       declaredBeforeLaunch: true)],                                       // NZ.7.8(ll)(v): the target is announced before each launch
        Flights = new AllFlights(),                                            // NZ.7.8(ll)(v): max 3 flights to achieve up to three targets
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 600,                                                 // NZ.7.8(ll)(v): working time 10 minutes
            PreparationTime = 180,                                             // NZ.7.8(aa)(i) — the stated floor
            MaxLaunches = 3,                                                   // NZ.7.8(ll)(v)
        },
        Score =
        [
            // A reached target is credited. NZ.7.8(ll)(v) .n's 9:50 vs 9:55 and its sum line
            // (487 vs 497) are defects; only .l's 9:59 cap is encoded.
            ScoreTerm.When(Predicate.GreaterThanOrEqual("flightTime", "targetTime"),
                   ScoreTerm.Rate("targetTime", 1, cap: 599)),                         // NZ.7.8(ll)(v)

            // NZ.7.8(ll)(v): the launch adjustment applies to achieved targets only.
            ScoreTerm.When(Predicate.GreaterThanOrEqual("flightTime", "targetTime"), LaunchAdjustment),        // NZ.7.8(ll)(v)

            // NZ.7.8(ll)(v): per-launch increments (-30), unlike Task B's cumulative rows (-20).
            ScoreTerm.Lookup(Intrinsic.FlightSequence,                                 // intrinsic ref
                Rows.UpTo(1, 0).ThenUpTo(2, -10).Rest(-20)),                       // NZ.7.8(ll)(v)
        ],
    };

    private static ImmutableArray<TaskDefinition> Catalogue => [TaskA, TaskB, TaskC, TaskE];

    // ---- the definition ----------------------------------------------------

    public static ClassDefinition Definition => new()
    {
        Name = "NZ F5K Hand Launch Electric Glider (NDC format)",
        // Blank: NZ Class Q is not FAI F5K; nothing in NZ.7.8 nominates the F5 rulebook.
        FaiDesignation = "",
        Version = "NZMAA Section 5 Soaring, October 2024 Rev 3.0",
        // SinglePhase: NZ.7.8(mm)(i)+c fix 4 rounds of raw sums, which a fly-off
        // (NZ.7.8(ff), via NZ.7.8(mm)(ii)) would nullify.

        Parameters =
        [
            Params.Number("minPerGroup",
                label: "Minimum per group",
                description: "Minimum pilots per group (NZ.7.8(y) states no minimum; CD decides)."),                                      // NZ.7.8(y) states no group minimum
        ],

        Reflight = new()
        {
            EntitledScores = ReflightSelection.Replacement,                    // NZ.7.8(bb)
            OthersScore = ReflightSelection.BetterOf,                          // NZ.7.8(bb)
            MinNewGroupSize = 4,                                               // NZ.7.8(bb)
        },

        Penalties =
        [
            // NZ.7.8(k)(ix) motor restart is "zero score for the TASK", so ZeroRound, not
            // FAI F5K's flight zero.
            ZeroRound("motorRestartInFlight"),                                 // NZ.7.8(k)(ix)
            ZeroRound("hitPersonOtherThanTimer"),                              // NZ.7.8(k)(ii) "zero for the task"
            ZeroFlight("nlhSettingDeviation"),                                 // NZ.7.8(k)(viii): NLH/motor-time setting deviation ->
                                                                               //   "zero score for the flight"
            ZeroRound("launchAfterMaxFlights"),                               // NZ.7.8(k)(x) "zero score for the task"

            // NZ.7.8(g)(i); the mid-air and first-ground-contact exceptions are field rulings.
            ZeroFlight("lostPart"),                                            // NZ.7.8(g)(i)

            // NZ.7.8(t)(i): zero flight for not leaving forbidden airspace when told (CD ruling).
            ZeroFlight("forbiddenAirspace"),                                   // NZ.7.8(t)(i)

            // NZ.7.8(p)(i)–(iii) off the final score; 7.8(q) highest only; 7.8(o)(i)/(r) unmodelled.
            Excluded("safetyAreaObjectContact", 100),                          // NZ.7.8(p)(i)
            Excluded("safetyAreaPersonContact", 300),                          // NZ.7.8(p)(i)i
            Excluded("personContactOutsideSafetyArea", 100),                   // NZ.7.8(p)(i)ii
        ],

        // NZ rules are silent on a total floor (owner decision applies it); the task
        // floor NZ.7.8(c)(iv) is separate.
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
                    RequireDistinctTaskPerRound = true,                        // NZ.7.8(mm)(i): 4 rounds and the catalogue has exactly
                                                                               //   4 tasks (A, B, C, E) — one each, by arithmetic
                    MaxRounds = 4,                                             // NZ.7.8(mm)(i) "will comprise 4 rounds"
                },
                Validity = new() { MinRounds = 4 },                            // NZ.7.8(mm)(i)
                // no drop (NZ.7.8(mm)(iii); 7.8(dd)(ii) needs 6+ rounds); no tie-break, places shared
                TieBreaks = [new EqualPlaces()],                               // Pete 2026-09-04: no fly-offs, no tie-breaking — equal places
                Tasks = Catalogue,                                             // NZ.7.8(mm)(iii): tasks A, B, C & E only
            },
        ],
    };

    private static PenaltyDefinition ZeroRound(string infraction) => new()
    {
        InfractionType = infraction,
        Effects = [new(PenaltyEffect.ZeroRound)],
    };

    private static PenaltyDefinition ZeroFlight(string infraction) => new()
    {
        InfractionType = infraction,
        Effects = [new(PenaltyEffect.ZeroFlight)],
    };

    private static PenaltyDefinition Excluded(string infraction, decimal points) => new()
    {
        InfractionType = infraction,
        ExclusionGroups = ["safetyInfraction"],
        Effects = [new(PenaltyEffect.DeductPoints, points)],
    };

    // ---- arithmetic check --------------------------------------------------
    // Raw caps before NZ.7.8(hh): A 585, B 300, C 720, E 599; 0.1 s (NZ.7.8(mm)(iv)).
}
