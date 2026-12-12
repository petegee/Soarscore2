// NZ Class P ALES Radian (NZ.7.7, NZ.4.17, NZ.3.6): like Class N with a 7 minute
// target and 200 m limit; no NZ.4.13(c) gate. CD group scoring (NZ.7.7(d)) is not writable.

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedNzPRadian
{
    private static TaskDefinition TaskD => new()
    {
        Code = "D",
        Name = "Duration",
        Metrics =
        [
            Metric.Number("flightTime", "s", RoundingMode.Truncate, 1, duration: true),             // NZ.7.7(e)(vi); no precision stated (chosen, not cited)
            Metric.Number("landingDistance", "m", RoundingMode.Truncate, 0.1m),     // NZ.7.7(e)(v); no capture precision stated
            // The two flags are recorded exceptions; absence means compliance.
            Metric.Flag("motorRestarted", whenNotRecorded: false),                  // NZ.7.7(e)(vii) — the restart (watch stops, landing points lost) is
                                                                                //   what is recorded; absence ⇒ no restart
            Metric.Flag("airborneAtRoundEnd", whenNotRecorded: false),              // NZ.7.7(e)(x), read per NZ.7.5(k) — see below; absence ⇒
                                                                                //   landed within the round
        ],
        Flights = new SingleFlight(),                                           // NZ.3.6(a) one official flight per round
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = NumberOrParam.Param("roundDuration"),                // NZ.7.7(e)(xi)
            MaxLaunches = 1,
        },

        // Individual scoring, NO normalise (NZ.7.7(e)(ix) raw total), no 75 m gate. Local
        // practice: floor each task-round at zero, as NZ.7.7 states no floor.
        FloorAtZero = true,

        Score =
        [
            // Cumulative bands: 450 s scores 420x1 + 30x(−1) = 390.
            ScoreTerm.Piecewise("flightTime",                                          // NZ.7.7(e)(iii)
                Bands.From(0)
                     .UpTo(420, 1)                                             // NZ.7.7(e)(iii) "one point for each second flown up to 7 minutes (i.e. 420 points)"
                     .Rest(-1)),                                               // NZ.7.7(e)(iii) "then one point lost for each second flown over
                                                                               //   this time"

            ScoreTerm.When(
                Predicate.All(
                    Predicate.Is("motorRestarted", false),                        // NZ.7.7(e)(vii) "landing points will be lost"
                    Predicate.Is("airborneAtRoundEnd", false)),                   // NZ.7.7(e)(x), read per NZ.7.5(k) — see below
                   ScoreTerm.Lookup("landingDistance",                                 // NZ.7.7(e)(v)
                       // exact 0 = paper "beyond the tape" → zero landing points (physically impossible reading, reserved)
                       Rows.UpTo(0, 0)
                           .ThenUpTo(7, 50)
                           .ThenUpTo(15, 25)
                           .Rest(0))),
        ],
    };

    public static ClassDefinition Definition => new()
    {
        Name = "ALES Radian (2 m all-foam electric glider)",
        FaiDesignation = "",                                                   // a national class; no FAI designation
        Version = "NZMAA Section 5 Soaring, October 2024 Rev 3.0",
        // no finalRanking: one phase, so SinglePhase (NZ.7.7 has no fly-off)

        Parameters =
        [
            Params.Number("roundDuration", "s", boundAt: ParameterBindingPoint.BeforeFlying,
                label: "Round duration",
                description: "Duration of each round in seconds — CD decides on field size, weather etc.; e.g. 1 hour (NZ.7.7(e)(xi))."),
                                                                               // NZ.7.7(e)(xi): the CD decides each round's duration (e.g. 1 hour)
        ],

        Reflight = new()
        {
            EntitledScores = ReflightSelection.NotPermitted,                    // NZ.7.7(e)(viii) "no re-flights are permitted"
            OthersScore = ReflightSelection.NotPermitted,                       // NZ.7.7(e)(viii)
            // no minNewGroup: no re-flight, so the field is INAPPLICABLE, not unstated
        },

        // every consequence NZ.7.7 itself states is derived from something
        // measured, so the only penalty is the general one
        Penalties =
        [
            new() { InfractionType = "lostPart", Effects = [new(PenaltyEffect.ZeroFlight)] },   // NZ.3.7(a)(ii) a part lost in launch or flight annuls the flight
        ],

        // NZ rules are silent on a total floor (owner decision applies it); the
        // round-grain floor is separate local practice.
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
                    MaxRounds = 3,                                              // NZ.7.7 "three 7 minutes flights over 3 rounds"
                },
                Validity = new() { MinRounds = 3 },                             // NZ.7.7
                // no drop (NZ.7.7(e)(ix)); no tie-break stated, owner ruling: ties stand equal
                TieBreaks = [new EqualPlaces()],                               // Pete 2026-09-04: ties stand equal, every placing
                Tasks = [TaskD],
            },
        ],
    };

    // NZ.7.7(e)(x)'s airborne wording cannot be meant; follows NZ.7.5(k), confirm with
    // NZMAA. The CD's group scoring (NZ.7.7 preamble) is not writable: individual form.
}
