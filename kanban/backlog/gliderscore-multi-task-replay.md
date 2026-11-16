# Story — Let the GliderScore replay harness run multi-task (F3B) rounds

**Raised:** 2026-11-16 (split out of
`kanban/backlog/f3b-nz-parallel-run-fixtures.md` during its refinement: the
harness, not the engine, still refuses multi-task replay)

## What

Teach the replay harness and the comparator to replay a competition whose
rounds fly three tasks (F3B: A Duration, B Distance, C Speed), under both the
fixture's own class definition (parity) and a seed class (parallel run). Nothing
in `src/` changes. After this story a multi-task fixture can be added with only a
fixture folder and a registry entry, like every other fixture.

## Why it matters

The **Organiser** and **Pilot** (`docs/users.md`) need Soarscore's F3B scoring
proven against what GliderScore scored on the day. F3B is the one class with
three tasks per round, so today none of it can be proven: the F3B seed
(`20-f3b.json`) is the only seed with no witnessing fixture. The engine draws
and scores multi-task rounds already; the harness cannot drive them.

Worked example: round 2 of the F3B International (23 pilots) has Duration in
four groups, Distance in six, Speed in one group of all 23. Today the replay
reads "round 2" as one group set, picks the first task-round, and cannot even
build the draw; so a wrong Speed normalisation would never show up.

## Before starting

Premises verified 2026-11-16 against the tree (re-verify; lines drift):

- **The engine does not refuse F3B any more.** `unsupportedRoundComposition` in
  `src/Soarscore.Domain/Competitions/Competition.cs` (codes at about :1838 and
  :1859) fires only for a catalogue-choice phase with more than one task per
  round, or a fixed-sequence phase whose declared task count differs from
  `TasksPerRound`. F3B (fixed sequence, three tasks, three declared) passes.
  `kanban/completed/ss_multi-task-round-draws.md` shipped multi-task draws and
  prescriptions. The registry's reason for skipping `f3b-international` is stale.
- **The harness is single-task throughout** (the work, each place to be widened):
  - `ReplayDriver.cs` ~:711-720 reads `phase.Rounds` and takes
    `TaskRounds.Single()`; the realised draw groups score rows by round and
    group only (~:675-700), with no task coordinate.
  - `ReplayDriver.cs` ~:820, :845, :857 hard-code task-round ordinal 1 for
    opening entries, capturing and completing.
  - `ReplayDriver.cs` ~:1196 `CaptureInputs` has capture maps for the duration
    family, F3K and F5K only. Nothing decodes Distance (`Laps` = legs) or Speed
    (`Time1Mins` is plain seconds with hundredths, not packed mm.ss).
  - `ReplayDriver.cs` ~:1254 refuses a two-timekeeper fixture (trap 5), a check
    written for duration; F3B International's Speed task has two timekeepers.
  - `Comparator.cs` ~:311-316 throws unless the fixture has exactly one GS
    `TaskNo`; ~:665, :838 and :1503 query `taskRoundOrdinal=1` only.
  - `DeriveDrawRows` (`ReplayDriver.cs` ~:1084-1100) treats every `ReFlightNo > 0`
    row as a destination-bearing make-up (`OriginalRoundNo` different from
    `RoundNo`). F3B International round 2 Distance has four rows with
    `ReFlightNo = 1` and `OriginalRoundNo = RoundNo` (the whole group flew
    again, `F3B.1.5 e`). That shape has no replay path.
  - The registry's `replay.syntheticSlots` (prescription-only slots for a pilot
    absent from a round's rows, as `f5j-hawkes-bay-trials` uses) are keyed by
    round, group and pilot, with no task. An NZ F3B fixture with a make-up flight
    (comp 134, pilot 90) needs the key to name the task.
- **Not a blocker:** `kanban/deferred-decisions.md` "Multi-task rounds (F3B)"
  says Task C starting order is not modelled and a pair meeting in all three
  task-rounds counts three meetings. Both are draw-time concerns; a replay
  prescribes the realised draw and list order is the flying order.
- Both comparators are being unified by
  `kanban/backlog/unify-gliderscore-comparators.md`, which edits the same
  files (`Comparator.cs`, `ParallelRunComparator.cs`). Sequence the two stories;
  do not run them in parallel.
- Scoring through the API for a three-task round is covered by unit tests
  (`PhaseAggregatorTests` `ByTask_drop_per_task_code`, the multi-task draw
  tests) but no acceptance test scores a multi-task round end to end. The first
  replay is therefore also the first end-to-end proof; a defect it exposes in
  `src/` stops this story and becomes its own **full**-track story.

Track suggestion for refinement: **standard** (test support only, behaviour-
preserving for the 11 existing fixtures; precedent
`kanban/completed/rationalise-gliderscore-harness.md`). The brief that raised
this split asked for full; it becomes full only if an engine defect appears.

## Decisions (owner, 2026-11-16)

1. **Two timekeepers on Speed: Option A.** Capture GliderScore's own averaged raw as
   the single `courseTime`, so the comparison tests scoring, not timekeeping. No
   second timer is modelled, so no new domain concept.
2. **Same-round whole-group re-flight: Option A.** Replay it through the engine's
   re-flight ruling path as `Replacement`/`BetterOf` per the seed, and let the
   oracle follow the rule; any GliderScore difference is ledgered. Evidence of what
   GliderScore actually did is below.

### Evidence the decisions need (gathered 2026-11-16 from the NZ master, comp 3)

- **Two timekeepers.** Of 207 flown Speed rows, 123 have both timers non-zero and 84
  have both zero; none has exactly one zero, so the averaging never meets a lone
  timer. The raw is the mean to 2 places, half-up, in every sampled row: 18.91 and
  19.00 give 18.96; 23.98 and 23.91 give 23.95; 28.95 and 28.94 give 28.95. The
  capture reads the stored raw (`RawScore`), not the two times, so the harness needs
  no averaging code; the two-timekeeper refusal (~:1254) is narrowed to allow it for
  Speed only when the fixture records the averaged raw.
- **In-place re-flight.** GliderScore keeps both the `ReFlightNo` 0 and the
  `ReFlightNo` 1 rows for all four pilots of round 2 Distance group 6, each
  normalised in its own set. Pilots 13 (14 legs), 23 (0) and 47 (32) are identical in
  both; pilot 12 flew 17 legs then 26. Under `Replacement` or `BetterOf` the engine's
  official figure for pilot 12 is 26 either way, so the choice cannot move a score
  here. What remains to read, at curation in the F3B story, is which row
  GliderScore's round total used for pilot 12; a difference is ledgered.
- **Needs the NZ F3B comps add** (comps 173 and 134 in
  `kanban/backlog/f3b-nz-parallel-run-fixtures.md`): a make-up row for pilot 90
  (Duration, `OriginalRoundNo` 1, `RoundNo` 2, `ReFlightNo` 0), which is the existing
  destination-bearing make-up path and so needs the task-round ordinal (~:820, :845,
  :857) and the `syntheticSlots` task key already listed above; and **sparse group
  numbers** in Distance (for example round 4 groups 3, 6, 7, 8, 9). The realised
  draw is membership and order, so the harness must accept a gap in `GroupNo`; add a
  check for it to this story's work. Both comps have one Speed timekeeper and no
  penalties, so nothing else is new.

## Owner questions (answered; options retained)

1. **Two timekeepers on Speed.** GliderScore stores both times and its raw score
   is their mean to 2 places, half-up (for example 18.91 and 19.00 give 18.96).
   **Option A (recommended):** capture GliderScore's own averaged raw as the
   single `courseTime`, so the comparison tests scoring, not timekeeping.
   **Option B:** model two timers: a new domain concept, so it stops here until
   approved. The rules (`F3B.2.5 c`) only say "recorded to at least 1/100 sec".
2. **In-place whole-group re-flight shape.** Which GliderScore row is official
   for a pilot whose group flew twice in the same round: the original or the
   re-flight? Say round 2 Distance group 6 (four pilots): pilot 12 scored 17 legs
   (531.3) first and 26 legs (812.5) on the re-flight. `F3B.1.5 e` says the
   re-flight is the entitled pilot's official score and everyone else keeps the
   better of two. **Option A (recommended):** replay it through the engine's
   re-flight ruling path as `Replacement`/`BetterOf` per the seed, and let the
   oracle follow the rule; any GliderScore difference is ledgered. **Option B:**
   exclude those four rows (silently shrinking the oracle, which the harness
   forbids). Needs evidence of what GliderScore did before choosing.
