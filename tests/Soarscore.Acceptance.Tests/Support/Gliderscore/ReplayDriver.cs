// kanban/completed/gliderscore-replay-and-compare-harness.md WI-1 — the
// replay half of the steel thread. Drives one fixture through the PUBLIC
// command surface only (every write goes over AcceptanceFixture.Client via
// ApiClient, same JSON options as the Api): publish class definition, create
// competition, register pilots, prescribe the realised draw (D5), accept,
// open an Entry for every scores-raw slot (D4), capture decoded measurements,
// complete each task-round, finalise. The only non-HTTP scoring surface in
// the whole harness is Comparator's Q1 grain, not this file.
//
// Decisions implemented here, cited by their story numbers:
//   D4 — every scores-raw row gets an Entry, including all-zero placeholder
//        rows; a flight-less entry yields NoResult ⇒ cell 0, which is what puts
//        GS's placeholder zeros into the drop-candidate pool. Only non-zero
//        inputs are captured: packed-mmss times decoded Fix-style ("500.0" =
//        300 s, arithmetic story Handoff §3), Landing > 0 as landingDistance
//        metres. Laps is ignored for duration-family fixtures (trap 6).
//   D5 — draw derivation: drop re-flight rows, dedupe phantom repeats keeping
//        the highest oracle NormalisedScore per (pilot, original round), then
//        fail loudly on any partition violation. Rounds ascending RoundNo,
//        groups ascending GroupNo, members in SeqNo order (prescribe-story
//        decision 4 — list order IS the flying order).
//   Trap 5 — a fixture with two timekeepers is refused loudly rather than
//        mis-modelled as a single-timekeeper decode.
//
// WI-3 widens two places, both cited where they happen below:
//   - round-scoped parameter bindings (f3j-international's round-1 target time,
//     oracle-reconciled knowledge that competition.json does not carry);
//   - the duration-family capture map: the two columns f3j-international's
//     score terms read are captured for every FLOWN slot including zeros,
//     because a score term over an uncaptured metric throws — while placeholder
//     rows stay flight-less exactly as D4 requires.
//
// WI-4 widens three places for f3k-sample-comp, cited where they happen:
//   - per-round task prescription: F3KTaskByRound names a GS task per round, so
//     the phase is authored ChooseFromCatalogue and every prescribed round
//     carries its TaskRef;
//   - the F3K capture map, PER GS TASK CODE (trap 6): ScrArr(0..6) = Laps,
//     Time1Mins, Time1Secs, Time2Mins, Time2Secs, Landing,
//     FlightScoreDeduction — each non-zero packed-mmss slot becomes ONE flight
//     carrying flightTime; slot order is preserved because task D pairs
//     flights positionally with descending ladder targets (ExactlyNInOrder).
//     The map and the per-task arithmetic it feeds were PROVEN against
//     expected-scores.json before this harness trusted them (90/90 raw cells);
//   - Scores.Penalty rows each name their own task-round. A declared row replays
//     competition-scoped via /record-competition-penalty — post-sum per-pilot deductions (provenance),
//     which our pipeline applies after aggregation before ranking
//     (the aggregate penalty stage), the same placement as GS. A seed
//     class that does not declare the infraction takes each row through
//     /record-discretionary-penalty as a DeductPoints.
//
// reflight-aggregate-destination.md WI-4 widens three more places, cited
// where they happen below:
//   - destination-bearing make-up rows (OriginalRoundNo ≠ RoundNo): D5 step 1
//     still keeps them out of the DRAW derivation (the prescription half stays
//     deferred), but now COLLECTS them and opens each one's entry in a
//     per-round SECOND pass — role Entitled, countsForRoundOrdinal =
//     OriginalRoundNo, reason recorded — then flies + captures it exactly as
//     any row. The two-pass order is trap 2's: the handler's Original branch
//     refuses any open once a live entry exists, so every make-up must come
//     after its competitor's Original in the same task-round; pass 1 opens
//     every regular slot, pass 2 the make-ups in SeqNo order.
//   - SyntheticSlots splits per trap 3: the two make-up fixtures' slots become
//     DRAW-PRESCRIPTION-ONLY (prescribeDraw.competitorMissing stays satisfied,
//     but NO entry is opened — the destination cell fills the slot), while
//     f3k-southern-fling's retired-pilot slots stay flight-less entries.
//   - OracleNormalisedScore keys by RoundNo, per the fixture's keyFormat
//     {"TaskNo"}/{"RoundNo"}/{"GroupNo"}/{"ReFlightNo"}/{"PilotNo"} (trap 1:
//     the old OriginalRoundNo key was harmless while every row had
//     OriginalRoundNo == RoundNo and fatal once make-ups replay).
//
// Deliberately NOT widened here: /record-entry-penalty calls for deductions (the
// one exception is the F5J motor-restart infraction). The WI-3 brief
// expected Scores.FlightScoreDeduction to replay as an entry-scoped DeductPoints
// penalty definition, but GS subtracts FltPenalty INSIDE RawScore
// pre-normalisation, which the raw stage now reproduces faithfully —
// ApplyRawPenalties acts on every declared effect of an entry-scoped record
// (Zero* → NoResult, DeductPoints → subtract, Disqualify → flag), and
// aggregate-scoped Zero* records route into the same raw path
// (kanban/completed/aggregated-scoped-zero-effects-and-entry-scoped-disqualify-no-op.md,
// D-A1). The deduction stays part of the fixture's class definition (a −1 rate
// term over a captured deduction column) and reaches the engine through the
// ordinary score pipeline. See Comparator.cs grain-1 notes.
//
// teams-mvp.md WI-9 widens one place, cited where it happens below: the
// decision-8 team mapping — a GS comp's team fields (CompPilots.Team,
// OmitFromTeamScore; the triage block's UseTeams / UseTeamProtection /
// NbrForTeamScore) replay as scoring-team memberships, protection-group
// memberships and the classification configuration. The mapping is a
// COMPATIBILITY BOUNDARY ONLY (owner decision 8): GS's single team number is
// split into the two independent concepts Soarscore models, and whatever the
// MVP cannot represent is ledgered as a semantic divergence, never emulated
// (R1 discipline) — see MapGliderscoreTeamsAsync.
//
// f5k-fixture-from-server-db.md WI-3 widens four places for f5k-ni-round-2,
// cited where they happen below:
//   - the per-round task schedule: F5KTaskandRefHeightByRound names a GS task
//     AND that round's NLH per round, so TaskByRound resolves F5K rounds too
//     and guards every RefHeight against the definition's nlh default;
//   - the F5K capture map, PER GS TASK CODE (trap 6): the row's Flight1..4
//     structured strings decode — case-insensitively over the server's three
//     coexisting key layouts (UPPER FNO/FTM/…, lowercase fno/…, one legacy
//     FltNbr/FltTim/… row) — into multi-flight captures of flightTime (packed
//     mmss) + launchAltitude (peak metres) + three flags, the first Flag-kind
//     captures in the corpus; task B pads its known launch count (NOF) with
//     score-neutral zero flights so the counted LAST flight carries its true
//     flight.sequence for the task's launch-cost lookup;
//   - ScoresRow gains the Flight1..4 strings (FixtureModels.cs);
//   - pilot 88's R6–R10 slots are PRESCRIPTION-ONLY (see the table below) —
//     GS deleted his rows when he stopped entering, so his group is
//     unknowable; prescribing an unopened slot keeps the draw complete, the
//     oracle (which omits him from R6 on) honest, and the ledger empty.
//
// gs_01_f5k-snapshot-result-parity.md adds the SNAPSHOT WINDOW, cited where
// it happens below: when the fixture's expected-result.json declares a scored
// window, rounds outside it are prescribed (the draw stays complete, exactly
// as the archived stub rows describe it) but never entered, never
// flown/captured and never completed — prescribed-but-unentered slots are
// absent from the result, not scored as zeros (NFR-4; ScoreCompetition
// finding 5), so no phantom zero enters the drop pool and the drop lands on
// the worst real score exactly as GS's TaskLastRound-gated pool does. No
// completion is invented to satisfy the API: /finalise-competition gates on
// flown rounds >= minRounds, which the scored window satisfies on its own.
//
// seed-definition-parallel-run.md WI-1 adds the PARALLEL-RUN MODE, cited
// where it happens below: ReplayAsync(fixture, new ParallelRunMode(seed))
// publishes the SEED class from tools/Soarscore.SeedData/json
// (SeedDefinitionLoader) instead of the fixture's GS-mirrored definition,
// binds the seed's no-default parameters from the comp's actual config
// before /prescribe-draw (DeriveParallelRunBindings records each value's
// derivation), gates capture on the PUBLISHED definition's metrics, and
// refuses a GS penalty row under an unauthored seed infraction mapping
// loudly. Entries, realised draw and flights are unchanged — the parity
// path (no ParallelRunMode) behaves exactly as before.

using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Json;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

/// <summary>
/// One replayed group, addressed by the oracle's own key coordinates: GliderScore
/// TaskNo, RoundNo, GroupNo and ReFlightNo (a same-round re-flight group is the
/// original group's coordinates with ReFlightNo above 0).
/// </summary>
public readonly record struct ReplayGroupKey(int TaskNo, int RoundNo, int GroupNo, int ReFlightNo);

/// <summary>
/// One replayed slot: a <see cref="ReplayGroupKey"/> plus the pilot — exactly
/// the oracle's "{TaskNo}/{RoundNo}/{GroupNo}/{ReFlightNo}/{PilotNo}" key.
/// </summary>
public readonly record struct ReplaySlotKey(int TaskNo, int RoundNo, int GroupNo, int ReFlightNo, long PilotNo);

/// <summary>
/// One replayed task-round: where the engine holds the (GliderScore task, round)
/// pair, and the task code the engine drew for it.
/// </summary>
public sealed record ReplayTaskRound(int TaskNo, int RoundNo, string TaskCode, int RoundOrdinal, int TaskRoundOrdinal);

/// <summary>
/// Everything the comparator needs to find its way around the replay.
/// </summary>
/// <param name="TaskRounds">Every replayed task-round, ascending by round then
/// task.</param>
/// <param name="CommandsIssued">WI-5 self-check: how many command POSTs this
/// replay made — a pure function of the fixture data, so two replays of one
/// fixture in one run must agree exactly (a difference means state bled across
/// replays through the shared store).</param>
public sealed record ReplayOutcome(
    CompetitionId CompetitionId,
    int PhaseOrdinal,
    IReadOnlyList<ReplayTaskRound> TaskRounds,
    IReadOnlyDictionary<ReplayGroupKey, GroupId> GroupIdByGroup,
    IReadOnlyDictionary<ReplaySlotKey, EntryId> EntryIdBySlot,
    IReadOnlyDictionary<long, CompetitorId> CompetitorByPilotNo,
    int CommandsIssued,
    // seed-definition-parallel-run.md WI-1 — what /publish-class-definition
    // returned (adoption's content hash: the proof the published definition
    // was accepted). Set in BOTH modes; parity behaviour is untouched.
    string? DefinitionContentHash = null,
    // The seed class's parameters bound from the comp's actual config in
    // parallel-run mode (name → value), in bind order. Null in parity mode.
    // Recorded on the outcome so the WI-2 ledger's provenance block can name
    // exactly what was bound and why — the provenance the parallel-run claim
    // is stated *given*.
    IReadOnlyDictionary<string, decimal>? ParallelRunBindings = null)
{
    /// <summary>Round ordinal by fixture RoundNo (a round holds one ordinal whatever its tasks).</summary>
    public IReadOnlyDictionary<int, int> RoundOrdinalByRoundNo =>
        TaskRounds.GroupBy(t => t.RoundNo).ToDictionary(g => g.Key, g => g.First().RoundOrdinal);
}

/// <summary>
/// seed-definition-parallel-run.md WI-1 item 2 — the parallel-run mode switch:
/// pass the seed class the fixture must run under and ReplayAsync publishes it
/// instead of the fixture's GS-mirrored definition, binds the seed's
/// parameters from the comp's actual config before the draw, and gates
/// capture on the published definition's metrics. Omit it and the replay is
/// the parity path, byte-identical in behaviour.
/// </summary>
/// <param name="SeedDefinition">The seed class, loaded from
/// tools/Soarscore.SeedData/json by SeedDefinitionLoader — the single source
/// of truth, never a copy.</param>
public sealed record ParallelRunMode(ClassDefinition SeedDefinition);

/// <summary>
/// The registry's per-fixture replay declarations: synthetic slots (a task is
/// required where the fixture flies several per round) and same-round
/// re-flight groups with their declared entitlement. A fixture with no
/// registry entry — an in-memory self-test fixture — supplies its own.
/// </summary>
public sealed record ReplayScope(
    IReadOnlyList<(int? TaskNo, int RoundNo, int GroupNo, long PilotNo)> PrescriptionOnly,
    IReadOnlyList<(int? TaskNo, int RoundNo, int GroupNo, long PilotNo)> FlightLess,
    IReadOnlyList<(int TaskNo, int RoundNo, int GroupNo, IReadOnlyList<long> EntitledPilotNos)> SameRoundReflights)
{
    public static ReplayScope FromRegistry(string slug) => new(
        CorpusReplayRegistry.PrescriptionOnlySlots().GetValueOrDefault(slug) ?? [],
        CorpusReplayRegistry.FlightLessSlots().GetValueOrDefault(slug) ?? [],
        CorpusReplayRegistry.SameRoundReflights().GetValueOrDefault(slug) ?? []);
}

public sealed class ReplayDriver(HttpClient client)
{
    private const string CdName = "Gliderscore replay harness";

    // WI-5 self-check 1 — the command counter behind ReplayOutcome.CommandsIssued.
    // One POST = one count, in ReplayAsync order; reads (GETs) are not commands.
    private int commandsIssued;

    // Round-scoped parameter bindings, keyed by fixture slug. The data lives
    // in corpus-registry.json (replay.roundParameterBinds, each with a
    // basisRef); the mechanism stays generic (POST /bind-parameter per entry,
    // phase 0 = the prescribed first phase).
    //
    // f3j-international: GS scored its round 1 against a 540 s target — every
    // one of the round's 22 over-target decay witnesses implies T = (t + TS)/2
    // = 540 exactly, while rounds 2-16 never decay and hold durTargetTime =
    // 600. The export carries no DurTargetTimeByRound rows at all (the table
    // is empty in the source .mdb), so this value exists nowhere in the
    // fixture's input files: it is oracle-reconciled knowledge, authored here
    // beside the capture maps rather than parsed (trap 6 precedent). The class
    // definition declares `targetTime` PerRound with default 600; this binding
    // pins round 1 to 540 before any entry opens (a round-scoped bind freezes
    // once flights exist).
    private static IReadOnlyDictionary<string, IReadOnlyList<(string Parameter, int RoundNo, decimal Value)>>
        RoundParameterBindings => CorpusReplayRegistry.RoundParameterBinds();

    // Slots a fixture needs prescribed although no scores-raw row backs them.
    // The data lives in corpus-registry.json (replay.syntheticSlots, each with
    // a basisRef). Both kinds are prescribed because prescribeDraw.competitorMissing
    // demands every registered competitor appear in every round; only the
    // flight-less kind gets an entry opened.
    //
    // SyntheticPrescriptionOnlySlots — make-up fixtures (jerilderie-2010 pilot
    // 29 R12; f5j-hawkes-bay-trials pilot 128 R1–R4; f5k-ni-round-2 pilot 88
    // R6–R10 — the first non-make-up use: rows deleted, group unknowable) plus
    // SyntheticFlightLessSlots — flight-less-entry slots (f3k-southern-fling
    // pilot 89 retired R9–R15: NoResult ⇒ cell 0, GS placeholder zeros in the
    // drop-candidate pool). See the registry basisRefs for the full per-slot
    // derivations.
    // Parallel-run-only per-pair widenings. The data lives in
    // corpus-registry.json (replay.parallelRun, each with a basisRef); both
    // maps are consulted only when parallelRun is not null.
    //
    // ParallelRunScoredWindowRounds — the rollup window GS actually scored
    // (rounds 1–11: the last round GS flagged Updated); R12–18 wholly-unflown
    // placeholders. ParallelRunLandingTapes — the NZ landing tape declared for
    // landingDistance (instrument + TapeCorpus stem, scale snapshotted via
    // TapeMapping.ToReadingScale). See the registry basisRefs.
    private static IReadOnlyDictionary<string, int> ParallelRunScoredWindowRounds =>
        CorpusReplayRegistry.ScoredWindowRounds();

    private static IReadOnlyDictionary<string, (string Instrument, string TapeFileName)> ParallelRunLandingTapes =>
        CorpusReplayRegistry.LandingTapes();

    // Parallel-run pairs whose parity round-scoped binds are deliberately
    // neither refused nor applied. The data lives in corpus-registry.json
    // (replay.parallelRun.skipParityRoundBinds with a basisRef). For
    // f3j-international the seed declares no targetTime parameter at all and
    // the R1 540 knowledge is triaged kind 1, never applied under the seed.
    private static IReadOnlySet<string> ParallelRunSkipParityRoundBinds =>
        CorpusReplayRegistry.SkipParityRoundBinds();

    // ------------------------------------------- WI-1 item 2 parameter binds

    /// <summary>
    /// <para>
    /// seed-definition-parallel-run.md WI-1 item 2 — the seed class's
    /// parameters bound from the comp's ACTUAL config, before /prescribe-draw.
    /// Every value is derived from the fixture's data or recorded as an
    /// explicitly unexercised choice — never tuned to make GS's numbers come
    /// out (the story's anti-goal); this record is the provenance WI-2's
    /// ledger block cites.
    /// </para>
    /// <para>
    /// Binding rules, per seed parameter:
    ///   no default      ⇒ MUST be bound — the engine cannot resolve an
    ///                     unbound parameter (prescription resolves
    ///                     minPerGroup; finalisation resolves MinRounds), and
    ///                     a no-default CompetitionSetup parameter freezes
    ///                     once the draw is accepted. The value is derived
    ///                     from the comp's actual data by parameter name; a
    ///                     name this mapping does not know is a per-pair
    ///                     mapping gap and fails loudly here.
    ///   targetTime      ⇒ the comp's actual announced target time — GS's
    ///                     durTargetTime, the value the club actually ran
    ///                     (ales: 600, which happens to equal the seed's
    ///                     declared default). Bound explicitly per the story,
    ///                     competition-wide (unscoped): round-scoped binds
    ///                     are refused for a non-PerRound parameter.
    ///   anything else   ⇒ the declared default governs; the harness binds
    ///                     nothing (a defaulted parameter is the class
    ///                     author's rulebook-faithful choice).
    /// </para>
    /// <para>
    /// Derivations for the ales pair (ales-sample-comp ↔ 80-nz-m-ales200):
    ///   groupSize  = the smallest ACTUAL group size in the realised draw
    ///              (ales-sample-comp draws one group of ten per round, so 10).
    ///   minRounds  = 3  — the rounds actually flown (the fixture's three
    ///              distinct RoundNos), matching the phase validity the seed
    ///              resolves at finalisation. Each ales fixture binds its own
    ///              flown-round count (ales-nz-nats-2020 flies four).
    ///   minNewGroup = 1 — the fixture has NO re-flights (every row carries
    ///              OriginalRoundNo == RoundNo and ReFlightNo == 0), so no
    ///              data determines the value and it is never exercised.
    ///              NZ.3.12.5 l states NO minimum for a re-flight group
    ///              — the seed parameter exists precisely because the CD
    ///              decides at setup — so 1 is the least-constraining
    ///              rulebook-consistent choice (the engine's own
    ///              members-empty refusal is the real floor), not an
    ///              assertion about this club's practice.
    ///   targetTime = 600 — the comp's actual durTargetTime (the announced
    ///              10-minute target the fixture ran under).
    /// </para>
    /// <para>
    /// Derivation for the class P pair (ales-radian-nz-nats-2022 ↔
    /// 85-nz-p-radian.json):
    ///   roundDuration = 3600 s — the CD's choice (NZ.7.7(e)(xi)), the data
    ///              holds none; any value above the longest flight (422 s)
    ///              is harmless because it is never scored.
    /// </para>
    /// <para>
    /// Derivations for the f5k pairs (f5k-ni-round-2 and f5k-nz-nats-2025 ↔
    /// 85f-nz-q-f5k.json):
    ///   minPerGroup = the smallest group that will actually fly in the scored
    ///              window (prescription-only slots excluded), so prescription
    ///              validates and the flown reality never drops below it.
    ///   flyoffSize, flyoffMinRounds = 1 — NZ.7.8(ff) fixes neither, so 1 is the
    ///              least-constraining choice; never exercised (no fly-off drawn).
    ///   The Nominal Launch Height is a Class Q rule constant, so nothing binds it.
    /// </para>
    /// </summary>
    private static List<(string Parameter, decimal Value)> DeriveParallelRunBindings(
        GliderscoreFixture fixture,
        ClassDefinition seed,
        IReadOnlyList<ScoresRow> drawnRows,
        HashSet<(int TaskNo, int RoundNo, int GroupNo, long PilotNo)> prescriptionOnly)
    {
        // The comp's actual shape, over the rows the realised draw keeps —
        // the same rows prescription will validate the seed's minPerGroup
        // against.
        //
        // gs_07 — the snapshot window scopes the "actually flown" measures:
        // a snapshot fixture (f5k-ni-round-2: oracle scoredWindow R1–R6 of 10
        // drawn) prescribes rounds it never enters, so the rounds actually
        // flown are the in-window distinct RoundNos and the smallest group
        // that will actually fly excludes prescription-only (never-entered)
        // slots. Full-window fixtures are unaffected (their window spans the
        // whole drawn range, so both measures reduce to the pre-gs_07 values).
        var window = fixture.ExpectedResult.ScoredWindow;
        var inWindow = window is null
            ? drawnRows
            : [.. drawnRows.Where(r => r.RoundNo >= window.FirstRound && r.RoundNo <= window.LastRound)];
        // The smallest drawn group is the least-constraining honest groupSize:
        // the seed refuses any group below it, and the rules state no size.
        var smallestDrawnGroup = drawnRows
            .GroupBy(r => (r.TaskNo, r.RoundNo, r.GroupNo))
            .Min(g => g.Count());
        var roundsFlown = inWindow.Select(r => r.RoundNo).Distinct().Count();
        var smallestEnteredGroup = inWindow
            .Where(r => !prescriptionOnly.Contains((r.TaskNo, r.RoundNo, r.GroupNo, r.PilotNo)))
            .GroupBy(r => (r.TaskNo, r.RoundNo, r.GroupNo))
            .Min(g => g.Count());

        var binds = new List<(string Parameter, decimal Value)>();

        foreach (var parameter in seed.Parameters)
        {
            if (parameter.DefaultValue is null)
            {
                // kanban/completed/f3j-international-parallel-run-retriage.md
                // decision 6 — KNOWN-UNEXERCISED SKIP, checked before the
                // unknown-parameter throw below: "carryPenalties" binds
                // NOTHING. Flag kind; the decimal-typed bind pipeline would
                // need widening for a parameter that is never read — the
                // fly-off phase never draws, so promotion's CarryPenalties
                // never resolves; F3J states nothing. Disclosed in
                // ledger provenance, not bound.
                if (parameter.Name == "carryPenalties")
                {
                    continue;
                }

                binds.Add((parameter.Name, parameter.Name switch
                {
                    "groupSize" => smallestDrawnGroup,
                    "minRounds" => roundsFlown,
                    // gs_07 — minPerGroup: the smallest group that will
                    // actually fly in the scored window (f5k-ni-round-2: R6 G2
                    // flies two — provenance raggedness.groupSizes; pilot 88's
                    // prescription-only slot restores the prescribed group to
                    // three, so prescription validates). Matches the parity
                    // definition's literal pin; safe under every reading —
                    // prescription carries >= this many everywhere and the
                    // flown reality never drops below it.
                    "minPerGroup" => smallestEnteredGroup,
                    // flyoffSize = 1: the rules fix no fly-off size, so it is a
                    // parameter; 1 is the least-constraining choice and never
                    // resolves, as the fly-off never draws on a single-phase
                    // prescription.
                    "flyoffSize" => 1m,
                    "minNewGroup" => 1m,
                    // flyoffMinRounds = 1 — F3J.11 states no fly-off minimum
                    // (silence is a parameter); 1 is the
                    // least-constraining rulebook-consistent choice (the ales
                    // minNewGroup=1 precedent); never exercised — the fly-off
                    // phase never draws.
                    "flyoffMinRounds" => 1m,
                    // roundDuration = 3600 — NZ.7.7(e)(xi) leaves the working
                    // time to the CD ("for example, 1 hour"); the data holds
                    // none, and it only governs contest flow, never a score.
                    "roundDuration" => 3600m,
                    _ => throw new NotSupportedException(
                        $"Seed class '{seed.Name}' declares no-default parameter '{parameter.Name}', which this "
                        + "harness's per-pair parameter mapping does not derive — a mapping gap "
                        + "(seed-definition-parallel-run.md WI-1 item 2), not something to guess."),
                }));
            }
            else if (parameter.BoundAt == ParameterBindingPoint.BeforeFlying && parameter.Name == "targetTime")
            {
                var dur = DurFamilyRow.Of(fixture.Competition)
                    ?? throw new InvalidOperationException(
                        $"Fixture '{fixture.Slug}': the seed's targetTime is derived from the comp's actual durTargetTime, "
                        + "but the fixture carries no Dur family row — a non-duration pair needs its own mapping.");

                binds.Add(("targetTime", dur.DurTargetTime));
            }
        }

        return binds;
    }

    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "Test-data seeding only: lowercases the e-mail addresses this replay freshly mints for the fixture's pilots (\"gliderscore-<slug>-pilot-<n>@example.com\"); the value flows solely into the register-person command of this same replay run, is never compared or round-tripped case-sensitively, and no security decision reads it.")]
    public async Task<ReplayOutcome> ReplayAsync(
        GliderscoreFixture fixture, ParallelRunMode? parallelRun = null, ReplayScope? scope = null)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        scope ??= ReplayScope.FromRegistry(fixture.Slug);

        // ------------------------------------------------------------ publish
        // Fails loudly here if the authored definition does not pass adoption
        // validation — which is how WI-1 proves it does.
        //
        // WI-1 item 2 — in parallel-run mode the SEED definition is published
        // instead of the fixture's GS-mirrored twin, through the same endpoint.
        // A seed class that fails adoption is an authoring-gap defect (story
        // anti-goal): it surfaces as this POST's failure and is REPORTED, never
        // worked around in the harness.
        var definition = parallelRun?.SeedDefinition ?? fixture.Definition;
        var contentHash = await PostAsync<string>(
            "/publish-class-definition", new PublishClassDefinition(definition));

        // ------------------------------------------------------------- create
        // Name/emails carry a run slug so scenarios sharing one store never
        // collide (the CapturingAScoreSteps discipline). CompDate gives the dates.
        //
        // nz-fixture-replay-scenarios.md D5 item 1 — CompDate is empty or null
        // in ALL FIVE NZ fixtures' competition.json (story Verified ground
        // truth), so the unconditional parse below threw on every one of them.
        // The replay date is scoring-irrelevant (it feeds only
        // CreateCompetition's display dates, never a score), so a fixed
        // 2000-01-01 stands in for a missing one. Fixtures with real dates —
        // the seven originals — parse exactly as before.
        //
        // WI-1 naming — a parallel-run competition carries the seed class's OWN
        // name/version ("ALES 200 (Altitude Limited Electric Soaring) — NZMAA
        // Section 5 Soaring, March 2024"), never the fixture's, so parallel-run
        // artifacts are self-describing against the fixture's GS-mirrored twin.
        var slug = Guid.NewGuid().ToString("N");
        var compName = parallelRun is null
            ? $"{fixture.Competition.Identity.CompName} ({slug})"
            : $"{parallelRun.SeedDefinition.Name} — {parallelRun.SeedDefinition.Version} ({slug})";
        var compDate = string.IsNullOrWhiteSpace(fixture.Competition.Identity.CompDate)
            ? new DateOnly(2000, 1, 1)
            : DateOnly.Parse(
                fixture.Competition.Identity.CompDate.Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture);

        var competitionId = await PostAsync<CompetitionId>(
            "/create-competition",
            new CreateCompetition(
                compName,
                parallelRun is null ? "Gliderscore replay" : "Gliderscore parallel run",
                compDate,
                compDate,
                contentHash));

        // f5j-christchurch-parallel-run-witness.md WI-2 item 4 — parallel-run
        // only, and only for a fixture naming its tape in
        // ParallelRunLandingTapes: declare the NZ landing tape the fixture was
        // read on for landingDistance through the parent's landed contract
        // (WI-0: POST /declare-instruments, scale snapshotted via
        // TapeCorpus…ToReadingScale(), harness-chosen instrument name). Right
        // after creation, so the declaration precedes every capture. Parity
        // and unmapped parallel-run pairs declare nothing: distances only,
        // exactly as before.
        string? landingInstrument = null;

        if (parallelRun is not null && ParallelRunLandingTapes.TryGetValue(fixture.Slug, out var tapeUse))
        {
            var tape = TapeCorpus.All.First(t => t.FileName == tapeUse.TapeFileName).Tape;

            await PostAsync<CompetitionId>(
                "/declare-instruments",
                new DeclareInstruments(
                    competitionId,
                    [new DeclaredInstrument
                    {
                        Instrument = tapeUse.Instrument,
                        Metric = "landingDistance",
                        Scale = tape.ToReadingScale(),
                    }],
                    CdName));

            landingInstrument = tapeUse.Instrument;
        }

        // ----------------------------------------------------------- register
        // D-trap 9: compPilots row order; names joined from the pilots table by
        // PilotNo; emails slug-unique per run (Person.IsPlausibleEmail forbids
        // whitespace). GS StartNo numbering is irrelevant — keys are internal ids.
        var pilotNames = fixture.Entries.Pilots.Rows.ToDictionary(p => p.PilotNo, p => $"{p.FirstName} {p.LastName}");
        var competitorByPilotNo = new Dictionary<long, CompetitorId>();

        foreach (var row in fixture.Entries.CompPilots.Rows)
        {
            var personId = await PostAsync<PersonId>(
                "/register-person",
                new RegisterPerson(
                    pilotNames.GetValueOrDefault(row.PilotNo, $"Pilot {row.PilotNo}"),
                    new ContactDetails { Email = $"gliderscore-{slug}-pilot-{row.PilotNo}@example.com".ToLowerInvariant() },
                    null));
            competitorByPilotNo[row.PilotNo] = await PostAsync<CompetitorId>(
                "/register-competitor", new RegisterCompetitor(competitionId, personId));
        }

        // ------------------------------------------------- WI-9 team mapping
        // Decision 8's mapping runs here — after registration (memberships
        // need competitors) and BEFORE the draw (AddProtectionGroupMember is
        // refused once any live phase exists, owner decision 6; GS itself
        // assigns teams at registration, and protection is a draw input).
        // Scoring-team commands carry no draw gate, but the protection ones
        // do, so the whole block precedes /prescribe-draw.
        await MapGliderscoreTeamsAsync(fixture, competitionId, competitorByPilotNo);

        // -------------------------------------------------------------- draw
        // GliderScore TaskNo values map to the definition's task positions by
        // ascending order; the fixture must fly exactly as many tasks per
        // round as the published phase declares.
        var taskNosAscending = fixture.ScoresRaw.Rows.Select(r => r.TaskNo).Distinct().Order().ToList();
        var phaseDefinition = definition.Phases[0];
        var tasksPerRound = phaseDefinition.Rounds.TasksPerRound;

        if (taskNosAscending.Count != tasksPerRound)
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': its scores-raw rows carry GliderScore TaskNo [{string.Join(", ", taskNosAscending)}] "
                + $"({taskNosAscending.Count} task(s)) but the published class definition flies {tasksPerRound} task(s) per round.");
        }

        var (keptRows, makeUpRows, reflightRows, dummyRows) = DeriveDrawRows(fixture);

        // f5j-christchurch-parallel-run-witness.md WI-2 item 1 — the scored
        // window, parallel-run mode only (the ales pair's shape is untouched).
        // Applies to keptRows before prescription/entry-opening; the loud
        // assertion inside proves the declared window still describes the
        // fixture's own scored rollup.
        if (parallelRun is not null && ParallelRunScoredWindowRounds.TryGetValue(fixture.Slug, out var scoredWindow))
        {
            ApplyParallelRunScoredWindow(fixture, keptRows, scoredWindow);
        }

        // WI-6 — append the fixture's synthetic slots (see the two tables) as
        // all-zero rows: zero time keeps CaptureDurationInputs flight-less
        // (NoResult ⇒ cell 0) for the flight-less kind, a SeqNo past every
        // real row puts the slot last in its group's flying order, and
        // OriginalRoundNo = RoundNo keeps any accidental re-derivation honest.
        // Appended AFTER derivation so D5's partition assertion judges the
        // real rows alone. BOTH kinds join keptRows — the prescription
        // structure (rounds, groups, drawn membership) needs every slot —
        // but the prescription-only kind is filtered out of the entry-opening
        // walk below (trap 3: no entry where a make-up's destination cell
        // fills the slot).
        var prescriptionOnlySlots = SyntheticSlotsOf(
            scope.PrescriptionOnly, fixture, taskNosAscending, "prescriptionOnly");
        var flightLessSlots = SyntheticSlotsOf(scope.FlightLess, fixture, taskNosAscending, "flightLess");

        foreach (var (taskNo, roundNo, groupNo, pilotNo) in prescriptionOnlySlots.Concat(flightLessSlots))
        {
            keptRows.Add(new ScoresRow(
                TaskNo: taskNo, RoundNo: roundNo, GroupNo: groupNo, ReFlightNo: 0, PilotNo: pilotNo,
                SeqNo: keptRows.Where(r => r.TaskNo == taskNo && r.RoundNo == roundNo).Max(r => r.SeqNo) + 1,
                Laps: 0m, Time1Mins: 0m, Time1Secs: 0m, Time2Mins: 0m, Time2Secs: 0m,
                FlightScoreDeduction: 0m, Landing: 0m, Penalty: 0, OriginalRoundNo: roundNo));
        }

        var prescriptionOnlySet = prescriptionOnlySlots.ToHashSet();

        // A round must carry every task the phase flies; a partial round is
        // never replayed.
        foreach (var roundNo in keptRows.Select(r => r.RoundNo).Distinct().Order())
        {
            foreach (var (taskNo, position) in taskNosAscending.Select((t, i) => (t, i)))
            {
                if (!keptRows.Exists(r => r.RoundNo == roundNo && r.TaskNo == taskNo))
                {
                    var taskName = tasksPerRound > 1 ? $" ('{phaseDefinition.Tasks[position].Code}')" : string.Empty;

                    throw new InvalidOperationException(
                        $"Fixture '{fixture.Slug}': round {roundNo} has no rows for GliderScore task {taskNo}{taskName} — "
                        + $"the published phase flies {tasksPerRound} task(s) per round and a partial round is never replayed.");
                }
            }
        }

        var sameRoundGroups = RequireSameRoundReflightDeclarations(
            fixture, definition, taskNosAscending, reflightRows, scope.SameRoundReflights);

        // gs_01 — the snapshot window, read from the oracle contract (null for
        // every fixture without one: the whole draw replays exactly as
        // before). Rounds outside the window stay prescribed — the draw above
        // covers all ten rounds — but the entry/completion walk below skips
        // them entirely: no entries opened, nothing flown or captured, no
        // /complete-task-round.
        //
        // gs_02 — every active fixture now declares a window, in two honest
        // flavours. A SNAPSHOT window (f5k: 1–6 of 10 drawn) excludes rounds
        // from entry/completion/comparison, so the loud assertion below
        // proves it still describes the fixture's own scored rollup (the
        // parallel-run window's discipline) — a window that no longer does
        // is a re-triage, never a silent shrink. A FULL window spans the
        // whole drawn range (unflown placeholder rounds ARE entered as
        // flight-less zeros and compared as zero cells — the comparator's
        // universe trim and outside-window guard are vacuous there), so
        // there is nothing to shrink and the assertion does not run; the
        // window still records the included scoring window and row
        // population the gs_02 contract requires.
        var snapshotWindow = fixture.ExpectedResult.ScoredWindow;

        var unscoredRounds = snapshotWindow is null
            ? []
            : keptRows.Select(r => r.RoundNo)
                .Where(n => n < snapshotWindow.FirstRound || n > snapshotWindow.LastRound)
                .ToHashSet();

        if (snapshotWindow is not null && unscoredRounds.Count > 0)
        {
            AssertSnapshotWindow(fixture, snapshotWindow);
        }

        // WI-4 — the fixture's per-round GS task schedule (empty for the
        // duration-family fixtures, whose FixedSequence phases prescribe a null
        // TaskRef and repeat their single task).
        var taskByRoundNo = TaskByRound(fixture);

        List<PrescribedGroup> PrescribedGroupsOf(int taskNo, int roundNo) =>
            [.. keptRows
                .Where(r => r.TaskNo == taskNo && r.RoundNo == roundNo)
                .GroupBy(r => r.GroupNo)
                .OrderBy(g => g.Key)
                .Select(g => new PrescribedGroup(
                    [.. g.OrderBy(r => r.SeqNo).Select(r => competitorByPilotNo[r.PilotNo])],
                    [.. DummyRowsOf(taskNo, roundNo, g.Key).Select(r => new DummySlot(DummyLabelOf(r, dummyRows), competitorByPilotNo[r.PilotNo]))]))];

        IEnumerable<ScoresRow> DummyRowsOf(int taskNo, int roundNo, int groupNo) =>
            dummyRows.Where(r => r.TaskNo == taskNo && r.RoundNo == roundNo && r.GroupNo == groupNo)
                .OrderBy(r => r.SeqNo).ThenBy(r => r.PilotNo);

        // A multi-task phase prescribes one task-round per task in definition
        // order and no task choice; a single-task phase prescribes the round's
        // groups (and its catalogue task, where the class has one).
        var prescribedRounds = keptRows
            .Select(r => r.RoundNo)
            .Distinct()
            .Order()
            .Select(roundNo => tasksPerRound > 1
                ? new PrescribedRound(
                    TaskRef: null,
                    Groups: [],
                    TaskRounds: [.. taskNosAscending.Select(taskNo => new PrescribedTaskRound(PrescribedGroupsOf(taskNo, roundNo)))])
                : new PrescribedRound(
                    TaskRef: taskByRoundNo.GetValueOrDefault(roundNo),
                    Groups: PrescribedGroupsOf(taskNosAscending[0], roundNo)))
            .ToList();

        // ------------------------------------------------- WI-1 item 2 binds
        // Parallel-run mode: the seed's parameters are bound from the comp's
        // ACTUAL config BEFORE /prescribe-draw — the no-default
        // CompetitionSetup parameters must be bound (the engine cannot resolve
        // an unbound one at prescription time, and CompetitionSetup freezes
        // once the draw is accepted), and BeforeFlying parameters are bound
        // competition-wide before any flight. Unscoped binds (no phase/round
        // named): round-scoped binds are refused for non-PerRound parameters,
        // and the seed's targetTime is BeforeFlying, not PerRound.
        // DeriveParallelRunBindings documents each value's derivation — they
        // are the WI-2 ledger provenance's binding record.
        IReadOnlyDictionary<string, decimal>? parallelRunBindings = null;

        if (parallelRun is not null)
        {
            var parallelBinds = DeriveParallelRunBindings(
                fixture, parallelRun.SeedDefinition, keptRows, prescriptionOnlySet);

            foreach (var (parameter, value) in parallelBinds)
            {
                await PostAsync<CompetitionId>(
                    "/bind-parameter",
                    new BindParameter(competitionId, parameter, MeasuredValue.Of(value), CdName));
            }

            parallelRunBindings = parallelBinds.ToDictionary(b => b.Parameter, b => b.Value);
        }

        await PostAsync<CompetitionId>("/prescribe-draw", new PrescribeDraw(competitionId, prescribedRounds, CdName));
        await PostAsync<CompetitionId>("/accept-draw", new AcceptDraw(competitionId));

        // Fixture ordinals are pure position math over the kept rows: rounds
        // ascending RoundNo, 1-based. Needed here already — a round-scoped
        // parameter bind names the round by this ordinal.
        var roundNosAscending = keptRows.Select(r => r.RoundNo).Distinct().Order().ToList();
        var roundOrdinalByRoundNo = roundNosAscending
            .Select((roundNo, index) => (roundNo, ordinal: index + 1))
            .ToDictionary(pair => pair.roundNo, pair => pair.ordinal);

        // WI-3 — apply the fixture's round-scoped parameter binds while every
        // task-round is still Drawn and no entry exists (the decide function
        // refuses a bind into a round that has started flying). Phase 0 is the
        // prescribed first phase (Phase.Ordinal is Phases.Length at draw time).
        //
        // WI-1 — never under parallel-run: these binds are ORACLE-RECONCILED
        // GS knowledge authored for the fixture's GS-mirrored definition (and
        // round-scoped, which a non-PerRound seed parameter refuses anyway).
        // Applying them under a seed class would tune the seed run to GS —
        // the story's stated anti-goal — so the pair is refused loudly and
        // must author its own mapping (the same discipline as
        // DeriveParallelRunBindings' unknown-parameter arm).
        var skipParityRoundBinds = parallelRun is not null
            && ParallelRunSkipParityRoundBinds.Contains(fixture.Slug);

        if (parallelRun is not null && RoundParameterBindings.ContainsKey(fixture.Slug) && !skipParityRoundBinds)
        {
            throw new NotSupportedException(
                $"Fixture '{fixture.Slug}' carries parity round-scoped parameter binds, which are GS-oracle knowledge "
                + "for its GS-mirrored definition. A parallel-run pair must author its own parameter mapping "
                + "(seed-definition-parallel-run.md anti-goal: seed classes are never tuned to GS).");
        }

        if (!skipParityRoundBinds && RoundParameterBindings.GetValueOrDefault(fixture.Slug) is { } binds)
        {
            foreach (var (parameter, roundNo, value) in binds)
            {
                await PostAsync<CompetitionId>(
                    "/bind-parameter",
                    new BindParameter(
                        competitionId, parameter, MeasuredValue.Of(value), CdName,
                        PhaseOrdinal: 0, RoundOrdinal: roundOrdinalByRoundNo[roundNo]));
            }
        }

        // --------------------------------------------- read back drawn structure
        // Ordinals are assigned by position at prescription time (Competition.
        // PrescribeDraw): Phase.Ordinal is Phases.Length at draw time — 0 for a
        // first phase — while Round/TaskRound/Group ordinals are 1-based. Read
        // them back rather than assume, and key everything the comparator needs
        // by FIXTURE coordinates (TaskNo/RoundNo/GroupNo/ReFlightNo/PilotNo),
        // not engine ordinals.
        var view = await ApiClient.GetAsync<CompetitionView>(client, new Uri($"/competition?id={competitionId.Value}", UriKind.RelativeOrAbsolute));
        var phase = view.Competition.Phases.Single();
        var roundsAscending = phase.Rounds.OrderBy(r => r.Ordinal).ToList();

        var groupIdByGroup = new Dictionary<ReplayGroupKey, GroupId>();
        var taskRounds = new List<ReplayTaskRound>();

        foreach (var roundNo in roundNosAscending)
        {
            var round = roundsAscending[roundOrdinalByRoundNo[roundNo] - 1];
            var engineTaskRounds = round.TaskRounds.OrderBy(t => t.Ordinal).ToList();

            foreach (var position in Enumerable.Range(0, taskNosAscending.Count))
            {
                var taskNo = taskNosAscending[position];
                var taskRound = engineTaskRounds[position];
                taskRounds.Add(new ReplayTaskRound(taskNo, roundNo, taskRound.TaskRef, round.Ordinal, taskRound.Ordinal));
                var groupNosAscending = keptRows
                    .Where(r => r.TaskNo == taskNo && r.RoundNo == roundNo)
                    .Select(r => r.GroupNo).Distinct().Order().ToList();

                foreach (var i in Enumerable.Range(0, groupNosAscending.Count))
                {
                    groupIdByGroup[new ReplayGroupKey(taskNo, roundNo, groupNosAscending[i], 0)] =
                        taskRound.Groups.OrderBy(g => g.Ordinal).ElementAt(i).Id;
                }
            }
        }

        // --------------------------------------------------- D4 cell universe
        // Outer walk is per ROUND then TASK-ROUND, inner per group: a
        // task-round's groups share ONE task-round, and completing it closes it
        // to new entries (openEntry.taskRoundClosed), so every group's entries
        // open before the task-round completes.
        var entryIdBySlot = new Dictionary<ReplaySlotKey, EntryId>();

        // The flight + capture half every pass shares: every opened entry —
        // regular, flight-less, re-flight or make-up — is flown and captured
        // identically.
        //
        // WI-1 item 3 — the capture GATE (which metrics a decoded row may be
        // captured under) reads the PUBLISHED definition: the seed class in
        // parallel-run mode, the fixture's own definition on the parity path.
        // The harness still captures only what the fixture data records — the
        // seed's never-recorded flags resolve through their declared
        // whenNotRecorded values in the engine, never through harness-fabricated
        // measurements.
        var captureGateDefinition = parallelRun?.SeedDefinition ?? fixture.Definition;

        async Task FlyAndCaptureAsync(EntryId entryId, ScoresRow row)
        {
            // Placeholder rows stay flight-less ⇒ NoResult ⇒ cell 0 (D4).
            // A FLOWN slot opens ONE FLIGHT PER NON-ZERO SLOT VALUE —
            // exactly one for the duration family (WI-3), up to seven
            // for F3K's packed columns (WI-4); captures carry the
            // flight sequence they belong to. Deliberate zeros inside a
            // flown slot — see CaptureInputs (WI-3 widening).
            var captures = CaptureInputs(fixture, captureGateDefinition, row, landingInstrument);

            if (captures is not null)
            {
                var flights = captures
                    .GroupBy(c => c.Flight)
                    .OrderBy(g => g.Key)
                    .ToList();

                foreach (var flight in flights)
                {
                    await PostAsync<EntryId>("/open-flight", new OpenFlight(entryId));

                    foreach (var (metric, value, _, flag, instrument) in flight)
                    {
                        await PostAsync<EntryId>(
                            "/capture-measurement",
                            new CaptureMeasurement(
                                entryId, flight.Key, metric,
                                flag is { } f ? MeasuredValue.Of(f) : MeasuredValue.Of(value),
                                instrument));
                    }
                }
            }

            // GS option 1 keeps a restart zero in the total; the row has no flight,
            // so the infraction is recorded at entry scope, where the class declares it.
            if (row.F5JMotorReStarted
                && fixture.Competition.FamilyRows.Dur?.F5JMotorRestartOption == 1
                && captureGateDefinition.Penalties.Any(p => p.InfractionType == "propellerTurningAfterRun"))
            {
                await PostAsync<EntryId>(
                    "/record-entry-penalty",
                    new RecordEntryPenalty(entryId, "propellerTurningAfterRun", PenaltyScope.Entry, null, null));
            }
        }

        foreach (var taskRound in taskRounds)
        {
            var roundNo = taskRound.RoundNo;
            var taskNo = taskRound.TaskNo;

            // gs_01 — rounds outside the snapshot window are prescribed but
            // never entered and never completed: no entries opened (every pass
            // skipped), no /complete-task-round. Their task-rounds
            // stay Drawn with no entries anywhere, so the engine omits them as
            // absent-not-zero (finding 5) — nothing invented, nothing zeroed.
            if (unscoredRounds.Contains(roundNo))
            {
                continue;
            }

            var groupNosAscending = keptRows
                .Where(r => r.TaskNo == taskNo && r.RoundNo == roundNo)
                .Select(r => r.GroupNo).Distinct().Order();

            // Pass 1 (trap 2) — every regular slot, group-ascending then
            // SeqNo: the prescription-only synthetic slots are NOT opened
            // (trap 3 — the destination cell fills them via the make-up's
            // counts-for).
            foreach (var groupNo in groupNosAscending)
            {
                var groupId = groupIdByGroup[new ReplayGroupKey(taskNo, roundNo, groupNo, 0)];

                foreach (var row in keptRows
                    .Where(r => r.TaskNo == taskNo && r.RoundNo == roundNo && r.GroupNo == groupNo
                                && !prescriptionOnlySet.Contains((r.TaskNo, r.RoundNo, r.GroupNo, r.PilotNo)))
                    .OrderBy(r => r.SeqNo))
                {
                    var entryId = await PostAsync<EntryId>(
                        "/open-entry",
                        new OpenEntry(
                            competitionId, phase.Ordinal, taskRound.RoundOrdinal, taskRound.TaskRoundOrdinal,
                            groupId, competitorByPilotNo[row.PilotNo]));

                    entryIdBySlot[SlotOf(row)] = entryId;
                    await FlyAndCaptureAsync(entryId, row);
                }
            }

            // Pass 2 — the task-round's same-round re-flight groups: each
            // whole-group re-flight is appended as ONE new group holding the
            // ReFlightNo = 1 pilots in SeqNo order, and each member's entry
            // opens under the registry-declared role (Entitled for the named
            // pilots, Filler for the rest) with no counts-for round — a live
            // Original does not block a reflight-role open.
            foreach (var group in sameRoundGroups.Where(g => g.TaskNo == taskNo && g.RoundNo == roundNo))
            {
                var groupId = await PostAsync<GroupId>(
                    "/append-reflight-group",
                    new AppendReflightGroup(
                        competitionId, phase.Ordinal, taskRound.RoundOrdinal, taskRound.TaskRoundOrdinal,
                        [.. group.Rows.Select(r => competitorByPilotNo[r.PilotNo])],
                        $"Gliderscore re-flight group (task {taskNo}, round {roundNo}, group {group.GroupNo})"));

                groupIdByGroup[new ReplayGroupKey(taskNo, roundNo, group.GroupNo, 1)] = groupId;

                foreach (var row in group.Rows)
                {
                    var entryId = await PostAsync<EntryId>(
                        "/open-entry",
                        new OpenEntry(
                            competitionId, phase.Ordinal, taskRound.RoundOrdinal, taskRound.TaskRoundOrdinal,
                            groupId, competitorByPilotNo[row.PilotNo],
                            Role: group.EntitledPilotNos.Contains(row.PilotNo) ? ReflightRole.Entitled : ReflightRole.Filler));

                    entryIdBySlot[SlotOf(row)] = entryId;
                    await FlyAndCaptureAsync(entryId, row);
                }
            }

            // Pass 3 — the task-round's make-up rows, SeqNo order
            // within the pass. Every competitor's Original in this task-round
            // is open by now, which the handler's Original-branch law requires
            // (any live entry blocks an Original open, so a make-up must never
            // precede its competitor's Original in the same task-round) — GS's
            // own flying order satisfies it. Role Entitled, destination
            // OriginalRoundNo, reason recorded; the destination is the
            // same task's task-round of that round. Fixture rounds are
            // contiguous from 1 in every corpus fixture (verified: jerilderie
            // 1–14, comp 135 1–16), so the GS RoundNo IS the round ordinal.
            foreach (var row in makeUpRows
                .Where(r => r.TaskNo == taskNo && r.RoundNo == roundNo)
                .OrderBy(r => r.SeqNo).ThenBy(r => r.GroupNo))
            {
                var groupId = groupIdByGroup[new ReplayGroupKey(taskNo, roundNo, row.GroupNo, 0)];
                var entryId = await PostAsync<EntryId>(
                    "/open-entry",
                    new OpenEntry(
                        competitionId, phase.Ordinal, taskRound.RoundOrdinal, taskRound.TaskRoundOrdinal,
                        groupId, competitorByPilotNo[row.PilotNo],
                        Role: ReflightRole.Entitled,
                        CountsForRoundOrdinal: (int)row.OriginalRoundNo,
                        Reason: $"Gliderscore re-flight row (OriginalRoundNo={row.OriginalRoundNo})"));

                entryIdBySlot[SlotOf(row)] = entryId;
                await FlyAndCaptureAsync(entryId, row);
            }

            // Pass 4 — the task-round's dummy rows: each is flown by its pilot as the
            // group's dummy, beside the pilot's own entry, and never scored for them.
            foreach (var row in dummyRows.Where(r => r.TaskNo == taskNo && r.RoundNo == roundNo).OrderBy(r => r.SeqNo))
            {
                var entryId = await PostAsync<EntryId>(
                    "/open-entry",
                    new OpenEntry(
                        competitionId, phase.Ordinal, taskRound.RoundOrdinal, taskRound.TaskRoundOrdinal,
                        groupIdByGroup[new ReplayGroupKey(taskNo, roundNo, row.GroupNo, 0)], competitorByPilotNo[row.PilotNo],
                        DummyLabel: DummyLabelOf(row, dummyRows)));

                entryIdBySlot[SlotOf(row)] = entryId;
                await FlyAndCaptureAsync(entryId, row);
            }

            await PostAsync<CompetitionId>(
                "/complete-task-round",
                new CompleteTaskRound(competitionId, phase.Ordinal, taskRound.RoundOrdinal, taskRound.TaskRoundOrdinal));
        }

        // Scores.Penalty rows are post-sum per-pilot competition penalties: GS
        // subtracts each pilot's penalty total from the summed kept cells
        // afterwards. One POST per occurrence row, because PerOccurrence
        // accrual multiplies the points per row. Each names its row's own
        // task-round. Recorded before finalise.
        //
        // The infraction comes from the pair's registry map
        // (replay.parallelRun.penaltyInfractions, by GliderScore task number),
        // else the GS-mirrored 'competitionPenalty'. A seed class that does not
        // declare that infraction takes the row as a discretionary points
        // deduction of the row's points instead.
        var penaltyMap = parallelRun is null
            ? new Dictionary<int, string>()
            : CorpusReplayRegistry.PenaltyInfractions().GetValueOrDefault(fixture.Slug)
                ?? new Dictionary<int, string>();
        var declaredInfractions = parallelRun?.SeedDefinition.Penalties
            .Select(p => p.InfractionType)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var row in fixture.ScoresRaw.Rows.Where(r => r.Penalty > 0))
        {
            var replayed = taskRounds.Single(t => t.TaskNo == row.TaskNo && t.RoundNo == row.RoundNo);
            var taskRoundRef = new TaskRoundCoordinate(phase.Ordinal, replayed.RoundOrdinal, replayed.TaskRoundOrdinal);

            if (declaredInfractions is null || IsDeclaredPenalty(row, penaltyMap, declaredInfractions))
            {
                await PostAsync<CompetitionId>(
                    "/record-competition-penalty",
                    new RecordCompetitionPenalty(
                        competitionId, PenaltyInfractionFor(penaltyMap, row.TaskNo), PenaltyScope.Competition,
                        competitorByPilotNo[row.PilotNo], taskRoundRef, By: CdName));
            }
            else
            {
                await PostAsync<CompetitionId>(
                    "/record-discretionary-penalty",
                    new RecordDiscretionaryPenalty(
                        competitionId, competitorByPilotNo[row.PilotNo], taskRoundRef,
                        new PenaltyEffectSpec(PenaltyEffect.DeductPoints, row.Penalty),
                        DiscretionaryPenaltyReason, By: CdName));
            }
        }

        await PostAsync<CompetitionId>("/finalise-competition", new FinaliseCompetition(competitionId, CdName));

        return new ReplayOutcome(
            CompetitionId: competitionId,
            PhaseOrdinal: phase.Ordinal,
            TaskRounds: taskRounds,
            GroupIdByGroup: groupIdByGroup,
            EntryIdBySlot: entryIdBySlot,
            CompetitorByPilotNo: competitorByPilotNo,
            CommandsIssued: this.commandsIssued,
            DefinitionContentHash: contentHash,
            ParallelRunBindings: parallelRunBindings);
    }

    // ------------------------------------------------- WI-9 decision-8 mapping

    /// <summary>
    /// <para>
    /// teams-mvp.md WI-9 — decision 8's GliderScore adapter mapping,
    /// compatibility boundary only. GS's one integer Team field is split into
    /// the two independent concepts Soarscore models, exactly as the owner
    /// settled it:
    /// </para>
    /// <para>
    ///   UseTeams=true  ⇒ each competitor's team number n maps to a
    ///                    scoring-team membership in a team named "Team {n}"
    ///                    with Contributes = !OmitFromTeamScore;
    ///   UseTeamProtection=true ⇒ the SAME number also maps to a protection
    ///                    group "Protection {n}" with that competitor as
    ///                    member — so an OmitFromTeamScore member is
    ///                    protection-only (no contribution) and
    ///                    UseTeamProtection=false leaves it scoring-only;
    ///   UseTeams=false ⇒ NEITHER membership (the switch is the master: a
    ///                    populated Team column alone maps to nothing).
    /// </para>
    /// <para>
    /// Team 0 is GS's own unassigned sentinel and maps to nothing. The team-
    /// classification configuration is only switched on when the fixture's
    /// declared method IS the MVP's — NbrForTeamScore == 3 — because
    /// NbrForTeamScore ≠ 3 is a different classification method, and a
    /// different method is NEVER emulated by configuring the MVP's fixed
    /// three-contributor policy as if it were the fixture's (R1 discipline):
    /// such fixtures keep memberships but leave the classification
    /// unconfigured, and the incomparability is pinned by a T1 ledger entry in
    /// the fixture's divergences.json. A NbrForTeamScore under UseTeams=false
    /// is an inert knob — GS computes no team scores at all — so it is not a
    /// divergence (f3j-international-flyoff witnesses exactly that shape).
    /// </para>
    /// <para>
    /// All names are minted fresh per replay ("Team {n}"), GS's numbering is
    /// preserved in the name so the rosters stay readable against the fixture,
    /// and every command is a pure function of the fixture data — the WI-5
    /// determinism check (identical command counts across replays) holds.
    /// </para>
    /// </summary>
    private async Task MapGliderscoreTeamsAsync(
        GliderscoreFixture fixture,
        CompetitionId competitionId,
        Dictionary<long, CompetitorId> competitorByPilotNo)
    {
        var triage = fixture.Competition.Triage;

        // The master switch (decision 8): UseTeams=false ⇒ neither membership.
        if (triage?.UseTeams != true)
        {
            return;
        }

        // Decision 8: UseTeamProtection=true ⇒ the same number ALSO maps to a
        // protection group; with UseTeams=false there is no "same number" to
        // map, so protection can never fire alone.
        var useProtection = triage.UseTeamProtection == true;

        var teamBearing = fixture.Entries.CompPilots.Rows
            .Where(r => (r.Team ?? 0) > 0)
            .OrderBy(r => r.PilotNo)
            .ToList();

        var teamIds = new Dictionary<int, ScoringTeamId>();
        var protectionGroupIds = new Dictionary<int, ProtectionGroupId>();

        foreach (var teamNo in teamBearing.Select(r => r.Team!.Value).Distinct().Order())
        {
            teamIds[teamNo] = await PostAsync<ScoringTeamId>(
                "/define-scoring-team", new DefineScoringTeam(competitionId, $"Team {teamNo}"));

            if (useProtection)
            {
                protectionGroupIds[teamNo] = await PostAsync<ProtectionGroupId>(
                    "/define-protection-group", new DefineProtectionGroup(competitionId, $"Protection {teamNo}"));
            }
        }

        foreach (var row in teamBearing)
        {
            // OmitFromTeamScore=true is the defending-champion case: drawn
            // alongside countrymen, never contributing to their team score.
            await PostAsync<CompetitionId>(
                "/assign-scoring-team-membership",
                new AssignScoringTeamMembership(
                    competitionId, competitorByPilotNo[row.PilotNo], teamIds[row.Team!.Value],
                    Contributes: !(row.OmitFromTeamScore ?? false)));

            if (useProtection)
            {
                await PostAsync<CompetitionId>(
                    "/add-protection-group-member",
                    new AddProtectionGroupMember(
                        competitionId, competitorByPilotNo[row.PilotNo], protectionGroupIds[row.Team!.Value]));
            }
        }

        // Only the MVP's own method may be configured as the fixture's policy
        // (see the doc comment): NbrForTeamScore == 3 IS bestThreeScoreSum,
        // anything else stays unconfigured and T1-ledgered.
        if (teamIds.Count > 0 && triage.NbrForTeamScore == 3)
        {
            await PostAsync<CompetitionId>(
                "/configure-team-classification",
                new ConfigureTeamClassification(competitionId, Enabled: true, By: CdName));
        }
    }

    // ------------------------------------------------------------- D5 draw

    /// <summary>
    /// f5j-christchurch-parallel-run-witness.md WI-2 item 1 — restrict the
    /// realised draw to the fixture's scored rollup window. Fails loudly
    /// unless the fixture's own MAX(RoundNo where Updated=='True') equals the
    /// declared window: a window that no longer describes the fixture is a
    /// re-triage, never a silent shrink.
    /// </summary>
    private static void ApplyParallelRunScoredWindow(
        GliderscoreFixture fixture, List<ScoresRow> keptRows, int scoredWindow)
    {
        var maxScored = fixture.ScoresRaw.Rows
            .Where(r => string.Equals(r.Updated, "True", StringComparison.OrdinalIgnoreCase))
            .Max(r => (int?)r.RoundNo) ?? throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}' declares scored-window {scoredWindow} but carries no Updated='True' "
                + "scores-raw row to witness it against — the window names a rollup the fixture never scored.");
        if (maxScored != scoredWindow)
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}' declares scored-window {scoredWindow} but its MAX(RoundNo where "
                + $"Updated='True') is {maxScored} — the window no longer describes the fixture's scored rollup; "
                + "re-triage, never silently shrink.");
        }

        keptRows.RemoveAll(r => r.RoundNo > scoredWindow);
    }

    /// <summary>
    /// gs_01_f5k-snapshot-result-parity.md — prove the oracle-declared
    /// snapshot window still describes the fixture's scored rollup. Fails
    /// loudly unless the fixture's own MAX(RoundNo where Updated=='True')
    /// equals the declared last round: a window that no longer describes the
    /// fixture is a re-triage, never a silent shrink (the parallel-run
    /// scored-window discipline, applied to the parity path from the oracle
    /// contract rather than a hardcoded map).
    /// </summary>
    private static void AssertSnapshotWindow(GliderscoreFixture fixture, ExpectedScoredWindow window)
    {
        var maxScored = fixture.ScoresRaw.Rows
            .Where(r => string.Equals(r.Updated, "True", StringComparison.OrdinalIgnoreCase))
            .Max(r => (int?)r.RoundNo) ?? throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}' declares scored window R{window.FirstRound}–R{window.LastRound} but carries "
                + "no Updated='True' scores-raw row to witness it against — the window names a rollup the fixture never scored.");
        if (maxScored != window.LastRound)
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}' declares scored window ending R{window.LastRound} but its MAX(RoundNo where "
                + $"Updated='True') is {maxScored} — the window no longer describes the fixture's scored rollup; "
                + "re-triage, never silently shrink.");
        }
    }

    /// <summary>
    /// The scores-raw rows that form the realised draw, after D5's filters —
    /// split from the two kinds of re-flight row step 1 removes. Make-ups
    /// (OriginalRoundNo ≠ RoundNo, ReFlightNo = 0) are destination-bearing;
    /// they stay out of the draw but are COLLECTED so the replay can open each
    /// one's entry after the originals. Same-round
    /// re-flight rows (ReFlightNo = 1, OriginalRoundNo = RoundNo) replay as one
    /// appended group per original group. Any other re-flight shape fails
    /// loudly: it is never defaulted.
    /// </summary>
    private static (List<ScoresRow> Kept, List<ScoresRow> MakeUpRows, List<ScoresRow> SameRoundReflightRows, List<ScoresRow> DummyRows)
        DeriveDrawRows(GliderscoreFixture fixture)
    {
        var makeUpRows = new List<ScoresRow>();
        var dummyRows = new List<ScoresRow>();
        var sameRoundRows = new List<ScoresRow>();
        var rows = new List<ScoresRow>();

        foreach (var row in fixture.ScoresRaw.Rows)
        {
            if (row.ReFlightNo > 1)
            {
                throw new NotSupportedException(
                    $"Fixture '{fixture.Slug}': task {row.TaskNo} round {row.RoundNo} group {row.GroupNo} pilot {row.PilotNo} "
                    + $"carries ReFlightNo {row.ReFlightNo}; only a first re-flight (ReFlightNo 1) is modelled.");
            }

            if (row.ReFlightNo == 1)
            {
                if (row.OriginalRoundNo != row.RoundNo)
                {
                    throw new NotSupportedException(
                        $"Fixture '{fixture.Slug}': task {row.TaskNo} round {row.RoundNo} group {row.GroupNo} pilot {row.PilotNo} "
                        + $"is a re-flight row with OriginalRoundNo {row.OriginalRoundNo} ≠ RoundNo — a re-flight that counts "
                        + "for another round is a make-up row (ReFlightNo 0).");
                }

                sameRoundRows.Add(row);
            }
            else if (row.OriginalRoundNo != row.RoundNo)
            {
                makeUpRows.Add(row);
            }
            else
            {
                rows.Add(row);
            }
        }

        // A make-up whose pilot also has a regular row for that original round and
        // task is a dummy flight: GliderScore has no dummy concept and stored the
        // flyer's flight as a second row against the flyer.
        dummyRows.AddRange(makeUpRows.Where(makeUp => rows.Exists(r =>
            r.PilotNo == makeUp.PilotNo && r.TaskNo == makeUp.TaskNo && r.RoundNo == makeUp.OriginalRoundNo)));
        makeUpRows.RemoveAll(dummyRows.Contains);

        // Step 2 — phantom repeats (GS phantom groups, f3j-international R1/G5):
        // a pilot twice in one task-round keeps the row whose oracle
        // NormalisedScore is highest for that (pilot, original round) — GS's
        // best-per-original-round aggregation, which is what makes the phantom
        // neutral.
        var kept = new List<ScoresRow>();

        foreach (var group in rows.GroupBy(r => (r.TaskNo, r.RoundNo, r.PilotNo)))
        {
            kept.Add(group.Count() == 1
                ? group.First()
                : group.OrderByDescending(row => OracleNormalisedScore(fixture, row)).First());
        }

        // Step 3 — the survivor set must partition cleanly; anything else is a
        // derivation bug and fails loudly here rather than as a score diff.
        var duplicated = kept
            .GroupBy(r => (r.TaskNo, r.RoundNo, r.PilotNo))
            .FirstOrDefault(g => g.Count() > 1);

        if (duplicated is not null)
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': draw derivation failed — pilot {duplicated.Key.PilotNo} still appears "
                + $"{duplicated.Count()} times in task {duplicated.Key.TaskNo} round {duplicated.Key.RoundNo} after deduplication.");
        }

        return (kept, makeUpRows, sameRoundRows, dummyRows);
    }

    /// <summary>One whole-group re-flight in the same task-round: its members in SeqNo order and the pilots the registry declares entitled.</summary>
    private sealed record SameRoundReflightGroup(
        int TaskNo, int RoundNo, int GroupNo, IReadOnlyList<ScoresRow> Rows, IReadOnlySet<long> EntitledPilotNos);

    /// <summary>"Dummy A", "Dummy B"... in the group's dummy rows' SeqNo order.</summary>
    private static string DummyLabelOf(ScoresRow row, List<ScoresRow> dummyRows) =>
        $"Dummy {(char)('A' + dummyRows
            .Where(r => r.TaskNo == row.TaskNo && r.RoundNo == row.RoundNo && r.GroupNo == row.GroupNo)
            .OrderBy(r => r.SeqNo).ThenBy(r => r.PilotNo).ToList().IndexOf(row))}";

    private static ReplaySlotKey SlotOf(ScoresRow row) =>
        new(row.TaskNo, row.RoundNo, row.GroupNo, row.ReFlightNo, row.PilotNo);

    /// <summary>
    /// A registry synthetic-slot kind for one fixture with its task resolved: a
    /// slot without a task is the sole task of a single-task fixture and fails
    /// loudly in a multi-task one, where it could not say which task-round it
    /// belongs to.
    /// </summary>
    internal static List<(int TaskNo, int RoundNo, int GroupNo, long PilotNo)> SyntheticSlotsOf(
        IReadOnlyList<(int? TaskNo, int RoundNo, int GroupNo, long PilotNo)> slots,
        GliderscoreFixture fixture,
        List<int> taskNosAscending,
        string kind) =>
        [.. slots.Select(slot =>
        {
            if (slot.TaskNo is { } declared)
            {
                return (declared, slot.RoundNo, slot.GroupNo, slot.PilotNo);
            }

            if (taskNosAscending.Count > 1)
            {
                throw new InvalidOperationException(
                    $"Fixture '{fixture.Slug}': replay.syntheticSlots.{kind} slot (round {slot.RoundNo}, group {slot.GroupNo}, "
                    + $"pilot {slot.PilotNo}) names no taskNo, but the fixture flies {taskNosAscending.Count} tasks per round — "
                    + "name the GliderScore TaskNo (field taskNo).");
            }

            return (taskNosAscending[0], slot.RoundNo, slot.GroupNo, slot.PilotNo);
        })];

    /// <summary>
    /// Pairs every same-round re-flight group in the rows with its registry
    /// declaration (replay.sameRoundReflights): entitlement is never inferred,
    /// because GliderScore's rows say who re-flew, not who was entitled. A
    /// missing declaration, a declared pilot outside the group, a declaration
    /// naming no re-flight rows, or a task whose class rule is silent on the
    /// role in use (UndefinedRequiresRuling) fails loudly naming the group.
    /// </summary>
    private static List<SameRoundReflightGroup> RequireSameRoundReflightDeclarations(
        GliderscoreFixture fixture,
        ClassDefinition definition,
        List<int> taskNosAscending,
        IReadOnlyList<ScoresRow> sameRoundRows,
        IReadOnlyList<(int TaskNo, int RoundNo, int GroupNo, IReadOnlyList<long> EntitledPilotNos)> declarations)
    {
        var phaseDefinition = definition.Phases[0];
        var groups = new List<SameRoundReflightGroup>();

        foreach (var group in sameRoundRows
            .GroupBy(r => (r.TaskNo, r.RoundNo, r.GroupNo))
            .OrderBy(g => g.Key.TaskNo).ThenBy(g => g.Key.RoundNo).ThenBy(g => g.Key.GroupNo))
        {
            var (taskNo, roundNo, groupNo) = group.Key;
            var where = $"task {taskNo} round {roundNo} group {groupNo}";
            var declaration = declarations.FirstOrDefault(d => d.TaskNo == taskNo && d.RoundNo == roundNo && d.GroupNo == groupNo);

            if (declaration.EntitledPilotNos is null)
            {
                throw new InvalidOperationException(
                    $"Fixture '{fixture.Slug}': same-round re-flight group ({where}) has no replay.sameRoundReflights "
                    + "declaration in corpus-registry.json — GliderScore's rows say who re-flew, not who was entitled, "
                    + "so entitlement is never inferred.");
            }

            var rows = group.OrderBy(r => r.SeqNo).ToList();
            var members = rows.Select(r => r.PilotNo).ToHashSet();
            var outsider = declaration.EntitledPilotNos.FirstOrDefault(p => !members.Contains(p), -1);

            if (outsider != -1)
            {
                throw new InvalidOperationException(
                    $"Fixture '{fixture.Slug}': replay.sameRoundReflights ({where}) names entitled pilot {outsider}, "
                    + "who is not in that re-flight group.");
            }

            var entitled = declaration.EntitledPilotNos.ToHashSet();
            var position = taskNosAscending.IndexOf(taskNo);
            var taskDefinition = phaseDefinition.Tasks.Length == taskNosAscending.Count
                ? phaseDefinition.Tasks[position]
                : phaseDefinition.Tasks.Single(t => t.Code == (TaskByRound(fixture).GetValueOrDefault(roundNo) ?? t.Code));
            var rule = taskDefinition.Reflight ?? definition.Reflight;

            if (entitled.Count > 0 && rule.EntitledScores == ReflightSelection.UndefinedRequiresRuling
                || rows.Count > entitled.Count && rule.OthersScore == ReflightSelection.UndefinedRequiresRuling)
            {
                throw new NotSupportedException(
                    $"Fixture '{fixture.Slug}': same-round re-flight group ({where}) is in task '{taskDefinition.Code}', whose "
                    + "class rule is UndefinedRequiresRuling for the role in use — a re-flight ruling is out of scope for the replay.");
            }

            groups.Add(new SameRoundReflightGroup(taskNo, roundNo, groupNo, rows, entitled));
        }

        var unused = declarations.FirstOrDefault(d => d.EntitledPilotNos is not null
            && !groups.Exists(g => g.TaskNo == d.TaskNo && g.RoundNo == d.RoundNo && g.GroupNo == d.GroupNo));

        if (unused.EntitledPilotNos is not null)
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': replay.sameRoundReflights declares task {unused.TaskNo} round {unused.RoundNo} "
                + $"group {unused.GroupNo}, but the fixture has no re-flight rows there.");
        }

        return groups;
    }

    /// <summary>
    /// Oracle lookup for D5 step 2, keyed exactly as expected-scores.json's
    /// keyFormat states: {"TaskNo"}/{"RoundNo"}/{"GroupNo"}/{"ReFlightNo"}/{"PilotNo"}
    /// — RoundNo, NOT OriginalRoundNo (reflight-aggregate-destination.md WI-4,
    /// trap 1: the oracle is RoundNo-keyed; the old OriginalRoundNo key was
    /// harmless while the rows seen here all had OriginalRoundNo == RoundNo,
    /// and fatal once make-up rows replay). A missing oracle cell ranks lowest
    /// rather than throwing — deduplication needs an ordering, not a verdict.
    /// </summary>
    private static decimal OracleNormalisedScore(GliderscoreFixture fixture, ScoresRow row) =>
        fixture.ExpectedScores.Scores.TryGetValue(
                $"{row.TaskNo}/{row.RoundNo}/{row.GroupNo}/{row.ReFlightNo}/{row.PilotNo}",
                out var cell)
            ? cell.NormalisedScore
            : 0m;

    // ---------------------------------------------------------- D4 capture

    // WI-4 — the infraction type f3k-sample-comp's class definition declares
    // for its Scores.Penalty column (post-sum per-pilot competition penalty).
    // kanban/completed/literal-record-f3k-sample-comp.md WI-1 — widened private → internal so the literal-record steps can record penalties.
    internal const string CompetitionPenaltyInfractionType = "competitionPenalty";

    /// <summary>The infraction a penalty row on <paramref name="taskNo"/> records: the pair's mapped one, else the harness's GS-mirrored type.</summary>
    internal static string PenaltyInfractionFor(IReadOnlyDictionary<int, string> mapByTask, int taskNo) =>
        mapByTask.TryGetValue(taskNo, out var infraction) ? infraction : CompetitionPenaltyInfractionType;

    internal const string DiscretionaryPenaltyReason = "recorded in GliderScore; reason not stored";

    /// <summary>Whether the seed class declares the infraction a penalty row on its task would record.</summary>
    internal static bool IsDeclaredPenalty(
        ScoresRow penaltyRow,
        IReadOnlyDictionary<int, string> mapByTask,
        IReadOnlySet<string> declaredInfractions) =>
        declaredInfractions.Contains(PenaltyInfractionFor(mapByTask, penaltyRow.TaskNo));

    /// <summary>
    /// One decoded slot value: the metric it is captured under, its value in
    /// seconds, and WHICH flight of the entry carries it (1-based, slot order).
    /// The duration family yields only flight 1; F3K's packed columns become
    /// flights 1..n in ScrArr order; F5K's Flight1..4 strings become one
    /// capture per declared metric per flight.
    /// FlagValue — f5k-fixture-from-server-db.md WI-3: the corpus's first
    /// Flag-kind captures (F5K's landedInPilotArea / landedOnField /
    /// overflewLandingWindow). Null for the number captures every earlier map
    /// emits; Entry.CaptureMeasurement refuses a Number value on a Flag metric
    /// and vice versa, so the two shapes cannot be confused.
    /// Instrument — f5j-christchurch-parallel-run-witness.md WI-2: the
    /// declared tape a reading was read on, carried through to
    /// CaptureMeasurement's optional Instrument parameter. Null is the
    /// distance path, exactly as before (parity and unmapped pairs).
    /// </summary>
    internal sealed record SlotCapture(string Metric, decimal Value, int Flight, bool? FlagValue = null, string? Instrument = null)
    {
        /// <summary>A Flag-metric capture; Value is unused and 0.</summary>
        public static SlotCapture Flag(string metric, bool value, int flight) =>
            new(metric, 0m, flight, value);
    }

    /// <summary>The (metric, value, flight) triples this row contributes, or null.
    /// <paramref name="captureGateDefinition"/> is the PUBLISHED definition whose
    /// declared metrics gate the captures (WI-1 item 3: the seed class in
    /// parallel-run mode, the fixture's own definition on the parity path).
    /// <paramref name="landingInstrument"/> names the declared tape a
    /// landingDistance reading was read on (f5j-christchurch-parallel-run-
    /// witness.md WI-2, parallel-run only for the mapped fixture); null keeps
    /// the distance path.</summary>
    internal static List<SlotCapture>? CaptureInputs(
        GliderscoreFixture fixture, ClassDefinition captureGateDefinition, ScoresRow row, string? landingInstrument = null)
    {
        if (fixture.Competition.Identity.GsCompClass == "F3K")
        {
            return CaptureF3KInputs(fixture, captureGateDefinition, row);
        }

        if (fixture.Competition.Identity.GsCompClass == "F3B")
        {
            return CaptureF3BInputs(fixture, captureGateDefinition, row, landingInstrument);
        }

        return IsF5KFamily(fixture)
            ? CaptureF5KInputs(fixture, captureGateDefinition, row)
            : CaptureDurationInputs(fixture, captureGateDefinition, row, landingInstrument);
    }

    /// <summary>
    /// The F5K family — GsCompClass "F5K" plus the server-path CompType spellings
    /// ("F5K2024"): everything the class family shares is the Flight1..4 capture
    /// shape, and no existing class name starts with F5K except this family.
    /// </summary>
    private static bool IsF5KFamily(GliderscoreFixture fixture) =>
        fixture.Competition.Identity.GsCompClass.StartsWith("F5K", StringComparison.Ordinal);

    /// <summary>
    /// <para>
    /// Duration family (WI-3 capture map). A row counts as flown iff it
    /// carries a packed-mmss flight time — verified for every duration fixture
    /// so far that non-flown rows are all-zero across every Scores column.
    /// For a flown slot the two columns f3j-international's score terms READ
    /// are captured even when zero: FlightInterpreter throws on a score-term
    /// metric that was never measured, and a zero landing / zero deduction is
    /// an observed fact of the flight, not missing data. D4's "only non-zero
    /// inputs" letter gives way here; its intent (placeholders stay
    /// flight-less, nothing is manufactured) does not.
    /// </para>
    /// <para>
    ///   flightTime           — Time1Mins decoded Fix-style ("500.0" = 300 s,
    ///                          Handoff §3); captured when non-zero.
    ///   landingDistance      — metres; ALWAYS captured for a flown slot. The
    ///                          class lookup scores a zero as zero (GS's
    ///                          exact-match miss on the empty distance).
    ///   lateLandingDeduction — Scores.FlightScoreDeduction payload points;
    ///                          ALWAYS captured for a flown slot. durFlightPenalty=1
    ///                          selects GS's late-landing scheme, under which
    ///                          the payload is subtracted from RawScore
    ///                          pre-normalisation — expressed in the class
    ///                          definition as a −1 rate term over this metric.
    /// Laps is ignored (trap 6); Time2* would mean two timekeepers (trap 5).
    /// </para>
    /// <para>
    /// WI-1 item 3 — the declared-metrics gate reads the PUBLISHED definition
    /// (the seed class in parallel-run mode): a metric the seed does not
    /// declare is not captured, even when the fixture's own definition would
    /// have (the engine refuses a capture of an undeclared metric); a metric
    /// the seed declares that the fixture data never records is NOT captured
    /// either — its absence resolves through the seed's declared
    /// whenNotRecorded values at scoring time, never through a
    /// harness-fabricated measurement.
    /// </para>
    /// </summary>
    private static List<SlotCapture>? CaptureDurationInputs(
        GliderscoreFixture fixture,
        ClassDefinition captureGateDefinition,
        ScoresRow row,
        string? landingInstrument = null,
        bool? flown = null)
    {
        var dur = DurFamilyRow.Of(fixture.Competition)
            ?? throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': no Dur family row — not a duration-family fixture.");

        if (dur.DurNumberOfTimekeepers != 1)
        {
            throw new NotSupportedException(
                $"Fixture '{fixture.Slug}': durNumberOfTimekeepers = {dur.DurNumberOfTimekeepers}. Two-timekeeper "
                + "fixtures are not supported by the harness yet (index.md 'Still open'; story trap 5).");
        }

        if (!(flown ?? row.Time1Mins > 0m))
        {
            return null;
        }

        // Only metrics the PUBLISHED definition declares may be captured —
        // the earlier fixtures declare no deduction column, so their flown
        // slots keep the two-capture shape.
        var declared = captureGateDefinition.Phases
            .SelectMany(p => p.Tasks)
            .SelectMany(t => t.Metrics)
            .Select(m => m.Name)
            .ToHashSet();

        var captures = new List<SlotCapture>();

        if (declared.Contains("flightTime"))
        {
            captures.Add(new SlotCapture("flightTime", DecodePackedMinutesSeconds(row.Time1Mins), Flight: 1));
        }

        if (declared.Contains("landingDistance"))
        {
            // f5j-christchurch-parallel-run-witness.md WI-2 item 4 — where
            // landingInstrument is set (parallel-run only for the mapped
            // fixture) row.Landing is submitted AS RECORDED naming that tape,
            // including 0 for the off-the-tape reading: no decoding, mapping,
            // interpolation, fallback, fabricated metres or second conversion.
            // Null keeps the distance path, exactly as before.
            captures.Add(new SlotCapture("landingDistance", row.Landing, Flight: 1, Instrument: landingInstrument));
        }

        if (declared.Contains("lateLandingDeduction"))
        {
            captures.Add(new SlotCapture("lateLandingDeduction", row.FlightScoreDeduction, Flight: 1));
        }

        // nz-fixture-replay-scenarios.md D5 item 5 — F5J's height term. For an
        // F5J fixture Scores.FlightScoreDeduction carries the launch HEIGHT in
        // metres (story trap 5: idx=3, NOT a deduction payload), and the F5J
        // class definitions (D3) declare it as the `launchHeight` metric their
        // piecewise score term reads. The mutual exclusion with the
        // lateLandingDeduction arm above is by DEFINITION CONTENT, not by
        // driver branching: the F5J definitions declare launchHeight, the f3j
        // fixtures declare lateLandingDeduction — never both (trap 5: never
        // author lateLandingDeduction for an F5J fixture). Same Flight: 1 arm
        // shape as its siblings.
        if (declared.Contains("launchHeight"))
        {
            captures.Add(new SlotCapture("launchHeight", row.FlightScoreDeduction, Flight: 1));
        }

        // On an F5J fixture GS's FlightScoreDeduction column holds the start
        // height. A flown row with a positive height captures startHeight, which
        // satisfies the recordedness gate (5.5.11.7 e: a flight without a recorded
        // start height is cancelled and scores zero). A zero height captures
        // nothing, so the flight stays flown but is cancelled. The seed declares
        // startHeight and the GS-mirrored definition declares launchHeight, never
        // both, so the two arms never fire together.
        if (declared.Contains("startHeight") && row.FlightScoreDeduction > 0m)
        {
            captures.Add(new SlotCapture("startHeight", row.FlightScoreDeduction, Flight: 1));
        }

        return captures;
    }

    // -------------------------------------------------------- F3B capture map

    /// <summary>
    /// <para>
    /// The F3B capture map, PER GS TASK CODE (TaskNo 1 Duration, 2 Distance,
    /// 3 Speed). A FLOWN row — Updated = True — captures its zero as a flown
    /// zero, because GliderScore scores a zero-leg Distance attempt or a
    /// zero-time Duration flight as a valid result of 0, and a flight-less
    /// entry would leave the group short of its valid results; a row not flown
    /// stays flight-less.
    /// </para>
    /// <para>
    ///   Duration — the duration family's packed time plus landing metres.
    ///   Distance — Laps captured as legs.
    ///   Speed    — courseTime, taken from GliderScore's own stored raw in
    ///              expected-scores.json: the one place the answer key is read
    ///              as input. Two timekeepers is GliderScore's own option and
    ///              its stored raw is its averaged result, so the Speed raw
    ///              column compares GliderScore with itself and the comparison
    ///              tests scoring, not timekeeping. A Speed row with no
    ///              positive time stays flight-less: the class rejects a
    ///              captured 0.
    /// </para>
    /// </summary>
    private static List<SlotCapture>? CaptureF3BInputs(
        GliderscoreFixture fixture, ClassDefinition captureGateDefinition, ScoresRow row, string? landingInstrument)
    {
        var flown = string.Equals(row.Updated, "True", StringComparison.OrdinalIgnoreCase);

        return row.TaskNo switch
        {
            1 => CaptureDurationInputs(fixture, captureGateDefinition, row, landingInstrument, flown),
            2 => CaptureDistanceInputs(fixture, captureGateDefinition, row, flown),
            3 => CaptureSpeedInputs(fixture, captureGateDefinition, row, flown),
            _ => throw new NotSupportedException(
                $"Fixture '{fixture.Slug}': GliderScore TaskNo {row.TaskNo} is not in the F3B capture map (1 Duration, 2 Distance, 3 Speed)."),
        };
    }

    private static List<SlotCapture>? CaptureDistanceInputs(
        GliderscoreFixture fixture, ClassDefinition captureGateDefinition, ScoresRow row, bool flown)
    {
        RequireDeclared(fixture, captureGateDefinition, "legs", "Distance");

        return flown ? [new SlotCapture("legs", row.Laps, Flight: 1)] : null;
    }

    private static List<SlotCapture>? CaptureSpeedInputs(
        GliderscoreFixture fixture, ClassDefinition captureGateDefinition, ScoresRow row, bool flown)
    {
        var spd = fixture.Competition.FamilyRows.Spd
            ?? throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': no Spd family row — the Speed timekeeper count is unknown.");

        if (spd.SpdNumberOfTimekeepers is not (1 or 2))
        {
            throw new NotSupportedException(
                $"Fixture '{fixture.Slug}': spdNumberOfTimekeepers = {spd.SpdNumberOfTimekeepers}. Only one or two "
                + "timekeepers are modelled for Speed.");
        }

        RequireDeclared(fixture, captureGateDefinition, "courseTime", "Speed");

        if (!flown)
        {
            return null;
        }

        var key = $"{row.TaskNo}/{row.RoundNo}/{row.GroupNo}/{row.ReFlightNo}/{row.PilotNo}";
        var stored = fixture.ExpectedScores.Scores.GetValueOrDefault(key)
            ?? throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': Speed row {key} has no oracle cell to read GliderScore's stored raw time from.");

        return stored.RawScore > 0m ? [new SlotCapture("courseTime", stored.RawScore, Flight: 1)] : null;
    }

    private static void RequireDeclared(
        GliderscoreFixture fixture, ClassDefinition captureGateDefinition, string metric, string task)
    {
        var declared = captureGateDefinition.Phases
            .SelectMany(p => p.Tasks)
            .SelectMany(t => t.Metrics)
            .Any(m => m.Name == metric);

        if (!declared)
        {
            throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': the published class definition declares no '{metric}' metric, which the F3B {task} capture needs.");
        }
    }

    // ------------------------------------------------------- F3K capture map

    /// <summary>
    /// <para>
    /// The per-round GS task schedule (WI-4; f5k-fixture-from-server-db.md WI-3
    /// widens it to the F5K family): F3KTaskByRound's / F5KTaskandRefHeightByRound's
    /// round → task code. Empty for every non-catalogue fixture — their phases
    /// are FixedSequence over one task and prescribe a null TaskRef.
    /// </para>
    /// <para>
    /// The F5K arm also guards the per-round NLH (RefHeight): every row must
    /// equal the class definition's nlh parameter default. All ten rows are 60
    /// in f5k-ni-round-2 = the default, so no per-round binding is needed (the
    /// authored definition carries nlh=60 and provenance records that); a
    /// fixture whose NLH varies per round is a loud widening gate here, not a
    /// silent mis-score — the NLH is the origin of every launch band in the
    /// class, so a divergent round would re-price every flight in it.
    /// </para>
    /// </summary>
    // kanban/completed/literal-record-f3k-sample-comp.md WI-1 — widened private → internal so the literal-record Given prescribes the same schedule.
    internal static IReadOnlyDictionary<int, string> TaskByRound(GliderscoreFixture fixture)
    {
        if (IsF5KFamily(fixture))
        {
            var rows = fixture.Competition.ScheduleTables?.F5KTaskAndRefHeightByRound?.Rows
                ?? throw new InvalidOperationException(
                    $"Fixture '{fixture.Slug}': GsCompClass '{fixture.Competition.Identity.GsCompClass}' but competition.json "
                    + "carries no scheduleTables.F5KTaskandRefHeightByRound — an F5K fixture must name its per-round task and NLH.");

            var nlhDefault = fixture.Definition.Parameters.FirstOrDefault(p => p.Name == "nlh")?.DefaultValue?.Number
                ?? throw new InvalidOperationException(
                    $"Fixture '{fixture.Slug}': the F5K schedule's per-round NLH has no definition default to be guarded against "
                    + "(no Number default on a parameter named 'nlh').");

            foreach (var row in rows)
            {
                if (row.RefHeight != nlhDefault)
                {
                    throw new NotSupportedException(
                        $"Fixture '{fixture.Slug}': round {row.RoundNo} sets RefHeight {row.RefHeight} against the definition's "
                        + $"nlh default {nlhDefault}. A per-round NLH binding (BindParameter, like the f3j-international "
                        + "targetTime precedent) must be authored before this fixture can replay.");
                }
            }

            return rows.ToDictionary(r => r.RoundNo, r => r.Task);
        }

        return fixture.Competition.ScheduleTables?.F3KTaskByRound?.Rows.ToDictionary(r => r.RoundNo, r => r.Task)
            ?? [];
    }

    /// <summary>
    /// <para>
    /// The F3K slot-column capture map, PER GS TASK CODE (trap 6). GS packs up
    /// to seven inputs into one Scores row — ScrArr(0..6) = Laps, Time1Mins,
    /// Time1Secs, Time2Mins, Time2Secs, Landing, FlightScoreDeduction
    /// (arithmetic story, F3K section) — and CalcRawScoreF3K reads a
    /// task-specific PREFIX as flight times, each mmss-decoded. The map below
    /// was derived from that Select Case and PROVEN against expected-scores.json
    /// before this harness trusted it: replaying decode → per-task cap /
    /// ladder-clamp → sum reproduces all 90 oracle RawScore cells exactly.
    /// </para>
    /// <para>
    ///   G    'Best5 2:00max' — five time slots, each clamped at 120 s;
    ///   A(1) 'L1 5max in 10m' — the Laps slot alone (packed), clamped at 300 s;
    ///   F    'Best3 3:00max' — three time slots, each clamped at 180 s;
    ///   D    'Ladder (Not FAI)' — ALL SEVEN slots positionally clamped at the
    ///        ladder targets 30/45/60/75/90/105/120 s (the landing-distance and
    ///        deduction slots count as flight times here — provenance; pilot
    ///        13 R4: Landing 145→105, Deduction 200→120);
    ///   C(3) 'AllUp 3:00*5' — five time slots, each clamped at 180 s;
    ///   X    'NoTaskSet' — placeholder rounds 6–9, nothing ever captured.
    /// </para>
    /// <para>
    /// nz-fixture-replay-scenarios.md D5 item 2 widens the map to the full
    /// 16-code catalogue the NZ fixtures' schedules name (story Verified
    /// ground truth, "F3K task catalogue" — proven cell-exact, 417/417 across
    /// comps 17 and 54; the VB source is not available on this machine, so the
    /// committed oracles are the proof of record and new-code task names are
    /// neutral descriptions, not GS's unverified strings):
    ///   A(2) — one flight from the Laps slot (packed), capped at 300 s;
    ///   B(1), B(2), D(1) — two slots (Laps, Time1Mins), UNCAPPED sum
    ///        (witnessed above would-be caps: B(1) 182, D(1) 300 — trap 4);
    ///   C(1) — three slots, each clamped at 180 s (the cap never bites this
    ///        data; AllUp-family convention, noted per trap 4);
    ///   E(1), I, J, M — three slots, uncapped sums (witnessed: E(1) 277.5,
    ///        I 200, M 309.8 — trap 4);
    ///   E    — five slots, uncapped sum (old E, no 2024 window reduction);
    ///   K    — five slots POSITIONALLY clamped at 60/90/120/150/180 (comp 17
    ///        P81 R1 slots [47,49,43,0,180] → 319); zero slots KEEP their seat
    ///        (D5 item 4 — see the capture policy below);
    ///   H    — four slots sorted DESCENDING, then positionally clamped at
    ///        240/180/120/60 (comp 17 R5 P76 slots [221,60,120,166] → sorted
    ///        [221,166,120,60] → 567; D5 item 3 — see the capture policy);
    ///   L    — one flight from the Laps slot (packed), uncapped.
    /// </para>
    /// <para>
    /// GS's working-window reduction (1 s per flown flight, D5) and its
    /// violation-zeroing are NOT expressible in our timing model — but they
    /// never bite this fixture's recorded data: every recorded slot set fits
    /// inside its reduced window with margin, so no cell needs ledgering.
    /// </para>
    /// </summary>
    // kanban/completed/literal-record-f3k-sample-comp.md WI-1 — widened private → internal so the literal-record steps resolve the same slot columns.
    internal static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> F3KSlotMap =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["G"] = ["Laps", "Time1Mins", "Time1Secs", "Time2Mins", "Time2Secs"],
            ["A(1)"] = ["Laps"],
            ["A(2)"] = ["Laps"],
            ["L"] = ["Laps"],
            ["B(1)"] = ["Laps", "Time1Mins"],
            ["B(2)"] = ["Laps", "Time1Mins"],
            ["D(1)"] = ["Laps", "Time1Mins"],
            ["F"] = ["Laps", "Time1Mins", "Time1Secs"],
            ["C(1)"] = ["Laps", "Time1Mins", "Time1Secs"],
            ["E(1)"] = ["Laps", "Time1Mins", "Time1Secs"],
            ["I"] = ["Laps", "Time1Mins", "Time1Secs"],
            ["J"] = ["Laps", "Time1Mins", "Time1Secs"],
            ["M"] = ["Laps", "Time1Mins", "Time1Secs"],
            ["E"] = ["Laps", "Time1Mins", "Time1Secs", "Time2Mins", "Time2Secs"],
            ["K"] = ["Laps", "Time1Mins", "Time1Secs", "Time2Mins", "Time2Secs"],
            ["H"] = ["Laps", "Time1Mins", "Time1Secs", "Time2Mins"],
            ["D"] = [
                "Laps", "Time1Mins", "Time1Secs", "Time2Mins", "Time2Secs",
                "Landing", "FlightScoreDeduction"],
            ["C(3)"] = ["Laps", "Time1Mins", "Time1Secs", "Time2Mins", "Time2Secs"],
            ["X"] = [],
        };

    internal static List<SlotCapture>? CaptureF3KInputs(
        GliderscoreFixture fixture, ClassDefinition captureGateDefinition, ScoresRow row)
    {
        var taskByRound = TaskByRound(fixture);
        var taskCode = taskByRound.GetValueOrDefault(row.RoundNo)
            ?? throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': F3K schedule names no task for round {row.RoundNo}.");

        if (!F3KSlotMap.ContainsKey(taskCode))
        {
            throw new NotSupportedException(
                $"Fixture '{fixture.Slug}': round {row.RoundNo} names GS task '{taskCode}', which is not in "
                + "the F3K slot-column capture map — widen F3KSlotMap with its CalcRawScoreF3K semantics first.");
        }

        // nz-fixture-replay-scenarios.md D5 items 3 and 4 — two codes carry a
        // proven slot discipline beyond the plain skip-zeros walk, each SPIKE-
        // PROVEN against the engine before adoption:
        //   K (D5 item 4) — capture ALL FIVE slots, zeros included. K pairs
        //     targets to SLOT positions (exactlyN 5, InOrder 60/90/120/150/180),
        //     and comp 17 witnesses one interior gap (R1 P89, slots
        //     [47,49,43,0,180] → GS raw 319): a skipped zero would shift every
        //     later flight onto the wrong rung. Spike: the engine accepts a
        //     zero flightTime flight and exactlyN selection scores it
        //     min(0, target) = 0 with positional alignment intact. An all-zero
        //     K row stays flight-less (D4 cell 0). Scoped to K ONLY — D keeps
        //     its prefix-shaped discipline (trap 7).
        //   H (D5 item 3) — decode the four slots, keep the non-zero values,
        //     sort them DESCENDING, then assign flights. GS sorts then clamps
        //     positionally against the descending targets 240/180/120/60
        //     (44/44; comp 17 R5 P76 slots [221,60,120,166] → sorted
        //     [221,166,120,60] → 567). Spike: exactlyN selection with FEWER
        //     flights than its count pairs in order against the leading
        //     targets without throwing, so H rows whose zero slots drop out
        //     replay cleanly.
        // Every other code keeps the plain walk below: zeros contribute
        // nothing under `all`/`last` selection, and the only exactlyN code it
        // serves is D, whose recorded rows are all prefix-shaped.
        return taskCode switch
        {
            "K" => CaptureKSlotsInSlotOrder(row, F3KSlotMap[taskCode]),
            "H" => CaptureHSlotsSortedDescending(row, F3KSlotMap[taskCode]),
            "E" or "E(1)" when DeclaresTargetTime(captureGateDefinition, taskCode) =>
                CapturePokerSlots(row, F3KSlotMap[taskCode]),
            _ => CaptureSlotsSkippingZeros(fixture, row, taskCode, F3KSlotMap[taskCode]),
        };
    }

    private static bool DeclaresTargetTime(ClassDefinition definition, string taskCode) =>
        definition.Phases
            .SelectMany(p => p.Tasks)
            .Any(t => t.Code == taskCode && t.Metrics.Any(m => m.Name == "targetTime"));

    /// <summary>Poker: GS stores only an achieved slot, so each non-zero slot is one
    /// flight whose target and flight time are both the slot value.</summary>
    private static List<SlotCapture>? CapturePokerSlots(ScoresRow row, IReadOnlyList<string> slots)
    {
        var decoded = slots
            .Select(s => DecodePackedMinutesSeconds(ColumnValue(row, s)))
            .Where(v => v != 0m)
            .ToList();

        return decoded.Count == 0
            ? null
            : [.. decoded.SelectMany((value, index) => new[]
            {
                new SlotCapture("targetTime", value, Flight: index + 1),
                new SlotCapture("flightTime", value, Flight: index + 1),
            })];
    }

    /// <summary>Task K (nz-fixture-replay-scenarios.md D5 item 4): all five
    /// slots as flights, zeros included, in slot order — targets pair to SLOT
    /// positions. All-zero rows stay flight-less.</summary>
    private static List<SlotCapture>? CaptureKSlotsInSlotOrder(ScoresRow row, IReadOnlyList<string> slots)
    {
        var decoded = slots.Select(s => DecodePackedMinutesSeconds(ColumnValue(row, s))).ToList();

        return decoded.TrueForAll(v => v == 0m)
            ? null
            : [.. decoded.Select((value, index) => new SlotCapture("flightTime", value, Flight: index + 1))];
    }

    /// <summary>Task H (nz-fixture-replay-scenarios.md D5 item 3): the non-zero
    /// slot values sorted descending become flights 1..n — GS sorts then clamps
    /// positionally against its descending target ladder.</summary>
    private static List<SlotCapture>? CaptureHSlotsSortedDescending(ScoresRow row, IReadOnlyList<string> slots)
    {
        var decoded = slots
            .Select(s => DecodePackedMinutesSeconds(ColumnValue(row, s)))
            .Where(v => v != 0m)
            .OrderDescending()
            .ToList();

        return decoded.Count == 0
            ? null
            : [.. decoded.Select((value, index) => new SlotCapture("flightTime", value, Flight: index + 1))];
    }

    private static List<SlotCapture>? CaptureSlotsSkippingZeros(
        GliderscoreFixture fixture, ScoresRow row, string taskCode, IReadOnlyList<string> slots)
    {
        var captures = new List<SlotCapture>();
        var seenNonZero = false;
        var gapAfterNonZero = false;

        foreach (var i in Enumerable.Range(0, slots.Count))
        {
            var decoded = DecodePackedMinutesSeconds(ColumnValue(row, slots[i]));

            if (decoded == 0m)
            {
                // Task D pairs flights POSITIONALLY with descending ladder
                // targets (ExactlyNInOrder + targetValues): a skipped slot
                // BETWEEN flown ones would shift every later flight onto the
                // wrong rung. Fail loudly rather than mis-score — every
                // recorded row in this fixture is prefix-shaped.
                if (taskCode == "D" && seenNonZero)
                {
                    gapAfterNonZero = true;
                }

                continue;
            }

            if (gapAfterNonZero)
            {
                throw new InvalidOperationException(
                    $"Fixture '{fixture.Slug}': round {row.RoundNo} pilot {row.PilotNo} has an interior zero "
                    + $"in ladder task D's slots (slot {i} follows a gap) — positional targets would mispair.");
            }

            seenNonZero = true;
            captures.Add(new SlotCapture("flightTime", decoded, Flight: captures.Count + 1));
        }

        return captures.Count == 0 ? null : captures;
    }

    // kanban/completed/literal-record-f3k-sample-comp.md WI-3 — widened
    // private → internal so the literal-record self-check reads the same slot
    // columns as the driver's capture maps (the DecodePackedMinutesSeconds
    // precedent): one name → ScoresRow column mapping, never a second copy.
    internal static decimal ColumnValue(ScoresRow row, string column) => column switch
    {
        "Laps" => row.Laps,
        "Time1Mins" => row.Time1Mins,
        "Time1Secs" => row.Time1Secs,
        "Time2Mins" => row.Time2Mins,
        "Time2Secs" => row.Time2Secs,
        "Landing" => row.Landing,
        "FlightScoreDeduction" => row.FlightScoreDeduction,
        _ => throw new ArgumentOutOfRangeException(nameof(column), column, "Unknown F3K slot column."),
    };

    /// <summary>
    /// GS packed mmss.s decode with Fix-truncation toward zero
    /// (Scoring_MOD.vb GetTimeInSeconds via arithmetic story Handoff §3):
    /// seconds = Fix(v/100)·60 + (v − 100·Fix(v/100)). "500.0" → 300 s.
    /// </summary>
    // kanban/completed/literal-record-replay-scenarios.md WI-1 — widened private → internal so the literal-record steps share the one decode.
    internal static decimal DecodePackedMinutesSeconds(decimal packed)
    {
        var minutes = Math.Truncate(packed / 100m);

        return minutes * 60m + (packed - 100m * minutes);
    }

    // -------------------------------------------------------- F5K capture map

    /// <summary>
    /// <para>
    /// The F5K slot capture map, PER GS TASK CODE (f5k-fixture-from-server-db.md
    /// WI-3; trap 6 precedent). GS packs each launch of an F5K round into one
    /// structured Flight1..4 string on the Scores row, in THREE coexisting
    /// serialisations of the same shape across the 80 flight strings
    /// (provenance, derivation.flightStrings): 67 uppercase-keyed rows
    /// (FNO/FTM/TPT/HVA/HPT/NOF/NFP/LOT/LOP/LLN/LLP/OOF/MOS/HPN/SFY/SFP/FPT),
    /// 12 lowercase (fno/…), 1 legacy long-key row (FltNbr/MdlID/FltTim/MinSec/
    /// TimPts/HgtVal/HgtPts/NbrFlts/NbrFltsPlty/LdgOut/LdgOutPlty/LateLdg/
    /// LateLdgPlty/OutOfFld/MotorReStart/HitPerson/Sfty/SftyPlty/FltPts).
    /// DecodeF5KFlightString parses case-insensitively over both key layouts.
    /// </para>
    /// <para>
    /// What each capture feeds (the authored class definition's metrics):
    ///   flightTime            — FTM/FltTim, packed mmss (400 = 240 s, 47 = 47 s).
    ///                           Never pre-clamped: tasks A/D clamp to the
    ///                           assigned target themselves (bestN AnyOrder,
    ///                           rank-by-flightTime) and B/C carry per-flight
    ///                           caps — the engine owns the clamp, and grain 1
    ///                           composes POST-clamp scores.
    ///   launchAltitude        — HVA/HgtVal, peak metres; the piecewise launch
    ///                           bands integrate (hva − nlh), the below-NLH bonus
    ///                           guarded by flightTime ≥ 30 (5.5.10.4).
    ///   landedInPilotArea     — !(LOT/LdgOut): the witnessed landed-out row
    ///                           scores its −10 through the class's conditional.
    ///   landedOnField         — !(OOF/OutOfFld): the flight-zeroing flag
    ///                           (5.5.10.12 flight penalty b).
    ///   landedInLandingArea   — !(LOT || OOF): a class with a single Launch and
    ///                           Landing Area zeroes the flight on either tick.
    ///                           Each landing flag is captured only when the gate
    ///                           definition declares it.
    ///   overflewLandingWindow — LLN/LateLdg, the late-landing flag; never true
    ///                           here (its LLP payload is 0 on every row).
    /// </para>
    /// <para>
    /// NOF/NbrFlts is NOT a capture: it is task B's launch COUNT, handled by
    /// padding (CaptureF5BLastFlight). NFP/LOP/LLP/SFP are GS's own point
    /// payloads — the class definition recomputes each from the captured
    /// metrics, so reading them would bypass the engine this harness exists to
    /// exercise (the curation-time verification proved GS's own payloads
    /// identical to that recompute on all 80 flight strings / 30 scored cells).
    /// </para>
    /// </summary>
    private static List<SlotCapture>? CaptureF5KInputs(
        GliderscoreFixture fixture, ClassDefinition captureGateDefinition, ScoresRow row)
    {
        var declared = captureGateDefinition.Phases
            .SelectMany(phase => phase.Tasks)
            .SelectMany(task => task.Metrics)
            .Select(metric => metric.Name)
            .ToHashSet(StringComparer.Ordinal);

        var taskByRound = TaskByRound(fixture);
        var taskCode = taskByRound.GetValueOrDefault(row.RoundNo)
            ?? throw new InvalidOperationException(
                $"Fixture '{fixture.Slug}': F5K schedule names no task for round {row.RoundNo}.");

        var flights = new[] { row.Flight1, row.Flight2, row.Flight3, row.Flight4 }
            .Where(s => !string.IsNullOrEmpty(s))
            .Select(s => DecodeF5KFlightString(s!))
            .Where(IsFlownF5KSlot)
            .ToList();

        if (flights.Count == 0)
        {
            return null;   // flight-less stub row ⇒ NoResult ⇒ cell 0 (D4)
        }

        return taskCode switch
        {
            "B" => CaptureF5BLastFlight(fixture, row, flights, declared),
            "A" or "C" or "D" => [.. flights.SelectMany((flight, index) => F5KFlightCaptures(flight, index + 1, declared))],
            _ => throw new NotSupportedException(
                $"Fixture '{fixture.Slug}': round {row.RoundNo} names GS task '{taskCode}', which is not in the "
                + "F5K capture map (this comp's F5KData catalogue is A–D) — widen CaptureF5KInputs with its semantics first."),
        };
    }

    /// <summary>
    /// Task B stores only the COUNTED last flight; NOF/NbrFlts names how many
    /// launches were made (1/2/3 → the cumulative launch cost 0/−10/−20 the
    /// class definition reads off that flight's flight.sequence — see SeedF5K).
    /// The unknown earlier launches are padded as zero flights so the
    /// counted flight carries its true sequence number; they are never selected
    /// (last-flight task), so their zero metrics cannot score — the K-task
    /// spike (nz-fixture-replay-scenarios.md D5 item 4) proved the engine
    /// accepts zero-time flights.
    /// </summary>
    private static List<SlotCapture> CaptureF5BLastFlight(
        GliderscoreFixture fixture,
        ScoresRow row,
        List<Dictionary<string, string>> flights,
        IReadOnlySet<string> declared)
    {
        if (flights.Count != 1)
        {
            throw new NotSupportedException(
                $"Fixture '{fixture.Slug}': round {row.RoundNo} pilot {row.PilotNo} task B stores {flights.Count} flight "
                + "strings — GS stores only the counted last flight; a multi-flight B row is an unwitnessed shape.");
        }

        var launches = (int)F5KNumber(flights[0], "nof", "nbrflts", 1m);

        if (launches is < 1 or > 3)
        {
            throw new NotSupportedException(
                $"Fixture '{fixture.Slug}': round {row.RoundNo} pilot {row.PilotNo} task B names NOF={launches} — "
                + "outside the task's maxLaunches of 3.");
        }

        var captures = new List<SlotCapture>();

        foreach (var launch in Enumerable.Range(1, launches - 1))
        {
            captures.AddRange(F5KPlaceholderFlightCaptures(launch, declared));
        }

        captures.AddRange(F5KFlightCaptures(flights[0], launches, declared));

        return captures;
    }

    /// <summary>
    /// A known-but-unrecorded launch: task B's NOF says it happened, GS stored
    /// nothing about it. Zero metrics; never selected under the last-flight
    /// selection, so nothing can read them — they exist to hold the sequence
    /// numbers below the counted flight.
    /// </summary>
    private static IEnumerable<SlotCapture> F5KPlaceholderFlightCaptures(int sequence, IReadOnlySet<string> declared)
    {
        yield return new SlotCapture("flightTime", 0m, sequence);
        yield return new SlotCapture("launchAltitude", 0m, sequence);
        yield return SlotCapture.Flag("overflewLandingWindow", false, sequence);

        foreach (var landing in F5KLandingFlags(declared, outsidePilotArea: false, outOfField: false, sequence))
        {
            yield return landing;
        }
    }

    private static IEnumerable<SlotCapture> F5KFlightCaptures(
        IReadOnlyDictionary<string, string> flight, int sequence, IReadOnlySet<string> declared)
    {
        yield return new SlotCapture(
            "flightTime", DecodePackedMinutesSeconds(F5KNumber(flight, "ftm", "flttim")), sequence);
        yield return new SlotCapture("launchAltitude", F5KNumber(flight, "hva", "hgtval"), sequence);
        yield return SlotCapture.Flag("overflewLandingWindow", F5KFlag(flight, "lln", "lateldg"), sequence);

        foreach (var landing in F5KLandingFlags(
                     declared, F5KFlag(flight, "lot", "ldgout"), F5KFlag(flight, "oof", "outoffld"), sequence))
        {
            yield return landing;
        }
    }

    /// <summary>
    /// The landing flags the gate definition declares: the FAI shape keeps GS's
    /// two ticks apart (pilot area, field); a class with one Launch and Landing
    /// Area takes either tick as landing outside it.
    /// </summary>
    private static IEnumerable<SlotCapture> F5KLandingFlags(
        IReadOnlySet<string> declared, bool outsidePilotArea, bool outOfField, int sequence)
    {
        if (declared.Contains("landedInPilotArea"))
        {
            yield return SlotCapture.Flag("landedInPilotArea", !outsidePilotArea, sequence);
        }

        if (declared.Contains("landedOnField"))
        {
            yield return SlotCapture.Flag("landedOnField", !outOfField, sequence);
        }

        if (declared.Contains("landedInLandingArea"))
        {
            yield return SlotCapture.Flag("landedInLandingArea", !(outsidePilotArea || outOfField), sequence);
        }
    }

    // A slot with no time, no launch height and no landing tick holds no flight;
    // GliderScore keeps such slots as empty placeholders.
    private static bool IsFlownF5KSlot(IReadOnlyDictionary<string, string> flight) =>
        F5KNumber(flight, "ftm", "flttim") != 0m
        || F5KNumber(flight, "hva", "hgtval") != 0m
        || F5KFlag(flight, "lot", "ldgout")
        || F5KFlag(flight, "oof", "outoffld");

    /// <summary>
    /// One Flight1..4 string → case-insensitive key → raw value. The server's
    /// two key layouts collapse onto their lowercase form (FNO/fno and
    /// FltNbr → fno); empty values ("NOF=", "MID=") are dropped so the
    /// readers' defaults apply; GS's trailing separator is tolerated.
    /// </summary>
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "Format decoding: lowercases each F5K flight-string key so the server's two key layouts (FNO/fno, FltNbr→fno) collapse onto one case-insensitive token that this decode's own lowercase reader keys match; the tokens come from GliderScore's exported flight strings, the comparison is invariant by construction, and no security or casing-sensitive decision consumes the decoded keys.")]
    private static Dictionary<string, string> DecodeF5KFlightString(string flight)
    {
        var fields = new Dictionary<string, string>();

        foreach (var pair in flight.Split('&', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = pair.IndexOf('=', StringComparison.Ordinal);

            if (separator <= 0)
            {
                throw new InvalidOperationException($"Malformed F5K flight string segment '{pair}'.");
            }

            var value = pair[(separator + 1)..];

            if (value.Length > 0)
            {
                fields[pair[..separator].ToLowerInvariant()] = value;
            }
        }

        return fields;
    }

    /// <summary>First key present (current then legacy layout), parsed invariant; fallback when neither appears.</summary>
    private static decimal F5KNumber(
        IReadOnlyDictionary<string, string> flight, string key, string legacyKey, decimal fallback = 0m)
    {
        if (flight.TryGetValue(key, out var current))
        {
            return decimal.Parse(current, System.Globalization.CultureInfo.InvariantCulture);
        }

        return flight.TryGetValue(legacyKey, out var legacy)
            ? decimal.Parse(legacy, System.Globalization.CultureInfo.InvariantCulture)
            : fallback;
    }

    /// <summary>First key present (current then legacy layout) read as a GS boolean; absent = false.</summary>
    private static bool F5KFlag(IReadOnlyDictionary<string, string> flight, string key, string legacyKey)
    {
        if (!flight.TryGetValue(key, out var value))
        {
            flight.TryGetValue(legacyKey, out value);
        }

        return value?.Equals("true", StringComparison.OrdinalIgnoreCase) == true;
    }

    // ---------------------------------------------------------------- misc

    // should-level-minima-warn-dont-refuse.md WI-4 — every prescribe caller
    // must handle the WI-2 {value, warnings} envelope: a SHOULD-level minimum
    // prescribed through returns 200 carrying the value beside the warnings,
    // while empty advisories return the value bare. Unwrap the envelope here;
    // warnings on /prescribe-draw are retained in PrescribeWarnings (the
    // folded phase retains them too — the provenance the witness ledger
    // cites — but the harness keeps its own copy beside the command count).
    internal IReadOnlyList<Advisory> PrescribeWarnings => this.prescribeWarnings;
    private readonly List<Advisory> prescribeWarnings = [];

    private async Task<T> PostAsync<T>(string path, object command)
    {
        this.commandsIssued++;

        using var response = await client.PostAsJsonAsync(path, command, ApiClient.Options, cancellationToken: Xunit.TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Replay POST {path} returned {(int)response.StatusCode} {response.StatusCode}: {body}");
        }

        using var document = System.Text.Json.JsonDocument.Parse(body);
        if (document.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object
            && document.RootElement.TryGetProperty("warnings", out var warningsElement))
        {
            var warnings = System.Text.Json.JsonSerializer.Deserialize<IReadOnlyList<Advisory>>(
                warningsElement.GetRawText(), ApiClient.Options) ?? [];
            if (path == "/prescribe-draw" && warnings.Count > 0)
            {
                this.prescribeWarnings.AddRange(warnings);
            }

            return System.Text.Json.JsonSerializer.Deserialize<T>(
                document.RootElement.GetProperty("value").GetRawText(), ApiClient.Options)!;
        }

        return System.Text.Json.JsonSerializer.Deserialize<T>(body, ApiClient.Options)!;
    }
}
