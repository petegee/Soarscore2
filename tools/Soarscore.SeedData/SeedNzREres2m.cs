// NZ Class R — E-RES 2M (Provisional)
// Rule refs: NZMAA Flying Rules, Section 5: Soaring, October 2024 Rev 3.0
//            (NZ.7.9; general clauses cited as NZ.3.x / NZ.4.x)
//
// An electric duration class: one flight a round, one point a second to 300 s
// and one deducted per second over, plus a landing bonus, with each group
// normalised to 1000. The National Decentralised Competition format scores raw
// and is a separate definition.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedNzREres2M
{
    internal static TaskDefinition TaskD => new()
    {
        Code = "D",
        Name = "Thermal Duration",
        Metrics =
        [
            Metric.Number("flightTime", "s", RoundingMode.Truncate, 1, duration: true),   // NZ.7.9(f)(iv) whole seconds only; no rounding
                                                                                //   direction is stated, so truncation is chosen
            Metric.Number("landingDistance", "m", RoundingMode.Ceiling, 1),             // NZ.4.13(a) distance rounded up to the next full metre
            // Both flags record exceptions, so absence means compliance.
            Metric.Flag("touchedByPerson", whenNotRecorded: false),                     // NZ.4.10(d) contact with any person before the model is at rest
            Metric.Flag("landedWithin75m", whenNotRecorded: true),                      // NZ.4.13(c) at rest within 75 m of the landing spot
        ],
        Flights = new SingleFlight(),                                           // NZ.7.9(f)(ii) one flight a round, no relaunches
        Timing = new()
        {
            Kind = WorkingTimeKind.UntilAllFlightsComplete,                    // NZ.7.9 sets no working time: a group flies until its last model is down
            MaxLaunches = 1,                                                   // NZ.7.9(f)(ii) no relaunches
        },
        Group = new()
        {
            MinPerGroup = 4,                                                   // NZ.7.9(f)(iii) a minimum of 4 pilots a group
            MinEnforcement = MinEnforcement.Should,                            //   "where possible": warn, don't refuse
        },
        Normalise = new()
        {
            Direction = NormalisationDirection.HigherIsBetter,
            WinnerScore = 1000,                                                // NZ.7.9(f)(iv) each group normalised to 1000; no rounding stated
        },
        FlightValidWhen = Predicate.Is("landedWithin75m", true),                // NZ.4.13(c) at rest beyond 75 m the flight scores zero

        // NZ.7.9 states no floor; local practice never records a negative round score.
        FloorAtZero = true,

        Score =
        [
            ScoreTerm.Piecewise("flightTime",
                Bands.From(0)
                     .UpTo(300, 1)                                             // NZ.7.9(f)(ii) one point a second up to 5 minutes
                     .Rest(-1)),                                               // NZ.7.9(f)(ii) one point deducted per second over

            ScoreTerm.When(Predicate.All(Predicate.LessThan("flightTime", 330),     // NZ.7.9(h)(iv) no landing points 30 s or more over the 5 minutes
                         Predicate.Is("touchedByPerson", false)),                  // NZ.4.10(d) contact with a person forfeits them
                   ScoreTerm.Lookup("landingDistance",                             // NZ.7.9(h)(ii) 50 within 1 m, 5 less per metre to 10 m (table of NZ.4.13)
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

    // NZ.7.9(i) states the entitlement to a re-flight and neither where it is
    // flown nor which score counts, so both are a CD ruling.
    internal static ReflightRule Reflight => new()
    {
        EntitledScores = ReflightSelection.UndefinedRequiresRuling,
        OthersScore = ReflightSelection.UndefinedRequiresRuling,
        MinNewGroupSize = NumberOrParam.Param("minNewGroup"),
    };

    internal static Parameter MinNewGroup =>
        Params.Number("minNewGroup",
            label: "Re-flight group minimum",
            description: "Minimum pilots for a re-flight group (NZ.7.9(i) states no minimum; CD decides).");

    internal static ImmutableArray<PenaltyDefinition> Penalties =>
    [
        Penalty("launchOutsideBuzzerWindow", PenaltyEffect.ZeroRound),          // NZ.7.9(g)(ii) launching over 30 s after the start signal scores zero
        Penalty("landedOutsideFieldBounds", PenaltyEffect.ZeroRound),           // NZ.7.9(h)(v) landing outside the contest field scores zero
        Penalty("lostPart", PenaltyEffect.ZeroFlight),                          // NZ.3.7(a)(ii) a part lost in launch or flight annuls the flight
    ];

    public static ClassDefinition Definition => new()
    {
        Name = "NZ E-RES 2M (Class R)",
        FaiDesignation = "",                                                   // a national class; no FAI designation
        Version = "NZMAA Section 5 Soaring, October 2024 Rev 3.0",
        Parameters = [MinNewGroup],
        Reflight = Reflight,
        Penalties = Penalties,

        // NZ states no floor on a competition score; a total never goes negative.
        FloorTotalAtZero = true,

        Phases =
        [
            new()
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                Validity = new() { MinRounds = 4 },                             // NZ.7.9(f)(i) at least 4 rounds for an official contest
                Drops =
                [
                    new()
                    {
                        Dimension = DropDimension.ByRound,
                        DropCount = 1,
                        ApplyWhenRoundsCompletedAtLeast = 5,                    // NZ.7.9(f)(v) at five or more rounds the lowest is discarded
                    },
                ],
                TieBreaks = [new EqualPlaces()],                               // NZ states no tie-break: ties stand as equal places
                Tasks = [TaskD],
            },
        ],
    };

    private static PenaltyDefinition Penalty(string infraction, PenaltyEffect effect) => new()
    {
        InfractionType = infraction,
        Effects = [new(effect)],
    };
}
