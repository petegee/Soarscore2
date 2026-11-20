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
- **June 2020:** the owner supplied the full report, to be committed as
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
    `f3j-international-flyoff`, `f3k-sample-comp`, and `f3k-june-2020`)
    the proxy report equals the real one byte for byte.
  - A pilot's drop count equals the number of thresholds j whose `DropjAtRound` is <= the
    counted rounds; 99 never fires. Each threshold fires on its own, so Drop1 at 5 and Drop2
    at 3 with 4 counted rounds gives one drop.
  - Counted rounds are comp-wide: the distinct `RoundNo` values with `RawScore` > 0, per task
    for `DropScoreOption` 0 and per round for option 1.
  - A null or unset threshold is refused, not read as a value
    (`test_unset_thresholds_are_refused_not_read_as_a_value`).
  - Floor, then drop: `Score = max(0, cells - |penalties|)` minus the dropped cells, and
    `Score <= Raw Score`.
  - Ranking is on `Score` alone, re-rounded to `GroupScoreDecimals`; ties print `=n` and
    share a rank. `Raw Score` only orders the print.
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
  committed transcripts and the June 2020 CSV (received) exactly; any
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

## Closing notes (developer green step, 2026-11-20)

### WI-1 — why GliderScore dropped with "null" settings

GliderScore never saw nulls. The fixtures' `Comps` rows were extracted with `access_parser`
0.0.6, which sizes each record's null bitmap from the table header's live column count (40
for the NZ master's `Comps`). Each record carries its own field count, which also counts
deleted columns (43), so the real bitmap is 6 bytes and the library read 5. Every null flag
and every Boolean was taken from the wrong bit; the stored values themselves, read from
fixed offsets, were right. `extract.py --tolerant` now sizes the bitmap from the record's own
field count (the plain mode is unchanged). The old "IsPublic off-by-one" crash was the same
fault.

Worked example, June 2020 (CompNo 54): read wrongly, `Drop1AtRound` and `Drop2AtRound` were
null, `GroupScoreOption` and `GroupScoreDecimals` null, `UseTeams` true, `ScoresLocked`
false. Read correctly: `Drop1AtRound` 12, `Drop2AtRound` 99, `GroupScoreOption` 1,
`GroupScoreDecimals` 1, `UseTeams` false, `ScoresLocked` true, `CompDate` 2020-06-06. With
13 rounds flown (13 >= 12) GliderScore drops each pilot's lowest round: Wurts has a raw
12913.0, drops round 9 (950.1) and scores 11962.9. The corrected `UseTeams` also explains why
the real report has no Team or Pilot column.

Corrected fixtures: the eight NZ master slices (`f3b-nz-ni-series-3`, `f3b-nz-series-2`,
`f3k-june-2020`, `f3k-ni-series-1-2019`, `f3k-southern-fling`, `f5j-christchurch-2019`,
`f5j-hawkes-bay-trials`, `f5j-nz-south-island`) have a re-cut `extract/Comps.json` (the
provenance hash is updated) and corrected `scoring` knobs in `competition.json`. Their
`triage` block still holds the old `UseTeams` read (`kanban/backlog/nz-master-slice-triage-switches-misread.md`).
Values now stored: `DropScoreOption` 0 everywhere; `Drop1AtRound` 12 (June), 5 (NI Series 1,
Southern Fling, Christchurch, Hawkes Bay, South Island), 6 (the two F3B comps); the other
thresholds 99; `GroupScoreDecimals` 1 (F3K, F5J) or 2 (F3B); `GroupScoreOption` 1.
`f3b-international`, `f3j-international`, `jerilderie-2010`, `ales-sample-comp` and the F3J
flyoff and F3K sample comps came from per-comp exports that read correctly; their knobs did not change.

### The rule the proxy follows (`dtCompResults_ApplyDropScores` and its callers)

- Drops apply only if any of `Drop1AtRound` to `Drop5AtRound` is below 99. `GetDropXAtRound`
  and `GetDropScoreOption` use `CInt(ExecuteScalar)`, so a true database null would throw,
  not read as 0 or 99. The proxy therefore refuses a null threshold.
- `DropScoreOption` 0 drops by task. Per task, the cells of rounds up to the last round
  flagged `Updated` are sorted lowest first, latest round first on a tie. Threshold k fires
  when the number of distinct rounds with `RawScore` > 0 for that task (range overload of
  `GetRoundsFlownForTask`, by `RoundNo`, all pilots) is at least `DropkAtRound`, and drops the
  k-th lowest cell. Each threshold fires on its own: `Drop1`=5 and `Drop2`=3 with four rounds
  flown drops the second-lowest cell once. Tasks other than F3K use thresholds 1 and 2; F3K
  uses all five.
- `DropScoreOption` 1 drops by round: round scores (sum over tasks) sorted lowest first; the
  rounds counted are `ToRound - FromRound + 1`, thresholds 1 to 5 (and 6 to 10 for F3Q).
- A zero cell dropped from a task shows as `*0`; with F5J and `F5JMotorRestartOption` 1 a
  motor-restart zero is an undroppable `0.00001` ("Motor 0"). A null `F5JMotorRestartOption`
  reads as 0 (not allowed).
- Total: `Score` = max(0, cells - |sum of penalties|) minus the dropped cells; `Raw Score` =
  cells - |penalties| with no floor. The story's formula `max(0, pre - dropped - penalties)`
  is not what GliderScore does: it floors before the drops, so a pilot whose penalties exceed
  the cells and who also drops a cell can print below zero. `Score <= Raw Score` holds
  whenever the cells cover the penalties.
- Both are re-rounded to `GroupScoreDecimals` (`Int((x + k) * 10^d) / 10^d`; any other
  decimals value rounds to 0). Ties are on `Score` alone and print `=n`; `Raw Score` only
  orders the print. F3K breaks a tie by adding the highest dropped scores one at a time.

### Corrections to completed stories (not edited there)

- `resolve-gliderscore-scoring-arithmetic.md` ("drop config unset DB-wide => NO drops fire",
  and the batch resolution quoted in `grow-corpus-nz-master-five-fixtures.md`): wrong. The
  nulls were a misread; every one of the eight NZ master comps drops (table above).
- `f3k-gliderscore-fixture-pairing.md` and `f3k-gliderscore-extra-comps.md`: the place swaps
  (June 4/5, 7/8, 10/11; NI Series 1 eight pilots) were oracle artefacts. The seed and
  GliderScore drop the same rounds and rank the same; only the round 7 poker cascade remains
  (totals 0.2 to 0.8 apart).
- `f5j-christchurch-parallel-run-witness.md` and `gs_09_f5j-south-island-seed-parallel-run.md`:
  the "rulebook drop-from-5 moves 7 (Christchurch) and 4 (South Island) pilots" splits were the
  same artefact; GliderScore drops from five rounds too.
- The F3B notes that the oracle holds the undropped sum: GliderScore does drop (`Drop1AtRound`
  6), but in `f3b-international` every dropped cell is a zero, so totals and places are
  unchanged.

### What else changed beyond the work items

- `extract.py --tolerant` fix and README; `gs_report.py` also writes the proxy's inputs
  from an extraction (`--init-from-extract`) and syncs settings (`--sync-settings`).
- Fixture class definitions that declared no drop now declare GliderScore's:
  `f3k-june-2020` (ByRound, from 12 rounds), `f3k-ni-series-1-2019` and `f3k-southern-fling`
  (ByRound, from 5; F3K's task changes each round, so ByTask would drop every round),
  `f5j-christchurch-2019`, `f5j-hawkes-bay-trials`, `f5j-nz-south-island` (ByTask, from 5).
  `jerilderie-2010` gained `tieBreaks: equalPlaces` because GliderScore ties on `Score` alone.
- Three F5J oracles now end their scored window at the last round flown (Christchurch R11,
  Hawkes Bay R10, South Island R11) with `finalised-snapshot-of-scored-window` and the later
  rounds in `excludedRounds`: GliderScore's drop ignores those placeholder rounds, so a
  replayed zero round would be dropped instead of a flown score.
- Harness: a `discard`-grain ledger entry needs no pinned values (`FixtureModels.cs`), and a
  parallel-run pair that declares every grain exact with no ledger must run exact
  (`ReplayVerdict.cs`); `f3k-ni-series-1-2019` x 85e is now such a pair.
- South Island pilot 131 (motor-restart zero, `F5JMotorRestartOption` 1) is ledgered twice
  (total 6149.6 vs 5787.4, and the discard identity) as permanent `D6`, with
  `kanban/backlog/f5j-undroppable-motor-restart-zero.md` for the model gap. The owner may
  prefer to leave it pending until that story lands, but pending entries fail strict mode.

### WI-4 — every changed oracle total and place (committed oracle -> corrected oracle)

Totals are `pilot old -> new`; places are `pilot old -> new`. Fixtures not listed (`f3j-international`, `f3j-international-flyoff`, `f3k-sample-comp`, `f5k-ni-round-2`) did not change.

- `ales-sample-comp`: 0 of 10 totals, 0 places.
- `f3b-international`: 0 of 23 totals, 0 places.
- `f3b-nz-ni-series-3`: 0 of 12 totals, 0 places.
- `f3b-nz-series-2`: 0 of 10 totals, 0 places.
- `f3k-june-2020`: 10 of 15 totals, 6 places.
  - Totals: 75 12239.6 -> 11663.9; 77 12913.0 -> 11962.9; 78 9482.7 -> 9258.7; 79 10434.3 -> 10126.9; 82 12875.4 -> 11947.6; 83 10755.4 -> 10289.3; 89 7801.3 -> 7801.0; 101 9745.1 -> 9255.3; 102 9071.5 -> 8795.2; 140 7811.1 -> 7629.3.
  - Places: 128 5 -> 4; 83 4 -> 5; 78 8 -> 7; 101 7 -> 8; 89 11 -> 10; 140 10 -> 11.
- `f3k-ni-series-1-2019`: 13 of 14 totals, 8 places.
  - Totals: 75 14582.8 -> 13811.4; 76 12197.2 -> 12032.1; 77 14340.0 -> 13673.3; 78 12227.6 -> 12062.5; 79 12333.7 -> 11762.3; 80 12935.8 -> 12377.4; 81 10645.1 -> 10341.5; 82 14427.1 -> 13651.2; 83 12072.7 -> 11631.5; 90 12053.5 -> 11750.0; 97 8994.5 -> 8884.4; 102 11668.3 -> 11298.3; 103 12289.6 -> 11959.0.
  - Places: 77 3 -> 2; 82 2 -> 3; 78 7 -> 5; 76 8 -> 6; 103 6 -> 7; 79 5 -> 8; 90 10 -> 9; 83 9 -> 10.
- `f3k-southern-fling`: 14 of 15 totals, 0 places.
  - Totals: 75 14727.2 -> 13876.7; 76 14538.0 -> 13783.4; 77 14880.1 -> 13943.3; 78 13234.5 -> 12612.3; 79 12611.3 -> 12014.3; 80 13650.7 -> 12957.4; 81 11118.8 -> 10727.3; 82 14933.1 -> 13973.8; 85 7987.9 -> 7774.6; 86 13897.3 -> 13197.3; 87 11317.6 -> 11009.3; 88 13058.4 -> 12441.8; 90 12966.3 -> 12349.6; 91 9493.6 -> 9366.9.
- `f5j-christchurch-2019`: 10 of 18 totals, 7 places.
  - Totals: 75 9944.1 -> 9451.9; 77 10734.6 -> 9944.9; 78 9189.2 -> 8644.9; 79 7539.3 -> 7274.2; 83 8602.7 -> 8244.7; 86 9201.5 -> 8886.1; 96 10661.8 -> 9757.5; 129 8440.2 -> 8175.8; 130 7839.7 -> 7427.5; 133 7598.8 -> 7337.2.
  - Places: 82 7 -> 6; 131 9 -> 7; 83 6 -> 8; 129 8 -> 9; 94 13 -> 11; 133 11 -> 12; 79 12 -> 13.
- `f5j-hawkes-bay-trials`: 10 of 18 totals, 8 places.
  - Totals: 75 9312.1 -> 8581.9; 77 9190.7 -> 8721.2; 80 8446.9 -> 7893.1; 82 8195.4 -> 7883.6; 83 9154.4 -> 8385.9; 86 8583.1 -> 7999.3; 96 9114.2 -> 8522.5; 109 7143.4 -> 6733.2; 128 6958.3 -> 6558.3; 151 9132.6 -> 8460.2.
  - Places: 77 2 -> 1; 75 1 -> 2; 96 5 -> 3; 83 3 -> 5; 88 11 -> 10; 122 13 -> 11; 109 10 -> 12; 128 12 -> 13; pilots 75 and 77 swap first and second.
- `f5j-nz-south-island`: 10 of 13 totals, 4 places.
  - Totals: 75 10621.5 -> 9869.4; 77 10169.0 -> 9686.0; 80 9461.4 -> 9011.8; 83 9225.1 -> 8697.7; 96 8481.9 -> 8159.0; 104 9670.3 -> 9365.4; 131 6149.6 -> 5787.4; 134 8092.2 -> 7801.0; 137 5158.0 -> 4973.8; 158 9712.9 -> 9261.2.
  - Places: 104 4 -> 3; 158 3 -> 4; 79 9 -> 8; 134 8 -> 9.
- `jerilderie-2010`: 0 of 63 totals, 2 places.
  - Places: 4 8 -> =8; 21 9 -> =8; pilots 4 and 21 now tie on =8.
