// Aggregate: MFNZ free flight power duration ("aggy"), the first non-soaring class.
// NZFF.x.y cites MFNZ Section 2 Free Flight, a rulebook apart from NZ.* and the FAI.

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedAggregate
{
    private static TaskDefinition TaskA => new()
    {
        Code = "A",
        Name = "Aggregate",
        Metrics =
        [
            Metric.Number("flightTime", "s", RoundingMode.Truncate, 1, duration: true),  // NZFF.1.7 "recorded to the nearest whole second below";
                                                                    //   the precision is the granularity step, so 1 = whole seconds
        ],
        Flights = new AllFlights(),  // NZFF.4.3 f — every flight in the window accrues toward the total (4.3 j)
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 1800,      // NZFF.4.3 f "flying is for a period of 30 minutes"
            // no MaxLaunches: unlimited (NZFF.4.3 f)
        },

        // no group and NO normalise: placings come from total raw flying seconds
        // across the whole field (NZFF.4.3 j)

        FlightValidWhen = Predicate.GreaterThanOrEqual("flightTime", 20),  // NZFF.4.3 d "flights of less than 20 seconds are not recorded";
                                                                           //   the same threshold the general no-flight rule states (NZFF.1.4.1 a)
        Score =
        [
            // PerFlight scope is the default: 4.3 e caps EACH flight. At 1 pt/s the
            // cap on the metric consumed and the cap on the points produced coincide.
            ScoreTerm.Rate("flightTime", 1, cap: NumberOrParam.Param("maxFlight")),  // NZFF.4.3 e "180 seconds maximum per flight"
        ],
    };

    public static ClassDefinition Definition => new()
    {
        Name = "Aggregate",
        FaiDesignation = "",  // a national class; no FAI designation
        Version = "MFNZ Section 2: Free Flight, May 2022",
        // no finalRanking: one phase, so SinglePhase (NZFF.4.3 j — placings from total flying times)

        Parameters =
        [
            // NZFF.4.3 e states 180 s. Reducing it on the day is CD safety practice, not a
            // rule, so 180 is the default and a change is a logged BeforeFlying binding.
            Params.Number("maxFlight", "s", @default: 180m, boundAt: ParameterBindingPoint.BeforeFlying,
                label: "Max flight time",
                description: "Maximum scoring time per flight in seconds — 180 s default; CD may reduce it on the day for safety (NZFF.4.3 e)."),
        ],

        Reflight = new()
        {
            EntitledScores = ReflightSelection.NotPermitted,  // NZFF.4.3 defines no attempt to re-fly: a flight under the
            OthersScore = ReflightSelection.NotPermitted,     //   threshold is simply "not recorded" (4.3 d) and the
                                                              //   competitor relaunches within the window
        },

        // No penalty definitions: every NZFF.4.3 consequence is measured or is conduct.
        // NZFF states no total floor; zero is applied by owner decision.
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
                    MaxRounds = 1,  // NZFF.4.3 f — one 30-minute period
                },
                Validity = new() { MinRounds = 1 },  // NZFF.4.3 f — the one period IS the round
                // no drop: NZFF.4.3 j — placings come from the total of ALL flights
                Tasks = [TaskA],
            },
        ],
    };
}
