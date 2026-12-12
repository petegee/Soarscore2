// NZ Class N ALES 123 (NZ.7.5, NZ.4.17, NZ.3.6): raw points summed (NZ.7.5(j)),
// no normalisation or re-flights (NZ.7.5(i)); no NZ.4.13(c) 75 m zero, as its NZ.7.5(f) bonus is not NZ.4.13.

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedNzNAles123
{
    private static TaskDefinition TaskD => new()
    {
        Code = "D",
        Name = "Duration",
        Metrics =
        [
            Metric.Number("flightTime", "s", RoundingMode.Truncate, 1, duration: true),             // NZ.7.5(g); no precision stated (chosen, not cited)
            Metric.Number("landingDistance", "m", RoundingMode.Truncate, 0.1m),     // NZ.7.5(f); no capture precision stated
            // The two flags are recorded exceptions; absence means compliance.
            Metric.Flag("motorRestarted", whenNotRecorded: false),                  // NZ.7.5(h) — the restart (watch stops, landing points lost) is
                                                                                //   what is recorded; absence ⇒ no restart
            Metric.Flag("airborneAtRoundEnd", whenNotRecorded: false),              // NZ.7.5(k) — the still-airborne-at-round-end ruling is what is
                                                                                //   recorded; absence ⇒ landed within the round
        ],
        Flights = new SingleFlight(),                                           // NZ.3.6(a) one official flight per round
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = NumberOrParam.Param("roundDuration"),                // NZ.7.5(l)
            MaxLaunches = 1,
        },

        // no group (NZ.7.5 has none), NO normalise, no 75 m gate. Local practice: floor
        // each task-round at zero, as NZ.7.5 states no floor.
        FloorAtZero = true,

        Score =
        [
            // Cumulative bands: 400 s scores 360x1 + 40x(−1) = 320.
            ScoreTerm.Piecewise("flightTime",                                          // NZ.7.5(d)
                Bands.From(0)
                     .UpTo(360, 1)                                             // NZ.7.5(d) "one point for each second flown up to 6 minutes
                                                                               //   (i.e. 360 points)"
                     .Rest(-1)),                                               // NZ.7.5(d) "then one point lost for each second flown over this time"
                                                                               // NZ.7.5(h)'s watch stop is timekeeping; only the bonus forfeit is scored.
            ScoreTerm.When(Predicate.All(Predicate.Is("motorRestarted", false),                        // NZ.7.5(h) "landing points will be lost"
                         Predicate.Is("airborneAtRoundEnd", false)),                   // NZ.7.5(k) "as well as no landing points awarded"
                   ScoreTerm.Lookup("landingDistance",                                 // NZ.7.5(f)
                       // exact 0 = paper "beyond the tape" → zero landing points (physically impossible reading, reserved)
                       Rows.UpTo(0, 0)
                           .ThenUpTo(7, 50)
                           .ThenUpTo(15, 25)
                           .Rest(0))),
        ],
    };

    public static ClassDefinition Definition => new()
    {
        Name = "ALES 123 Open (Altitude Limited Electric Soaring)",
        FaiDesignation = "",                                                   // a national class; no FAI designation
        Version = "NZMAA Section 5 Soaring, October 2024 Rev 3.0",
        // no finalRanking: one phase, so SinglePhase (NZ.7.5 has no fly-off)

        Parameters =
        [
            Params.Number("roundDuration", "s", boundAt: ParameterBindingPoint.BeforeFlying,
                label: "Round duration",
                description: "Duration of each round in seconds — CD decides on field size, weather and other factors (NZ.7.5(l))."),
                                                                               // NZ.7.5(l): the CD decides each round's duration, entirely open
        ],

        Reflight = new()
        {
            EntitledScores = ReflightSelection.NotPermitted,                    // NZ.7.5(i) "no re-flights are permitted"
            OthersScore = ReflightSelection.NotPermitted,                       // NZ.7.5(i)
            // no minNewGroup: no re-flight, so INAPPLICABLE; adoption rejects a value.
        },

        // every consequence NZ.7.5 itself states is derived from something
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
                    MaxRounds = 3,                                              // NZ.7.5 "three 6 minutes flights over 3 rounds"
                },
                Validity = new() { MinRounds = 3 },                             // NZ.7.5
                // no drop (NZ.7.5(j)); no tie-break stated, owner ruling: ties stand equal
                TieBreaks = [new EqualPlaces()],                               // Pete 2026-09-04: ties stand equal, every placing
                Tasks = [TaskD],
            },
        ],
    };
}
