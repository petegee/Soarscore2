# Story stub - F5K NATs 2025 (NZ master comp 148) parity and parallel run

**Started:** 2026-11-23

**Correction 2026-11-24 (plan audit, owner-approved):** WI-1/WI-2 now supply the
pilots' `Pilots.json` rows for the init; Decision 3 no longer ledgers the drop (it
never fires in four rounds); WI-2 lists what the sibling `competition.json` really
carries (no `F5K` family row) and two stale "Before starting" bullets are struck;
invariant 4 and WI-5 describe the eight-round prescription and `excludedOracleCells`.
Re-audit (same day): WI-2 no longer adds `scheduleTables.F5KDataByRound` (no such
table in the master) and takes the NZ-master triage block, not the server one.

**Raised:** 2026-11-23 (owner: add an F5K competition from the NZ master to the
parallel-run set)

**Refined:** 2026-11-23 (product-owner; premises re-verified against
`gliderscore/NZContests.mdb` and the tree, nothing written to the repo).

## What

Curate NZ master comp 148, "F5K NATs" (GS class `F5K2024`, 2025-01-01), as a
fixture, build its oracle with `gs_report.py` (skill `gs-oracle-from-report`),
run it in parity against its own class definition, then parallel-run it against
`tools/Soarscore.SeedData/json/40-f5k.json` and land the ledger.

## Why it matters

The Organiser and Pilot (`docs/users.md`) need to see that Soarscore scores an
F5K round as GliderScore did. The only F5K fixture today, `f5k-ni-round-2`, is a
six-round club snapshot from the GliderScore server. This is a real national
championship from the Jet master, so it checks the same seed on a second source
format and a second event. Example: round 2 is task B and a pilot's four flights
score time plus launch-height bonus; if the seed rounded or capped differently
from GliderScore, every group's 1000-point base moves.

## Before starting

Facts measured 2026-11-23 from `gliderscore/NZContests.mdb`; re-verify (rule 8).

- Comp 148: 11 pilots, 2 groups, 8 drawn rounds, rounds 1-4 scored (44 rows),
  rounds 5-8 wholly unflown `Updated='False'` placeholders. The oracle's scored
  window is therefore R1-R4 with R5-R8 in `excludedRounds`.
- Settings: `Drop1AtRound` 5 (never fires in 4 scored rounds), `GroupScoreOption`
  1, `GroupScoreDecimals` 1, `RoundOrTruncate` 0, no teams, no series or merge
  links.
- Schedule A, B, C, D, A, B, C, D, each at ref height 60 m; `f5kBonusTable` 1;
  `f5kGroupsPerRound` 2. Flights sit in `Flight1..4` as query strings, the same
  encoding as `f5k-ni-round-2`.
- Seed catalogue A-D matches the schedule (gate G1); the other gates are
  re-verified below.
- `gs_report.py --init-from-extract` copies only the `Dur` family and the F3K
  task table, so the F5K schedule and bonus lookup are added to `competition.json`
  by hand (WI-2). A scratch `--init-from-extract 148` followed by `gs_report.py`
  runs clean and prints a plausible report (Joe Wurts 3880.9, Kevin Botherway
  3621.4, Peter Williams 3522.0 over R1-R4; round cells such as Peter Glassey R1
  985.4 and R2 702.0 equal the persisted `NormalisedScore`), so the proxy's generic
  cell path works for this comp.
- The existing F5K fixture has no `CompNo` (surrogate 0, server source); this one
  has a real `CompNo` 148. Comps 163 and 167 are the same class and could follow.

## Premises re-verified 2026-11-23 (kanban rule 8)

- **MDB facts hold:** comp 148 has 11 pilots (75, 77, 79, 80, 82, 95, 96, 99,
  102, 104, 105), 88 `Scores` rows (TaskNo 6, two groups of 5 and 6 per round, no
  re-flight, every `Penalty` 0), rounds 1-4 `Updated='True'` (44 rows), rounds 5-8
  `Updated='False'` placeholders. `Comps`: Drop1AtRound 5, Drop2-5 99,
  GroupScoreOption 1, GroupScoreDecimals 1, RoundOrTruncate 0, DropScoreOption 0,
  no teams, GSCompClass `F5K2024`, CompDate 2025-01-01, venue Carterton.
  `F5K`: groups per round 2, bonus table 1, ref height 60. Schedule A, B, C, D, A,
  B, C, D at 60 m. `F5KBonusData` ladder 1 is the same four rungs the
  `f5k-ni-round-2` fixture carries (-1: 0.5, 0: 0, 1: 1.0, 11: 3.0).
- **Harness is already F5K-aware:** `ReplayDriver` decodes `Flight1..4` for the
  whole `F5K*` family (task A, B, C, D; E refuses), reads
  `scheduleTables.F5KTaskandRefHeightByRound`, and replays a scored-window snapshot
  of a longer drawn schedule (`f5k-ni-round-2` is R1-R6 of 10). This comp is R1-R4
  of 8, the same path. No `src/` change is expected.
- **Runnability gates (`parallel-run-mapping.md`):** G1 task codes A-D are all in
  the seed catalogue; G2 one task per round; G3 the F5K capture map supplies
  flightTime, launchAltitude, landedInPilotArea, landedOnField and
  overflewLandingWindow on every flight; G4 no penalty rows; G5 no landing
  evidence (F5K has none); G6 no series, merge or prelim link. Gate G3 is proven for
  tasks A-D by `f5k-ni-round-2` and re-proven by this run.
- **Seed group minimum:** `40-f5k.json` takes `minPerGroup` as a parameter and
  F5K states no minimum, so the 5 and 6 pilot groups need only the parameter bound
  to the smallest group (5), as the harness derives it.
- **The pilot names** in the NZ master slices are carried as in the existing NZ
  fixtures (`f3b-nz-series-2`); no new redaction rule applies.

## Decisions (owner, 2026-11-23)

**Track:** standard - fixture data, registry and ledger; no new scoring behaviour
and nothing under `src/` or `tools/`. A real scoring defect or a harness gap found in
triage stops the story: the fix is a new **full** story or a backlog stub (house
rule 6), never a quiet change.

1. **Scored window R1-R4, R5-R8 excluded.** The oracle's `scoredWindow` is rounds
   1-4 and `excludedRounds` is `[5, 6, 7, 8]` (GliderScore's drop reads only up to the
   last `Updated` round). All eight rounds stay in `scores-raw.json`, as
   `f5k-ni-round-2` keeps its unflown rounds.
2. **Source is the NZ master only.** Comps 163 and 167 (same class) are not part of
   this story; they would be separate stories if the owner wants them.
3. **Ledger, not seed edit.** Differences from `40-f5k.json` that move a cell (GS
   half-point raws against the seed's whole-point truncation `5.5.10.15`, GS
   HalfUp-1dp normalisation against the seed's whole-point rounding) become named
   ledger cells stating GS's effective value and the seed's. GS's `Drop1AtRound` 5
   against the rulebook's drop-from-7 (`5.5.10.16`) moves no cell in four scored
   rounds, so it is not a ledger entry (the strict ledger rejects a stale entry);
   it is recorded as "never fires in four rounds" in the pairing `why` and the
   ledger provenance. The seed is not changed.
   **Added 2026-11-24 (owner):** a fourth ledger entry for the launch-bonus guard
   is kept. GS stores `f5kMinTimeForHeightBonus` 0 for this comp, so it pays the
   below-NLH bonus on pilot 102's zero-second flight (R1 G2, 39 m launch: raw 246.5);
   the seed follows `5.5.10.4` (no bonus for a flight under 30 s: raw 236). The class
   definition mirrors GS with a `launchAltitude >= 1` guard, and the entry cites
   `5.5.10.4`.
4. **Own class definition for parity.** `class-definition.json` adapts
   `f5k-ni-round-2`'s (GS-mirrored: HalfUp 0.1 normalisation, no raw truncation, one
   drop at 5), with the schedule and `minPerGroup` of this comp. The core is not
   touched (NFR-1).

## Test plan

- **Invariants** (pinned witness cells and the strict ledger; no new generators):
  1. **Oracle is the report.** `gs_report.py <slug> --write` reproduces
     `expected-result.json` byte for byte, and its R1-R4 per-round cells equal the
     persisted `Scores.NormalisedScore` for every one of the 44 scored rows.
  2. **Window honesty.** Only R1-R4 cells are compared (44 raw, 44 normalised);
     R5-R8 rows stay intact in `scores-raw.json` and no unflown placeholder is
     scored as a zero.
  3. **Parity is exact.** Replayed against its own class definition every raw,
     normalised and ranking cell equals GS (ledger size 0); the drop never fires in
     four rounds.
  4. **No draw refusal.** The seed run prescribes all eight drawn rounds (tasks A-D
     twice, groups of 5 and 6) with no `prescribeDraw.*` refusal; only R1-R4 are
     entered and completed.
  5. **Ledger is complete and minimal.** Every ledger entry names a cell that
     really differs and every differing cell has one (strict ledger mode, no stale
     entry); each names its effective GS setting and the seed's rule ref.
  6. **Placings are stated.** The final-placing grain is either exact or each
     moved pilot is named with the cell that moved him.
  7. **Registry coherence.** `corpus.py regen --check` and `validate.py --registry
     tests/GliderscoreFixtures/corpus-registry.json` pass; the new row is `done`
     with a `ledger` citation; `python3 -m unittest discover
     tests/GliderscoreFixtures/extract` passes.
- **Scenarios** (registry cases run by `GliderscoreReplayTests.Replay_matches_GliderScore`,
  one `parity` and one `parallel-run` mode on the new entry; no new feature files):
  - *`f5k-nz-nats-2025 / parity`.*
  - *`f5k-nz-nats-2025 / parallel-run / 40-f5k`.*
  Each runs on both stores (`SOARSCORE_TEST_STORE`).

## Work items

- **WI-1 - slice.** Extract the NZ master to scratch and commit only comp 148's
  rows as `tests/GliderscoreFixtures/f5k-nz-nats-2025/extract/`, cut as the sibling
  NZ slices were (`Comps`, `CompPilots`, `Scores`, `DBParams`, `comps-field-provenance`,
  plus the `F5K`, `F5KTaskandRefHeightByRound` and `F5KBonusData` rows). The master
  `.mdb` is never staged.
- **WI-2 - oracle.** Write the oracle block (Decision 1, `discardUnit` `round`). Run
  `gs_report.py --init-from-extract 148` with the 11 pilots' `Pilots.json` rows
  present in the fixture's `extract/` (copied from the scratch extract and removed
  before staging, as the sibling slices did), so `entries.json` carries all 11 pilot
  rows with names. Hand-extend `competition.json` with
  `scheduleTables.F5KTaskandRefHeightByRound` (the 8 rows: A, B, C, D, A, B, C, D at
  60 m) and `lookups.f5kBonusSchemes`, as `f5k-ni-round-2` carries them
  (its `familyRows` is empty, so no `F5K` family row is added). Do not add
  `scheduleTables.F5KDataByRound`: it is server-only curation metadata, the NZ
  master has no `F5KData` table, and the replay never reads it. The triage block is
  the NZ-master form (`f3b-nz-series-2`): the `UseTeams`, `UseTeamProtection` and
  `NbrForTeamScore` the init writes, plus `CompSeriesNo`, `PrelimCompNo` and
  `MergedComps` from comp 148's `Comps` row, so `validate.py` really checks gate G6.
  Then `gs_report.py --write`. Check invariant 1.
- **WI-3 - class definition and provenance.** Author `class-definition.json`
  (Decision 4) and `provenance.json` (source, extraction, derivation, the four
  drop and window facts, oracle by `gs_report.py`).
- **WI-4 - parity.** Register the fixture (`corpus-registry.json`: parity mode,
  `proxy-gs-report` oracleRef, notes) and run parity; fix fixture data until it is
  exact. A parity difference that is a model gap is a backlog stub, not a change.
- **WI-5 - parallel run.** Add the `parallel-run` mode and `parallel-run/40-f5k.json`
  ledger, declaring R5-R8 in its `excludedOracleCells` as the sibling's does; triage
  every difference (Decision 3); record counts by grain and cause;
  `seedPairing` `witness`/`done` with its `why` and `ledger` citation.
- **WI-6 - regen and gate.** `corpus.py regen` and `validate.py`, the extract unit
  tests, then the full gate on both stores: build, tests, `dotnet format
  --verify-no-changes`, `build/check-inspections.sh`, strict ledger mode,
  `build/check-citations.sh` silent.

## Acceptance criteria

- [x] `f5k-nz-nats-2025` parity replay passes with a ledger of 0: 44 raw and 44
  normalised cells compared, placings equal to the oracle, on sqlite and postgres.
- [x] `f5k-nz-nats-2025` replays against `40-f5k` with no draw refusal; strict
  ledger mode passes with every difference explained; the measured counts by
  grain and cause and the final placings are recorded in the completion note.
- [x] `parallel-run-mapping.md` and `index.md` show the fixture (regenerated);
  `corpus.py regen --check`, `validate.py --registry ...` and the extract unit tests
  pass.
- [x] `gliderscore/NZContests.mdb` is untracked; nothing under `src/`, `tools/` or
  `docs/` changes.

## Cross-reference (house rule 2)

No conflict found. `docs/users.md` (Organiser, Pilot) is served; NFR-1 and NFR-2
hold (all variance is in the fixture's class data and the ledger); the F5K rules
(`5.5.10.15` whole-point truncation, `5.5.10.16` drop-from-7) are cited as the
seed's side of the ledger and are not edited; no deferred decision covers a parallel
run of F5K; no new domain concept is introduced.

## Completion note (2026-11-24)

**Track:** standard. Comp 148 is now the fixture `f5k-nz-nats-2025` (R1-R4 of 8
drawn rounds, 44 scored rows); no change under `src/`, `tools/` or `docs/`.

- **Parity:** exact against the fixture's own class definition; ledger 0, 44 raw and
  44 normalised cells compared, placings equal the oracle; sqlite and postgres.
- **Parallel run against `40-f5k.json`:** no draw refusal (eight rounds prescribed,
  `minPerGroup` 5); 48 cells differ in 4 ledger entries, all triage kind 1, strict
  ledger mode passes. Raw: 15 cells where GS keeps half-points and the seed truncates
  (`5.5.10.15`, delta -0.5) and 1 cell (R1 G2 pilot 102: GS 246.5, seed 236) from the
  launch-bonus guard (`5.5.10.4`, GS stores a minimum time of 0). Normalised: 31 cells
  from GS's half-up 1 dp against whole-point rounding, and pilot 102's cell downstream
  (455.6 against 436). Final placings: 11 of 11 exact. The drop at round 5 never fires
  in four rounds and is not a ledger entry.
- **Owner decisions:** the fourth ledger entry (launch-bonus guard, class definition
  guard `launchAltitude >= 1`) kept, citing `5.5.10.4`.
- **Gates:** full gate passed; code review clean apart from two ledger-text counts,
  fixed. One full-suite run showed six unrelated failures that passed on re-run
  (2632 of 2632); the Marten one is recorded in `kanban/tech-debt.md`, the CORS one
  was already there.
- **Not witnessed:** a long flight with a recorded launch height of 0.
