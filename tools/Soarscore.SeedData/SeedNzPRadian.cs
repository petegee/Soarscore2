// NZ Class P — ALES Radian (or similar 2 m all-foam electric glider)
// Rule refs: NZMAA Flying Rules, Section 5: Soaring, October 2024 Rev 3.0
//            (NZ.7.7, plus NZ.4.17, NZ.3.6)
//
// Class N's shape with a 7
// minute target and a 200 m limit, written out in full rather than derived from
// Class N: `like` is a task-level shortcut within ONE class definition and these
// are two classes. That is a real cost of PhaseDefinition owning its tasks, and
// it is worth seeing.
//
// Its own contribution to the corpus is a gap rather than an extension: NZ.7.7(d)
// makes group scoring a CD choice, and no ParameterRef slot can reach a
// Normalisation. See the foot of this file.
//
// The 75 m flight cancellation (NZ.4.13(c)) does NOT reach this class — same
// reading as Class N; see the SeedNzNAles123 header.

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedNzPRadian
{
    private static TaskDefinition TaskD => new()
    {
        Code = "D",
        Name = "Duration",
        Metrics =
        [
            Metric.Number("flightTime", "s", RoundingMode.Truncate, 1, duration: true),             // NZ.7.7(e)(vi); no precision stated (chosen, not cited)
            Metric.Number("landingDistance", "m", RoundingMode.Truncate, 0.1m),     // NZ.7.7(e)(v); no capture precision stated
            // The two flags are the NZMAA observation protocol's recorded
            // EXCEPTIONS; absence resolves to compliance.
            Metric.Flag("motorRestarted", whenNotRecorded: false),                  // NZ.7.7(e)(vii) — the restart (watch stops, landing points lost) is
                                                                                //   what is recorded; absence ⇒ no restart
            Metric.Flag("airborneAtRoundEnd", whenNotRecorded: false),              // NZ.7.7(e)(x), read per NZ.7.5(k) — see below; absence ⇒
                                                                                //   landed within the round
        ],
        Flights = new SingleFlight(),                                           // NZ.3.6(a) one official flight per round
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = NumberOrParam.Param("roundDuration"),                // NZ.7.7(e)(xi)
            MaxLaunches = 1,
        },

        // no group: individual scoring, so there is no scoring group; a
        //   group-scored Class P is not writable — see the note at the foot.
        // NO normalise. NZ.7.7(e)(ix): "the final score is the total of all
        //   points over three flights". This is the NDC-eligible form of the class.
        // No flightValidWhen gate: the 75 m cancellation does not reach this
        //   class (see the header).

        // Local practice (Joe Wurts, senior MFNZ Soaring SIG member, verbal
        //   2026-09-30: "I would go with the assumption of no negative scores",
        //   in reply to max(0, raw) per round for M+NDC/N/P where NZ.7.7
        //   states no floor): floor the task-round score at zero.
        //   docs/rules/nz/ untouched (house-keeping rule 1).
        FloorAtZero = true,

        Score =
        [
            // Cumulative bands: 450 s scores 420x1 + 30x(−1) = 390.
            ScoreTerm.Piecewise("flightTime",                                          // NZ.7.7(e)(iii)
                Bands.From(0)
                     .UpTo(420, 1)                                             // NZ.7.7(e)(iii) "one point for each second flown up to 7 minutes (i.e. 420 points)"
                     .Rest(-1)),                                               // NZ.7.7(e)(iii) "then one point lost for each second flown over
                                                                               //   this time"

            ScoreTerm.When(
                Predicate.All(
                    Predicate.Is("motorRestarted", false),                        // NZ.7.7(e)(vii) "landing points will be lost"
                    Predicate.Is("airborneAtRoundEnd", false)),                   // NZ.7.7(e)(x), read per NZ.7.5(k) — see below
                   ScoreTerm.Lookup("landingDistance",                                 // NZ.7.7(e)(v)
                       // exact 0 = paper "beyond the tape" → zero landing points (physically impossible reading, reserved)
                       Rows.UpTo(0, 0)
                           .ThenUpTo(7, 50)
                           .ThenUpTo(15, 25)
                           .Rest(0))),
        ],
    };

    public static ClassDefinition Definition => new()
    {
        Name = "ALES Radian (2 m all-foam electric glider)",
        FaiDesignation = "",                                                   // a national class; no FAI designation
        Version = "NZMAA Section 5 Soaring, October 2024 Rev 3.0",
        // no finalRanking: one phase, so SinglePhase (NZ.7.7 has no fly-off)

        Parameters =
        [
            Params.Number("roundDuration", "s", boundAt: ParameterBindingPoint.BeforeFlying,
                label: "Round duration",
                description: "Duration of each round in seconds — CD decides on field size, weather etc.; e.g. 1 hour (NZ.7.7(e)(xi))."),
                                                                               // NZ.7.7(e)(xi) "decided by the CD taking into account the number
                                                                               //   of competitors, weather conditions etc. For example each
                                                                               //   round could be 1 hour"
        ],

        Reflight = new()
        {
            EntitledScores = ReflightSelection.NotPermitted,                    // NZ.7.7(e)(viii) "no re-flights are permitted"
            OthersScore = ReflightSelection.NotPermitted,                       // NZ.7.7(e)(viii)
            // no minNewGroup: NZ.7.7(e)(viii) permits no re-flight, so no new group is
            //   ever formed and the field is INAPPLICABLE, not unstated
        },

        // every consequence NZ.7.7 itself states is derived from something
        // measured, so the only penalty is the general one
        Penalties =
        [
            new() { InfractionType = "lostPart", Effects = [new(PenaltyEffect.ZeroFlight)] },   // NZ.3.7(a)(ii) a part lost in launch or flight annuls the flight
        ],

        // Competition-total floor: NZ rulebook silent — applied per owner decision
        //   2026-09-30 (universal corpus-wide application). The round-grain task
        //   datum (Joe Wurts local practice) is untouched — different datum,
        //   different grain.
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
                    MaxRounds = 3,                                              // NZ.7.7 "three 7 minutes flights over 3 rounds"
                },
                Validity = new() { MinRounds = 3 },                             // NZ.7.7
                // no drop: NZ.7.7(e)(ix) "each flight counts"
                // no tie-breaking: the NZ rules state none anywhere
                //   (docs/rules/nz/00-nz-general-rules.md:117), and Pete's
                //   2026-09-04 ruling fixes what that silence left open:
                //   ties are never broken — equal places ("1st equal") at
                //   every placing
                TieBreaks = [new EqualPlaces()],                               // Pete 2026-09-04: ties stand equal, every placing
                                                                               //   encoding: kanban/completed/tie-break-policy-in-class-definition.md
                Tasks = [TaskD],
            },
        ],
    };

    // ---- RULES QUERY, not a model gap --------------------------------------
    // NZ.7.7(e)(x) reads: "The model must be airborne at the end of the round the
    // flight time for the flight & landing to count." As written that requires a
    // model to be STILL FLYING for its landing to score, which cannot be meant.
    // The parallel Class N clause NZ.7.5(k) says the opposite and makes sense:
    // "if the model is still airborne at the end of the round the flight time
    // stops at that point as well as no landing points awarded."
    // This definition follows Class N. The reading should be confirmed with the
    // NZMAA before this class is used to score a contest, and per house-keeping
    // rule 1 the rule document itself is NOT to be edited to match.
    //
    // ---- unresolved --------------------------------------------------------
    // GROUP SCORING IS A CD CHOICE AND IS NOT WRITABLE. NZ.7.7 preamble: "A
    // Contest Director may decide to mass launch groups of pilots … The CD may use
    // group scoring in this instance but points will not be eligible for any
    // record claims or NDC." Whether the task normalises is therefore bound at
    // setup, and Normalisation is a value object, so no ParameterRef slot reaches
    // it (the same limit Rounding has). This definition writes the
    // individual form, which is the one that counts for NDC.
}
