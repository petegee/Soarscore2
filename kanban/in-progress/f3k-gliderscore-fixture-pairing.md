# Story — Pair the GliderScore F3K fixtures with the NZ F3K GliderScore seed

**Started:** 2026-11-19
**Raised:** 2026-11-18 (split out of `kanban/completed/f3k-gliderscore-variant-mapping.md`
re-refinement)
**Refined:** 2026-11-19 (sample comp dropped, owner)

## What

Pair two of the F3K fixtures the corpus holds (`f3k-june-2020`,
`f3k-southern-fling`) with the seed
`85e-nz-f3k-gliderscore` (landed; `tools/Soarscore.SeedData/json/85e-nz-f3k-gliderscore.json`),
run seed parity and parallel-run on each, and land one ledger per pair. The two
registry rows and `tests/GliderscoreFixtures/parallel-run-mapping.md` leave
`refused`; the harness learns the poker capture (`targetTime` and `flightTime`
from the one GS slot value); every difference from GS's per-comp rounding, drops
and tie-break chain is a divergence-ledger entry, never a seed edit.

`f3k-sample-comp` is **not paired** (owner, 2026-11-19): it is GliderScore's shipped
example data (ZZ test names), and four of its nine rounds are `X` placeholders. Its
registry row stays `refused` at G1 (`X`). Extra F3K comps from the NZ master, which
replace it as the third witness, are **out of scope** here (house rule 6): they are
the stub `kanban/backlog/f3k-gliderscore-extra-comps.md` (WI-6).

## Why it matters

The **Organiser** and **Pilot** (`docs/users.md`) need evidence that Soarscore
scores an F3K round the way GliderScore did. The seed class alone proves nothing
until a real comp runs against it. F3K is the most-flown class in the NZ master,
and no GliderScore F3K round has ever been parallel-run.

Worked example: in `f3k-june-2020`, round 5 is `M` (huge ladder, 3/5/7 min) and
round 7 is `E(1)` (poker, three targets). Today both refuse at gate G1. After this
story the whole 13-round comp replays, and the ledger says, round by round, where
Soarscore's 0.1 rounding or one-drop rule differs from what that club set in
GliderScore.

## Premises re-verified 2026-11-19 (kanban rule 8)

- `85e-nz-f3k-gliderscore.json` exists. The variant-mapping story and ladder `D`
  are both in `completed/`; **the ladder is no longer a dependency**.
- All three F3K fixtures are `refused` at G1 in `parallel-run-mapping.md`; the seed row
  `85e-nz-f3k-gliderscore.json` is `uncovered`, pairing owned by this story.
- Schedules (sample-comp `G A(1) F D C(3) X X X X`, unpaired): june-2020 `B(1) D(1) G H M A(2) E(1) C(1) I J K L F` (13 rounds);
  southern-fling `K I A(2) E H G J C(1) D F B(1) H G B(2) C(1)` (15 rounds).
  Every code in the two paired schedules is in `85e`.
- `ReplayDriver.F3KSlotMap` already holds every code the two paired schedules use
  (including `E` with five slot columns, `D` with seven, `C(3)` with five). It has
  **no capture rule that turns a poker slot into a target**; poker rows go through
  the plain skip-zeros walk (`CaptureSlotsSkippingZeros`) today. It also has no
  entries for the `85e` codes no fixture uses (`C(2)`, `E(2)`, `L(1)`), which the
  pairing does not need.
- The fixtures already carry `divergences.json` for the *literal-record*
  (parity) path. The seed path needs its own ledger under `parallel-run/`, as
  `f5j-nz-south-island/parallel-run/30-f5j.json` does. Cite the new files as
  `tests/GliderscoreFixtures/<slug>/parallel-run/85e-nz-f3k-gliderscore.json`.
- The fixtures' own `class-definition.json` encodings (loose positional tasks,
  fixed-target `D`) are a replay convenience, not evidence of what a GS code
  means; the seed path never uses them.

## Decisions (owner, 2026-11-19)

**Track:** standard — harness capture and ledger data; no new scoring behaviour and
nothing under `src/`. A real scoring defect found in triage stops the story: the fix
is a new **full** story (house rule 6).

1. **Pairing order is by risk.** `f3k-june-2020` first (13 codes, no `X`, no
   ladder `D`, no poker-5), then `f3k-southern-fling` (adds poker-5 `E` and ladder
   `D`). Each lands as its own commit with
   its own ledger and its own registry row, so one stuck pair never blocks the others.
2. **`f3k-sample-comp` is not paired; extra comps are a separate stub** (WI-6).
3. **Ledger, not seed edit.** The seed is GS's task table and the FAI carry-overs
   listed in the variant-mapping story. A difference in rounding decimals, drop
   slots, tie-break chain or the 2024 window cut is a ledger entry stating the GS
   setting and the seed value; never a change to `85e`.

## Test plan

- **Invariants** (property tests where generation helps; otherwise pinned witness cells):
  1. **No refusal at G1.** Every task code in each paired fixture's replayed round
     window is in `85e`'s catalogue: the draw never raises
     `prescribeDraw.taskNotInCatalogue`.
  2. **Poker capture is exact.** For every poker round (`E`, `E(1)`), every captured
     flight has `targetTime == flightTime ==` the GS slot value; a zero slot produces
     no flight; at most five (`E`) or three (`E(1)`) flights are captured per pilot.
  3. **Raw grain exact unless ledgered.** For every in-window `(round, group, pilot)`
     cell, Soarscore's raw score equals GS's `RawScore`, or the cell is in the ledger
     with a stated cause. No unexplained difference (strict ledger mode passes).
  4. **Ledger is complete and minimal.** Every ledger entry names a cell that really
     differs; every differing cell has an entry (`SOARSCORE_GS_LEDGER_MODE=strict`
     passes, no stale entry).
  5. **Normalised and ranking grains differ only for stated settings.** Any
     normalised-grain difference is explained by GS's configured decimals or
     `RoundOrTruncate`; any placing difference is explained by the drop or tie-break
     configuration. The ledger entry names which.
  6. **The seed is untouched.** `85e-nz-f3k-gliderscore.json` stays byte-identical
     (regeneration check) and no file under `src/` changes (NFR-1, NFR-2).
  7. **Registry coherence.** `corpus.py regen --check` and `validate.py --index`
     pass; each paired row has character, `done` status and a `ledger` citation; no
     row cites `refused` for a gate that now passes.
- **Scenarios** (extend the existing seed replay suite in
  `tests/Soarscore.Acceptance.Tests`; the exact host is the one the
  `f5j-nz-south-island` parallel-run uses, `MultiTaskReplayTests.cs`):
  - *june-2020 replays against the NZ F3K GliderScore class.*
  - *southern-fling replays against the NZ F3K GliderScore class, poker of five and ladder included.*
  Each runs on both stores (`SOARSCORE_TEST_STORE`).

## Work items

- **WI-1 — poker capture.** Add to the replay harness a poker rule for `E` and
  `E(1)`: each non-zero GS slot becomes one flight with `targetTime == flightTime ==`
  slot value, in slot order (invariant 2). Unit-test the capture on `f3k-southern-fling`
  and `f3k-june-2020` poker rows.
- **WI-2 — pair `f3k-june-2020`.** Replay all 13 rounds against `85e`; triage every
  difference into `parallel-run/85e-nz-f3k-gliderscore.json`; record the measured
  outcome (counts by grain and cause). Round 7 holds a re-draw (pilot 101 cancelled
  and re-flown in a new group): confirm the existing D5 dedup holds on the seed path.
- **WI-3 — pair `f3k-southern-fling`.** Same, 15 rounds, with ladder `D` and
  five-flight `E`. Pilot 89 (retired after R8, absent R9–R15) is a known
  `competitorMissing` divergence; carry it onto the seed path. Any `D` row using slots 6–7
  (landing or deduction counted as flight time in GS) is a ledger entry.
- **WI-4 — GS-versus-seed settings.** For each fixture record the comp's own
  rounding, drop and tie-break settings from `competition.json` `scoring` and show
  which seed values they differ from (the variant-mapping story's difference 6);
  these become the ledger's causes.
- **WI-5 — registry and mapping.** For each paired fixture: flip the
  `corpus-registry.json` entry to `parallel-run` with the ledger path, set the
  seed entry `85e-nz-f3k-gliderscore.json` to `witness` (replacing its `uncoveredReason`),
  run `corpus.py regen` and `validate.py`; update the two refused rows to `done`
  rows with a one-line measured outcome and `config` + `ledger` citations.
- **WI-6 — third witness.** The stub `kanban/backlog/f3k-gliderscore-extra-comps.md`
  (refined: NZ-master comp 33, chosen for its real penalty row, poker and ladder
  rounds) is a follow-on story, not work here.
- **WI-7 — gate.** Full gate on both stores: build, tests, `dotnet format
  --verify-no-changes`, `build/check-inspections.sh`, strict ledger mode,
  `build/check-citations.sh` silent.

## Acceptance criteria

- [ ] `f3k-june-2020` and `f3k-southern-fling` each replay against
  `85e-nz-f3k-gliderscore` with no `prescribeDraw.taskNotInCatalogue`, on sqlite and
  postgres.
- [ ] Each pair has a ledger at
  `tests/GliderscoreFixtures/<slug>/parallel-run/85e-nz-f3k-gliderscore.json`;
  strict mode passes with every difference explained.
- [ ] Poker rows (`E`, `E(1)`) capture `targetTime == flightTime`; a test shows it.
- [ ] `parallel-run-mapping.md` shows the two rows `done`; the sample-comp row stays `refused` (G1, `X`); the
  seed `85e` is `witness`, not `uncovered`; `corpus.py regen --check` and
  `validate.py --index` pass.
- [ ] The measured outcome of each pair (differences by grain and cause) is
  recorded in the story's completion note.
- [ ] `85e-nz-f3k-gliderscore.json` regenerates byte-identical; the diff touches
  nothing under `src/` or `docs/`.
- [ ] `kanban/backlog/f3k-gliderscore-extra-comps.md` exists (it already does).

## Cross-reference (house rule 2)

Checked against `docs/users.md` (Organiser, Pilot: trustworthy standings), NFR-1/2
(class is data, seed untouched), NFR-4 (missing and partial rounds: an unflown or
placeholder round never gates results) and `docs/rules/f3k.md`: no conflict.
`docs/rules/nz/` has no rule for the non-NDC tasks, so the ledger reasons cite GS
settings, not a rulebook. No new glossary concept, except Option B for `X`, which is
why A is the default. `kanban/deferred-decisions.md` already settles `U10`/`U15` as
left out; no pairing fixture uses them.
