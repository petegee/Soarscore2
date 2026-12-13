// NZ Class M NDC (NZ.7.4(h), taking NZ.7.4(b)–(g)): 4 raw 10-minute rounds. Deviation:
// by MFNZ SIG ruling, no NZ.4.13(c) 75 m zero (reached via NZ.7.4(c)(ii)).

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedNzMNdc
{
    private static TaskDefinition TaskD => new()
    {
        Code = "D",
        Name = "Thermal Duration (NDC)",
        Metrics =
        [
            Metric.Number("flightTime", "s", RoundingMode.Truncate, 1, duration: true),             // NZ.7.4(d)(i)
            Metric.Number("landingDistance", "m", RoundingMode.Ceiling, 1),         // NZ.4.13
            // Flags are exceptions (NZ.7.4(c)(iv)/(v)); no NZ.4.13(c) 75 m flag, see the header.
            Metric.Flag("damagedAndNotSafelyFlyable", whenNotRecorded: false),      // NZ.7.4(c)(iv) — conjunctive; see the parent for the full clause
            Metric.Flag("touchedByCompetitor", whenNotRecorded: false),             // NZ.7.4(c)(v) "touches either the pilot or his helper"
        ],
        Flights = new SingleFlight(),                                           // NZ.3.6(a) one official flight per round
        Timing = new()
        {
            Kind = WorkingTimeKind.UntilAllFlightsComplete,                    // NZ.7.4(b)(viii)
            MaxLaunches = 1,
        },

        // no group and NO normalise: NZ.7.4(h)(iii) "the sum of the four rounds Raw
        // Scores", so the landing bonus is in raw. Zero floor per round is local practice.
        FloorAtZero = true,

        Score =
        [
            ScoreTerm.Piecewise("flightTime",                                          // NZ.7.4(d)(ii)
                Bands.From(0)
                     .UpTo(600, 1)                                             // NZ.7.4(h)(i) 10 minute target;
                                                                               //   NZ.7.4(h)(iv) "flight time max is 10min (600 points)"
                     .Rest(-1)),                                               // NZ.7.4(b)(xiv)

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

    public static ClassDefinition Definition => new()
    {
        Name = "ALES 200 (NDC format)",
        FaiDesignation = "",
        Version = "NZMAA Section 5 Soaring, October 2024 Rev 3.0",
        // SinglePhase: no fly-off. NZ.7.4(h)(i) fixes 10-minute rounds, so no targetTime
        // parameter (unlike NZ.7.4(b)(vii)).
        Parameters =
        [
            Params.Number("minNewGroup",
                label: "Re-flight group minimum",
                description: "Minimum pilots for a re-flight group (NZ.7.4(f)(xii) states no minimum; CD decides)."),                                      // NZ.7.4(f)(xii) states no minimum for a re-flight group,
        ],                                                                     //   as the parent

        Reflight = new()
        {
            EntitledScores = ReflightSelection.UndefinedRequiresRuling,         // NZ.7.4(f)(xii), as the parent
            OthersScore = ReflightSelection.UndefinedRequiresRuling,            // NZ.7.4(f)(xii)
            MinNewGroupSize = NumberOrParam.Param("minNewGroup"),               // NZ.7.4(f)(xii), as the parent
        },

        Penalties = SeedNzMAles200.Penalties,                                  // NZ.7.4(h) takes the parent's rules except for the scoring

        // NZ.7.4 is silent on a total floor (owner decision); round floor is local practice.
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
                    MaxRounds = 4,                                              // NZ.7.4(h)(i) "an NDC contest will comprise 4 rounds"
                },
                Validity = new() { MinRounds = 4 },                             // NZ.7.4(h)(i)
                // no drop (NZ.7.4(h)(iii)); no tie-break stated, owner ruling: ties stand equal
                TieBreaks = [new EqualPlaces()],                               // Pete 2026-09-04: ties stand equal, every placing
                Tasks = [TaskD],
            },
        ],
    };

    // ---- arithmetic check --------------------------------------------------
    // NZ.7.4(h)(iv)-(v): 600 + 50 = 650 per round, 2600 over four.
}
