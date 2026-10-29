// F3F — RC Slope Soaring Gliders
// Rule refs: FAI Sporting Code Volume F3 Soaring 2025 (F3F.x)
//
// The seventh class, and the first the
// notation was not designed against (notation §11). Structurally the simplest in
// the corpus — one phase, one task, one flight, one metric — and shape-identical
// to F3B Task C. It is interesting only for the three things it broke (F22, F23,
// F28) and the one it still cannot say.

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedF3F
{
    // ---- Task S, Speed -----------------------------------------------------
    // The inverted task, as F3B Task C is. A raw zero is the FASTEST time in the
    // group, so every "scores zero" clause in F3F.1.6 reaches validWhen — never a
    // zero score term, and never a zeroFlight penalty effect.

    private static TaskDefinition TaskS => new()
    {
        Code = "S",
        Name = "Speed",                                                        // F3F.1.8 ten (10) legs of a 100 m closed course
        Metrics =
        [
        // courseTime is the demanded observation (F3F.1.12) — no assumption. Every
        // flag below is one limb of F3F.1.6's "A flight is official but gets a zero
        // score if" schedule — the recorded EXCEPTIONS — so absence of each flag
        // resolves to the compliant limb value and the flight scores its time.
        Metric.Number("courseTime", "s", RoundingMode.Truncate, 0.01m),         // F3F.1.12 "the time in seconds and hundredths of seconds"
        Metric.Flag("courseCompleted", whenNotRecorded: true),                  // F3F.1.6 e "the flight is not carried through" is recorded; absence ⇒ carried through
        Metric.Flag("landedInDefinedArea", whenNotRecorded: true),              // F3F.1.6 f — landing outside the assigned area is recorded; absence ⇒ inside
        Metric.Flag("launchedWithin30s", whenNotRecorded: true),                // F3F.1.6 g — the late launch is recorded; absence ⇒ within 30 s
        Metric.Flag("modelIntact", whenNotRecorded: true),                      // F3F.1.6 b — losing a part while airborne is recorded; absence ⇒ intact
        Metric.Flag("clearedPlaneWithin5s", whenNotRecorded: true),             // F3F.1.6 h — the failure to clear is recorded; absence ⇒ cleared
        Metric.Flag("seenEnteringCourse", whenNotRecorded: true),               // F3F.1.6 i — the judge's "not seen entering" is recorded; absence ⇒ seen
        Metric.Flag("flownWithinRules", whenNotRecorded: true),                 // F3F.1.6 a, c, d — non-conforming model, helper advice during the
                                                                            //   timed flight, control by anyone other than the competitor:
                                                                            //   three officials' rulings, one recorded observation
        ],
        Flights = new SingleFlight(),                                           // F3F.1.5 "the competitor has one (1) attempt on each flight"
        Timing = new()
        {
            Kind = WorkingTimeKind.UntilAllFlightsComplete,
            PreparationTime = 180,                                             // F3F.1.7 "three (3) minutes of preparation time"
            MaxLaunches = 1,
        },
        Group = new() { MinPerGroup = 10 },                                    // F3F.1.7 "at least ten (10) competitors in one group";
                                                                               //   no annulment threshold is stated, so minValidResults is unset (F12)
        Normalise = new()
        {
            Direction = NormalisationDirection.LowerIsBetter,
            WinnerScore = 1000,                                                // F3F.1.12 Ri = 1000 x Tw / Ti; no precision stated (F12)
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
                                                                                               //   time — courseCompleted=true alone does not rule that out,
                                                                                               //   and a raw 0 would otherwise be crowned the group's winner
                                                                                               //   (this file's own header note on the inverted task)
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
            // F3F.1.5 "after a fixed number of pilots (e.g. 5), pre-defined and
            // announced by the organiser". Declared so the CD's choice reaches the
            // event log; NOTHING READS IT, which is legal — the resolution check
            // runs one way only (notation §3, adoption check 3).
            Params.Number("reflightAfterNPilots", boundAt: ParameterBindingPoint.BeforeFlying,
                label: "Pilots before re-flight",
                description: "Pilots flown before a re-flight is inserted, e.g. 5 (F3F.1.5 — organiser pre-defines and announces it). Recorded only; not scored."),
        ],

        Reflight = new()
        {
            EntitledScores = ReflightSelection.Replacement,                     // F3F.1.5 — the repeat replaces; no better-of provision
            OthersScore = ReflightSelection.UndefinedRequiresRuling,            // F3F.1.5 re-flies one pilot; it says nothing about the rest of the group
            // F3F.1.5's "provisional re-flight" is NOT a third selection value:
            //   under protest both attempts are flown and the jury afterwards
            //   decides which counts. That is one instance's ruling, not the
            //   class's rule, and it is recorded by annulling the Entry that did
            //   not count.
            // no minNewGroup: F3F.1.5 re-flies into the running order, not into a
            //   new group, so the field is INAPPLICABLE, not unstated
        },

        // F3F.1.10 is the corpus's only clause that both MULTIPLIES a penalty (F23)
        // and states exclusion PAIRWISE rather than as one group (F28). A person
        // contact supersedes both other infractions; the crossing and the object
        // contact ADD, on the clause's own wording — "if there was an ADDITIONAL
        // penalty of 100 points because of crossing the safety plane only 1000
        // points will be deducted". Two groups say all three facts; one group says
        // two of them. Two crossings and an object contact deduct 300; a person
        // contact with anything else deducts 1000 and no more.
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

        // Competition-total floor: no own floor clause in docs/rules/f3f.md —
        //   applied per owner decision 2026-09-30 (universal corpus-wide
        //   application).
        FloorTotalAtZero = true,

        Phases =
        [
            new()
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                // rounds: F3F.1.7 "the flights are to be performed round by round"
                //   — the default composition, one task per round, and no ceiling
                //   is stated (notation §7.2)
                Validity = new() { MinRounds = 4 },                             // F3F.1.13 "a minimum of four (4) rounds must be flown"
                Drops =
                [
                    // Two tiers, most selective first (F22). Reversed, a 15-round
                    // contest would match the >= 4 line and discard one — adoption
                    // rejects non-descending gates (check 10).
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
                // Tie-breaks: F3F.1.13 — fly more rounds of the task until the tie
                // breaks (operational first); if that is not possible, the best
                // dropped score defines the ranking (the comparator fallback).
                // D7 deviation: F3F.1.13's "concerning the five best scores"
                // scoping is deliberately unmodelled — readmitted as a scope field
                // the day a second class needs one.
                TieBreaks = [new ClassificationRounds(), new BestDroppedScore()],  // F3F.1.13
                                                                                //   encoding: kanban/completed/tie-break-policy-in-class-definition.md
                Tasks = [TaskS],
            },
        ],
    };
}
