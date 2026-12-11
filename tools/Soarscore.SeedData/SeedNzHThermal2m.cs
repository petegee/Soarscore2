// NZ Class H thermal 2 m (NZ.5.5; NZ.3.x, NZ.4.x), tow-launched (NZ.5.5(c)(i)): five flights,
// raw sum, no groups. Owner: MinRounds 5, (e)(iii) zeroes all, NZ.3.6(b) repeats unmodelled.

using System.Globalization;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedNzHThermal2M
{
    private static TaskDefinition TaskFor(int minutes) => new()
    {
        Code = string.Create(CultureInfo.InvariantCulture, $"{minutes}"),
        Name = string.Create(CultureInfo.InvariantCulture, $"{minutes}-minute flight"),
        Metrics =
        [
            Metric.Number("flightTime", "s", RoundingMode.Truncate, 1, duration: true),             // NZ.5.5(e)(i)-(ii) — points are per second; no capture precision
                                                                                    //   stated (chosen, not cited): Truncate/1 s is CHOSEN here, not cited
            Metric.Number("landingDistance", "m", RoundingMode.Ceiling, 1),         // NZ.5.5(f)(i) — measured to the nose; Ceiling to 1 m is
                                                                                    //   chosen, not cited (as NZ.4.13)
        ],
        Flights = new LastFlight(),                                            // NZ.5.5(d)(ii) — the nominated flight counts; a NZ.3.6(b)
                                                                               //   repeat is ignored by this selection
        Timing = new()
        {
            Kind = WorkingTimeKind.UntilAllFlightsComplete,                    // NZ.5.5(d)(ii) "when to launch is up to the individual";
                                                                               //   only NZ.5.5(d)(i)'s contest window bounds it
        },

        // no group and NO normalise (NZ.5.5(e)(iv)), so the landing bonus is in raw score.
        // (e)(iii): over target by more than 60 s zeroes the whole flight; exactly 60 scores.
        FlightValidWhen = Predicate.LessThanOrEqual("flightTime", minutes * 60 + 60),   // NZ.5.5(e)(iii)

        Score =
        [
            ScoreTerm.Piecewise("flightTime",                                          // NZ.5.5(e)(i)-(ii)
                Bands.From(0)
                     .UpTo(minutes * 60, 1)                                    // NZ.5.5(e)(i) one point per second up to the target
                     .Rest(-1)),                                               // NZ.5.5(e)(ii) one point deducted per second over

            // Ungated: no observation protocol (cf. NZ.7.4(c); NZ.4.11), so outside 15 m scores 0.
            ScoreTerm.Lookup("landingDistance",                                 // NZ.5.5(f)(i) — the class's own single-step bonus
                // exact 0 = paper "beyond the tape" → zero landing points (physically impossible reading, reserved)
                Rows.UpTo(0, 0)
                    .ThenUpTo(15, 50)
                    .Rest(0)),
        ],
    };

    // MaxLaunches unset; NZ.3.6(b), NZ.3.6(c)(vii) repeats are CD workflow. The landing bonus
    // is not NZ.4.12's; re-flight outcome unstated, as NZ.7.4(f)(xii); no NDC variant, unlike NZ.7.4(h).
    public static ClassDefinition Definition => new()
    {
        Name = "NZ Thermal 2 Metre (Class H)",
        FaiDesignation = "",                                                   // a national class; no FAI designation
        Version = "NZMAA Section 5 Soaring, October 2024 Rev 3.0",
        // no finalRanking: one phase, so SinglePhase (NZ.5.5 has no fly-off)

        Parameters =
        [
            Params.Number("contestTime", "s", boundAt: ParameterBindingPoint.BeforeFlying,
                label: "Contest time",
                description: "Maximum contest time in seconds — 3 hours is suggested (NZ.5.5(d)(i); CD determines). Contest flow only; not scored."),
                                                                                // NZ.5.5(d)(i): the CD chooses the contest time (3 h only suggested; NZ.4.14(a)).
                                                                                // No scoring stage consumes it, as (d)(iii) expiry is contest flow.
            Params.Number("minNewGroup",
                label: "Re-flight group minimum",
                description: "Minimum pilots for a re-flight group (NZ.5.5 states no minimum; CD decides)."),                                      // NZ.5.5 states no minimum for a re-flight group; the
        ],                                                                     //   re-flight fields are Undefined (owner decision 3)

        Reflight = new()
        {
            EntitledScores = ReflightSelection.UndefinedRequiresRuling,         // NZ.5.5 states no re-flight rule; NZ.3.6(b)'s
                                                                                //   grounds state no scoring outcome
            OthersScore = ReflightSelection.UndefinedRequiresRuling,            // as above
            MinNewGroupSize = NumberOrParam.Param("minNewGroup"),               // rules state no minimum; the CD decides
        },

        Penalties =
        [
            ZeroRound("landedOutsideFieldBounds"),                              // NZ.5.5(f)(i) "All flight and landing points will be forfeited" if
                                                                                //   outside the field: zero for that flight (as NZ.7.4(e)(i)), not the contest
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
                    Kind = CompositionKind.ChooseFromCatalogue,
                    TasksPerRound = 1,
                    RequireDistinctTaskPerRound = true,                         // NZ.5.5(d)(ii) — one flight per target, in any order
                    MaxRounds = 5,                                              // NZ.5.5(d)(ii) — five flights
                },
                Validity = new() { MinRounds = 5 },                             // owner decision — NZ.5.5(d)(ii) five flights required
                                                                                // no drop (NZ.5.5(e)(iv)); no tie-break stated, owner ruling: ties stand equal
                TieBreaks = [new EqualPlaces()],                               // Pete 2026-09-04: ties stand equal, every placing
                Tasks = [TaskFor(3), TaskFor(4), TaskFor(5), TaskFor(6), TaskFor(7)],  // NZ.5.5(d)(ii)
            },
        ],
    };

    private static PenaltyDefinition ZeroRound(string infraction) => new()
    {
        InfractionType = infraction,
        Effects = [new(PenaltyEffect.ZeroRound)],
    };

    // ---- arithmetic check --------------------------------------------------
    // NZ.5.5(e)(i)-(iv), (f)(i): per task target + 50, contest max 1750.
}
