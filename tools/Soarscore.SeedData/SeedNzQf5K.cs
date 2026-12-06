// NZ F5K (NZ Class Q) — RC Hand Launch Electric Glider, standard contest format
// Rule refs: NZMAA Flying Rules, Section 5: Soaring, October 2024 Rev 3.0 —
//            NZ.7.8 (Class Q, hand-launch electric)
//
// The standard format over the rule content SeedF5KNdc shares: the launch
// adjustment, flight validity, penalties and tasks A, B, C and E. What differs
// is the scoring frame: whole-second flight times and task results, groups
// normalised to 1000 and truncated to one decimal (NZ.7.8(cc)), the lowest
// round dropped from six rounds (dd)(ii), a tie-break ladder (ee)(i), the
// optional fly-off (ff), and Task D (ll)(iv).

using System.Collections.Immutable;
using Soarscore.Domain;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedNzQf5K
{
    // NZ.7.8(w)(ii): flight time is recorded in completed seconds.
    private static ImmutableArray<MetricDefinition> Metrics => SeedF5KNdc.FlightMetricsAt(1);

    private static TaskDefinition Standard(TaskDefinition task) => task with
    {
        Metrics = Metrics,
        RawScore = new(RoundingMode.Truncate, 1),                              // NZ.7.8(cc)(ii): a task result is truncated down to whole seconds
        Normalise = new()
        {
            Direction = NormalisationDirection.HigherIsBetter,
            WinnerScore = 1000,                                                // NZ.7.8(cc)(ii): the group's best scores 1000
            Round = new(RoundingMode.Truncate, 0.1m),                          // NZ.7.8(cc)(v): normalised scores are truncated to one decimal
        },
    };

    // Same shape as Task A; the 585 s cap on total flight time is the tasks' own
    // number (NZ.7.8(ll)(i), (iv)).
    private static TaskDefinition TaskD => SeedF5KNdc.TaskA with
    {
        Code = "D",
        Name = "3, 3, 4 minute flights in any order",                          // NZ.7.8(ll)(iv): task D is three flights of 3, 3 and 4 minutes
        Flights = new BestNFlights
        {
            Count = 3,
            RankByMetric = "flightTime",
            Targets = TargetAssignment.AnyOrder,
            TargetValues = [180, 180, 240],                                    // NZ.7.8(ll)(iv): 3, 3 and 4 minute targets
        },
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 600,                                                 // NZ.7.8(ll)(iv): three launches within a 10 minute window
            PreparationTime = 180,                                             // NZ.7.8(aa)(i): the stated floor
            MaxLaunches = 3,                                                   // NZ.7.8(ll)(iv): three launches
        },
    };

    private static TaskDefinition TaskE => Standard(SeedF5KNdc.TaskE) with
    {
        Metrics =
        [
            .. Metrics,
            Metric.Number("targetTime", "s", RoundingMode.Truncate, 1, declaredBeforeLaunch: true),  // NZ.7.8(ll)(v): the target is announced before launch
        ],
    };

    private static ImmutableArray<TaskDefinition> Catalogue =>
        [Standard(SeedF5KNdc.TaskA), Standard(SeedF5KNdc.TaskB), Standard(SeedF5KNdc.TaskC), Standard(TaskD), TaskE];

    // NZ.7.8(p), (dd)(iii)–(iv): safety deductions come off the final score and
    // stay when a round is dropped, so they are recorded against a round or the
    // competition, never a flight.
    private static readonly string[] SafetyDeductions =
        ["safetyAreaObjectContact", "safetyAreaPersonContact", "personContactOutsideSafetyArea"];

    private static ImmutableArray<PenaltyDefinition> Penalties =>
    [
        .. SeedF5KNdc.Definition.Penalties.Select(p => SafetyDeductions.Contains(p.InfractionType)
            ? p with { PermittedScopes = [PenaltyScope.TaskRound, PenaltyScope.Competition] }
            : p),
    ];

    public static ClassDefinition Definition => new()
    {
        Name = "NZ F5K Hand Launch Electric Glider",
        FaiDesignation = "",
        Version = "NZMAA Section 5 Soaring, October 2024 Rev 3.0",
        FinalRanking = FinalRankingKind.LastPhaseReplaces,                     // NZ.7.8(ff)(ii): earlier points and penalties are not considered

        Parameters =
        [
            Params.Number("minPerGroup",
                label: "Minimum per group",
                description: "Minimum pilots per group (NZ.7.8(y) states no minimum; CD decides)."),
            Params.Number("flyoffSize",
                label: "Fly-off size",
                description: "Pilots promoted to the fly-off (NZ.7.8(ff) states no number; CD decides)."),
            Params.Number("flyoffMinRounds",
                label: "Fly-off minimum rounds",
                description: "Rounds a fly-off needs to replace the preliminary result (NZ.7.8(ff) states none; CD decides)."),
        ],

        Reflight = SeedF5KNdc.Definition.Reflight,
        Penalties = Penalties,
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
                },
                Validity = new() { MinRounds = 3, MinTasks = 3 },              // NZ.7.8(cc)(i): three rounds, each a different task
                Drops =
                [
                    new()
                    {
                        Dimension = DropDimension.ByRound,
                        DropCount = 1,
                        ApplyWhenRoundsCompletedAtLeast = 6,                   // NZ.7.8(dd)(ii): the lowest score is dropped from six rounds
                    },
                ],
                TieBreaks = [new BestDroppedScore(), new TieBreakFlyoff()],    // NZ.7.8(ee)(i): best dropped score, then a tie-break fly-off
                Tasks = Catalogue,
            },

            new()
            {
                Ordinal = 2,
                Type = PhaseType.Flyoff,                                       // NZ.7.8(ff)(i): the organiser may announce one
                Promotion = new()
                {
                    Kind = PromotionKind.TopN,
                    TopN = NumberOrParam.Param("flyoffSize"),
                    MinGroupSize = NumberOrParam.Param("minPerGroup"),
                    CarryPenalties = false,                                    // NZ.7.8(ff)(ii): earlier penalties are not considered
                },
                Rounds = new()
                {
                    Kind = CompositionKind.ChooseFromCatalogue,
                    TasksPerRound = 1,
                },
                Validity = new() { MinRounds = NumberOrParam.Param("flyoffMinRounds") },
                Tasks = Catalogue,
            },
        ],
    };
}
