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
   cell of all three F3B tasks from its own stored raw score and the best stored raw
   score in its group (a group is one task, round, group number and re-flight number).
   Speed uses GliderScore's stored raw (the average of the two timekeepers), not the
   packed time field. Flag any cell that differs by more than 0.05.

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
this cell on check 1, and on check 2 pilot 49's round 3 raw plus the four un-normalised
cells already in the ledger (pilot 72 round 5 Duration, pilot 70 round 5 Duration and
Distance, pilot 65 round 6 Duration) and nothing else. All five already have `A1` lines,
so the new stage passes every committed fixture unchanged.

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
4. **An `A1` line with `pilotNo: "*"` excuses no cell** (an `A1` line covers exactly one
   cell).

**Plan audit corrections (2026-11-18):** (a) only raw and normalised ledger lines carry
task, round, group and pilot (52 of the 123 lines in `f3b-international` are ranking,
total and pre-drop lines without a task), so the matcher reads only those two grains and
only reasons starting `A1:`; (b) F3B Speed is normalised from GliderScore's stored raw
(two-timekeeper average), because the packed time field misses 118 cells by more than 0.1
and the stored raw misses by at most 0.0055; (c) a group for "best" and the ledger key
include the re-flight number (missing means 0), because a re-flight such as Distance
round 2 group 6 would otherwise let one line excuse both of a pilot's flights; (d) a
check 1 flag is a raw-grain, task 1 cell, so pilot 49's raw line excuses both checks and
his normalised line excuses nothing, since check 2 does not flag that cell; (e) the
check 2 allowance is 0.05 inclusive, compared exactly, because every legitimate cell on
the 1 dp grid misses by at most half a unit (17/32 = 531.25 stored as 531.3) and the four
stale cells miss by 269 or more; (f) re-audit: INV-2 states the Duration formula (F3B.2.3:
one point per full second, minus one per second over 600 s) with its target-time source,
the 0.05 allowance and a skip for flights over 630 s; INV-3 states the 1000 scale and the
zero case; the acceptance criterion for a changed time now removes the raw-grain line so
the flag is visible; (g) third audit: INV-2 states the formula in seconds with the target
read from the round table's `TargetTime` or `familyRows.Dur.durTargetTime`, and requires
a rate of 1.0; INV-3 says highest raw for Duration and Distance and smallest positive
raw for Speed; two self-test cases added (a zero-best group, a flight over 630 s);
(h) fourth audit: the scan sentence counts five check 2 flags (pilot 49's raw and the four
stale cells), and a non-1.0 `DurPointsPerSecond` fails the fixture outright with one
self-test case.

## Test plan

- **Invariants:**
  - INV-1: a packed Duration time whose last two digits are 60 or more is flagged; one
    ending 59 or 00 is not.
  - INV-2: an F3B Duration flight's persisted raw score equals `DurPointsPerSecond` times
    (the seconds up to the target time, minus one point per second over it) plus the
    landing scheme's points, to within 0.05 inclusive: with t the decoded seconds and T the
    target time, raw = `DurPointsPerSecond` x (min(t, T) - max(0, t - T)) + landing points
    (a 612 s flight with 30 landing points scores 600 - 12 + 30 = 618). T is the
    `TargetTime` of the `scheduleTables.DurTargetTimeByRound` row whose `RoundNo` matches,
    else `familyRows.Dur.durTargetTime`, in seconds. Check 2 fails an F3B fixture whose
    `DurPointsPerSecond` is not 1.0 (F3B fixes one point per second); that failure belongs
    to the fixture, not a cell, and no ledger line excuses it. Flights over
    630 s are skipped (no landing bonus applies and no fixture holds one). Any other raw
    is flagged, so pilot 49's round 3 flight (228 against 240, a miss of 12) is flagged
    and every other F3B Duration flight in the corpus passes.
  - INV-3: an F3B normalised cell equals 1000 times its stored raw over the highest stored
    raw in its group (Duration, Distance) or 1000 times the group's smallest positive
    stored raw (the fastest time) over its own stored raw (Speed; times 15.2 s, 16.0 s and
    0 give the 16.0 s pilot 950.0), where a group is one task, round, group number and re-flight
    number, to within 0.05 inclusive (compared exactly, so a tie such as 17/32 = 531.25
    stored as 531.3 cannot flip on floating-point noise); a cell whose own raw is 0
    (Speed) or whose group's best raw is 0 (Duration, Distance) must be stored as 0, and
    is neither flagged nor a crash; the four stale cells are flagged, and the 1 dp-grid
    and double-rounded Speed cells are not.
  - INV-4: a flagged cell passes only when `divergences.json` holds a raw or normalised
    line whose reason starts `A1:` with the same task, round, group, re-flight number
    (missing means 0), pilot and grain; a line for another cell, another grain or another
    re-flight does not excuse it, a `pilotNo: "*"` line excuses nothing, and a fixture
    with no `divergences.json` has no excuses. A check 1 flag is a raw-grain, task 1 cell.
  - INV-5: check 2 never runs on a fixture whose `competition.json` `identity.GSCompClass`
    is not `F3B`; check 1 never runs on a fixture with no Duration family row.
  - INV-6: the stage reads fixture files and never writes one.
  - INV-7: the committed corpus passes `validate.py --registry` with no ledger or fixture
    file changed.
- **Scenarios:** none in Gherkin (no product behaviour changes). The cases are
  `validate.py --self-test` cases on throwaway fixtures: a time of 3:60 fails without its
  `A1` line and passes with it; a raw that disagrees with its time fails; a zero-raw
  Speed cell stored as 0 passes; a Duration or Distance group whose best raw is 0 with
  every cell stored as 0 passes; a flight over 630 s is skipped by the raw check; an F3B
  fixture with `DurPointsPerSecond` 2.0 fails; an
  un-normalised cell fails; a 1 dp-grid cell passes; a re-flight's `A1` line does not
  excuse the same pilot's first flight; a `pilotNo: "*"` line excuses nothing; a non-F3B
  fixture with a raw or normalised anomaly is left alone by check 2, while a 3:60 time
  in it is still flagged by check 1.

## Work items

- **WI-1** Re-verify the premises below against the tree before writing code, and confirm
  the 0.05 allowance flags the four stale cells and passes every cell already on a
  coarser grid.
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
- Removing pilot 49's raw-grain `A1` line from a copy of `f3b-international/divergences.json` makes
  `validate.py` on that copy exit non-zero and name round 3, group 3, pilot 49.
- On a copy with pilot 49's time changed from `360` to `400` (4:00) and his raw-grain
  `A1` line removed, `validate.py` exits non-zero; its output names round 3, group 3,
  pilot 49 under check 2 and reports no check 1 flag.
- `python3 tests/GliderscoreFixtures/extract/validate.py --self-test` exits 0, and the CI
  job runs it.
- `git status` shows no fixture file modified by running the stage.

## Before starting

- Re-verify (kanban rule 8): that Duration flights are the rows with `TaskNo` 1 in every
  fixture that has a Duration family row; that `Time1Mins` holds whole numbers for those
  rows (confirmed by the plan audit, with the Duration values all valid except pilot 49's);
  that every raw and normalised `divergences.json` line carries `task`, `round`, `group`,
  `pilotNo` and `grain`, and `reFlight` when above 0 (the ranking, total and pre-drop
  lines do not); that the landing table gives each F3B landing its points (the audit
  confirmed it with the real table: only pilot 49 fails); and that the committed corpus
  passes with the 0.05 allowance (the audit confirmed the four stale cells fail by 269 or
  more and every other cell passes).
- GliderScore's `Updated` column is `True` on all 556 comp 3 score rows, so it cannot mark
  an edited row and must not be used as a signal.
- Follow-ups, each its own story if the owner wants them: add a `rootCause` id so a
  ledger entry's consequences point at the entry that caused them; record per anomaly
  which value is believed correct and whether the source sheet has been checked; add a
  rules-against-fixtures coverage matrix.
