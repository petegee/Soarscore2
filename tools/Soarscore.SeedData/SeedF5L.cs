// F5L — RC Electric Thermal Gliders, RES (provisional class)
// Rule refs: FAI Sporting Code Volume F5 Electric 2026 ed.2 (5.5.12.x)
//
// Two things make F5L worth writing
// even though it is the simplest class:
//   - its penalty catalogue is EMPTY. Every consequence in the F5L rules is
//     derived from something measured, so all of them are score terms.
//   - it is the class ReflightSelection.UndefinedRequiresRuling exists for.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedF5L
{
    // ---- metricSet f5lFlight -----------------------------------------------

    private static ImmutableArray<MetricDefinition> FlightMetrics =>
    [
        // flightTime and landingDistance are the demanded observations (5.5.12.11.1,
        // 5.5.12.11.2) — no assumption. Every flag here is a recorded EXCEPTION of
        // 5.5.12.11.2 ("zero points ... will be recorded for the competitor, if")
        // or 5.5.12.4 d / 5.5.12.7, so absence resolves to compliance.
        Metric.Number("flightTime", "s", RoundingMode.Truncate, 1),                 // 5.5.12.11.1 recorded in full seconds
        Metric.Number("landingDistance", "m", RoundingMode.Truncate, 0.1m),         // 5.5.12.11.2 — no capture precision stated (F12 residual)
        Metric.Number("overflySeconds", "s", RoundingMode.Truncate, 1,
            whenNotRecorded: 0),                                               // 5.5.12.11.2 b — overfly is the recorded exception; a flight
                                                                                //   landing within working time has none
        Metric.Flag("landedInLandingArea", whenNotRecorded: true),                  // 5.5.12.11.2 — resting OUTSIDE the landing area is the recorded
                                                                                //   task-zero exception; absence ⇒ inside (also 5.5.12.5 d)
        Metric.Flag("lostPart", whenNotRecorded: false),                            // 5.5.12.11.2 a — "the model loses any part" is recorded; absence ⇒ intact
        Metric.Flag("touchedByCompetitor", whenNotRecorded: false),                 // 5.5.12.11.2 c — the touch is recorded; absence ⇒ no touch
        Metric.Flag("touchedBeforeMeasuring", whenNotRecorded: false),              // 5.5.12.11.2 d — the touch before measuring is recorded; absence ⇒ none
        Metric.Flag("amrtPresetsCorrect", whenNotRecorded: true),                   // 5.5.12.7 — the organiser checks AMRT settings (30 s / 90 m presets)
                                                                                //   before the competition; a zero is RECORDED when they differ.
                                                                                //   (Citation corrected from 5.5.12.4, where the clause does not
                                                                                //   live — flagged in the WI-4 report.)
        Metric.Flag("timingDeviationInFavour", whenNotRecorded: false),             // 5.5.12.4 d — a sampled deviation > 3 s in the competitor's favour
                                                                                //   is what is recorded; absence ⇒ no such deviation
    ];

    // ---- the task ----------------------------------------------------------

    private static TaskDefinition TaskD => new()
    {
        Code = "D",
        Name = "Duration",
        Metrics = FlightMetrics,
        Flights = new LastFlight(),                                            // 5.5.12.8 b "entitled to unlimited attempts during the working
                                                                               //   time"; 5.5.12.8 d "the result of the last flight will be
                                                                               //   the official score"
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 540 },    // 5.5.12.11.1 "within nine (9) minutes (540s) working time"
        Group = new() { MinPerGroup = NumberOrParam.Param("groupSize") },      // 5.5.12.4 — not fixed by the rules; see the fly-off below
        Normalise = new()
        {
            Direction = NormalisationDirection.HigherIsBetter,
            WinnerScore = 1000,                                                // 5.5.12.11 states no rounding precision, so none is applied (F12)
        },
        Score =
        [
            // 2 pt/s to 390 s, then the overflying time is "deducted from 390 s" —
            // F3B Task A's shape at a different rate. 400 s scores
            // 390x2 + 10x(−2) = 760, i.e. 380 scored seconds.
            ScoreTerm.When(Predicate.All(Predicate.Is("landedInLandingArea", true),                    // 5.5.12.11.2 zero for the entire task
                         Predicate.LessThanOrEqual("overflySeconds", 30),                           // 5.5.12.11.2 b
                         Predicate.Is("amrtPresetsCorrect", true),                     // 5.5.12.4
                         Predicate.Is("timingDeviationInFavour", false)),              // 5.5.12.4 d
                   ScoreTerm.Piecewise("flightTime",
                       Bands.From(0)
                            .UpTo(390, 2)                                      // 5.5.12.11.1 two points per second, max 6:30
                            .Rest(-2))),                                       // 5.5.12.11.1 "the overflying time will be deducted from 390 s"

            // Five separate ways to lose the landing bonus, plus the two that zero
            // the whole task. Seven conditions on one term — the clearest case in
            // the corpus for finding F3.
            ScoreTerm.When(Predicate.All(Predicate.Is("landedInLandingArea", true),                    // 5.5.12.11.2 (entire task)
                         Predicate.Is("amrtPresetsCorrect", true),                     // 5.5.12.4
                         Predicate.Is("timingDeviationInFavour", false),               // 5.5.12.4 d
                         Predicate.Equal("overflySeconds", 0),                            // 5.5.12.11.2 b
                         Predicate.LessThan("flightTime", 540),                           // horn: 540 means flyaway → no landing (5.5.12.11.2 b)
                         Predicate.Is("lostPart", false),                              // 5.5.12.11.2 a
                         Predicate.Is("touchedByCompetitor", false),                   // 5.5.12.11.2 c
                         Predicate.Is("touchedBeforeMeasuring", false)),               // 5.5.12.11.2 d
                   ScoreTerm.Lookup("landingDistance",                                 // 5.5.12.11.2
                       // exact 0 = paper "beyond the tape" → zero landing points (physically impossible reading, reserved)
                       // The same twenty-four measured bands F3J.10.5 states (plus the
                       // exact-zero convention row), and
                       // deliberately written out again: a fragment is scoped to
                       // one class definition, so the duplication BETWEEN
                       // definitions stays on the page as an honest record of what
                       // that discipline costs (notation §7.1).
                       Rows.UpTo(0, 0)
                           .ThenUpTo(0.2m, 100)
                           .ThenUpTo(0.4m, 99)
                           .ThenUpTo(0.6m, 98)
                           .ThenUpTo(0.8m, 97)
                           .ThenUpTo(1.0m, 96)
                           .ThenUpTo(1.2m, 95)
                           .ThenUpTo(1.4m, 94)
                           .ThenUpTo(1.6m, 93)
                           .ThenUpTo(1.8m, 92)
                           .ThenUpTo(2.0m, 91)
                           .ThenUpTo(3.0m, 90)
                           .ThenUpTo(4.0m, 85)
                           .ThenUpTo(5, 80)
                           .ThenUpTo(6, 75)
                           .ThenUpTo(7, 70)
                           .ThenUpTo(8, 65)
                           .ThenUpTo(9, 60)
                           .ThenUpTo(10, 55)
                           .ThenUpTo(11, 50)
                           .ThenUpTo(12, 45)
                           .ThenUpTo(13, 40)
                           .ThenUpTo(14, 35)
                           .ThenUpTo(15, 30)
                           .Rest(0))),
        ],
    };

    // F5L changes nothing about the task in the fly-off — the only class of the
    // seven for which that is true.
    private static TaskDefinition FlyoffTaskD => TaskD with { Name = "Duration (fly-off)" };

    // ---- the definition ----------------------------------------------------

    public static ClassDefinition Definition => new()
    {
        Name = "RC Electric Thermal Gliders, RES",
        FaiDesignation = "F5L",
        Version = "FAI F5 Electric 2026 ed.2",
        FinalRanking = FinalRankingKind.SplitByPromotion,                      // 5.5.12.12 qualifiers ranked by the fly-off, non-qualifiers by qualifying

        Parameters =
        [
            Params.Number("groupSize",
                label: "Group size",
                description: "Pilots per group, preliminary and fly-off alike (5.5.12.4 — not fixed by the rules; CD decides)."),                                        // 5.5.12.4 — group size not fixed by the rules (F12);
                                                                               //   declared once because the fly-off must match it
            Params.Number("flyoffSize",
                label: "Fly-off size",
                description: "Pilots promoted to the fly-off — the top normalised qualifiers, number not stated (5.5.12.4; CD decides)."),                                       // 5.5.12.4 "the top normalised qualifiers" — number not stated (F12)
            Params.Flag("carryPenalties",
                label: "Carry penalties to fly-off",
                description: "Whether preliminary-round penalties carry into the fly-off (rules silent; CD decides)."),                                     // F5L states nothing (F12)
            Params.Number("minNewGroup",
                label: "Re-flight group minimum",
                description: "Minimum pilots for a re-flight group (5.5.12.9 states no minimum; CD decides)."),                                      // 5.5.12.9 states no minimum for a re-flight group (F12)
        ],

        // 5.5.12.9 states entitlement and the claim/waiver conditions and NOTHING
        // about placement or which score counts. Borrowing the parent pattern would
        // be a CD ruling, not an F5L rule — so the class says it does not know.
        Reflight = new()
        {
            EntitledScores = ReflightSelection.UndefinedRequiresRuling,         // 5.5.12.9
            OthersScore = ReflightSelection.UndefinedRequiresRuling,            // 5.5.12.9
            MinNewGroupSize = NumberOrParam.Param("minNewGroup"),               // 5.5.12.9 states no minimum, so the CD decides at setup (F12)
        },

        // no penalty definitions — see the header note

        // Competition-total floor: docs/rules/00-general-rules.md sec 6 (common:
        //   "A score that would go negative is recorded as zero (penalties still
        //   stand)"). 5.5.12.12 checked-silent — the seed rides on the common §6
        //   + owner decision 2026-09-30 (universal corpus-wide application), not
        //   an own clause.
        FloorTotalAtZero = true,

        Phases =
        [
            new()
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                Validity = new() { MinRounds = 4 },                             // 5.5.12.4 "at least 4 qualifying rounds"
                Drops =
                [
                    new()
                    {
                        Dimension = DropDimension.ByRound,
                        DropCount = 1,
                        ApplyWhenRoundsCompletedAtLeast = 6,                    // 5.5.12.12 "if more than 5, the lowest round score is dropped"
                    },
                ],
                // Tie-breaks: 5.5.12.12 states classification and stops — silence
                //   (UndefinedRequiresRuling), both phases.
                TieBreaks = [new UndefinedRequiresRuling()],                    // 5.5.12.12
                                                                                //   encoding: kanban/completed/tie-break-policy-in-class-definition.md
                Tasks = [TaskD],
            },

            new()
            {
                Ordinal = 2,
                Type = PhaseType.Flyoff,                                        // 5.5.12.4
                Promotion = new()
                {
                    Kind = PromotionKind.TopN,
                    TopN = NumberOrParam.Param("flyoffSize"),
                    // "The fly-off group size equals the preliminary group size" is
                    // why groupSize is declared once and referenced twice.
                    MinGroupSize = NumberOrParam.Param("groupSize"),
                    MaxGroupSize = NumberOrParam.Param("groupSize"),
                    CarryPenalties = FlagOrParam.Param("carryPenalties"),       // 5.5.12.4; F5L is SILENT on carry-over (F12)
                },
                Validity = new() { MinRounds = 2 },                             // 5.5.12.4 "minimum 2 rounds"
                // no drop: 5.5.12 states no fly-off discard
                // no tie-breaks: 5.5.12.12 states classification and stops —
                //   silence (UndefinedRequiresRuling), both phases
                TieBreaks = [new UndefinedRequiresRuling()],                    // 5.5.12.12
                                                                                //   encoding: kanban/completed/tie-break-policy-in-class-definition.md
                Tasks = [FlyoffTaskD],
            },
        ],
    };
}
