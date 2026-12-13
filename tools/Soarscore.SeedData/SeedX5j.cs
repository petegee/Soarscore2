// NZ Class X5J (NZ.7.6, NZ.4.13, NZ.4.13(c), NZ.3.6): four 10-minute flights,
// glide seconds plus landing bonus, summed raw. The NDC format itself, unlike NZ.7.4 / NZ.7.4(h).

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedX5J
{
    private static TaskDefinition TaskD => new()
    {
        Code = "D",
        Name = "Glide Duration",
        Metrics =
        [
            // glideTime and landingDistance are demanded (NZ.7.6(c)(iii)/(iv), NZ.4.13). A
            // restart (NZ.7.6(c)(vii)) alone records run time, so absent is 0; flags are exceptions.
            Metric.Number("glideTime", "s", RoundingMode.Truncate, 1, duration: true),              // NZ.7.6(c)(iii)/(iv) — glide only, motor run excluded;
                                                                                //   precision unstated: Truncate/1 s is chosen
            Metric.Number("motorRestartRunTime", "s", RoundingMode.Truncate, 1,
                whenNotRecorded: 0),                                           // NZ.7.6(c)(vii) "subsequent run times" — only a restart creates
                                                                                //   any; absence ⇒ no restart ⇒ nothing to deduct
            Metric.Flag("motorRestarted", whenNotRecorded: false),                  // NZ.7.6(c)(vii) — the restart (and its landing-points forfeit) is
                                                                                //   what is recorded; absence ⇒ no restart
            Metric.Flag("airborneAtRoundEnd", whenNotRecorded: false),              // NZ.7.6(c)(vi) — still airborne at round end
                                                                                //   (watch stops, no landing points); absence means landed within the round
            Metric.Flag("landedWithin75m", whenNotRecorded: true),                  // NZ.4.13(c) — the outside-75m cancellation is what is recorded;
                                                                                //   absence ⇒ within
            Metric.Number("landingDistance", "m", RoundingMode.Ceiling, 1),         // NZ.4.13 "rounded to the next full metre"
        ],
        Flights = new SingleFlight(),                                           // NZ.3.6(a) one official flight per round
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 600,                                                 // NZ.7.6(c)(ii) "10 minute working time" per flight;
                                                                               //   the 4 flights are the 4 rounds (NZ.7.6(c)(i))
            MaxLaunches = 1,
        },
        // no preparationTime, group or normalise: NZ.7.6 states none, and NZ.7.6(c)(i)'s
        // 4 flights "are summed", so the landing bonus is in the raw score.

        FlightValidWhen = Predicate.Is("landedWithin75m", true),                       // NZ.4.13(c)
        Score =
        [
            // No cap or over-time band: NZ.7.6(c)(vi) stops the watch at the end of working
            // time. NZ.7.4(b)(xiv) states a deduction for Class M; NZ.7.6 states none.
            ScoreTerm.Rate("glideTime", 1),                                            // NZ.7.6(c)(iv) "one point for each second flown on the glide"

            // Unconditional: the metric is 0 without a motor restart.
            ScoreTerm.Rate("motorRestartRunTime", -1),                                 // NZ.7.6(c)(vii) "deducted from the glide score at
                                                                               //   1 point per second"

            ScoreTerm.When(Predicate.All(Predicate.Is("motorRestarted", false),                        // NZ.7.6(c)(vii) "no landing points are awarded"
                         Predicate.Is("airborneAtRoundEnd", false)),                   // NZ.7.6(c)(vi) "no landing points are
                                                                               //   awarded"
                   ScoreTerm.Lookup("landingDistance",                                 // NZ.7.6(c)(v), table at NZ.4.13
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

    public static ClassDefinition Definition => new()
    {
        Name = "X5J Unlimited",
        FaiDesignation = "",                                                   // a national class; no FAI designation
        Version = "NZMAA Section 5 Soaring, October 2024 Rev 3.0",
        // no finalRanking: one phase, so SinglePhase (NZ.7.6 has no fly-off)

        Parameters =
        [
            Params.Number("minNewGroup",
                label: "Re-flight group minimum",
                description: "Minimum pilots for a re-flight group (NZ.7.6 states no minimum; CD decides)."),                                      // NZ.7.6 states no minimum for a re-flight group,
        ],                                                                     //   as Class M
        // Silent on re-flights (cf. NZ.7.4(f)(xii), NZ.7.5(i), NZ.7.7(e)(viii)): needs a ruling.
        Reflight = new()
        {
            EntitledScores = ReflightSelection.UndefinedRequiresRuling,         // NZ.7.6 silence
            OthersScore = ReflightSelection.UndefinedRequiresRuling,            // NZ.7.6 silence
            MinNewGroupSize = NumberOrParam.Param("minNewGroup"),               // as Class M
        },

        // A motor restart under NZ.7.6(c) is scored as a term, so the only penalty is the
        // general one.
        Penalties =
        [
            new() { InfractionType = "lostPart", Effects = [new(PenaltyEffect.ZeroFlight)] },   // NZ.3.7(a)(ii) a part lost in launch or flight annuls the flight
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
                    Kind = CompositionKind.FixedSequence,
                    TasksPerRound = 1,
                    MaxRounds = 4,                                              // NZ.7.6(c)(i) "A Contest consists of 4 flights"
                },
                Validity = new() { MinRounds = 4 },                             // NZ.7.6(c)(i)
                // no drop ("all count"); no tie-break stated, owner ruling: ties stand equal
                TieBreaks = [new EqualPlaces()],                               // Pete 2026-09-04: ties stand equal, every placing
                Tasks = [TaskD],
            },
        ],
    };

    // ---- arithmetic check --------------------------------------------------
    // NZ.7.6(d) "600 seconds, less run time, plus 50 landing points": 4 x 650 = 2600.
}
