# Story — Check a GliderScore fixture's oracle against its own inputs when it is extracted

**Raised:** 2026-11-18 (found while explaining pilot 49's round 3 Duration cell in
`tests/GliderscoreFixtures/f3b-international/`; not fixed there, per house rule 6)

**Refined:** 2026-11-18 (product-owner; premises re-verified against the tree)

**Started:** 2026-11-18

## What

A GliderScore fixture stores both the inputs GliderScore held (`scores-raw.json`) and
the scores it persisted (`expected-scores.json`). Nothing checks that the second follows
from the first. Add a stage to `extract/validate.py` that does, before any replay, and
fails on each cell it cannot reproduce unless the fixture's parity ledger
(`divergences.json`) already records that cell with an `A1` line (the reason code for
"GliderScore's own saved numbers don't add up"). Two checks:

1. **Valid packed times.** A Duration flight stores its time as packed minutes and
   seconds (957 means 9:57). Flag any value whose seconds part is 60 or more.
2. **Persisted cells follow from persisted inputs** (F3B fixtures only). Recompute each
   Duration flight's raw score from its stored time and landing, and each normalised
   cell of all three F3B tasks from its own raw score and its group's best. Flag any cell
   that differs by more than GliderScore's own rounding allows.

The stage never edits a fixture.

## Why it matters

The **Organiser** and the owner need to tell a Soarscore defect from a GliderScore data
fault quickly. Today that takes a hand investigation each time.

Worked example: in F3B International, pilot 49 (ZZRae, Mike) has round 3 Duration time
stored as `360` (3 min 60 s, not a valid time) while GliderScore persisted a raw score of
228, which is 3:48. The replay decodes 240 s, so the seed scores 342.86 against
GliderScore's 325.71, and the gap sits in the ledger as a Soarscore-versus-GliderScore
difference. Check 1 flags the stored time and check 2 flags the 12 s residual, both on
the day the fixture is built. A scan run on 2026-11-18 over all 14 fixtures found exactly
this cell on check 1, and on check 2 the four un-normalised cells already in the ledger
(pilot 72 round 5 Duration, pilot 70 round 5 Duration and Distance, pilot 65 round 6
Duration) and nothing else, so the new stage passes every committed fixture unchanged.

## Decisions (owner, 2026-11-18)

**Track:** standard — fixture tooling (`validate.py`, its self-test and README) with no
change under `src/` or to any scoring behaviour; tests are written alongside the code.

1. **A flagged cell with no matching `A1` line fails validation** (not a warning), so a
   new anomaly cannot be committed unrecorded.
2. **Check 2 covers F3B fixtures only.** Check 1 runs on every fixture with Duration
   flights. Other classes are added when one shows an anomaly, each with its own rules.
3. **No comparison tolerance is introduced.** The 2026-08-28 deferred decision (exact-decimal
   oracle comparison; GliderScore's artefacts are ledgered, never tolerated) stands. The
   rounding allowance in check 2 applies only when GliderScore is compared with its own
   inputs, never in the Soarscore-versus-GliderScore comparison. The earlier idea of
   declaring tolerances per grain is dropped from this story's follow-ups.

## Test plan

- **Invariants:**
  - INV-1: a packed Duration time whose last two digits are 60 or more is flagged; one
    ending 59 or 00 is not.
  - INV-2: an F3B Duration flight's persisted raw score equals points-per-second times the
    scored seconds (decayed past the target time) plus the landing points from the
    fixture's landing table; any other raw is flagged, so pilot 49's round 3 flight (228
    against 240) is flagged and every other F3B Duration flight in the corpus passes.
  - INV-3: an F3B normalised cell equals its raw over the group's best (Duration,
    Distance) or the group's best positive time over its own time (Speed), within
    GliderScore's rounding; the four stale cells are flagged, and the 1 dp-grid and
    double-rounded Speed cells are not.
  - INV-4: a flagged cell passes only when `divergences.json` holds an `A1` line with the
    same task, round, group, pilot and grain; a line for another cell or another grain
    does not excuse it, and a fixture with no `divergences.json` has no excuses.
  - INV-5: check 2 never runs on a non-F3B fixture; check 1 never runs on a fixture with
    no Duration flights.
  - INV-6: the stage reads fixture files and never writes one.
  - INV-7: the committed corpus passes `validate.py --registry` with no ledger or fixture
    file changed.
- **Scenarios:** none in Gherkin (no product behaviour changes). The cases are
  `validate.py --self-test` cases on throwaway fixtures: a time of 3:60 fails without its
  `A1` line and passes with it; a raw that disagrees with its time fails; an
  un-normalised cell fails; a 1 dp-grid cell passes; a non-F3B fixture with the same
  anomalies is left alone by check 2.

## Work items

- **WI-1** Re-verify the premises below against the tree before writing code, and settle
  the rounding allowance from the data: it must flag the four stale cells and pass the
  cells already on a coarser grid.
- **WI-2** Check 1 in `validate.py` for fixtures that carry a Duration family row, with
  its self-test cases.
- **WI-3** Check 2 for F3B fixtures (Duration raw, then normalised cells of all three
  tasks), with its self-test cases.
- **WI-4** Match each flag against `divergences.json` `A1` lines and fail on a miss, naming
  the cell and the missing line, with self-test cases for both directions.
- **WI-5** Document the two checks and the fail rule in the README's validation rules, and
  run `validate.py --self-test` in the `gs-corpus-contract` CI job (it does not run there
  today, so the new cases would not bind).

## Acceptance criteria

- `python3 tests/GliderscoreFixtures/extract/validate.py --registry tests/GliderscoreFixtures/corpus-registry.json` exits 0 on the committed corpus.
- Removing pilot 49's `A1` line from a copy of `f3b-international/divergences.json` makes
  `validate.py` on that copy exit non-zero and name round 3, group 3, pilot 49.
- Changing a copy's pilot 49 time from `360` to `400` (4:00) while leaving the persisted
  raw at 228 is still flagged by check 2.
- `python3 tests/GliderscoreFixtures/extract/validate.py --self-test` exits 0, and the CI
  job runs it.
- `git status` shows no fixture file modified by running the stage.

## Before starting

- Re-verify (kanban rule 8): that Duration flights are the rows with `TaskNo` 1 in every
  fixture that has a Duration family row; that `Time1Mins` holds whole numbers for those
  rows; that `divergences.json` entries carry `task`, `round`, `group`, `pilotNo` and
  `grain` on every entry (pilot 49's does); that the landing table gives each F3B landing
  its points exactly as the scan assumed; and the 2026-11-18 scan itself (it used a
  tolerance of 1.0 and a modal-residual raw check, not the fixture's landing table).
- GliderScore's `Updated` column is `True` on all 556 comp 3 score rows, so it cannot mark
  an edited row and must not be used as a signal.
- Follow-ups, each its own story if the owner wants them: add a `rootCause` id so a
  ledger entry's consequences point at the entry that caused them; record per anomaly
  which value is believed correct and whether the source sheet has been checked; add a
  rules-against-fixtures coverage matrix.
