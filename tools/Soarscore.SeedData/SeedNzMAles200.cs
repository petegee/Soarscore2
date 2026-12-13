// NZ Class M ALES 200 (NZ.7.4, NZ.4.13, NZ.4.13(c), NZ.4.17, NZ.3.6): landing is
// added after normalising, and the target time is announced by the CD.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedNzMAles200
{
    private static TaskDefinition TaskD => new()
    {
        Code = "D",
        Name = "Thermal Duration",
        Metrics =
        [
            Metric.Number("flightTime", "s", RoundingMode.Truncate, 1, duration: true),             // NZ.7.4(d)(i) "truncated for scoring purposes"
            Metric.Number("landingDistance", "m", RoundingMode.Ceiling, 1),         // NZ.4.13 "rounded to the next full metre"
            // NZ.7.4(c)(iv) is one CD flag. NZ.4.13(c), NZ.7.4(c)(iv)/(v) flags are exceptions.
            Metric.Flag("damagedAndNotSafelyFlyable", whenNotRecorded: false),      // NZ.7.4(c)(iv) — recorded exception; absence ⇒ no such damage
            Metric.Flag("touchedByCompetitor", whenNotRecorded: false),             // NZ.7.4(c)(v) "touches EITHER THE PILOT OR HIS HELPER"; absence ⇒ no touch
            Metric.Flag("landedWithin75m", whenNotRecorded: true),                  // NZ.4.13(c) — the outside-75m cancellation is what is recorded; absence ⇒ within
        ],
        Flights = new SingleFlight(),                                           // NZ.3.6(a) one official flight per round
        Timing = new()
        {
            Kind = WorkingTimeKind.UntilAllFlightsComplete,                    // NZ.7.4(b)(viii) one mass launch on a 10 s buzzer; NZ.7.4 sets no
            MaxLaunches = 1,                                                   //   working time, the group flies until the last model is down
        },
        Group = new() { MinPerGroup = NumberOrParam.Param("groupSize") },      // NZ.7.4 "Man-On-Man (Group scored)"
        Normalise = new()
        {
            Direction = NormalisationDirection.HigherIsBetter,
            WinnerScore = 1000,                                                // NZ.7.4(d)(iii) "the ratio of the contestants score to that of the
        },                                                                     //   highest score for that flight group and multiplying by
                                                                               //   1000"; no precision stated
        FlightValidWhen = Predicate.Is("landedWithin75m", true),                       // NZ.4.13(c) "the flight is cancelled and recorded as a zero score"

        // Local practice (senior MFNZ SIG member): floor at zero; NZ.7.4 states no floor.
        FloorAtZero = true,

        // Cumulative bands turning at the target: at 600, a 700 s flight scores 500. Both
        // sides of the join use the same parameter.
        Score =
        [
            ScoreTerm.Piecewise("flightTime",                                          // NZ.7.4(d)(ii)
                Bands.From(0)
                     .UpTo(NumberOrParam.Param("targetTime"), 1)               // NZ.7.4(b)(xiii) "1 point/second for each second up to and
                                                                               //   including the target time"
                     .Rest(-1)),                                               // NZ.7.4(b)(xiv) "for each second beyond the target time the score
                                                                               //   will be decreased by 1 point/second"
        ],

        // Added AFTER normalising: NZ.7.4(b)(v) "added to the normalized flight score",
        // restated in NZ.7.4(d)(iv).
        ScoreNormalised =
        [
            ScoreTerm.When(Predicate.All(Predicate.Is("damagedAndNotSafelyFlyable", false),            // NZ.7.4(c)(iv)
                         Predicate.Is("touchedByCompetitor", false)),                  // NZ.7.4(c)(v)
                   ScoreTerm.Lookup("landingDistance",                                 // NZ.7.4(c)(ii), table at NZ.4.13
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
                           .Rest(0))),
        ],
    };

    internal static ImmutableArray<PenaltyDefinition> Penalties =>
    [
        ZeroRound("launchOutsideBuzzerWindow"),                             // NZ.7.4(b)(viii) "launched before or after the launch buzzer will
                                                                            //   receive 0 points for the round"
        ZeroRound("landedOutsideFieldBounds"),                              // NZ.7.4(e)(i) "landing beyond the field boundaries will receive
                                                                            //   0 points for the round"
        new() { InfractionType = "lostPart", Effects = [new(PenaltyEffect.ZeroFlight)] },   // NZ.3.7(a)(ii) a part lost in launch or flight annuls the flight

    // NZ.4.17(c), (f): the CD "may assign a score of zero", so it is a ruling, not here.
    ];

    public static ClassDefinition Definition => new()
    {
        Name = "ALES 200 (Altitude Limited Electric Soaring)",
        FaiDesignation = "",                                                   // a national class; no FAI designation
        Version = "NZMAA Section 5 Soaring, October 2024 Rev 3.0",
        // no finalRanking: one phase, so SinglePhase (NZ.7.4 has no fly-off)

        Parameters =
        [
            Params.Number("targetTime", "s", 600, boundAt: ParameterBindingPoint.BeforeFlying,
                label: "Target time",
                description: "Target flight time in seconds — 10 min recommended; CD may change it for local conditions (NZ.7.4(b)(vi–vii))."),
                                                                               // NZ.7.4(b)(vi) CD announces the target ("10 minutes is recommended"), NZ.7.4(b)(vii) may
                                                                               // change it; announced at the meeting (NZ.4.14(a)), hence BeforeFlying.
            Params.Number("groupSize",
                label: "Group size",
                description: "Pilots per group for Man-On-Man scoring (NZ.7.4 states no size; CD decides)."),                                        // NZ.7.4 states no group size at all
            Params.Number("minRounds",
                label: "Minimum rounds",
                description: "Minimum rounds for a valid contest (NZ.7.4 states no count; CD decides)."),                                        // NZ.7.4 states no round count; only the NDC variant fixes one
            Params.Number("minNewGroup",
                label: "Re-flight group minimum",
                description: "Minimum pilots for a re-flight group (NZ.7.4(f)(xii) states no minimum; CD decides)."),                                      // NZ.7.4(f)(xii) states no minimum for a re-flight group
        ],

        // NZ.7.4(f)(xii) grants the re-flight but not which score counts, so it is
        // UndefinedRequiresRuling, not NotPermitted.
        Reflight = new()
        {
            EntitledScores = ReflightSelection.UndefinedRequiresRuling,         // NZ.7.4(f)(xii)
            OthersScore = ReflightSelection.UndefinedRequiresRuling,            // NZ.7.4(f)(xii)
            MinNewGroupSize = NumberOrParam.Param("minNewGroup"),               // NZ.7.4(f)(xii) states no minimum, so the CD decides at setup
        },

        Penalties = Penalties,

        // NZ rules are silent on a total floor (owner decision applies it); the
        // round-grain floor is separate local practice.
        FloorTotalAtZero = true,

        Phases =
        [
            new()
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                Validity = new() { MinRounds = NumberOrParam.Param("minRounds") },
                // no drop: NZ.7.4 states none; NZ rules state no tie-break, so by owner ruling
                // ties stand equal
                TieBreaks = [new EqualPlaces()],                               // Pete 2026-09-04: ties stand equal, every placing
                Tasks = [TaskD],
            },
        ],
    };

    private static PenaltyDefinition ZeroRound(string infraction) => new()
    {
        InfractionType = infraction,
        Effects = [new(PenaltyEffect.ZeroRound)],
    };
}
