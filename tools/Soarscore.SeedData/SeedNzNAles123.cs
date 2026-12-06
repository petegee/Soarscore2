// NZ Class N — ALES 123 Open (Altitude Limited Electric Soaring)
// Rule refs: NZMAA Flying Rules, Section 5: Soaring, October 2024 Rev 3.0
//            (NZ.7.5, plus NZ.4.17, NZ.3.6)
//
// It does not normalise. NZ.7.5(j) — "each flight counts. The final
// score is the total of all points over three flights" — is raw points summed
// across rounds, and there is no normalisation that leaves scores unchanged, so
// `normalise` had to become optional rather than be satisfied with an invented
// `winner 1000`.
//
// NZ.7.5(i): "no re-flights are permitted" is a definite
// rule, not a rulebook silence.
//
// The 75 m flight cancellation (NZ.4.13(c)) does NOT reach this class: it is
// scoped to the classes that adopt the electric precision-landing table
// (NZ.4.13) and this class uses its own three-step bonus (NZ.7.5(f)) without
// referencing that table. (The superseded March 2024 edition carried the rule
// as a general clause and was read as reaching here — see
// kanban/deferred-decisions.md.) A landing outside 15 m forfeits the bonus
// only; the flight stands.

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedNzNAles123
{
    private static TaskDefinition TaskD => new()
    {
        Code = "D",
        Name = "Duration",
        Metrics =
        [
            Metric.Number("flightTime", "s", RoundingMode.Truncate, 1, duration: true),             // NZ.7.5(g); no precision stated (chosen, not cited)
            Metric.Number("landingDistance", "m", RoundingMode.Truncate, 0.1m),     // NZ.7.5(f); no capture precision stated
            // The two flags are the NZMAA observation protocol's recorded
            // EXCEPTIONS; absence resolves to compliance.
            Metric.Flag("motorRestarted", whenNotRecorded: false),                  // NZ.7.5(h) — the restart (watch stops, landing points lost) is
                                                                                //   what is recorded; absence ⇒ no restart
            Metric.Flag("airborneAtRoundEnd", whenNotRecorded: false),              // NZ.7.5(k) — the still-airborne-at-round-end ruling is what is
                                                                                //   recorded; absence ⇒ landed within the round
        ],
        Flights = new SingleFlight(),                                           // NZ.3.6(a) one official flight per round
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = NumberOrParam.Param("roundDuration"),                // NZ.7.5(l)
            MaxLaunches = 1,
        },

        // no group: NZ.7.5 never mentions groups and the class is scored
        //   individually — there is no scoring group, rather than a group of one.
        // NO normalise: the raw score below IS the task result, and rounds
        //   aggregate raw points.
        // No flightValidWhen gate: the 75 m cancellation does not reach this
        //   class (see the header).

        // Local practice (Joe Wurts, senior MFNZ Soaring SIG member, verbal
        //   2026-09-30: "I would go with the assumption of no negative scores",
        //   in reply to max(0, raw) per round for M+NDC/N/P where NZ.7.5
        //   states no floor): floor the task-round score at zero.
        //   docs/rules/nz/ untouched (house-keeping rule 1).
        FloorAtZero = true,

        Score =
        [
            // Cumulative bands: 400 s scores 360x1 + 40x(−1) = 320.
            ScoreTerm.Piecewise("flightTime",                                          // NZ.7.5(d)
                Bands.From(0)
                     .UpTo(360, 1)                                             // NZ.7.5(d) "one point for each second flown up to 6 minutes
                                                                               //   (i.e. 360 points)"
                     .Rest(-1)),                                               // NZ.7.5(d) "then one point lost for each second flown over
                                                                               //   this time"

            // Two ways to lose the landing bonus. NZ.7.5(h) also stops the watch
            // at the restart, which is a measurement rule the timekeeper applies —
            // only the bonus forfeit is scoring data.
            ScoreTerm.When(Predicate.All(Predicate.Is("motorRestarted", false),                        // NZ.7.5(h) "landing points will be lost"
                         Predicate.Is("airborneAtRoundEnd", false)),                   // NZ.7.5(k) "as well as no landing points awarded"
                   ScoreTerm.Lookup("landingDistance",                                 // NZ.7.5(f)
                       // exact 0 = paper "beyond the tape" → zero landing points (physically impossible reading, reserved)
                       Rows.UpTo(0, 0)
                           .ThenUpTo(7, 50)
                           .ThenUpTo(15, 25)
                           .Rest(0))),
        ],
    };

    public static ClassDefinition Definition => new()
    {
        Name = "ALES 123 Open (Altitude Limited Electric Soaring)",
        FaiDesignation = "",                                                   // a national class; no FAI designation
        Version = "NZMAA Section 5 Soaring, October 2024 Rev 3.0",
        // no finalRanking: one phase, so SinglePhase (NZ.7.5 has no fly-off)

        Parameters =
        [
            Params.Number("roundDuration", "s", boundAt: ParameterBindingPoint.BeforeFlying,
                label: "Round duration",
                description: "Duration of each round in seconds — CD decides on field size, weather and other factors (NZ.7.5(l))."),
                                                                               // NZ.7.5(l) "the duration of each round will be decided by the
                                                                               //   CD taking into account the number of competitors, weather
                                                                               //   conditions and any other pertinent factors" — entirely open
        ],

        Reflight = new()
        {
            EntitledScores = ReflightSelection.NotPermitted,                    // NZ.7.5(i) "no re-flights are permitted"
            OthersScore = ReflightSelection.NotPermitted,                       // NZ.7.5(i)
            // no minNewGroup: NZ.7.5(i) permits no re-flight, so no new group is
            //   ever formed and the field is INAPPLICABLE, not unstated.
            //   Adoption rejects a populated minNewGroupSize here (check 13).
        },

        // every consequence NZ.7.5 itself states is derived from something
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
                    MaxRounds = 3,                                              // NZ.7.5 "three 6 minutes flights over 3 rounds"
                },
                Validity = new() { MinRounds = 3 },                             // NZ.7.5
                // no drop: NZ.7.5(j) "each flight counts"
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
}
