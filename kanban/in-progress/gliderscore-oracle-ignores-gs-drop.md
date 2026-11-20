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

**Track:** full — it changes the expected values every F3K (and possibly F3B/F3J/F5J)
parallel run is judged against, and the transpiled report is scoring logic that needs
test-first invariants. The skill and its scripts are tooling and carry no `src/` change.

- The proxy is a **transpilation of the GS report code**, not a rewrite from the
  arithmetic story. Where the VB is ambiguous, the real reports win.
- **Scope: every `reconstructed-ladder` fixture** (11 of 15): `ales-sample-comp`,
  `f3b-international`, `f3b-nz-ni-series-3`, `f3b-nz-series-2`, `f3k-june-2020`,
  `f3k-ni-series-1-2019`, `f3k-southern-fling`, `f5j-christchurch-2019`,
  `f5j-hawkes-bay-trials`, `f5j-nz-south-island`, `jerilderie-2010`. `f5k-ni-round-2`
  (server-persisted) stays out; the three `gs-report-transcript` fixtures are the
  proxy's validation set, not its targets.
- Oracle `source` becomes a new value naming the proxy (e.g. `proxy-gs-report`), kept
  distinct from `gs-report-transcript`, so the corpus never presents transpiled output
  as an observed GS report. Where a real report is held it stays the stronger source.
- Completed stories are history: corrections go here, not into them.

## Test plan

- **Invariants** (one per line; the proxy's own tests, CsCheck where generative):
  - Validation: for each fixture with a real GS report (`f3j-international`,
    `f3j-international-flyoff`, `f3k-sample-comp` transcripts, and the June 2020 report
    held by `gs-ss-comparison`), the proxy report equals the real one on every rank,
    Score, Raw Score and round cell (to the printed decimals).
  - A drop is applied only when the stored threshold is reached, with each null/99
    reading taken exactly as `GetDropXAtRound` and the drop code take it; null
    thresholds never silently mean "no drop" unless the VB says so.
  - Dropped totals: `Score == preDropTotal − sum(dropped cells)` and `Score <= Raw
    Score` for every pilot.
  - Drop count per pilot equals the number of thresholds crossed by the rounds flown.
  - Ranking is `Score DESC, Raw Score DESC`, re-rounded to the effective decimals first;
    ties print `=n` and the tied pilots share a rank.
  - Re-flights and re-draws: each original round contributes the pilot's highest
    normalised cell once.
  - Penalties are subtracted once from the pilot total and the total never goes below 0.
  - The proxy is deterministic: same fixture in, byte-identical CSV out.
  - Every oracle derived by the proxy passes the existing fixture schema/validator
    (`tests/GliderscoreFixtures/extract/validate.py`).
- **Scenarios:** none new in `Features/`. Existing parallel-run acceptance and
  Infrastructure suites must pass on both stores with the corrected oracles, with the
  ledger entries that vanish removed and no new entry left untriaged.

## Work items

- **WI-1 — Find why GS drops with null settings.** Read `GetDropXAtRound`
  (`GlobalFunctions_MOD.vb:4323`) and the drop code (`Rpt_Results_Calculations_MOD.vb:292-540`).
  Lead to confirm, not assume: a null `Drop1AtRound` is read through `CInt(ExecuteScalar)`
  and may land as 0, which would satisfy `RndsFlown >= Drop1AtRound` from round 1.
  Record the answer and the full rule (null/0/99 per threshold, per `DropScoreOption`,
  F3K `Drop1F3K…Drop5F3K` fields) in the story's closing notes. Correct
  `kanban/completed/resolve-gliderscore-scoring-arithmetic.md`'s wrong "no drop fires"
  finding by a note here, not an edit there.
- **WI-2 — Transpile the Overall Results report to Python** under
  `tests/GliderscoreFixtures/extract/` (stdlib only, like `ladder.py`): inputs are a
  fixture's `expected-scores.json`, `competition.json`, `entries.json`, and the stored
  settings in `extract/Comps.json`; output is the Overall Results CSV in the transcript
  shape. Cover aggregation per original round, drop-worst (both `DropScoreOption`
  variants, F3K fields), penalties, re-round, rank and `=n` ties, and the F3K rescue chain
  (`Rpt_Results_Calculations_MOD.vb:806-1029`). Each ported function cites its VB source
  line in the *script*, as `ladder.py` does.
- **WI-3 — Validate the proxy against every real report we hold.** Reproduce the three
  committed transcripts and the June 2020 report exactly; any mismatch is a transpilation
  bug, fixed before anything else moves.
- **WI-4 — Regenerate the 11 reconstructed oracles from the proxy**; set the new
  `source`; diff each old oracle against the new one and list every changed rank or
  total in the story notes. Delete the per-fixture `ladder.py` files (owner, 2026-11-20:
  no wrappers) and anything that cites them, and update `corpus-registry.json`, then
  `python3 extract/corpus.py regen`.
- **WI-5 — Correct the ledgers.** Re-run the parallel-run comparisons on both stores;
  remove the F3K ledger rank entries that were oracle artefacts (june-2020 4/5, 7/8,
  10/11; NI Series 1 eight pilots); triage anything the new oracle exposes in the F3B,
  F3J and F5J comps (a real gap, or an earlier false claim of agreement, each its own
  ledger entry or a `kanban/backlog/` stub per rule 6). Update the F3B script note in
  `.claude/skills/gs-ss-comparison/` that still assumes the old no-drop premise, and let
  the F3K script take its drop from the oracle instead of applying it itself.
- **WI-6 — Write the skill** `.claude/skills/gs-oracle-from-report/` (name to confirm at
  refinement of the skill, not here): the repeatable procedure to add a comp's oracle in
  parallel with other comps. It states: extract the comp (`extract.py --tolerant`), run
  the proxy, compare against a real report when one exists, write `expected-result.json`,
  set `source`/`provenance`, regenerate the index, and what to do on a mismatch. It lists
  the exact commands and the files each step touches, so several comps can be added at
  once without two steps writing the same file. It follows `skill-creator` conventions and
  is registered in the `AGENTS.md` skills table. Done when a fresh comp added only from the
  skill produces an oracle with no manual edits to `expected-result.json`.

## Acceptance criteria

- `python3 <proxy> f3k-june-2020` prints an Overall Results CSV with Wurts at 11962.9
  and every pilot's rank and total matching the real June 2020 report.
- The proxy reproduces `overall-results-transcript.csv` byte-for-byte for
  `f3j-international`, `f3j-international-flyoff` and `f3k-sample-comp`.
- All 11 reconstructed-ladder fixtures have proxy-generated `expected-result.json` with
  the new `source`; the registry and `index.md` are regenerated and `validate.py` passes.
- The June 2020, Southern Fling and NI Series 1 ledgers carry no rank entry that the real
  or proxy report contradicts; the three completion notes' claims are corrected here.
- Store-backed and acceptance suites pass on PostgreSQL and SQLite; build, format and
  `build/check-inspections.sh` are clean.
- The skill exists, is listed in `AGENTS.md`, and a dry run adding one comp follows it
  end to end without edits outside the steps it lists.

## Before starting

- Re-verify (kanban rule 8): the June 2020 report totals against the seed's values
  (Hiscock 10289.3 vs 10290.1, Rhodes 7801.0 vs 7801.4, Wurts 11962.9 vs 11962.7 all
  differ by the poker cascade only), and that the VB line numbers above still match
  `gliderscore/GliderScore_Master/` (that tree is gitignored: the story assumes it is
  present in the checkout).
- Only June 2020 has an observed real report for an F3K comp; Southern Fling and NI
  Series 1 are validated through the proxy only (`kanban/blocked/gs_06b_result-report-followup-acquisition.md`
  still wants real reports). Say so in each oracle's notes.
- Open for the owner at start: the skill's name.
- Out of scope, stub if wanted: the Team Results and By-Task reports; `f5k-ni-round-2`.
