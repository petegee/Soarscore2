# Story stub - 2020 NATS ALES 200 (NZ master comp 46) parity and parallel run

**Started:** 2026-11-24

**Correction 2026-11-24 (plan audit, owner-approved):** WI-3 now writes the scheme 11
landing table into `competition.json` (`validate.py` rule 2) and spells out the init
command; acceptance criterion 1 counts 76 cells (73 flown plus 3 absent slots);
pilot 86's total is not a ledger entry (the parallel run compares placings only);
WI-1 also rewrites the three "largest" comments and renames the variable; the tape
references, the registry tape entry and WI-2's table list are corrected.

**Raised:** 2026-11-23 (owner: add an ALES 200 competition from the NZ master to
the parallel-run set)

**Refined:** 2026-11-24 (product-owner; premises re-verified against
`gliderscore/NZContests.mdb` extract, the GliderScore VB source in
`gliderscore/GliderScore_Master/` and the tree; nothing built).

**Correction 2026-11-24 (review):** the stub said the sample comp is "comp 12".
The `ales-sample-comp` fixture carries `CompNo` 17 from its own export; NZ master
comp 12 is a different sample (`DurGeneral`, penalties 0). The fact that matters
holds: the fixture's `durLndg` is 6, comp 46's is 11.

## What

Curate NZ master comp 46, "2020 NATS ALES 200" (GS class `DurALES`,
2019-12-31), as a fixture, build its oracle with `gs_report.py` (skill
`gs-oracle-from-report`), run it in parity, then parallel-run it against
`tools/Soarscore.SeedData/json/80-nz-m-ales200.json` and land the ledger.

## Why it matters

The class M seed is witnessed only by `ales-sample-comp`, a synthetic GliderScore
sample with three single-group rounds of which only the first holds flights. Comp
46 is the real thing: 19 pilots in three groups over four scored rounds, with
landing points in 66 rows. Example: in a three-group round each group normalises
to its own winner, so a wrong group-score basis shows up as a shifted final order,
which the single-group sample cannot reveal. Serves the Organiser and Pilot
(`docs/users.md`).

## Premises re-verified 2026-11-24 (kanban rule 8)

- **MDB facts hold.** Comp 46: 19 pilots, 114 `Scores` rows (TaskNo 1, no
  re-flight, every `Penalty` 0, `LandingOver75m` false). Rounds 1-4 `Updated='True'`
  except one slot in R3 (pilot 108, group 2) and two in R4 (pilots 99, 108, group 3):
  73 flown rows. Rounds 5-6 are 38 unflown placeholders. Group sizes: R1 5/7/7, R2
  6/7/6, R3 6/6/7, R4 6/6/7, R5 7/6/6, R6 7/6/6; every pilot is in every round.
  `Comps`: `GroupScoreOption` 2, `GroupScoreDecimals` 0, `RoundOrTruncate` 0, `Drop*`
  99, `DropScoreOption` 0, `UseTeams` false, `CompSeriesNo` 0, `PrelimCompNo` -1,
  `MergedComps` empty. `Dur`: target 600 s, `durLndg` 11, `durFlightPenalty` 0 (so
  the height-penalty settings are inert; every `FlightScoreDeduction` is 0).
  `DurTargetTimeByRound` has no rows for comp 46.
- **(a) GroupScoreOption 2 = group score on Time.** `Scoring_MOD.vb`
  `Update_GroupScores` (0 none, 1 points, 2 time): with no flight deduction each
  group's time scores are normalised to 1000, rounded to `GroupScoreDecimals`,
  then the landing bonus (`GetLandingBonus`) is added after normalising. This is
  the same basis as `ales-sample-comp` (also option 2) and as `NZ.7.4(b)(v)` and
  `(d)(iv)`, which the seed encodes (normalise flight points, add landing after).
  Recomputed over all 73 flown rows: 0 mismatches with the stored `RawScore` and
  `NormalisedScore` (times are packed mmss; R4 pilot 97 flew 10:02 = 598 points
  under the -1 per second above target). `gs_report.py` never reads the option; it
  reproduces persisted cells. Comp 88 has option 0 (no group scoring) and is not a
  twin for this basis.
- **(b) Landing schemes.** Scheme 6 "ALES Landing" is a distance 1-10 m scale (50 to
  5 points). Scheme 11 "F5J Enter Landing" takes tape readings 100 to 55 (5 to 50
  points): the NZ F3J-side tape pre-composed with the {1..10 m} table. The data
  uses 60-100 and 0 (off-tape, 7 flown rows). `tape-nz-f3j-side` composes with
  `80-nz-m-ales200` (its boundaries refine the seed's; see the `SeedTapeNzF3JSide.cs` header and `TapeLandingScaleProofTests.cs`), the
  same mechanism as `f3b-nz-series-2` and `f5j-christchurch-2019`. Every distinct
  reading gives the same award from GS's table and from the seed's metre bands.
- **(c) Absent and placeholder slots.** The three `Updated='False'` slots in R3-R4
  are real zero-time rows: the harness opens them flight-less (no result, cell 0)
  and GS stores 0. Pilot 131 in R4 group 2 is `Updated='True'` with 0 s, the same
  outcome. No synthetic slot is needed. R5-R6 go in `excludedRounds`.
- **Runnability gates (`parallel-run-mapping.md`).** G1 the seed is one fixed task,
  no catalogue; G2 one task per round; G3 `flightTime` and `landingDistance` are
  captured and the three flag metrics are seed `whenNotRecorded`; G4 no penalty
  rows; G5 pass by tape declaration (above); G6 no series, merge or prelim link.
  All pass once WI-1 lands (the draw gate below).
- **Draw gate (harness gap).** The seed's `minPerGroup` is the parameter `groupSize`
  with a hard (shall) minimum; `ReplayDriver.cs` binds `groupSize` to the largest
  drawn group, which suited the sample's single group of ten.
- **Names.** Pilot names carry as in the existing NZ fixtures; no new redaction rule.

## Decisions

**Track:** standard - fixture data, registry, ledger and one test-support
derivation; no new scoring behaviour and nothing under `src/` or `tools/`. A real
scoring defect or model gap found in triage stops the story: the fix is a new
**full** story or a backlog stub (house rule 6).

1. **Scored window R1-R4, R5-R6 excluded.** `scoredWindow` is rounds 1-4,
   `excludedRounds` `[5, 6]`; all six rounds stay in `scores-raw.json`, and the
   ledger declares R5-R6 in `excludedOracleCells`.
2. **Source is the NZ master only.** Comp 88 (option 0, three rounds) and comps 73,
   101, 113 are not part of this story.
3. **Own class definition for parity.** `class-definition.json` mirrors GS: the
   sample's shape (time piecewise, whole-number half-up normalisation) with the
   landing lookup keyed by tape reading (scheme 11) placed in `scoreNormalised`.
4. **Landing on the declared tape.** The parallel run declares `tape-nz-f3j-side`
   for `landingDistance` and submits readings verbatim. The registry entry is
   `replay.parallelRun.landingInstrument` = `{"instrument": "nz-f3j-side",
   "tapeFile": "tape-nz-f3j-side", "basisRef": ...}`, as `f3b-nz-series-2` carries it.
5. **Ledger, not seed edit.** Differences from `80-nz-m-ales200.json` become named
   ledger cells (triage kind 1, local practice): GS folds landing into the raw score
   and the seed adds it after normalising; GS rounds the normalised time score to
   whole numbers and the seed keeps the exact ratio. Only cells that really differ.
6. **Owner decision 2026-11-24: bind `groupSize` to the smallest drawn group.** The
   harness widens its derivation of the seed parameter `groupSize` from the largest
   to the smallest drawn group (test support only). Example: comp 46 R1 draws groups
   of 5, 7 and 7. Binding the largest (7) makes the draw refuse the 5-pilot group
   with `prescribeDraw.groupBelowClassMinimum` and no run starts; binding the
   smallest (5) draws all six rounds. For `ales-sample-comp` (one group of 10) the
   smallest equals the largest, so it is unchanged. NZ.7.4 states no group size, so
   the smallest drawn size is the least-constraining honest value.

## Test plan

- **Invariants** (pinned witness cells and the strict ledger; no new generators):
  1. **Oracle is the report.** `gs_report.py <slug> --write` reproduces
     `expected-result.json` byte for byte, and its R1-R4 per-round cells equal the
     persisted `Scores.NormalisedScore` for every one of the 73 flown rows (19, 19,
     18, 17 by round) and 0 for the three absent slots.
  2. **Window honesty.** Only R1-R4 cells are compared; R5-R6 rows stay intact in
     `scores-raw.json` and no unflown placeholder is scored.
  3. **Parity is exact.** Replayed against its own class definition every raw,
     normalised and ranking cell equals GS (ledger size 0); no drop fires.
  4. **Group-size binding.** The replay binds `groupSize` to the smallest drawn
     group: 5 for comp 46, 10 for `ales-sample-comp`; the seed run prescribes all
     six rounds with no `prescribeDraw.*` refusal.
  5. **Landing agrees on the tape.** Every one of the 73 readings scores the same
     landing award under the declared tape and the seed's table as under GS scheme
     11; the only raw-grain difference is composition (landing in GS's raw).
  6. **Ledger is complete and minimal.** Every entry names a cell that really
     differs and every differing cell has one (strict ledger mode, no stale entry);
     each states GS's effective value and the seed's rule ref.
  7. **Placings are stated.** Each moved final placing names its pilot and the cell
     that moved him.
  8. **Registry coherence.** `corpus.py regen --check` and `validate.py --registry
     tests/GliderscoreFixtures/corpus-registry.json` pass; the row is `done` with a
     `ledger` citation; `python3 -m unittest discover
     tests/GliderscoreFixtures/extract` passes.
- **Predicted ledger shape (my arithmetic, to be measured at run time).** Raw: 66
  cells (one per landed row; GS folds landing in). Normalised: about 45 of the 73
  flown cells (GS whole-number rounding against exact ratios). Final placings: not
  exact - GS ties pilots 101 and 102 on 3577 (rank =10) while the seed's exact
  totals give 101 3577.40 and 102 3577.18 (ranks 10 and 11), so two ranking-grain
  cells; pilot 86 (GS 4194, seed 4194.997) stays first; the parallel run compares placings,
  not totals, so there is no ledger entry for it and it is recorded in the
  completion note only. Every other placing is predicted equal. The registry `expect` is then
  raw split, normalised split, ranking split.
- **Scenarios** (registry cases run by `GliderscoreReplayTests.Replay_matches_GliderScore`;
  no new feature files), each on both stores (`SOARSCORE_TEST_STORE`):
  - *`ales-nz-nats-2020 / parity`.*
  - *`ales-nz-nats-2020 / parallel-run / 80-nz-m-ales200`.*
  - Unchanged by WI-1: *`ales-sample-comp / parity`* and *`ales-sample-comp /
    parallel-run / 80-nz-m-ales200`*, and every other fixture's replay case.

## Work items

- **WI-1 - group-size binding (test support).** In
  `tests/Soarscore.Acceptance.Tests/Support/Gliderscore/ReplayDriver.cs` bind the
  seed parameter `groupSize` to the smallest drawn group (Decision 6), with a short
  why-comment per the AGENTS.md comments rule (self-contained, forward-facing, no
  story reference). Also rewrite the `ReplayDriver.cs` doc comment that says
  "groupSize = 10 - the largest ACTUAL group size" (about :325), rename the
  `largestActualGroup` variable (about :380 and :410), and reword the
  `ales-sample-comp/parallel-run/80-nz-m-ales200.json` ledger explanation ("the
  largest ACTUAL group size in the realised draw", about :20) to "smallest"; the
  bound value 10 is unchanged. Nothing under `src/` or `tools/`. Done when `ales-sample-comp`
  parity and parallel-run pass unchanged and the other fixtures' replay cases pass
  unchanged on both stores.
- **WI-2 - slice.** Extract the NZ master to scratch and commit only comp 46's rows
  as `tests/GliderscoreFixtures/ales-nz-nats-2020/extract/`, cut as the sibling NZ
  slices were (`Comps`, `CompPilots`, `Scores`, `DBParams`, `comps-field-provenance`,
  `Dur`, and the `LndgNames`/`LndgPoints` rows of scheme
  11). The master `.mdb` is never staged. No server-only table.
- **WI-3 - oracle.** Write the oracle block (Decision 1). Run `gs_report.py
  ales-nz-nats-2020 --init-from-extract 46 <oracle-spec.json>` with the 19 pilots' `Pilots.json` rows present in the
  fixture's `extract/` (copied from the scratch extract and removed before staging),
  so `entries.json` carries names. The triage block is the NZ-master form
  (`f3b-nz-series-2`): `UseTeams`, `UseTeamProtection`, `NbrForTeamScore` plus
  `CompSeriesNo`, `PrelimCompNo` and `MergedComps` from comp 46's `Comps` row, so
  `validate.py` really checks G6. Hand-extend `competition.json` with
  `lookups.landingSchemes` = `[{LndgNo: 11, Name: "F5J Enter Landing", points: [the
  18 LndgPoints rows]}]`, as `f5j-christchurch-2019/competition.json` does, because
  the init writes no `lookups` block and `validate.py` rule 2 fails without it. Then
  `gs_report.py --write`; check invariant 1.
- **WI-4 - class definition and provenance.** Author `class-definition.json`
  (Decision 3) and `provenance.json` (source, extraction, derivation, window and
  scheme-11 facts, oracle by `gs_report.py`).
- **WI-5 - parity.** Register the fixture (`corpus-registry.json`: parity mode,
  `proxy-gs-report` oracleRef, notes) and run parity; fix fixture data until exact.
  A parity difference that is a model gap is a backlog stub, not a change.
- **WI-6 - parallel run.** Add the `parallel-run` mode, `replay.parallelRun.landingInstrument`
  (Decision 4, `basisRef` naming scheme 11) and `parallel-run/80-nz-m-ales200.json`
  with R5-R6 in `excludedOracleCells`; triage every difference (Decision 5);
  record counts by grain and cause; `seedPairing` `witness`/`done` with its `why`
  and `ledger` citation.
- **WI-7 - regen and gate.** `corpus.py regen`, `validate.py`, the extract unit
  tests, then the full gate on both stores: build, tests, `dotnet format
  --verify-no-changes`, `build/check-inspections.sh`, strict ledger mode,
  `build/check-citations.sh` silent.

## Acceptance criteria

- [x] `ales-nz-nats-2020` parity replay passes with a ledger of 0: 76 raw and 76
  normalised cells compared (73 flown, 3 absent slots at 0), placings equal to the oracle, on sqlite and
  postgres.
- [x] `ales-nz-nats-2020` replays against `80-nz-m-ales200` with no draw refusal;
  strict ledger mode passes with every difference explained; measured counts by
  grain and cause and the final placings (including pilots 101 and 102, and pilot 86's
  total) are recorded in the completion note.
- [x] `ales-sample-comp` parity and parallel-run, and every other fixture's replay
  case, pass unchanged on both stores after WI-1.
- [x] `parallel-run-mapping.md` and `index.md` show the fixture (regenerated);
  `corpus.py regen --check`, `validate.py --registry ...` and the extract unit tests
  pass.
- [x] `gliderscore/NZContests.mdb` is untracked; nothing under `src/`, `tools/` or
  `docs/` changes.

## Cross-reference (house rule 2)

No conflict found. `docs/users.md` (Organiser, Pilot) is served; NFR-1 and NFR-2
hold (all variance sits in the fixture's class data, the declared tape and the
ledger); `NZ.7.4(b)(v)`/`(d)(iv)` (landing added after normalising) and `NZ.4.13`
(landing table, next full metre) are cited as the seed's side and not edited; no new
domain concept is introduced.

## Completion note (2026-11-24)

**Track:** standard. NZ master comp 46 is now the fixture `ales-nz-nats-2020` (R1-R4
of 6 drawn rounds, 73 flown rows plus 3 absent slots); the only code edit is test
support in `ReplayDriver.cs`; nothing under `src/`, `tools/` or `docs/` changed.

- **WI-1:** the replay harness binds the seed parameter `groupSize` to the smallest
  drawn group (Decision 6): 5 for comp 46 (R1 groups 5, 7, 7), 10 for
  `ales-sample-comp` (unchanged). All 80 `gliderscore` replay cases pass on sqlite
  and postgres with the strict ledger.
- **Parity:** exact against the fixture's own class definition; ledger 0, 76 raw and
  76 normalised cells compared, 19 pilots ranked, placings equal the oracle.
- **Parallel run against `80-nz-m-ales200.json`:** no draw refusal; 3 ledger entries
  covering 113 cells, all triage kind 1, strict ledger mode passes. Raw: 66 cells
  (GS folds the scheme-11 landing points into the pre-normalisation raw, the seed adds
  them after normalising, `NZ.7.4(b)(v)` and `(d)(iv)`; each differs by exactly its
  landing points). Normalised: 45 cells (GS half-up whole numbers against the seed's
  exact ratio, `NZ.7.4(d)(iii)` states no precision). Ranking: 2 lines, both for pilot
  102 (GS ties 101 and 102 on 3577, rank =10; the seed's exact totals are 3577.3957 and
  3577.1832, places 10 and 11). Every other placing is exact.
- **Pilot 86:** total 4194 in GS and 4194.997 in the seed, first on both. The
  parallel run compares placings, not totals, so it has no ledger entry.
- **Gates:** full gate passed except `CorsPreflightSmokeTests`, the intermittent
  failure already in `kanban/tech-debt.md` (three failures across two runs, all passing
  alone on both stores). Code review found no score or logic problem; four data and
  wording findings (a count of 111 for 113, citations naming the wrong rules file,
  `minRounds` 4 against the siblings' 1, a stale class-M line) and one comment clause
  were fixed.
- **Follow-up:** `60-f5l.json` also takes `groupSize`; the F5L story
  (`kanban/backlog/f5l-nz-nats-2024-parallel-run.md`) must check that binding the
  smallest preliminary group does not also cap the fly-off group.
