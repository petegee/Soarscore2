# Story — Pair the GliderScore F3K fixtures with the NZ F3K GliderScore seed

**Started:** 2026-11-19
**Raised:** 2026-11-18 (split out of `kanban/completed/f3k-gliderscore-variant-mapping.md`
re-refinement)
**Refined:** 2026-11-19 (sample comp dropped, owner; plan audit corrections applied
2026-11-19)

## What

Pair two of the F3K fixtures the corpus holds (`f3k-june-2020`,
`f3k-southern-fling`) with the seed
`85e-nz-f3k-gliderscore` (landed; `tools/Soarscore.SeedData/json/85e-nz-f3k-gliderscore.json`),
run seed parity and parallel-run on each, and land one ledger per pair. The two
registry rows and `tests/GliderscoreFixtures/parallel-run-mapping.md` leave
`refused`; the harness learns the poker capture (`targetTime` and `flightTime`
from the one GS slot value, where the class declares `targetTime`); every
difference from GS's effective rounding, drops and tie-break chain is a
divergence-ledger entry. The one seed edit is the group minimum marked "should"
(Decision 5).

`f3k-sample-comp` is **not paired** (owner, 2026-11-19): it is GliderScore's shipped
example data (ZZ test names), and four of its nine rounds are `X` placeholders. Its
registry row stays `refused` at G1 (`X`).

**Out of scope** (house rule 6): the third witness, NZ-master comp 33 (a real penalty
row, poker and ladder rounds), is the follow-on story
`kanban/backlog/f3k-gliderscore-extra-comps.md`.

## Why it matters

The **Organiser** and **Pilot** (`docs/users.md`) need evidence that Soarscore
scores an F3K round the way GliderScore did. The seed class alone proves nothing
until a real comp runs against it. F3K is the most-flown class in the NZ master,
and no GliderScore F3K round has ever been parallel-run.

Worked example: in `f3k-june-2020`, round 5 is `M` (huge ladder, 3/5/7 min) and
round 7 is `E(1)` (poker, three targets). Today both refuse at gate G1. After this
story the whole 13-round comp replays. GliderScore flew it with no drops; the seed
drops each pilot's worst round (one drop from six rounds) and breaks ties by best
dropped score, so the ledger shows, pilot by pilot, where that moves a placing.

## Premises re-verified 2026-11-19 (kanban rule 8)

- `85e-nz-f3k-gliderscore.json` exists. The variant-mapping story and ladder `D`
  are both in `completed/`; **the ladder is no longer a dependency**.
- All three F3K fixtures are `refused` at G1 in `parallel-run-mapping.md`; the seed row
  `85e-nz-f3k-gliderscore.json` is `uncovered`, pairing owned by this story.
- Schedules: june-2020 `B(1) D(1) G H M A(2) E(1) C(1) I J K L F` (13 rounds);
  southern-fling `K I A(2) E H G J C(1) D F B(1) H G B(2) C(1)` (15 rounds).
  Every code in the two paired schedules is in `85e`.
- `ReplayDriver.F3KSlotMap` already holds every code the two paired schedules use
  (including `E` with five slot columns, `D` with seven, `C(3)` with five). It has
  **no capture rule that turns a poker slot into a target**; poker rows go through
  the plain skip-zeros walk (`CaptureSlotsSkippingZeros`) today, and
  `CaptureF3KInputs` keys on the task letter and never reads the class definition. It
  also has no entries for the `85e` codes no fixture uses (`C(2)`, `E(2)`, `L(1)`).
- The fixtures' own `class-definition.json` declares `E` / `E(1)` with only
  `flightTime` (`flights: all`), no `targetTime`. The existing parity replays use it and
  pass today, so the poker rule must not run under it.
- GS only stores a poker slot that was achieved, so a recorded slot means the target
  was reached; `targetTime == flightTime` never changes the outcome. `85e` cuts
  `targetTime` to the whole second while `flightTime` keeps 0.1 s: june-2020 round 7
  (`E(1)`) has fractional slots (pilot 75: 277.5 s, GS raw 577.5; pilot 77: 207.6 s, raw
  567.6; pilot 82: 285.5 s, raw 585.5). Under `85e` they score 277, 207 and 285. Southern-
  fling round 4 (`E`) has none.
- Southern-fling round 9 is the ladder `D`: in 12 of its 14 rows the Landing and
  Deduction columns hold real rungs 6 and 7 (e.g. pilot 79 flew 30/45/60/75/90/105/120;
  GS stored 525). `85e`'s ladder (start 30 s, step 15 s, 7 rungs) scores those rows the
  same, so they do not differ.
- GS effective settings are in the fixtures' notes, not in a stored setting: southern-fling's
  `provenance.json` records 1 dp rounding and that no drop can fire ("half-up" is in its
  `expected-result.json` notes) (its
  `competition.json` `scoring` is null); june-2020's `provenance.json` records only the
  half-up 1 dp rounding, and "no drops" is in `competition.json` `scoringCaveats` and the
  `expected-result.json` notes (its `scoring` holds `RoundOrTruncate` 0 and
  `DropScoreOption` 0). `85e` also normalises half-up to 0.1. The real expected difference is the seed's one-drop-from-six and its
  tie-break chain (best dropped score, then fly-off), shown at the ranking grain.
- The fixtures already carry `divergences.json` for the *literal-record*
  (parity) path. The seed path needs its own ledger under `parallel-run/`, as
  `f5j-nz-south-island/parallel-run/30-f5j.json` does. Cite the new files as
  `tests/GliderscoreFixtures/<slug>/parallel-run/85e-nz-f3k-gliderscore.json`.
- june-2020 round 7: four pilots (85, 101, 102, 128) were cancelled in group 3 and
  re-flown in a new group 4; the parity ledger holds 8 `excludedOracleCell` entries
  (4 pilots × 2 grains). Southern-fling pilot 89 (retired, absent R9–R15) is carried by
  7 `flightLess` slots (rounds 9–15, group 3) in the registry's `replay.syntheticSlots`,
  used by both replay modes; the parity ledger shows them as 14 `syntheticSlot` entries
  (7 slots × 2 grains). june-2020 also carries 3 double-precision raw cells (deferred decision R1:
  ledgered, never tolerated).
- The seed parallel-run host is `GliderscoreReplayTests.Replay_matches_GliderScore`,
  driven by the registry, not `MultiTaskReplayTests.cs` (the F3B multi-task self-test).
- `validate.py` takes a fixture folder, `--registry <path>` or `--self-test`; it has no
  `--index`.

- `85e` sets `minPerGroup: 5` on all 22 tasks and no `minEnforcement`, so an undersized
  group is a hard refusal (`prescribeDraw.groupBelowClassMinimum`,
  `Competition.cs` `CheckPrescribedGroups`); `kanban/deferred-decisions.md` keeps F3K's 5
  hard in the FAI seed. june-2020 round 7, after the re-draw clean-up (group 3's four cancelled
  zero rows dropped), has four groups of 4, 3, 4 and 4 (all other rounds 5/5/5), so the
  whole draw would refuse. The parity
  replay passes only because the fixture's own class allows groups of 2. Southern-fling
  draws 5/5/5 in rounds 9–15 once pilot 89's 7 flight-less slots sit in group 3.

## Decisions (owner, 2026-11-19)

**Track:** standard — harness capture and ledger data; no new scoring behaviour and
nothing under `src/`. A real scoring defect found in triage stops the story: the fix
is a new **full** story (house rule 6).

1. **Pairing order is by risk.** `f3k-june-2020` first (13 codes, no `X`, no
   ladder `D`, no poker-5), then `f3k-southern-fling` (adds poker-5 `E` and ladder
   `D`). Each lands as its own commit with its own ledger and its own registry row, so
   one stuck pair never blocks the other.
2. **`f3k-sample-comp` is not paired; the third witness is a separate story.**
3. **Ledger, not seed edit** (except Decision 5). The seed is GS's task table and the FAI
   carry-overs listed in the variant-mapping story. A difference in rounding, drop slots, tie-break
   chain, whole-second poker targets or the 2024 window cut is a ledger entry stating the
   effective GS setting and the seed value; never a change to `85e`.
4. **The poker rule is class-data driven.** The harness captures `targetTime` only when
   the class in use declares a `targetTime` metric for that task (true under `85e`, false
   under the fixture's own class), never by task letter.
5. **`85e`'s group minimum is "should" (owner, 2026-11-19, Option A).** The class records
   NZ club practice, not the rulebook: GliderScore itself flew 3- and 4-pilot groups, as
   the F3B seed does (owner decision 2026-11-16). `MinEnforcement = Should` on every
   `85e` group constraint; the FAI `10-f3k` seed stays hard. june-2020 then replays with
   four recorded warnings (round 7, groups 1–4) and southern-fling with none.
   This is the only seed edit; it is class data, so nothing under `src/` changes and the
   track stays standard. Option B (leave the seed, refuse june-2020) was declined.

## Test plan

- **Invariants** (property tests where generation helps; otherwise pinned witness cells):
  1. **No draw refusal.** Every task code in each paired fixture's replayed round
     window is in `85e`'s catalogue and no group is refused: the draw never raises
     `prescribeDraw.taskNotInCatalogue` or `prescribeDraw.groupBelowClassMinimum`.
     june-2020 records exactly four group-minimum warnings (round 7, groups 1–4, sizes 4/3/4/4),
     southern-fling none.
  2. **Poker capture sends exact values.** For every poker round (`E`, `E(1)`) under a
     class that declares `targetTime`, each captured flight is sent with
     `targetTime == flightTime ==` the GS slot value; a zero slot produces no flight; at
     most five (`E`) or three (`E(1)`) flights are captured per pilot. Under a class
     without `targetTime` the capture is unchanged from today (the parity replays still pass).
  3. **Raw grain exact unless ledgered.** For every in-window `(round, group, pilot)`
     cell, Soarscore's raw score equals GS's `RawScore`, or the cell is in the ledger
     with a stated cause. The expected entries include the three june-2020 fractional
     poker cells (pilots 75, 77, 82, round 7; cause: whole-second seed target against a
     fractional GS slot) and the three double-precision cells. No unexplained difference
     (strict ledger mode passes).
  4. **Ledger is complete and minimal.** Every ledger entry names a cell that really
     differs; every differing cell has an entry (`SOARSCORE_GS_LEDGER_MODE=strict`
     passes, no stale entry). A `D` row is ledgered only if its raw score differs.
  5. **Normalised and ranking grains differ only for stated settings.** Any
     normalised-grain difference is explained by the effective GS rounding (from
     `provenance.json`) or by a ledgered raw cell above; any placing difference is
     explained by the seed's drop or tie-break chain. The ledger entry names which.
  6. **The seed changes only in enforcement.** The sole difference in
     `85e-nz-f3k-gliderscore.json` is `minEnforcement: "Should"` on its group constraints
     (no task, metric or penalty differs); the JSON regenerates byte-identical from the
     C#; the FAI `10-f3k.json` is unchanged; no file under `src/` changes (NFR-1, NFR-2).
  7. **Registry coherence.** `corpus.py regen --check` and
     `validate.py --registry tests/GliderscoreFixtures/corpus-registry.json` pass; each
     paired row has character, `done` status and a `ledger` citation; no row cites
     `refused` for a gate that now passes.
- **Scenarios** (registry cases run by `GliderscoreReplayTests.Replay_matches_GliderScore`,
  one new `modes` entry per fixture; no new feature-file scenarios):
  - *`f3k-june-2020 / parallel-run / 85e-nz-f3k-gliderscore`.*
  - *`f3k-southern-fling / parallel-run / 85e-nz-f3k-gliderscore`, poker of five and ladder included.*
  Each runs on both stores (`SOARSCORE_TEST_STORE`).

## Work items

- **WI-0 — group minimum.** In `tools/Soarscore.SeedData/SeedNzF3kGliderscore.cs` set
  `MinEnforcement = MinEnforcement.Should` on every group constraint with a comment saying
  why in words (GS flew groups under 5; NZ club practice, not the rulebook), as `SeedF3B.cs`
  does; regenerate `json/85e-nz-f3k-gliderscore.json`; confirm june-2020 round-7 group
  sizes (4/3/4/4); re-check any test that pins `85e` (`NzF3KGliderscoreSeedPropertyTests`, the
  catalogue steps) and its content hash; amend the F3K line of
  `kanban/deferred-decisions.md` ("shall-hard unchanged: F3K 5") to say the FAI seed stays
  hard and `85e` is "should" by owner decision 2026-11-19.
- **WI-1 — poker capture.** Add to the replay harness a poker rule for `E` and `E(1)`:
  when the class in use declares `targetTime` for the task (Decision 4), each non-zero
  GS slot becomes one flight with `targetTime == flightTime ==` slot value, in slot order
  (invariant 2); otherwise the plain capture stays. Unit-test both branches on
  `f3k-southern-fling` and `f3k-june-2020` poker rows.
- **WI-2 — pair `f3k-june-2020`.** Replay all 13 rounds against `85e`; triage every
  difference into `parallel-run/85e-nz-f3k-gliderscore.json`; record the measured
  outcome (counts by grain and cause). Round 7's re-draw (pilots 85, 101, 102, 128
  cancelled and re-flown): confirm the existing D5 dedup holds on the seed path, with the
  four pilots' oracle cells in the ledger's `provenance.excludedOracleCells`. Ledger the
  three fractional poker cells and the three double-precision cells.
- **WI-3 — pair `f3k-southern-fling`.** Same, 15 rounds, with ladder `D` and
  five-flight `E`. Pilot 89 is carried by the registry's `replay.syntheticSlots` on the
  seed path as on the parity path. Ledger a `D` row only where its raw score actually
  differs.
- **WI-4 — effective GS-versus-seed settings.** For each fixture read the comp's
  effective rounding, drop and tie-break behaviour from the notes named in the premises
  (`provenance.json`; for june-2020 also `scoringCaveats` and the `expected-result.json`
  notes), wording stored-null settings as the `30-f5j` ledger does ("stored null, effective 1") and show which seed values differ; these become
  the ledger's causes (variant-mapping story difference 6).
- **WI-5 — registry and mapping.** For each paired fixture: add a `modes` entry
  `{mode: "parallel-run", seed: "85e-nz-f3k-gliderscore", ledgerSize, expect: {raw,
  normalised, ranking}, warningCount}` (pin `warningCount`: undersized groups warn — june-2020 pins 4, round 7
  groups 1–4 against `85e`'s 5-pilot minimum; southern-fling pins 0); replace the row's `seedPairing` with `{seed: "85e-nz-f3k-gliderscore.json",
  character: "witness", status: "done", why: "… \`ledger
  tests/GliderscoreFixtures/<slug>/parallel-run/85e-nz-f3k-gliderscore.json\`"}`; delete
  `uncoveredReason` from the `85e` seed entry; update the `10-f3k.json` and
  `85b-nz-f3k-ndc.json` reasons that name these two rows as refused; rewrite the
  `f3k-sample-comp` row's `why` (not paired, owner 2026-11-19; `X` refuses under `85e` too;
  no citation of this story, which moves to `completed/`); correct the
  southern-fling registry note that calls `Landing=145.0` a phantom (it is ladder rung 6).
  Run `corpus.py regen` and `validate.py --registry …`.
- **WI-6 — gate.** Full gate on both stores: build, tests, `dotnet format
  --verify-no-changes`, `build/check-inspections.sh`, strict ledger mode,
  `build/check-citations.sh` silent. At finish, re-point the citations in
  `kanban/backlog/f3k-gliderscore-extra-comps.md` to the `completed/` path (kanban rule 2).

## Acceptance criteria

- [ ] `f3k-june-2020` and `f3k-southern-fling` each replay against
  `85e-nz-f3k-gliderscore` with no draw refusal (neither `taskNotInCatalogue` nor
  `groupBelowClassMinimum`), on sqlite and postgres; june-2020 shows 4 group-minimum
  warnings, southern-fling none.
- [ ] Each pair has a ledger at
  `tests/GliderscoreFixtures/<slug>/parallel-run/85e-nz-f3k-gliderscore.json`;
  strict mode passes with every difference explained.
- [ ] Poker rows (`E`, `E(1)`) send `targetTime == flightTime` under `85e` and are
  unchanged under the fixtures' own class; tests show both, and the existing parity
  replays still pass.
- [ ] `parallel-run-mapping.md` shows the two rows `done`; the sample-comp row stays
  `refused` (G1, `X`); the seed `85e` is `witness`, not `uncovered`; `corpus.py regen
  --check` and `validate.py --registry tests/GliderscoreFixtures/corpus-registry.json`
  pass.
- [ ] The measured outcome of each pair (differences by grain and cause) is
  recorded in the story's completion note.
- [ ] `85e-nz-f3k-gliderscore.json` differs from before only by `minEnforcement: "Should"`
  and regenerates byte-identical; the diff touches nothing under `src/` or `docs/`
  (`kanban/deferred-decisions.md` is the one board file amended).

## Cross-reference (house rule 2)

Checked against `docs/users.md` (Organiser, Pilot: trustworthy standings), NFR-1/2
(class is data, seed untouched; the harness keys on the declared metric, not the class)
and `docs/rules/f3k.md`: no conflict. NFR-4 (a missing score never gates results) is
untouched: no pilot is missing in either fixture. `docs/rules/nz/` has no rule for the
non-NDC tasks, so the ledger reasons cite GS settings, not a rulebook. No new glossary
concept. `kanban/deferred-decisions.md` already settles `U10`/`U15` as left out (no
pairing fixture uses them) and that double-precision leftovers are ledgered, never
tolerated.

## Completion note (2026-11-20)

Track: standard. Nothing under `src/` or `docs/` changed. `85e-nz-f3k-gliderscore`
differs only by `minEnforcement: "Should"` on the group minimum (owner, 2026-11-19).

**f3k-june-2020** — 4 group-minimum warnings (round 7 draws 4/3/4/4). 9 ledger entries,
195 of 199 oracle cells compared (4 excluded cells, pilots 85, 101, 102, 128).
- Raw, 6 cells: 3 binary64 artefacts (R4 P85, R5 P77, R5 P128) and 3 fractional poker
  cells, because the seed truncates `targetTime` to whole seconds (R7 P82 585.5→585,
  P75 577.5→577, P77 567.6→567).
- Normalised, 5 cells: the round 7 cascade from those poker cells.
- Ranking, 3 swaps (4/5, 7/8, 10/11), 6 pilots: all caused by the seed's one drop. The
  poker cascade alone changes no placing.

**f3k-southern-fling** — 0 warnings. Raw and normalised match GS on all 218 oracle
cells, including five-flight poker `E` and ladder `D`, so no `D` row is ledgered. The
only differences are pilot 89's seven retired flight-less seats (R9–15), 14 cells in 2
entries. Ranking exact.

No scoring defect found. Gate: build, format, inspections, citations clean; 2589 of 2590
tests (the one failure, `CorsPreflightSmokeTests`, returned 401 once in the sqlite full
run, passes alone and passed on postgres: a flake outside this story); BDD postgres
404 of 404. Review fixes: round 9 ladder wording (12 rows reach rung 6, 6 of them rung 7)
and a zero-slot poker test case.
