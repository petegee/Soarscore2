// F3F, RC slope soaring gliders (FAI Sporting Code F3 Soaring, F3F.x): one task,
// one metric, with tiered drops and pairwise-exclusive per-occurrence penalties.

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedF3F
{
    // ---- Task S, Speed -----------------------------------------------------
    // Inverted: every F3F.1.6 "scores zero" clause goes to validWhen, never a zero score.

    private static TaskDefinition TaskS => new()
    {
        Code = "S",
        Name = "Speed",                                                        // F3F.1.8 ten (10) legs of a 100 m closed course
        Metrics =
        [
        // courseTime is demanded (F3F.1.12). Each flag is a recorded F3F.1.6 zero-score
        // exception, so absence means compliance.
        Metric.Number("courseTime", "s", RoundingMode.Truncate, 0.01m, duration: true),         // F3F.1.12 "the time in seconds and hundredths of seconds"
        Metric.Flag("courseCompleted", whenNotRecorded: true),                  // F3F.1.6 e "the flight is not carried through" is recorded; absence ⇒ carried through
        Metric.Flag("landedInDefinedArea", whenNotRecorded: true),              // F3F.1.6 f — landing outside the assigned area is recorded; absence ⇒ inside
        Metric.Flag("launchedWithin30s", whenNotRecorded: true),                // F3F.1.6 g — the late launch is recorded; absence ⇒ within 30 s
        Metric.Flag("modelIntact", whenNotRecorded: true),                      // F3F.1.6 b — losing a part while airborne is recorded; absence ⇒ intact
        Metric.Flag("clearedPlaneWithin5s", whenNotRecorded: true),             // F3F.1.6 h — the failure to clear is recorded; absence ⇒ cleared
        Metric.Flag("seenEnteringCourse", whenNotRecorded: true),               // F3F.1.6 i — the judge's "not seen entering" is recorded; absence ⇒ seen
        Metric.Flag("flownWithinRules", whenNotRecorded: true),                 // F3F.1.6 a, c, d — non-conforming model, helper advice during the
                                                                            //   timed flight, control by another: three rulings, one observation
        ],
        Flights = new SingleFlight(),                                           // F3F.1.5 "the competitor has one (1) attempt on each flight"
        Timing = new()
        {
            Kind = WorkingTimeKind.UntilAllFlightsComplete,
            PreparationTime = 180,                                             // F3F.1.7 "three (3) minutes of preparation time"
            MaxLaunches = 1,
        },
        Group = new() { MinPerGroup = 10 },                                    // F3F.1.7 "at least ten (10) competitors in one group";
                                                                               //   no annulment threshold is stated, so minValidResults is unset
        Normalise = new()
        {
            Direction = NormalisationDirection.LowerIsBetter,
            WinnerScore = 1000,                                                // F3F.1.12 Ri = 1000 x Tw / Ti; no precision stated
        },
        ValidWhen = Predicate.All(                                                     // F3F.1.6 — "official but gets a zero score" means NO RESULT here
            Predicate.Is("courseCompleted", true),
            Predicate.Is("landedInDefinedArea", true),
            Predicate.Is("launchedWithin30s", true),
            Predicate.Is("modelIntact", true),
            Predicate.Is("clearedPlaneWithin5s", true),
            Predicate.Is("seenEnteringCourse", true),
            Predicate.Is("flownWithinRules", true),
            Predicate.GreaterThan("courseTime", 0)),                                           // a captured 0 is a mis-capture, not a course flown in zero
                                                                                               //   time; a raw 0 would otherwise win the group
        Score = [ScoreTerm.Rate("courseTime", 1)],                                     // the raw result IS the elapsed time; the direction inverts it
    };

    // ---- the definition ----------------------------------------------------

    public static ClassDefinition Definition => new()
    {
        Name = "RC Slope Soaring Gliders",
        FaiDesignation = "F3F",
        Version = "FAI F3 Soaring 2025",
        // no finalRanking: one phase, so SinglePhase (F3F has no fly-off)

        Parameters =
        [
            // F3F.1.5 "after a fixed number of pilots (e.g. 5)", announced by the organiser.
            // Declared so the CD's choice is logged; nothing reads it.
            Params.Number("reflightAfterNPilots", boundAt: ParameterBindingPoint.BeforeFlying,
                label: "Pilots before re-flight",
                description: "Pilots flown before a re-flight is inserted, e.g. 5 (F3F.1.5 — organiser pre-defines and announces it). Recorded only; not scored."),
        ],

        Reflight = new()
        {
            EntitledScores = ReflightSelection.Replacement,                     // F3F.1.5 — the repeat replaces; no better-of provision
            OthersScore = ReflightSelection.UndefinedRequiresRuling,            // F3F.1.5 re-flies one pilot, silent on the group
            // No minNewGroup. A "provisional re-flight" is recorded by annulling the other Entry.
        },

        // F3F.1.10: a person contact (1000) supersedes both others; the safety-plane
        // crossing and the object contact add. Hence two exclusion groups.
        Penalties =
        [
            new()
            {
                InfractionType = "safetyPlaneCrossing",
                ExclusionGroups = ["safetyMax"],
                Accrual = PenaltyAccrual.PerOccurrence,
                MaxDeduction = 1000,                                            // F3F.1.10 "only 1000 points will be deducted"
                Effects = [new(PenaltyEffect.DeductPoints, 100)],               // F3F.1.10 "penalised by 100 points each"
            },
            new()
            {
                InfractionType = "safetyAreaObjectContact",
                ExclusionGroups = ["contact"],
                Effects = [new(PenaltyEffect.DeductPoints, 100)],               // F3F.1.10 "the number of contacts does not matter (maximum one penalty)"
            },
            new()
            {
                InfractionType = "safetyAreaPersonContact",
                ExclusionGroups = ["contact", "safetyMax"],
                Effects = [new(PenaltyEffect.DeductPoints, 1000)],              // F3F.1.10 "only 1000 points will be deducted"
            },
            new()
            {
                InfractionType = "prohibitedTelemetry",
                Effects = [new(PenaltyEffect.Disqualify)],                      // F3F.1.2 "the competitor will be disqualified from the contest"
            },
        ],

        // No floor clause in the F3F rules; zero is applied by owner decision.
        FloorTotalAtZero = true,

        Phases =
        [
            new()
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                // rounds: F3F.1.7 "the flights are to be performed round by round", one task per
                //   round, no ceiling stated
                Validity = new() { MinRounds = 4 },                             // F3F.1.13 "a minimum of four (4) rounds must be flown"
                Drops =
                [
                    // Most selective tier first: reversed, 15 rounds would match >= 4 and discard
                    // one. Adoption rejects non-descending gates.
                    new()
                    {
                        Dimension = DropDimension.ByRound,
                        DropCount = 2,
                        ApplyWhenRoundsCompletedAtLeast = 15,                   // F3F.1.13 "if more than fourteen (14) rounds were flown,
                    },                                                          //   the two (2) lowest round scores will be discarded"
                    new()
                    {
                        Dimension = DropDimension.ByRound,
                        DropCount = 1,
                        ApplyWhenRoundsCompletedAtLeast = 4,                    // F3F.1.13 "in this case the lowest round score of each
                    },                                                          //   competitor will be discarded"
                ],
                // F3F.1.13: fly more rounds until the tie breaks, else best dropped score. Its
                // "five best scores" scoping is deliberately unmodelled.
                TieBreaks = [new ClassificationRounds(), new BestDroppedScore()],  // F3F.1.13
                Tasks = [TaskS],
            },
        ],
    };
}
