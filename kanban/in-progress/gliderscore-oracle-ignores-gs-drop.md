# Story — Generate GliderScore Overall Results oracles from a transpiled GS report, and fix the oracle's missing drop-worst

**Started:** 2026-11-20
**Raised:** 2026-11-20 (found while comparing the June 2020 fixture with the GliderScore
Overall Results report; not fixed in `kanban/completed/f3k-gliderscore-fixture-pairing.md`
or `kanban/completed/f3k-gliderscore-extra-comps.md`, per house rule 6)
**Refined:** 2026-11-20

## What

The GliderScore report for `f3k-june-2020` drops one round per pilot (starred cells; Wurts
scores 11962.9 against a raw 12913.0), yet the fixture's `expected-result.json` is a
reconstructed ladder (`ladder.py`) that assumes no drop fires, because the stored `Comps`
settings are `DropScoreOption=0` with null thresholds. The F3K parallel-run ledgers
therefore record place swaps (june-2020 4/5, 7/8, 10/11; NI Series 1 eight pilots) that do
not exist: against the report, the seed and GS drop the same rounds and rank the same, and
totals differ only by the round 7 poker cascade (0.2 to 0.8).

The fix is not another hand-built reconstruction. This story builds the **report itself**
as a tool: a Python transpilation of GliderScore's Overall Results report code
(`gliderscore/GliderScore_Master/Rpt_Results_Overall_MOD.vb` and
`Rpt_Results_Calculations_MOD.vb`, plus what they call) that reads a fixture's persisted
cells and settings and emits the same Overall Results CSV GliderScore prints. That proxy
report becomes the single generator of every `expected-result.json`, replacing the
per-fixture `ladder.py` scripts. It ends with a **repeatable skill** so a new comp is
added to the corpus, with its oracle, by following the same steps every time.

## Why it matters

The **Organiser** and **Pilot** (`docs/users.md`) rely on the parallel run to show
whether Soarscore's standings match GliderScore's. Today three F3K ledger rank entries
and two completion notes report differences that are artefacts of the oracle, and the
same premise may hide a real gap (or a false claim of agreement) in F3B, F3J and F5J
comps. A transpiled report removes the guesswork: if it reproduces the real reports we
hold, the oracle for a comp we hold no report for is trustworthy by the same code path.

Worked example: for June 2020 the proxy report must print Wurts at 11962.9 (the real
report's figure), not 12913.0. Once it does, the ledger no longer lists "place 4/5 swap"
for pilots the real report ranks identically.

## Decisions (owner, 2026-11-20)

**Track:** standard — changes no `src/` behaviour: a Python proxy plus regenerated test
oracles, so there is no C# contract for a red phase to lock. The proxy's tests are written
alongside it and WI-3 (matching the real reports) is the gate. If WI-5 finds a real
Soarscore scoring gap, that fix is its own full story. (The owner chose standard after
the plan audit; refinement had said full.)

- The proxy is a **transpilation of the GS report code**, not a rewrite from the
  arithmetic story. Where the VB is ambiguous, the real reports win.
- **Scope: every `reconstructed-ladder` fixture** (11 of 15): `ales-sample-comp`,
  `f3b-international`, `f3b-nz-ni-series-3`, `f3b-nz-series-2`, `f3k-june-2020`,
  `f3k-ni-series-1-2019`, `f3k-southern-fling`, `f5j-christchurch-2019`,
  `f5j-hawkes-bay-trials`, `f5j-nz-south-island`, `jerilderie-2010`. `f5k-ni-round-2`
  (server-persisted) stays out; the transcript fixtures are the proxy's validation set.
- **Sources after WI-4:** ten fixtures become `proxy-gs-report`; `f3k-june-2020` becomes
  `gs-report-transcript` (today every one of the eleven is `reconstructed-ladder`).
- Oracle `source` for a proxy-built oracle is a new value, `proxy-gs-report`, kept
  distinct from `gs-report-transcript`, so the corpus never presents transpiled output as
  an observed GS report. A fixture whose full real report is held as
  `overall-results-transcript.csv` is `gs-report-transcript`. In `corpus.py`
  `proxy-gs-report` counts as reconstructed, not external.
- **June 2020:** the owner supplies the full report as
  `f3k-june-2020/overall-results-transcript.csv`. That makes it a fourth byte-for-byte
  check and makes its oracle `gs-report-transcript`. The Score column held in
  `compare_f3k.py` is not enough alone (no Raw Score, round cells or starred cells).
- **Team step:** deleting `ladder.py` would lose the only rebuild of
  `f3b-international/expected-teams.json`, so the small team-ladder step is ported into
  the proxy as a separate output, never claimed to be the GS Team Results report.
- The proxy writes `expected-result.json` from its internal results (including
  `Discards`, `PreDropTotals` and `FieldAvailability`), not by parsing its own CSV.
- Completed stories are history: corrections go here, not into them.

## Test plan

Tests are stdlib `unittest` (table cases plus a seeded `random` generator for the
generative ones), run with `python3 -m unittest discover tests/GliderscoreFixtures/extract`
and called from `corpus.py`'s self-check.

- **Invariants** (one per line):
  - Validation: for each fixture with a full real GS report (`f3j-international`,
    `f3j-international-flyoff`, `f3k-sample-comp`, and `f3k-june-2020` once the owner
    supplies its CSV) the proxy report equals the real one byte for byte.
  - A pilot's drop count equals the number of thresholds j whose `DropjAtRound` is <= the
    pilot's counted rounds; 99 never fires. Each threshold fires on its own, so Drop1 at 5
    and Drop2 at 3 with 4 counted rounds gives one drop. Counted rounds are per task for
    `DropScoreOption` 0 and per round for option 1. How a null threshold reads is fixed by WI-1, then stated here
    as its own invariant.
  - One total formula, confirmed against the VB in WI-1:
    `Score = max(0, preDropTotal - dropped - penalties)`, and `Score <= Raw Score`.
  - Ranking is `Score DESC, Raw Score DESC`, both re-rounded to `GroupScoreDecimals`
    (when null, the GS default read in WI-1) first; ties print `=n` and share a rank.
  - Re-flights and re-draws: each original round contributes the pilot's highest
    normalised cell once.
  - The proxy is deterministic: same fixture in, byte-identical output.
  - Every oracle the proxy writes passes `tests/GliderscoreFixtures/extract/validate.py`.
- **Scenarios:** none new in `Features/`. Existing parallel-run acceptance and
  Infrastructure suites must pass on both stores with the corrected oracles, with the
  ledger entries that vanish removed and no new entry left untriaged.

## Work items

- **WI-1 — Find why GS drops with null settings.** Read `GetDropXAtRound`
  (`GlobalFunctions_MOD.vb:4323`) and the drop and penalty code
  (`Rpt_Results_Calculations_MOD.vb` 292-728: `dtCompResults_ApplyDropScores`,
  `_UpdateScores_DropTasks`, `_UpdateScores_DropRounds`, `GetTotalPenalties`, the
  drop-marker helpers). Leads to confirm, not assume: `CInt(ExecuteScalar)` on a NULL
  column throws in VB.NET rather than returning 0, so the exported nulls are probably not
  what GS saw when the report printed. Candidates: the comp's settings differ from the
  exported row; the export or parser loses a value; GS writes defaults on open. If the
  answer is "the export does not show what GS used", the proxy takes an explicit,
  recorded drop setting per fixture instead of a VB-faithful reading of null. Record the
  answer and the full rule (null/0/99 per threshold, per `DropScoreOption`, F3K
  `Drop1F3K…Drop5F3K` fields) in the story's closing notes. Correct
  `kanban/completed/resolve-gliderscore-scoring-arithmetic.md`'s wrong "no drop fires"
  finding by a note here, not an edit there.
- **WI-2 — Transpile the Overall Results report to Python** under
  `tests/GliderscoreFixtures/extract/` (stdlib only): inputs are a fixture's
  `competition.json` (knobs and family rows), `entries.json` and `expected-scores.json`;
  outputs are the Overall Results CSV in the transcript shape and `expected-result.json`
  (from internal results, not the CSV). Cover aggregation per original round, drop-worst
  (both `DropScoreOption` variants, F3K fields), penalties, re-round, rank and `=n` ties,
  and the F3K tie-separation block (inside `dtCompResults_FillPilotRankAndPcnt`,
  `Rpt_Results_Calculations_MOD.vb` 730-1048). Each ported function's comment
  names the VB function it ports, not a file:line. Port the F3B team-ladder step as a
  separate output.
- **WI-3 — Validate the proxy against every real report we hold.** Reproduce the three
  committed transcripts and, once the owner supplies it, the June 2020 CSV exactly; any
  mismatch is a transpilation bug, fixed before anything else moves.
- **WI-4 — Regenerate the 11 reconstructed oracles from the proxy**; set the new
  `source`; diff each old oracle against the new one and list every changed rank or total
  in the story notes. Delete the nine per-fixture `ladder.py` files (owner: no wrappers;
  `ales-sample-comp` and `jerilderie-2010` have none) after porting the F3B team step.
  Re-point every citer except `kanban/completed/`: each fixture's `provenance.json` and
  `expected-result.json` notes, `divergences.json` (f3b-international, f3k-june-2020, f3j-international), the
  f5j `parallel-run/30-f5j.json` ledgers, the comments citing `ladder.py` in
  `tests/Soarscore.Acceptance.Tests/Support/Gliderscore/ReplayDriver.cs` (lines ~274 and
  ~1589) and `F5JChristchurchTapeReadingExamplesTests.cs` (~55), reworded to state their
  reason themselves, `corpus-registry.json` and
  `corpus-registry.schema.json:158`, `compare_f3b.py`, `extract/corpus.py`
  (`EXTERNAL_SOURCES` near line 67, the self-check near 616-683) and
  `extract/templates/index.md`. Reword only the pointer in ledger and divergence `reason`
  text, never the finding. Then `python3 extract/corpus.py regen`.
- **WI-5 — Correct the ledgers.** Re-run the parallel-run comparisons on both stores;
  remove the F3K ledger rank entries that were oracle artefacts (june-2020 4/5, 7/8,
  10/11; NI Series 1 eight pilots); triage anything the new oracle exposes in the F3B,
  F3J and F5J comps (a real gap, or an earlier false claim of agreement, each its own
  ledger entry or a `kanban/backlog/` stub per rule 6). Update the F3B script note in
  `.claude/skills/gs-ss-comparison/` that still assumes the old no-drop premise, and let
  the F3K script take its drop from the oracle instead of applying it itself.
- **WI-6 — Write the skill** `.claude/skills/gs-oracle-from-report/` (name to confirm):
  the repeatable procedure to add a comp's oracle in parallel with other comps. It
  states: extract the comp (`extract.py --tolerant`), run the proxy, compare against a
  real report when one exists, write `expected-result.json`, set `source`/`provenance`,
  regenerate the index, and what to do on a mismatch. It lists the exact commands and the
  files each step touches, so several comps can be added at once without two steps writing
  the same file. It follows `skill-creator` conventions; discovery is by its own
  description, with no `AGENTS.md` table change. Done when re-adding `ales-sample-comp`
  from its committed `.mdb` (`tests/GliderscoreFixtures/sources/`) under a scratch slug,
  following only the skill, gives an empty diff against the committed oracle. (Hawkes Bay
  was rejected: its source is the uncommitted `NZContests.mdb`.)

## Acceptance criteria

- `python3 <proxy> f3k-june-2020` prints an Overall Results CSV with Wurts at 11962.9
  and every pilot's rank, total and round cell matching the real June 2020 report.
- The proxy reproduces `overall-results-transcript.csv` byte-for-byte for
  `f3j-international`, `f3j-international-flyoff`, `f3k-sample-comp` and `f3k-june-2020`.
- `python3 -m unittest discover tests/GliderscoreFixtures/extract` passes.
- All 11 reconstructed-ladder fixtures have proxy-generated `expected-result.json` with
  the new `source` (June 2020 becomes `gs-report-transcript`); the registry and `index.md`
  are regenerated and `validate.py` passes.
- The June 2020, Southern Fling and NI Series 1 ledgers carry no rank entry that the real
  or proxy report contradicts; the three completion notes' claims are corrected here.
- Store-backed and acceptance suites pass on PostgreSQL and SQLite; build, format and
  `build/check-inspections.sh` are clean.
- The skill exists and the `ales-sample-comp` dry run follows it end to end without
  edits outside the steps it lists.

## Before starting

- Re-verify (kanban rule 8): the June 2020 report totals against the seed's values
  (Hiscock 10289.3 vs 10290.1, Rhodes 7801.0 vs 7801.4, Wurts 11962.9 vs 11962.7 all
  differ by the poker cascade only), and that the VB refs above still match
  `gliderscore/GliderScore_Master/` (gitignored: the story assumes it is in the checkout).
- **June 2020 report received 2026-11-20** at
  `gliderscore/oracle-reports/2020 June F3K - Overall Results R1-R13.csv` (gitignored
  tree). It has 15 rows, not 14: the 14 pilots plus `DUMMY, D` (3337.5), and exactly one
  starred (dropped) cell per pilot over 13 rounds. Its header has no `Team` or `Pilot`
  columns and no `Penalty` column, unlike `f3k-sample-comp`'s, so the proxy's CSV shape
  follows each report's own columns. WI-3 copies it to
  `f3k-june-2020/overall-results-transcript.csv`. The comparison tooling's 14-pilot
  Score list lacks `DUMMY, D`. Southern
  Fling and NI Series 1 have no observed report and are validated through the proxy only
  (`kanban/blocked/gs_06b_result-report-followup-acquisition.md` still wants real
  reports); say so in each oracle's notes.
- Open for the owner: the skill's name.
- Plan audit 2026-11-20 raised 13 problems; the corrections above (track, inputs, VB refs,
  WI-1 lead, invariants, test runner, `ladder.py` citers, team oracle, comment rule,
  dry-run comp) were applied from it.
- Out of scope, stub if wanted: the Team Results and By-Task reports; `f5k-ni-round-2`.
