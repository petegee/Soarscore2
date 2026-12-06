// NZ Class C — Premier Thermal Duration
// Rule refs: NZMAA Flying Rules, Section 5: Soaring, October 2024 Rev 3.0
//            (NZ.5.3; general clauses cited as NZ.3.x / NZ.4.x)
//
// A gliding duration class flown in groups: one 10 minute flight in a 12 minute
// working time, one point a second to 600 s and one deducted per second over,
// plus a landing bonus, with each group normalised to 1000.
//
// A flight is chosen as the last one only once its time and landing distance are
// captured. An annulled or airborne last flight therefore needs both entered: the
// timed seconds, and 0 m where no landing is measured. Until then the earlier
// flight shows, as a provisional score.
//
// The draw matrices of NZ.5.3(d)(ii) and (m) are not modelled: NZ.5.3(m)(x)
// allows any matrix shown to competitors before the contest.

using Soarscore.Domain;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedNzCPremier
{
    private static TaskDefinition TaskD => new()
    {
        Code = "D",
        Name = "Duration",
        Metrics =
        [
            Metric.Number("flightTime", "s", RoundingMode.Truncate, 1, duration: true),             // NZ.5.3(e)(i) one point for each full second: truncated
            Metric.Number("landingDistance", "m", RoundingMode.Ceiling, 0.1m),      // no capture precision stated (chosen, not cited): rounded up, so a
                                                                                    //   model outside a band never earns it
            Metric.Flag("airborneAtWorkingTimeEnd", whenNotRecorded: false),        // NZ.5.3(e)(iii)
            Metric.Flag("touchedByPerson", whenNotRecorded: false),                 // NZ.4.10(d)
            Metric.Flag("lostPart", whenNotRecorded: false),                        // NZ.5.3(k)(ii)
            Metric.Flag("launchDeviceThrown", whenNotRecorded: false),              // NZ.5.3(k)(v)
            Metric.Flag("annulledForInfraction", whenNotRecorded: false),           // NZ.5.3(k)(i), NZ.3.7
        ],
        Flights = new LastFlight(),                                            // NZ.5.3(g)(i) the official flight is the last one flown
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 720,                                                 // NZ.5.3(a), (d)(vi) a 12 minute working time
            PreparationTime = 300,                                             // NZ.5.3(d)(iv) 5 minutes preparation time
                                                                               // MaxLaunches unset: NZ.5.3(f)(i) unlimited attempts
        },
        Group = new() { MinPerGroup = 2, MinEnforcement = MinEnforcement.Shall },   // a group of one has nobody to score against
        Normalise = new()
        {
            Direction = NormalisationDirection.HigherIsBetter,
            WinnerScore = 1000,                                                // NZ.5.3(j)(i) each group's winner scores 1000; no rounding stated
        },

        // An annulled flight stays the last one and scores zero: a flag rather than
        // a penalty, which would zero the whole round of a pilot who may relaunch.
        FlightValidWhen = Predicate.All(
            Predicate.Is("lostPart", false),                                   // NZ.5.3(k)(ii) losing a part annuls the flight in progress
            Predicate.Is("launchDeviceThrown", false),                         // NZ.5.3(k)(v) throwing the tow launching device cancels the flight
            Predicate.Is("annulledForInfraction", false)),                     // NZ.5.3(k)(i) an infraction annuls the flight in progress

        // NZ.5.3 states no floor; a round score is never negative.
        FloorAtZero = true,

        Score =
        [
            ScoreTerm.Piecewise("flightTime",
                Bands.From(0)
                     .UpTo(600, 1)                                             // NZ.5.3(a), (e)(i) one point a second; the 360 maximum of (e)(i) is
                                                                               //   read as an error against the 10 minute flight
                     .Rest(-1)),                                               // NZ.5.3(e)(ii) one point deducted per second over 600

            ScoreTerm.When(Predicate.All(
                    Predicate.Is("airborneAtWorkingTimeEnd", false),           // NZ.5.3(e)(iii) still airborne at the end of working time: no landing points
                    Predicate.Is("touchedByPerson", false)),                   // NZ.4.10(d) contact with a person before rest: no landing points
                ScoreTerm.Lookup("landingDistance", SeedF3J.LandingRows)),    // NZ.5.3 gives no table: the gliding table of NZ.4.12, 100 within 0.2 m
                                                                               //   down to 30 within 15 m, nothing beyond
        ],
    };

    public static ClassDefinition Definition => new()
    {
        Name = "NZ Premier Thermal Duration (Class C)",
        FaiDesignation = "",                                                   // a national class; no FAI designation
        Version = "NZMAA Section 5 Soaring, October 2024 Rev 3.0",

        Parameters =
        [
            Params.Number("minNewGroup",
                label: "Re-flight group minimum",
                description: "Minimum pilots for a re-flight group (NZ.5.3(h) states no minimum; CD decides)."),
        ],

        Reflight = new()
        {
            EntitledScores = ReflightSelection.Replacement,                     // NZ.5.3(h)(i) the entitled pilot's repeat is the official score
            OthersScore = ReflightSelection.BetterOf,                           // NZ.5.3(h)(i) others take the better of their two results
            MinNewGroupSize = NumberOrParam.Param("minNewGroup"),
        },

        Penalties =
        [
            ZeroRound("modelControlledByAnother"),                              // NZ.5.3(k)(iii) disqualified from the current round
            ZeroRound("winchPulleyCameLoose"),                                  // NZ.5.3(k)(vi) flight cancelled, no further attempt
            ZeroRound("winchPartEjected"),                                      // NZ.5.3(k)(vii) flight cancelled, no further attempt
            HundredPoints("safetyAreaContact"),                                 // NZ.5.3(l)(iii) 100 points off the final score, at most one per flight: the Scorer records it once
            HundredPoints("winchLineNotRetrieved"),                             // NZ.4.8(b)(iii) 100 points after normalising for a line not wound down
            new()
            {
                InfractionType = "flagrantViolation",
                Effects = [new(PenaltyEffect.Disqualify)],                      // NZ.5.3(k)(i) a flagrant violation may disqualify the competitor
            },
        ],

        // NZ.5.3 states no floor on a competition score; a total never goes negative.
        FloorTotalAtZero = true,

        Phases =
        [
            new()
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                Validity = new() { MinRounds = 3 },                             // NZ.5.3(i)(i) at least three rounds; no maximum
                // no drop: NZ.5.3(j)(iii) the total adds the scores of all rounds
                TieBreaks = [new EqualPlaces()],                               // NZ states no tie-break: ties stand as equal places
                Tasks = [TaskD],
            },
        ],
    };

    private static PenaltyDefinition ZeroRound(string infraction) => new()
    {
        InfractionType = infraction,
        Effects = [new(PenaltyEffect.ZeroRound)],
    };

    // Recorded against a task round only, so it comes off the total after
    // normalising; every record counts.
    private static PenaltyDefinition HundredPoints(string infraction) => new()
    {
        InfractionType = infraction,
        Accrual = PenaltyAccrual.PerOccurrence,
        PermittedScopes = [PenaltyScope.TaskRound],
        Effects = [new(PenaltyEffect.DeductPoints, 100)],
    };
}
