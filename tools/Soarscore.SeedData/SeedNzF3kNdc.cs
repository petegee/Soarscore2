// NZ F3K NDC (NZ.2.2, NZ.2.3): FAI F3K.x tasks B, D, G, H (NZ.2.2(c)), raw sums at 0.1 s.
// F3K.9.1, F3K.9.6 and penalties carry (ruling); F3K.10's five rounds cannot: 4 by ruling.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedNzF3KNdc
{
    // ---- metricSet f3kFlight -----------------------------------------------
    // flightTime is demanded (F3K.7, NZ.2.3(a)); flags are F3K.9.3 and F3K.7 exceptions.

    private static ImmutableArray<MetricDefinition> FlightMetrics =>
    [
        Metric.Number("flightTime", "s", RoundingMode.Truncate, 0.1m, duration: true),  // F3K.7; NZ.2.3(a) recorded to 0.1 s, truncated
        Metric.Flag("landedWithinWindow", whenNotRecorded: true),       // F3K.9.3 (carried by NZ.2.2) — "lands later ⇒ that flight will
                                                                    //   score zero" is what is recorded; absence ⇒ within the window
        Metric.Flag("launchedInWorkingTime", whenNotRecorded: true),    // F3K.7 (carried by NZ.2.2) — the early-launch zero is what is
                                                                    //   recorded; absence ⇒ in time
    ];

    // ---- tasks: B, D, G, H only (NZ.2.3(a)) -------------------------------

    private static TaskDefinition TaskB => new()
    {
        Code = "B",
        Name = "Next to last and last flight",                                 // F3K.11.2
        Metrics = FlightMetrics,
        Flights = new LastNFlights(2),
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = NumberOrParam.Param("workingTime.B") },
        Group = new() { MinPerGroup = 5, MinEnforcement = MinEnforcement.Should },  // F3K.9.1 (carries by ruling; governs the draw) requires at least 5 in a group; Should records NZ club practice, not the rule
                                                                                    // NO normalise: NZ.2.3(a) "Total is sum of raw scores"
        FlightValidWhen = Predicate.All(
            Predicate.Is("landedWithinWindow", true),                                  // F3K.9.3
            Predicate.Is("launchedInWorkingTime", true)),                              // F3K.7
        Score = [ScoreTerm.Rate("flightTime", 1, cap: NumberOrParam.Param("maxFlight.B"))],  // F3K.11.2; NZ.2.3(b) worked example 55 + 85 = 140
    };

    // SeedF3K's D inherits A's score term through `like`; this definition
    // restates it explicitly since it has no `like` parent to inherit from.
    private static TaskDefinition TaskD => new()
    {
        Code = "D",
        Name = "Two flights",                                                  // F3K.11.4
        Metrics = FlightMetrics,
        Flights = new AllFlights(),
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 600, MaxLaunches = 2 },
        Group = new() { MinPerGroup = 5, MinEnforcement = MinEnforcement.Should },  // F3K.9.1 carries (ruling); see TaskB
        // NO normalise — see TaskB
        FlightValidWhen = Predicate.All(
            Predicate.Is("landedWithinWindow", true),                                  // F3K.9.3
            Predicate.Is("launchedInWorkingTime", true)),                              // F3K.7
        Score = [ScoreTerm.Rate("flightTime", 1, cap: 300)],                           // F3K.11.4 "300 s each, both flights summed"
    };

    private static TaskDefinition TaskG => new()
    {
        Code = "G",
        Name = "Five longest flights",                                         // F3K.11.7
        Metrics = FlightMetrics,
        Flights = new BestNFlights { Count = 5 },
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
        Group = new() { MinPerGroup = 5, MinEnforcement = MinEnforcement.Should },  // F3K.9.1 carries (ruling); see TaskB
        // NO normalise — see TaskB
        FlightValidWhen = Predicate.All(
            Predicate.Is("landedWithinWindow", true),                                  // F3K.9.3
            Predicate.Is("launchedInWorkingTime", true)),                              // F3K.7
        Score = [ScoreTerm.Rate("flightTime", 1, cap: 120)],                           // F3K.11.7
    };

    // The target is the cap. F3K.11.8 targets the four longest flights, so rankBy
    // flightTime. Worked example NZ.2.3(e): 569.
    private static TaskDefinition TaskH => new()
    {
        Code = "H",
        Name = "1, 2, 3 and 4 minute targets, any order",                      // F3K.11.8
        Metrics = FlightMetrics,
        Flights = new BestNFlights
        {
            Count = 4,
            RankByMetric = "flightTime",
            Targets = TargetAssignment.AnyOrder,
            TargetValues = [60, 120, 180, 240],
        },
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
        Group = new() { MinPerGroup = 5, MinEnforcement = MinEnforcement.Should },  // F3K.9.1 carries (ruling); see TaskB
        // NO normalise — see TaskB
        FlightValidWhen = Predicate.All(
            Predicate.Is("landedWithinWindow", true),                                  // F3K.9.3
            Predicate.Is("launchedInWorkingTime", true)),                              // F3K.7
        Score = [ScoreTerm.Rate("flightTime", 1)],                                     // F3K.11.8
    };

    // ---- the definition ----------------------------------------------------

    public static ClassDefinition Definition => new()
    {
        Name = "RC Hand-Launch Gliders (NDC format)",
        FaiDesignation = "F3K",                                                // S5 §3.8.1: this rulebook class IS FAI F3K
        Version = "NZMAA Section 5 Soaring, October 2024 Rev 3.0",
        // no finalRanking: one phase, as NZ.2.2 has no fly-off

        // NZ.2.3(b) restates the 10 and 7 minute variants; nothing else is a parameter.
        Parameters =
        [
            Params.Number("workingTime.B", "s", 600, [420, 600], ParameterBindingPoint.PerRound,
                label: "Task B working time",
                description: "Working time for Task B — 10 min, 7 min for large fields (F3K.11.2; NZ.2.3(b)). Set per round."),  // F3K.11.2; NZ.2.3(b)
            Params.Number("maxFlight.B", "s", 240, [180, 240], ParameterBindingPoint.PerRound,
                label: "Task B max flight",
                description: "Maximum scoring flight for Task B — 240 s, 180 s for large fields (F3K.11.2; NZ.2.3(b)). Set per round."),    // F3K.11.2; NZ.2.3(b)
        ],

        Reflight = new()
        {
            EntitledScores = ReflightSelection.Replacement,                    // F3K.9.6 carries (ruling 2)
            OthersScore = ReflightSelection.BetterOf,                          // F3K.9.6
            MinNewGroupSize = 4,                                               // F3K.9.6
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

            // F3K.4.1 deducts via F3K.4.3; this adds the round zero, so two infractions.
            new()
            {
                InfractionType = "personContactAtLaunch",
                Effects = [new(PenaltyEffect.ZeroRound)],                       // F3K.4.1 "in addition … a zero score for the whole round"
            },
        ],

        // Competition-total floor: NZ rulebook silent — applied per owner decision
        //   2026-09-30 (universal corpus-wide application).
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
                    RequireDistinctTaskPerRound = true,                        // ruling: 4 rounds, one per task (B, D, G, H each once)
                    MaxRounds = 4,                                             // ruling; NZ.2.2 is silent, NZ.2.4/NZ.7.4(h) state 4
                },
                Validity = new() { MinRounds = 4 },                            // ruling
                // no drop (NZ.2.3(a)); no tie-break stated, owner ruling: ties stand equal
                TieBreaks = [new EqualPlaces()],                               // Pete 2026-09-04: ties stand equal, every placing
                Tasks = [TaskB, TaskD, TaskG, TaskH],                          // NZ.2.3(a) catalogue B/D/G/H only
            },
        ],
    };

    private static PenaltyDefinition Excluded(string infraction, decimal points) => new()
    {
        InfractionType = infraction,
        ExclusionGroups = ["safetyInfraction"],
        Effects = [new(PenaltyEffect.DeductPoints, points)],
    };

    // ---- arithmetic check (no stated maxima, unlike NZ.7.4(h)(iii)) --------
    // B 2x240 + D 2x300 + G 5x120 + H 600 = 2280 raw, no normalising or discard.
}
