// F3B — RC Multi-Task Gliders
// Rule refs: FAI Sporting Code Volume F3 Soaring 2025 ed.2 (F3B.x)
//
// The structural outlier, and the
// reason a Task owns normalisation, group constraints, rounding and flight-time
// precision rather than the class or the round: every one of those differs
// between A, B and C inside this one definition.

using Soarscore.Domain;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedF3B
{
    // ---- A, Duration -------------------------------------------------------

    private static TaskDefinition TaskA => new()
    {
        Code = "A",
        Name = "Duration",                                                     // F3B.2.3
        Metrics =
        [
        // flightTime and landingDistance are the demanded observations (F3B.2.3
        // b/d) — no assumption. The three flags are the rulebook's recorded
        // EXCEPTIONS, so absence resolves to compliance.
        Metric.Number("flightTime", "s", RoundingMode.Truncate, 1, duration: true),             // F3B.2.3 b "each full second"
        Metric.Number("landingDistance", "m", RoundingMode.Ceiling, 1),         // F3B.2.3 d "rounded to the nearest higher metre"
        Metric.Flag("landedInDefinedArea", whenNotRecorded: true),              // F3B.2.3 b — "does not land on the defined landing area ⇒ the whole
                                                                            //   flight is zero" is what is recorded; absence ⇒ on the area
        Metric.Flag("atRestBy12Min", whenNotRecorded: true),                    // F3B.2.3 e — not at rest at 12 min ⇒ time-only scoring, no bonus;
                                                                            //   that ruling is what is recorded; absence ⇒ at rest in time
        Metric.Flag("touchedByCompetitor", whenNotRecorded: false),             // F3B.1.7 d — the touch forfeiting landing points is what is
                                                                            //   recorded; absence ⇒ no touch
        ],
        Flights = new LastFlight(),                                            // F3B.1.5 unlimited attempts; the last is the attempt
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 720 },    // F3B.2.3 a 12 min from the order of the starter, incl. towing
        // F3B.1.8 b says a group must have at least 5 competitors; Should records NZ club
        // practice (a smaller group warns, not refuses), not the rule. F3B.1.8 c: at least 2 valid results.
        Group = new() { MinPerGroup = 5, MinEnforcement = MinEnforcement.Should, MinValidResults = 2 },
        Normalise = new()
        {
            Direction = NormalisationDirection.HigherIsBetter,
            WinnerScore = 1000,                                                // F3B.2.6 states no rounding precision, so none is applied
        },
        Score =
        [
            // Flight points and the overtime deduction are ONE cumulative
            // piecewise term over one metric, not two terms. 601 s scores 599.
            ScoreTerm.When(Predicate.Is("landedInDefinedArea", true),                          // F3B.2.3 b "if the model does not land on the defined landing area, the whole flight is zero"
                   ScoreTerm.Piecewise("flightTime",
                       Bands.From(0)
                            .UpTo(600, 1)                                      // F3B.2.3 b max 600 points
                            .Rest(-1))),                                       // F3B.2.3 c one point deducted per full second over 600

            // Landing bonus, forfeited four separate ways. The fourth is stated
            // outside F3B.2.3, in the general flight rules, which is why it is
            // easy to miss — F3J states the identical rule inside its own
            // scoring clause (F3J.10.8).
            ScoreTerm.When(Predicate.All(Predicate.Is("landedInDefinedArea", true),                    // F3B.2.3 b
                         Predicate.LessThanOrEqual("flightTime", 630),                              // F3B.2.3 d "no landing bonus if the flight time exceeds 630 seconds"
                         Predicate.Is("atRestBy12Min", true),                          // F3B.2.3 e
                         Predicate.Is("touchedByCompetitor", false)),                  // F3B.1.7 d "touches either the competitor or his helper during
                                                                               //   landing manoeuvres of task A, no landing points will be given"
                   ScoreTerm.Lookup("landingDistance",                                 // F3B.2.3 d
                       // exact 0 = paper "beyond the tape" → zero landing points (physically impossible reading, reserved)
                       Rows.UpTo(0, 0)
                           .ThenUpTo(1, 100)
                           .ThenUpTo(2, 95)
                           .ThenUpTo(3, 90)
                           .ThenUpTo(4, 85)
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

    // ---- B, Distance -------------------------------------------------------

    private static TaskDefinition TaskB => new()
    {
        Code = "B",
        Name = "Distance",                                                     // F3B.2.4
        Metrics =
        [
            Metric.Number("legs", "legs", RoundingMode.Truncate, 1),                // F3B.2.4 e only full 150 m legs are counted
            Metric.Flag("landedInDefinedArea", whenNotRecorded: true),              // F3B.2.4 f — landing off the defined area ⇒ the flight is zero;
                                                                                //   that ruling is what is recorded; absence ⇒ on the area
        ],
        Flights = new LastFlight(),
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 420 },    // F3B.2.4 a 7 min incl. towing (the 4 min timed window inside it is not modelled)
        // F3B.1.8 b says a group must have at least 3 competitors; Should records NZ club
        // practice (a smaller group warns, not refuses), not the rule. F3B.1.8 c: at least 2 valid results.
        Group = new() { MinPerGroup = 3, MinEnforcement = MinEnforcement.Should, MinValidResults = 2 },
        Normalise = new()
        {
            Direction = NormalisationDirection.HigherIsBetter,
            WinnerScore = 1000,                                                // F3B.2.6 — no precision stated
        },
        Score =
        [
            ScoreTerm.When(Predicate.Is("landedInDefinedArea", true),                          // F3B.2.4 f
                   ScoreTerm.Rate("legs", 1)),                                         // F3B.2.6 partial B is the leg count normalised
        ],
    };

    // ---- C, Speed ----------------------------------------------------------
    // The inverted task. Note validWhen rather than a zero score: a raw zero in a
    // LowerIsBetter group is the FASTEST time in the group.

    private static TaskDefinition TaskC => new()
    {
        Code = "C",
        Name = "Speed",                                                        // F3B.2.5
        Metrics =
        [
            Metric.Number("courseTime", "s", RoundingMode.Truncate, 0.01m, duration: true),         // F3B.2.5 c "recorded to at least 1/100 sec"
            Metric.Flag("courseCompleted", whenNotRecorded: true),                  // F3B.2.5 g — resting before completing the task ⇒ zero is what
                                                                                //   is recorded; absence ⇒ completed
            Metric.Flag("landedInDefinedArea", whenNotRecorded: true),              // F3B.2.5 f — landing off the defined area ⇒ zero is what is
                                                                                //   recorded; absence ⇒ on the area
        ],
        Flights = new LastFlight(),                                            // F3B.2.5 i re-launch permitted only before Base A is first crossed
        Timing = new() { Kind = WorkingTimeKind.Fixed, WorkingTime = 240 },    // F3B.2.5 a 4 min incl. towing
        // F3B.1.8 b: a Speed group is at least 8 competitors, or all of them. Should records NZ club
        // practice (a smaller group warns, not refuses). F3B.1.8 c: at least 2 valid results.
        Group = new() { MinPerGroup = 8, MinEnforcement = MinEnforcement.Should, MinValidResults = 2 },
        Normalise = new()
        {
            Direction = NormalisationDirection.LowerIsBetter,
            WinnerScore = 1000,                                                // F3B.2.6 partial C = 1000 x T_winner / T_own; no precision stated
        },
        // The class default comes from F3B.1.5 e, which scopes itself to
        // "task A (Duration) … or task B (Distance)" BY NAME and says nothing
        // about Task C. The silence is recorded rather than assumed away.
        Reflight = new()
        {
            EntitledScores = ReflightSelection.UndefinedRequiresRuling,         // F3B.1.5 e covers Tasks A and B only
            OthersScore = ReflightSelection.UndefinedRequiresRuling,            // F3B.1.5 e
            MinNewGroupSize = NumberOrParam.Param("minNewGroup"),
        },
        ValidWhen = Predicate.All(Predicate.Is("courseCompleted", true),                       // course completed, and landed in the defined area
                          Predicate.Is("landedInDefinedArea", true),
                          Predicate.GreaterThan("courseTime", 0)),                              // a captured 0 is a mis-capture, not a course flown in zero
                                                                                                //   time — courseCompleted=true alone does not rule that out,
                                                                                                //   and a raw 0 would otherwise be crowned the group's winner
                                                                                                //   (this file's own header note on the inverted task)
        Score = [ScoreTerm.Rate("courseTime", 1)],                                     // the raw result IS the elapsed time; the direction inverts it
    };

    // ---- the definition ----------------------------------------------------

    public static ClassDefinition Definition => new()
    {
        Name = "RC Multi-Task Gliders",
        FaiDesignation = "F3B",
        Version = "FAI F3 Soaring 2025 ed.2",
        // no finalRanking: one phase, so SinglePhase (F3B has no fly-off)

        Parameters =
        [
            Params.Number("minRounds", @default: 1, allowed: [1, 5],
                label: "Minimum rounds",
                description: "Minimum rounds for a valid contest — 1 normally, 5 at World/Continental Championships (F3B.2.1 b)."),           // F3B.2.1 b — 1 normally, 5 at World/Continental Championships
            Params.Number("minNewGroup",
                label: "Re-flight group minimum",
                description: "Minimum pilots for a re-flight group (rules state no minimum; CD decides)."),                                      // F3B states no minimum for a re-flight group
        ],

        Reflight = new()
        {
            EntitledScores = ReflightSelection.Replacement,                     // F3B.1.5 e "the repetition is the official score"
            OthersScore = ReflightSelection.BetterOf,                           // F3B.1.5 e
            MinNewGroupSize = NumberOrParam.Param("minNewGroup"),               // F3B states no minimum, so the CD decides at setup
        },

        Penalties =
        [
            new()
            {
                InfractionType = "safetyPlaneCrossing",
                Effects = [new(PenaltyEffect.DeductPoints, 300)],               // F3B.2.5 h "deduction from the competitor's final score"
            },

            // Two effects at two points in the pipeline: the rule zeroes the
            // flight AND deducts from the final score.
            new()
            {
                InfractionType = "nonConformingWinch",
                Effects =
                [
                    new(PenaltyEffect.ZeroFlight),                              // F3B.2.2 p the flight preceding the test is zeroed
                    new(PenaltyEffect.DeductPoints, 1000),                      // F3B.2.2 p
                ],
            },

            // The six penalties below are deductions from the final score (F3B.1.7, F3B.1.10 b),
            // so a Flight-scoped record, which acts before normalisation, is refused.
            new()
            {
                InfractionType = "lostPart",
                PermittedScopes = [PenaltyScope.TaskRound, PenaltyScope.Competition],
                Effects = [new(PenaltyEffect.DeductPoints, 100)],               // F3B.1.7 b a part lost in flight costs 100 points
            },
            new()
            {
                InfractionType = "outsideControl",
                PermittedScopes = [PenaltyScope.TaskRound, PenaltyScope.Competition],
                Effects = [new(PenaltyEffect.Disqualify)],                      // F3B.1.7 c a model controlled by anyone but the competitor: disqualified
            },
            new()
            {
                InfractionType = "turnaroundTornOut",
                PermittedScopes = [PenaltyScope.TaskRound, PenaltyScope.Competition],
                Effects = [new(PenaltyEffect.DeductPoints, 1000)],              // F3B.1.7 e upwind pulley loose or turnaround device torn out: 1000 points
            },
            new()
            {
                InfractionType = "winchTornOut",
                PermittedScopes = [PenaltyScope.TaskRound, PenaltyScope.Competition],
                Effects = [new(PenaltyEffect.DeductPoints, 1000)],              // F3B.1.7 f winch torn out or rotating parts separated: 1000 points
            },
            new()
            {
                InfractionType = "safetyAreaObjectContact",
                PermittedScopes = [PenaltyScope.TaskRound, PenaltyScope.Competition],
                ExclusionGroups = ["contact"],
                Effects = [new(PenaltyEffect.DeductPoints, 300)],               // F3B.1.10 b contact with an object in the safety area: 300 points, once per attempt
            },
            new()
            {
                InfractionType = "safetyAreaPersonContact",
                PermittedScopes = [PenaltyScope.TaskRound, PenaltyScope.Competition],
                ExclusionGroups = ["contact"],
                Effects = [new(PenaltyEffect.DeductPoints, 1000)],              // F3B.1.10 b contact with a person in the safety area: 1000 points, once per attempt
            },
        ],

        // Competition-total floor: docs/rules/00-general-rules.md sec 6 (common:
        //   "A score that would go negative is recorded as zero (penalties still
        //   stand)"). F3B.2.8 checked-silent — the seed rides on the common §6 +
        //   owner decision 2026-09-30 (universal corpus-wide application), not an
        //   own clause.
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
                    TasksPerRound = 3,                                          // F3B: a round is one flight of each of A, B and C
                },
                Validity = new()
                {
                    MinRounds = NumberOrParam.Param("minRounds"),
                    MinTasks = 1,                                               // F3B.2.1 b "A minimum of one (1) round and one (1) task
                                                                                //   must be flown that the competition is valid"
                },
                Drops =
                [
                    // Both gates, conjunctive. They diverge whenever a group
                    // is annulled under F3B.1.8 c: a competitor can hold six
                    // completed rounds but only five Task-C results, and the rule
                    // requires both counts before the drop applies.
                    new()
                    {
                        Dimension = DropDimension.ByTask,
                        DropCount = 1,
                        ApplyWhenRoundsCompletedAtLeast = 6,                    // F3B.2.8 "if more than five complete rounds are flown,
                        ApplyWhenResultsAtLeast = 6,                            //   the lowest partial score of each task with more than
                    },                                                          //   five results is omitted"
                ],
                // Tie-breaks: F3B.2.8 — a tie is broken by flying one additional
                // full round (all the class's tasks).
                TieBreaks = [new AdditionalFullRound()],                        // F3B.2.8
                                                                                //   encoding: kanban/completed/tie-break-policy-in-class-definition.md
                Tasks = [TaskA, TaskB, TaskC],
            },
        ],
    };
}
