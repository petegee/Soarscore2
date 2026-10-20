// NZ F5K (NZ Class Q) — RC Hand Launch Electric Glider, NDC format
// Rule refs: NZMAA Flying Rules, Section 5: Soaring, October 2024 Rev 3.0 —
//            NZ.7.8 (Class Q, hand-launch electric), varied by NZ.7.8(mm)
//            (the NDC frame). Rev 3.0 renumbered the March 2024 3.16.x
//            paragraphs into 7.8's lettered items; the stale "3.16.37.c"
//            cross-reference inside NZ.7.8(mm)(ii) is left as written.
//
// NZ.7.8(mm) is the National Decentralised Contest frame over Class Q: 4 rounds
// (a); Tasks A, B, C and E only, scored as "the sum of the rounds RAW Scores
// only. Do NOT Normalize scores" (c); timing to 1/10th of a second (d). The
// same pipeline split as SeedNzMNdc: a different scoring frame over the same
// rulebook class, hence its own CompetitionClass.
//
// NZ Class Q is a NEW ZEALAND class, NOT FAI F5K — nothing in NZ.7.8 nominates
// the FAI F5 rulebook (contrast SeedNzF3kNdc, whose class IS FAI F3K via S5
// §3.8.1, so the FAI F3K numbers carry there). The FAI F5K numbers therefore do
// NOT carry, and the genuine NZ variations are visible in the encoding:
//   - the NLH is a rule constant, 60 m with a 7 s maximum motor run
//     (NZ.7.8(hh)(ii)), not the FAI parameterised 60/70 m choice (5.5.10.3);
//   - landing validity is the Launch and Landing Area (NZ.7.8(l)(iii)/(iv)): there
//     is no 75 m rule in Class Q and no pilot-area −10 tier;
//   - overflying the landing window ZEROES the flight (NZ.7.8(z)(ii)) where FAI
//     F5K deducts 100 (5.5.10.12 a), and 7.8(z)(i) states NO deduction for
//     flying over the maximum time or past the end of the working time;
//   - the launch adjustment is in SECONDS per metre added to the raw score
//     (NZ.7.8(hh)), not FAI F5K's points relative to a parameter.
//
// Task E's rule text carries two defects, flagged where they bite and not
// editorialised further: clause .n is internally inconsistent (a stated 9:50
// against its own parenthetical's 9:55 arithmetic), and the worked example's
// sum line (95 + 187 + 195 = 487) contradicts its own subtotals
// (95 + 197 + 205 = 497).

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedF5kNdc
{
    // ---- metricSet nzF5kFlight ---------------------------------------------

    // flightTime and launchAltitude are the demanded observations — flightTime
    // per NZ.7.8(mm)(iv), launchAltitude per NZ.7.8(hh)(iii) ("recorded and captured
    // in the AMRT", feeding the NZ.7.8(hh)(v)–(vii) adjustment every task scores) —
    // no assumption on either; a flight without them is a genuine await. The
    // four flags are the rulebook's recorded EXCEPTIONS, so absence resolves to
    // compliance.
    private static ImmutableArray<MetricDefinition> FlightMetrics =>
    [
        // NZ.7.8(mm)(iv) "Timing to be to 1/10th of a second" — 0.1 s precision.
        // The ROUNDING MODE is unstated (F12 residual); Truncate follows the
        // FAI 5.5.10.6 f culture and the SeedNzF3kNdc precedent ("59.99 seconds
        // is recorded at 59.9 seconds").
        Metric.Number("flightTime", "s", RoundingMode.Truncate, 0.1m),              // NZ.7.8(mm)(iv)
        Metric.Number("launchAltitude", "m", RoundingMode.Truncate, 1),             // NZ.7.8(hh)(iii): recorded in the AMRT, measured during the
                                                                                //   10 s after motor stop; whole metres (the worked table)
        Metric.Flag("landedInLandingArea", whenNotRecorded: true),                  // NZ.7.8(l)(iii)/(iv)/(v) — landing outside the Launch and Landing
                                                                                //   Area ⇒ the flight zero is what is recorded; absence ⇒ inside
        Metric.Flag("overflewLandingWindow", whenNotRecorded: false),               // NZ.7.8(z)(ii) — landing after the 15 s window ⇒ the flight
                                                                                //   zero is what is recorded; absence ⇒ within it
        Metric.Flag("launchedInWindow", whenNotRecorded: true),                     // NZ.7.8(w)(iv) — the before-working-time launch zero is what is
                                                                                //   recorded; absence ⇒ in window. For the self-paced Task A;
                                                                                //   the 3 s mass-launch window for B/C/E — one flag, per-task
                                                                                //   citations on the tasks
        Metric.Flag("touchedBeforeStop", whenNotRecorded: false),                   // NZ.7.8(l)(ii) — the touch (flight continues until grounded and
                                                                                //   stopped, then zero) is what is recorded; absence ⇒ no touch
    ];

    // The flight-validity conjunction shared by all four tasks. NZ.7.8(z)(ii)
    // ZEROES what FAI F5K deducts 100 for (5.5.10.12 a) — a genuine NZ
    // variation, so there is no OverflyDeduction term anywhere in this class.
    // Likewise no pilot-area deduction: landing outside the Launch and Landing
    // Area is a flight zero via landedInLandingArea (NZ.7.8(l)(iv)), and the
    // FAI −10 tier does not carry.
    private static AllOf FlightValidWhen =>
        Predicate.All(
            Predicate.Is("landedInLandingArea", true),                                 // NZ.7.8(l)(iii)/(iv)
            Predicate.Is("overflewLandingWindow", false),                              // NZ.7.8(z)(ii)
            Predicate.Is("launchedInWindow", true),                                    // NZ.7.8(w)(iv) (Task A); 3 s mass-launch window (B/C/E)
            Predicate.Is("touchedBeforeStop", false));                                 // NZ.7.8(l)(ii)

    // ---- the NZ launch adjustment (NZ.7.8(hh)(v)–(vii)) -------------------------
    // One PiecewiseTerm, declared once and reused by all four tasks (notation
    // §7.1): every task scores the same altitude adjustment, only the GUARD
    // varies (Task E wraps it in the target-achieved condition). Written out in
    // each task it would be four hand-maintained copies of one table — the
    // F22/F24 failure shape.
    //
    // The origin is the NLH, fixed at 60 m with a 7 s maximum motor run
    // (NZ.7.8(hh)(ii)) — a rule constant, not a parameter. e: no penalty while
    // the zoom after motor stop is within 2 m of the NLH; f: 1 s per metre for
    // 2-6 m above, 2 s per metre beyond 6 m; g: 1 s per metre for 2-6 m below,
    // 2 s per metre beyond 6 m below. Rates are SECONDS per metre —
    // NZ.7.8(hh)'s examples express the adjustment in seconds, added to the
    // flight-time points.
    //
    // SIGN CONVENTION. FlightInterpreter.EvaluatePiecewise integrates each
    // band's rate over the walk from the origin to metric − origin as a SIGNED
    // integral: the direction of travel (the sign of metric − origin) flips the
    // sign of the accumulated rate × width. A BONUS below the origin therefore
    // carries a NEGATIVE rate — the backwards walk flips it to points — and a
    // penalty above the origin a negative one too, so every non-zero rate in
    // this table is negative and only its position relative to the origin says
    // bonus or penalty. Same convention as FAI F5K's Below(0, −0.5) (5.5.10.4);
    // see kanban/completed/signed-width-piecewise-integration.md (the engine
    // fix that made both encodings agree).
    //
    // Bands (rate, s/m): (−∞, −6] −2, [−6, −2] −1, [−2, +2] 0, [+2, +6] −1,
    // [+6, ∞) −2. Verification against NZ.7.8(hh)'s own examples (adjusted =
    // altitude − 60; below-origin rows accumulate |rate| × metres and the walk
    // direction flips their sign — above-origin rows keep the negative sign):
    //   41 → −19: 13×2 + 4×1 = +30        50 → −10: 4×2 + 4×1   = +12
    //   51 →  −9:  3×2 + 4×1 = +10        52 →  −8: 2×2 + 4×1   = +8
    //   53 →  −7:  1×2 + 4×1 = +6         54 →  −6: 0×2 + 4×1   = +4
    //   55 →  −5:  3×1       = +3         56 →  −4: 2×1         = +2
    //   57 →  −3:  1×1       = +1         58 →  −2: width 0     = 0
    //   59 →  −1:  zero band  = 0         61 →  +1: zero band   = 0
    //   62 →  +2:  zero band  = 0         63 →  +3: 1×(−1)      = −1
    //   64 →  +4:  2×(−1)    = −2         65 →  +5: 3×(−1)      = −3
    //   66 →  +6:  4×(−1)    = −4         67 →  +7: 4×(−1)+1×(−2) = −6
    //   68 →  +8:  −4 + 2×(−2) = −8       69 →  +9: −4 + 3×(−2) = −10
    //   70 → +10:  −4 + 4×(−2) = −12
    private static PiecewiseTerm LaunchAdjustment =>                       // NZ.7.8(hh)(v)–(vii)
        ScoreTerm.Piecewise("launchAltitude",
            Bands.Below(-6, -2).UpTo(-2, -1).UpTo(2, 0).UpTo(6, -1).Rest(-2),
            60);                                                           // NLH fixed 60 — NZ.7.8(hh)(ii)

    // ---- Task A, the task the other three derive from ----------------------
    // Four targets in any order; every flight counts whether or not its target
    // is reached, so the target is a clamp, not a Poker condition.

    private static TaskDefinition TaskA => new()
    {
        Code = "A",
        Name = "1, 2, 3, 4 minute flights in any order",                       // NZ.7.8(ll)(i)
        Metrics = FlightMetrics,
        Flights = new BestNFlights
        {
            Count = 4,
            // Load-bearing (F16): the assigned target clamps the raw flight
            // time ("Time flown will be entered into the scoring, with a
            // maximum of the target time per flight", NZ.7.8(ll)(i)), so a
            // flight's score is a function of its rank and ranking the
            // candidates by score is circular — rank by the raw metric. Same
            // reasoning as SeedNzF3kNdc's TaskH. The targets fly in any order
            // and a pilot need not achieve the current target before the next
            // flight (NZ.7.8(ll)(i)).
            RankByMetric = "flightTime",
            Targets = TargetAssignment.AnyOrder,
            TargetValues = [60, 120, 180, 240],                                // NZ.7.8(ll)(i)
        },
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 600,                                                 // NZ.7.8(ll)(i): four launches max within a 10 min window
            PreparationTime = 180,                                             // NZ.7.8(aa)(i) "at least 3 minutes" — the stated floor
            MaxLaunches = 4,                                                   // NZ.7.8(ll)(i)
        },
        Group = new() { MinPerGroup = NumberOrParam.Param("minPerGroup") },    // NZ.7.8(y) states no group minimum (F12); governs the
                                                                               //   draw only — its normalisation sentence is superseded
                                                                               //   by NZ.7.8(mm)(iii)'s raw-sum total
                                                                               // NO normalise (F25): NZ.7.8(mm)(iii) "the sum of the rounds RAW Scores
                                                                               //   only. Do NOT Normalize scores" — there is no normalisation scale
                                                                               //   anywhere in this class.
        RawScore = new(RoundingMode.Truncate, 0.1m),                           // F12 residual: raw-score rounding unstated; 0.1 s per NZ.7.8(mm)(iv)
        FlightValidWhen = FlightValidWhen,                                     // NZ.7.8(l)(ii)/(iv); 7.8(z)(ii); 7.8(w)(iv)

        // NZ.7.8(c)(iv): "If the total of all points is negative, the score is
        //   zero (0)". Stated inside (c)'s per-launch breakdown but floored at
        //   the TASK-ROUND grain — (c)'s trailing sentence ("The score is the
        //   accumulation of the flight times, adjusted for penalties and
        //   bonuses for launch altitude and any other penalties") reads the
        //   accumulated score, FAI F5K 5.5.10.15 floors the raw task result
        //   (Σ over launches), and tasks A/C's multi-launch sums are where the
        //   grains would differ. Owner decision 2026-09-27,
        //   kanban/completed/minimum-score-floor.md WI-3.
        FloorAtZero = true,

        Score =
        [
            // 1 pt/s. NZ.7.8(ll)(i) "Maximum total flight time used for
            // scoring: 9.45 min" — read as m.ss, 9 min 45 s = 585 s, the m.ss
            // reading parallel to FAI 5.5.10.2's "9.59 min" -> 599 in SeedF5K.
            // Independently confirmed: 600 s of targets less the three 5 s
            // turnarounds (NZ.7.8(ll)(i): minimum 5 s between landing and start)
            // = 585. Flag: a-vi's notation is ambiguous exactly where FAI's
            // is; here the arithmetic corroborates the m.ss reading.
            ScoreTerm.Rate("flightTime", 1, cap: 585, capScope: CapScope.PerTask),     // NZ.7.8(ll)(i)

            LaunchAdjustment,                                                  // NZ.7.8(hh)(v)–(vii)
        ],
    };

    // ---- B -----------------------------------------------------------------
    // Only the last flight counts, so the start penalty must be read off that
    // flight's own sequence number. B restates `score`, which replaces A's
    // block entirely (A's PerTask cap does not reach B); everything B does not
    // restate — Metrics, Group, RawScore, FlightValidWhen, no normalise —
    // comes from A through the `with`.

    private static TaskDefinition TaskB => TaskA with
    {
        Code = "B",
        Name = "Last flight",                                                  // NZ.7.8(ll)(ii)
        Flights = new LastFlight(),                                            // NZ.7.8(ll)(ii): the last flight counts; max flight 5 min
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 420,                                                 // NZ.7.8(ll)(ii): three launches max within a 7 min window
            PreparationTime = 180,                                             // NZ.7.8(aa)(i) — the stated floor
            MaxLaunches = 3,                                                   // NZ.7.8(ll)(ii)
        },
        Score =
        [
            ScoreTerm.Rate("flightTime", 1, cap: 300),                                 // NZ.7.8(ll)(ii): max flight 5 minutes

            // NZ.7.8(ll)(ii): start penalties CUMULATIVE at the last flight's
            // own start number — 1st 0, 2nd −10, 3rd −20 (the worked example
            // shows flight 2 → −10, flight 3 → −20). B selects only the last
            // flight, so the rows are the cumulative cost at that flight's
            // sequence number. Character-identical to Task E's rows and
            // deliberately not one shared list — see the note there.
            ScoreTerm.Lookup(Intrinsic.FlightSequence,                                 // intrinsic ref (F6)
                Rows.UpTo(1, 0).ThenUpTo(2, -10).Rest(-20)),                       // NZ.7.8(ll)(ii)

            LaunchAdjustment,                                                  // NZ.7.8(hh)(v)–(vii)
        ],
    };

    // ---- C -----------------------------------------------------------------

    private static TaskDefinition TaskC => TaskA with
    {
        Code = "C",
        Name = "All up, Last down, 4 minutes maximum (3x)",                    // NZ.7.8(ll)(iii)
        Flights = new AllFlights(),                                            // NZ.7.8(ll)(iii): 3 flights total, all count
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            // NZ.7.8(ll)(iii) "No working time is necessary" — the mass-launch
            // signal structure replaces it. 258 s is 4:18, the per-attempt
            // signal window of NZ.7.8(z)(iii) (3 s launch window + 240 s flight
            // + 15 s landing window), the F13 per-launch reading — compare
            // SeedF5K TaskC's 241.
            WorkingTime = 258,
            PreparationTime = 180,                                             // NZ.7.8(aa)(i) — the stated floor
            MaxLaunches = 3,                                                   // NZ.7.8(ll)(iii): 3 flights
        },
        Score =
        [
            // Max measured flight time 240 s; the time stops at landing or at
            // the 4-minute acoustic signal (NZ.7.8(ll)(iii)).
            ScoreTerm.Rate("flightTime", 1, cap: 240),                                 // NZ.7.8(ll)(iii)

            LaunchAdjustment,                                                  // NZ.7.8(hh)(v)–(vii)
        ],
    };

    // ---- E -----------------------------------------------------------------
    // Poker. Unlike FAI 5.5.10.2 E, NZ.7.8(ll)(v) states no 30-second inner rule
    // and nothing about unachieved flights carrying the height penalty, so the
    // target-achieved guard encodes .m exactly as written — no FAI-style
    // inner bonus-only conditional. NZ.7.8(ll)(v) puts the start penalty on
    // EVERY launch, so the selection stays `all` (an unachieved flight scores
    // no flight points and no height adjustment, but still carries its start
    // penalty).

    private static TaskDefinition TaskE => TaskA with
    {
        Code = "E",
        Name = "Poker",                                                        // NZ.7.8(ll)(v)
        Metrics = [.. FlightMetrics,
                   Metric.Number("targetTime", "s", RoundingMode.Truncate, 0.1m,
                       declaredBeforeLaunch: true)],                                       // NZ.7.8(ll)(v): the target is announced before each launch
        Flights = new AllFlights(),                                            // NZ.7.8(ll)(v): max 3 flights to achieve up to three targets
        Timing = new()
        {
            Kind = WorkingTimeKind.Fixed,
            WorkingTime = 600,                                                 // NZ.7.8(ll)(v): working time 10 minutes
            PreparationTime = 180,                                             // NZ.7.8(aa)(i) — the stated floor
            MaxLaunches = 3,                                                   // NZ.7.8(ll)(v)
        },
        Score =
        [
            // NZ.7.8(ll)(v): if the flight reaches/exceeds the target, the
            // target time is credited. Cap 599 from NZ.7.8(ll)(v)'s "all in"
            // call — "target and maximum result is 9.59 minute" (9:59 = 599 s),
            // the one clean stated maximum. DEFECTS FLAGGED, not resolved:
            // clause .n states "The maximum flight time is 9.50 minutes" while
            // its own parenthetical computes 9:55 for two nominations (10 min
            // less 5 s per additional nomination) — internally inconsistent;
            // and the worked example's sum line (95 + 187 + 195 = 487)
            // contradicts its own subtotals (95 + 197 + 205 = 497). Neither
            // 9:50 nor 9:55 is encoded: l's 9:59 is the only self-consistent
            // number in the clause.
            ScoreTerm.When(Predicate.GreaterThanOrEqual("flightTime", "targetTime"),
                   ScoreTerm.Rate("targetTime", 1, cap: 599)),                         // NZ.7.8(ll)(v)

            // NZ.7.8(ll)(v): the launch adjustment attaches to ACHIEVED targets
            // only — the same guard wraps the whole shared PiecewiseTerm.
            // Nested rather than conjoined with the term above: both clauses
            // share one condition, and the guard's meaning is "the adjustment
            // exists only on a target-achieved flight".
            ScoreTerm.When(Predicate.GreaterThanOrEqual("flightTime", "targetTime"), LaunchAdjustment),        // NZ.7.8(ll)(v)

            // NZ.7.8(ll)(v): start penalties on EVERY launch — 1st 0, 2nd −10,
            // 3rd −20 as per-flight increments (the worked example shows them
            // on each flight), unconditional on target achievement. These rows
            // are character-identical to Task B's and are deliberately NOT one
            // shared list: they are two different statements that happen to
            // agree. B selects only the last flight, so its rows are the
            // CUMULATIVE cost at that flight's sequence number (−20 total over
            // three launches); E selects every flight, so its rows are the
            // per-launch INCREMENT (−30 total). Same pattern as SeedF5K
            // Tasks B/E.
            ScoreTerm.Lookup(Intrinsic.FlightSequence,                                 // intrinsic ref (F6)
                Rows.UpTo(1, 0).ThenUpTo(2, -10).Rest(-20)),                       // NZ.7.8(ll)(v)
        ],
    };

    private static ImmutableArray<TaskDefinition> Catalogue => [TaskA, TaskB, TaskC, TaskE];

    // ---- the definition ----------------------------------------------------

    public static ClassDefinition Definition => new()
    {
        Name = "NZ F5K Hand Launch Electric Glider (NDC format)",
        // Blank: NZ Class Q (NZ.7.8) is a NZ-defined class, NOT FAI F5K —
        // nothing in NZ.7.8 nominates the FAI F5 rulebook. Contrast
        // SeedNzF3kNdc, whose class IS FAI F3K and whose FaiDesignation is set.
        FaiDesignation = "",
        Version = "NZMAA Section 5 Soaring, October 2024 Rev 3.0",
        // no finalRanking: NZ.7.8(mm)(i)+c fix the contest at 4 rounds scored as
        //   their raw sum; a fly-off (NZ.7.8(ff), carried by 7.8(mm)(ii)) would
        //   nullify that total and is varied away. One phase, so SinglePhase.

        Parameters =
        [
            Params.Number("minPerGroup",
                label: "Minimum per group",
                description: "Minimum pilots per group (NZ.7.8(y) states no minimum; CD decides)."),                                      // NZ.7.8(y) states no group minimum (F12)
        ],

        Reflight = new()
        {
            EntitledScores = ReflightSelection.Replacement,                    // NZ.7.8(bb)
            OthersScore = ReflightSelection.BetterOf,                          // NZ.7.8(bb)
            MinNewGroupSize = 4,                                               // NZ.7.8(bb)
        },

        Penalties =
        [
            // NZ.7.8(k)(ix): motor restart after the initial climb -> "zero score
            // for the TASK". NZ says task — one task per round — so FAI F5K's
            // flight-level zero does not carry.
            ZeroRound("motorRestartInFlight"),                                 // NZ.7.8(k)(ix)
            ZeroRound("hitPersonOtherThanTimer"),                              // NZ.7.8(k)(ii) "zero for the task"
            ZeroFlight("nlhSettingDeviation"),                                 // NZ.7.8(k)(viii): NLH/motor-time setting deviation ->
                                                                               //   "zero score for the flight"
            ZeroRound("launchAfterMaxFlights"),                               // NZ.7.8(k)(x) "zero score for the task"

            // NZ.7.8(g)(i). The mid-air and first-ground-contact exceptions are
            // field rulings, not encodable predicates.
            ZeroFlight("lostPart"),                                            // NZ.7.8(g)(i)

            // NZ.7.8(t)(i): zero flight if told to leave the forbidden airspace
            // and not complying immediately — CD adjudication, encoded as a
            // zero-flight penalty definition.
            ZeroFlight("forbiddenAirspace"),                                   // NZ.7.8(t)(i)

            // NZ.7.8(p)(i)–(iii), the deduction "from the competitor's final
            // score"; 7.8(q): only the highest single penalty per attempt —
            // one exclusion group, largest wins (F20). All three effects are
            // deductions, which is what the group requires (check 16). The
            // mid-air exception (7.8(o)(i)/(r): no re-flights and no penalties)
            // is a field ruling, not an encodable predicate.
            Excluded("safetyAreaObjectContact", 100),                          // NZ.7.8(p)(i)
            Excluded("safetyAreaPersonContact", 300),                          // NZ.7.8(p)(i)i
            Excluded("personContactOutsideSafetyArea", 100),                   // NZ.7.8(p)(i)ii
        ],

        // Competition-total floor: NZ rulebook silent — applied per owner decision
        //   2026-09-30 (universal corpus-wide application). The round-grain task
        //   datum (NZ.7.8(c)(iv)) is untouched — different datum, different grain.
        FloorTotalAtZero = true,

        Phases =
        [
            new()
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                Rounds = new()
                {
                    Kind = CompositionKind.ChooseFromCatalogue,
                    TasksPerRound = 1,
                    RequireDistinctTaskPerRound = true,                        // NZ.7.8(mm)(i): 4 rounds and the catalogue has exactly
                                                                               //   4 tasks (A, B, C, E) — one each, by arithmetic
                    MaxRounds = 4,                                             // NZ.7.8(mm)(i) "will comprise 4 rounds"
                },
                Validity = new() { MinRounds = 4 },                            // NZ.7.8(mm)(i)
                // no drop: NZ.7.8(mm)(iii) "the sum of the rounds RAW Scores only"
                //   — and 7.8(dd)(ii)'s discard (6+ rounds) can never fire at a
                //   fixed four
                // NZ.7.8(ee)(i) ("the best dropped score defines the ranking. If
                //   the tie still exists, a separate fly-off ...") — BOTH halves
                //   are varied away in the NDC frame. Pete's 2026-09-04 ruling:
                //   there are never any fly-offs in NZ NDC. The scoring fly-off
                //   is textually impossible (NZ.7.8(ff)(ii) discards prior rounds
                //   from the final score; 2.4(d) / 7.8(mm)(iii) fix the score at the
                //   raw sum of four), and the tie-break fly-off half does not
                //   carry either — superseding the story's Interpretation 2.
                //   The best-dropped-score half is vacuous besides — a fixed
                //   four rounds and no discard (7.8(mm)(iii); 7.8(dd)(ii)'s 6+
                //   discard can never fire) — and adoption check 19 refuses
                //   BestDroppedScore without a drop policy regardless. The
                //   ladder is the STATED SETTLEMENT: Pete ruled the same day
                //   that NZ has NO tie-breaking at all — a tie is never
                //   broken, the competitors share the place ("1st equal") at
                //   EVERY placing — EqualPlaces, across all eight NZ classes.
                //   encoding: kanban/completed/tie-break-policy-in-class-definition.md
                TieBreaks = [new EqualPlaces()],                               // Pete 2026-09-04: no fly-offs, no tie-breaking — equal places
                Tasks = Catalogue,                                             // NZ.7.8(mm)(iii): tasks A, B, C & E only
            },
        ],
    };

    private static PenaltyDefinition ZeroRound(string infraction) => new()
    {
        InfractionType = infraction,
        Effects = [new(PenaltyEffect.ZeroRound)],
    };

    private static PenaltyDefinition ZeroFlight(string infraction) => new()
    {
        InfractionType = infraction,
        Effects = [new(PenaltyEffect.ZeroFlight)],
    };

    private static PenaltyDefinition Excluded(string infraction, decimal points) => new()
    {
        InfractionType = infraction,
        ExclusionGroups = ["safetyInfraction"],
        Effects = [new(PenaltyEffect.DeductPoints, points)],
    };

    // ---- arithmetic check --------------------------------------------------
    // NZ.7.8(mm)(iii) fixes the identity: the contest total is exactly the sum of
    // the four rounds' RAW scores — no normalisation rescale (7.8(mm)(iii) "Do NOT
    // Normalize scores") and no discard. Per-task flight-time maxima, before
    // the NZ.7.8(hh) launch adjustment (seconds per metre, adding on top of
    // every flight):
    //   A: cap 585                          NZ.7.8(ll)(i) "9.45 min" = 9:45
    //                                       (600 s of targets − 3 × 5 s turnarounds)
    //   B: cap 300                          NZ.7.8(ll)(ii), 5 minutes
    //   C: 3 × 240                  = 720   NZ.7.8(ll)(iii), 4 min × 3 attempts
    //   E: credited targets, ≤ 599 each     NZ.7.8(ll)(v) — .n's own task total
    //                                       is internally inconsistent (see
    //                                       Task E), so no clean task maximum
    //                                       is asserted from it
    // A's cap is a PerTask cap (F4a), applied by FlightSelector.ApplyPerTaskCaps
    // across the four selected flights.
    // Timing to 0.1 s throughout (NZ.7.8(mm)(iv)).
    //
    // NZ.7.8(hh)'s own worked table (NLH 60; adjusted = altitude − 60), which
    // the LaunchAdjustment bands must reproduce:
    //   41 → +30   50 → +12   51 → +10   52 → +8    53 → +6    54 → +4
    //   55 → +3    56 → +2    57 → +1    58 → 0    59 → 0     61 → 0
    //   62 → 0     63 → −1    64 → −2    65 → −3   66 → −4    67 → −6
    //   68 → −8    69 → −10   70 → −12
}
