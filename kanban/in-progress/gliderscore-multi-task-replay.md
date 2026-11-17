# Story — Let the GliderScore replay harness run multi-task (F3B) rounds

**Started:** 2026-11-17

**Raised:** 2026-11-16 (split out of
`kanban/backlog/f3b-nz-parallel-run-fixtures.md` during its refinement: the
harness, not the engine, still refuses multi-task replay)

**Refined:** 2026-11-16 (product-owner; every premise re-checked against the
tree and the shared GliderScore extraction, see "Premises re-verified")

## What

Teach the replay harness and both comparators to replay a competition whose
rounds fly three tasks (F3B: A Duration, B Distance, C Speed), under the
fixture's own class definition (parity) and under a seed class (parallel run).
That means: address every slot by the GliderScore key (task, round, group,
re-flight number, pilot); prescribe, fly, capture and complete each task-round
separately; decode Distance and Speed flights; replay a same-round whole-group
re-flight through the engine's re-flight path; and carry the task (and
re-flight number) into the mismatch and ledger identities. Nothing in `src/`
changes. After this story a multi-task fixture is added with only a fixture
folder and a registry entry, like every other fixture.

## Why it matters

The **Organiser** and **Pilot** (`docs/users.md`) need Soarscore's F3B scoring
proven against what GliderScore scored on the day. F3B is the one class with
three tasks per round, so today none of it can be proven: the F3B seed
(`20-f3b.json`) is the only seed with no witnessing fixture. The engine draws
and scores multi-task rounds already; the harness cannot drive them.

Worked example: round 2 of the F3B International (23 pilots) has Duration in
four groups, Distance in six, Speed in one group of all 23. Today the replay
reads "round 2" as one group set, takes the first task-round, and cannot even
build the draw; a wrong Speed normalisation would never show up. A second:
pilot 12 sits in Duration group 1, Distance group 4 and the Speed group in the
same round, so a ledger entry that names only "round 2, group 1, pilot 12"
cannot say which of three scores it means.

## Premises re-verified 2026-11-16 (kanban rule 8)

Checked against the tree and `tests/GliderscoreFixtures/sources/gliderscore-example-comps-extract/`
(comp 3 = the F3B International). Lines drift; re-check at start.

**Held (from the stub):**

- The engine does not refuse F3B: `unsupportedRoundComposition`
  (`Competition.cs` ~:1838, :1859) fires only for a catalogue-choice multi-task
  phase or a fixed-sequence phase whose declared task count differs from
  `TasksPerRound`. `PrescribedRound` takes `TaskRounds` for a multi-task phase
  (`Competition.cs` ~:490-500). The registry row's reason for skipping
  `f3b-international` is stale (that row is retired by the F3B fixtures story).
- The harness is single-task: `ReplayDriver.cs` :711 `Phases.Single()`, :719
  `TaskRounds.Single()`, :820 / :845 / :857 task-round ordinal literal `1`;
  :1254 refuses two timekeepers; `Comparator.cs` :311-316 throws unless exactly one
  `TaskNo`, with `taskRoundOrdinal=1` at :665, :838, :1503; `DeriveDrawRows`
  :1088-1103 treats every `ReFlightNo > 0` row as a destination-bearing make-up.
- The 11 active registry entries (16 modes) are all single-task: their `TaskNo`
  is 1, 5 or 6 (GliderScore's own task-type code), none has a `ReFlightNo > 0`
  row, and only `f5j-hawkes-bay-trials` (4) and `jerilderie-2010` (1) have
  make-up rows.
- `kanban/deferred-decisions.md` "Multi-task rounds (F3B)" (Task C starting
  order not modelled; a pair meeting in three task-rounds counts three meetings)
  does not block: a replay prescribes the realised draw.
- Comp 3 data: `TaskNo` 1 / 2 / 3 = Duration (184 rows) / Distance (188) /
  Speed (207); Distance groups 1-6, Speed one group; every row `Updated = True`;
  the four `ReFlightNo = 1` rows are round 2 Distance group 6 (pilots 12, 13, 23,
  47, `OriginalRoundNo = RoundNo`). Pilots 13 (14), 23 (0) and 47 (32) have the same legs
  both times; pilot 12 flew 17 then 26.

**Not in the stub, found now (the work is wider than the stub said):**

1. **Slot maps carry no task and no re-flight number.** `ReplayOutcome`
   (`ReplayDriver.cs` :155-161) keys `GroupIdByRoundAndGroup` by (round, group),
   `EntryIdBySlot` by (round, group, pilot), `TaskCodeByRoundNo` by round. In comp 3 the
   same (round, group, pilot) exists in several tasks, and pilot 12 holds two
   Distance rows in group 6. Used heavily in `Comparator.cs` and `ParallelRunComparator.cs` (the three maps, plus
   `RoundOrdinalByRoundNo`), plus `SnapshotResultParityTests` and
   `Steps/RecordingAGliderscoreFixtureSteps.cs`.
2. **The comparators hard-code task 1 further than the stub listed:**
   `ParallelRunComparator.cs` :254-260 (guard) and :461 (query);
   `Comparator.cs` :876 and :1517 build aggregation cells with `TaskOrdinal: 1`;
   `OracleCell` (:2255) and `RecordCell` (:2209) hard-code `ReFlightNo` 0, so an
   oracle cell for a re-flight row (`.../1/12`) can never be found or counted.
3. **Mismatches and ledger entries cannot name a task.** `GrainMismatch`
   (`Comparator.cs` :113), `DivergenceEntry` (`FixtureModels.cs` :330),
   `ParallelRunDifferenceEntry` and `ParallelRunExpectedCell`
   (`ParallelRunLedger.cs` :229, :189) identify a cell by grain, round, group,
   pilot only. In a multi-task fixture two different scores collide.
4. **The stub's evidence for Decision 1 does not hold** (see Open owner
   question 1). Fixture `scores-raw.json` rows carry no `RawScore`; GliderScore's
   stored raw lives only in the oracle (`expected-scores.json`). And across all
   123 two-timer Speed rows the stored raw is the mean of the two timers to 2
   places in only 22 rows (21.79 and 21.92 store 21.86); 98 store the unrounded mean
   (19.37 and 19.12 store 19.245); 3 equal no mean at all (round 4 pilot 56: 24.20 and 24.24, stored 24.0; round 5 pilot 70:
   28.4 and 28.76, stored 29.0; round 6 pilot 24: 20.06 and 20.8, stored 20.0).
5. **The Speed timekeeper count is in a family row the loader drops.**
   `FamilyRowsTable` (`FixtureModels.cs` :48) holds only `Dur` and `F3K`. The
   extraction's `Spd` table has `spdNumberOfTimekeepers` (2 for comp 3) and
   `spdDecimalsForTiming` (2); `Dis` has no capture-relevant column.
6. **Zeros are common and must be valid results.** Comp 3 Distance has 78 flown
   rows with 0 legs (of 188), Duration 55 rows with time 0 (of 184), Speed 84 with both
   timers 0 (of 207). A zero-leg Distance attempt scored by F3B is a valid result of 0;
   if the harness left it flight-less, a group could fall under `MinValidResults`
   (F3B.1.8 c: fewer than two valid results annuls the group) and be annulled in
   Soarscore but not in GliderScore.
7. **`minNewGroup` is bound as a fixed 1** (`ReplayDriver.cs` :392), not "from the
   comp's smallest re-flight group" as the F3B fixtures story says. 1 is
   correct for a four-pilot re-flight group; that story's claim needs correcting.
8. **Same-round re-flight needs a new group.** The engine's path is
   `AppendReflightGroup` (new group in the task-round, `Competition.cs` ~:2405) then
   `OpenEntry` with role Entitled or Filler and no counts-for round
   (`OpenEntry.cs`; a live Original does not block). GliderScore's rows say who
   re-flew, not who was entitled. F3B's own re-flight rule is `Replacement` /
   `BetterOf` for the class default (A and B) and `UndefinedRequiresRuling` for
   Speed (`SeedF3B.cs` :145-148, :179-182).
9. **The existing discards oracle has no task identity.** `ExpectedPilotDiscards`
   (`FixtureModels.cs` :258) lists dropped round numbers only, and the comparator's
   dropped-cell record is keyed by round (`Comparator.cs` ~:1468). A multi-task fixture
   with a per-task drop cannot express it. Comp 3 as GliderScore scored it drops nothing
   (thresholds 99), so this story only guards (WI-8); the stub is
   `kanban/backlog/gliderscore-multi-task-discard-identity.md`.
10. **No acceptance test scores a multi-task round end to end** (unit tests only,
    `PhaseAggregatorTests` `ByTask_drop_per_task_code`, the multi-task draw tests). The
    first multi-task replay is also that proof; an engine defect it exposes stops
    this story and becomes its own full-track story.

## Correction 2026-11-17 (plan audit, owner-approved)

SeedF3B.cs ranges re-pointed after the seed-gaps story; the answered owner question is
Decision 1; no new stub is added; the owed F3B-story corrections are done; the parallel-run
path gets its own self-test and INV-9 covers both ledgers.

## Decisions (owner, 2026-11-16)

**Track:** standard — test-support code only (`tests/`), behaviour-preserving for
the 11 existing fixtures (16 modes), tests written alongside; precedent
`kanban/completed/rationalise-gliderscore-harness.md`. Not tests-only: it rewrites
harness code, and the plan audit is worth having. Not full: no scoring or draw
behaviour changes. If a replay exposes an engine defect, the fix is a new full
story (house rule 6).

1. **Two timekeepers on Speed: capture GliderScore's own averaged raw as the single
   `courseTime`**, so the comparison tests scoring, not timekeeping. No second timer
   is modelled, so no new domain concept. Confirmed by the owner (option A) after the
   evidence was corrected: two timekeepers is GliderScore's per-competition option
   (`spdNoOfTimekeepers`: 2 only for comps 3 and 14 of the 37 in the NZ master; NZ
   comps 173 and 134 use 1, and NZ never times Speed with two). `F3B.2.5 c` requires
   1/100 s timing and states no timekeeper count or averaging, and `docs/rules/nz/`
   has no F3B rule. So the averaging is a GliderScore convention, not a rule, and the
   Speed raw column for comp 3 compares GliderScore with itself. The fixture
   provenance records the 25 rows where the stored raw is not the plain mean (22
   rounded to 2 places, 3 matching no mean: pilots 56, 70, 24).
2. **Same-round whole-group re-flight: replay it through the engine's re-flight
   ruling path as `Replacement` / `BetterOf` per the seed**, and let the oracle follow
   the rule; any GliderScore difference is ledgered. Evidence: comp 3 round 2 Distance
   group 6, pilots 13 / 23 / 47 identical both times, pilot 12 17 then 26, so under
   either selection the engine's official figure for pilot 12 is 26. Which row
   GliderScore's round total used for pilot 12 is read at curation in the F3B story.

Settled by the evidence (not owner questions): the comp 134 make-up (pilot 90,
Duration, `OriginalRoundNo` 1, `RoundNo` 2) uses the existing destination-bearing
make-up path with a task-keyed synthetic slot; sparse Distance group numbers
(comp 134 round 4: 3, 6, 7, 8, 9) are accepted because the realised draw is
membership and order, not the number.

## Test plan

- **Invariants** (each a statement a test must hold):
  - **INV-1 Slot identity.** Every replayed slot is addressed by (task, round, group,
    re-flight number, pilot), the oracle's own key. The replay holds exactly one engine
    entry per `scores-raw` row (less declared prescription-only slots); a pilot in the
    same round and group number of two tasks gets two distinct entries; a re-flight row
    gets its own entry beside the original.
  - **INV-2 Draw round-trip, per task-round.** In every task-round each flying pilot is
    in exactly one original group, group membership and order equal the rows by `SeqNo`,
    a sparse `GroupNo` set (3, 6, 7, 8, 9) is accepted, and the same `GroupNo` in two tasks
    is two groups.
  - **INV-3 No partial round, no guessing.** A round missing a task the definition's
    phase declares, or a fixture whose distinct `TaskNo` count differs from the
    definition's tasks per round, fails loudly naming the round and task; GliderScore
    `TaskNo` maps to the task's definition position by ascending order.
  - **INV-4 Capture decode.** Duration decodes as the duration family does (packed time
    plus landing metres), Distance captures `Laps` as `legs`, Speed captures `courseTime`
    per Decision 1. A flown row (`Updated = True`) of Duration or Distance captures its
    zero as a flown zero (valid result); a Speed row with no positive time is left
    flight-less (the seed rejects a captured 0). A row not flown stays flight-less.
  - **INV-5 Timekeeper guard.** The Duration two-timekeeper refusal is unchanged; Speed
    accepts the family row's declared count only when it is 1 or 2, and refuses any
    other loudly; the single-task fixtures' behaviour is untouched.
  - **INV-6 Same-round re-flight.** The whole group re-flying is appended as one new group
    holding exactly the `ReFlightNo = 1` pilots in `SeqNo` order; entitled pilots come only
    from registry data, the rest are fillers; the engine's official figure equals the
    class rule's outcome (`Replacement` for the entitled, `BetterOf` for fillers); the
    original and the re-flight cells each compare against their own oracle key. A missing
    declaration, a `ReFlightNo` above 1, a re-flight with `OriginalRoundNo` different from
    `RoundNo`, or a task whose resolved rule is `UndefinedRequiresRuling` fails loudly,
    never defaulted.
  - **INV-7 Make-up per task.** A make-up for task A of round n counts for task A of its
    origin round only; tasks B and C of that round are untouched, and a task-keyed
    synthetic slot is required when the fixture has more than one task per round.
  - **INV-8 Oracle coverage.** Every oracle key of a multi-task fixture is compared exactly
    once per grain, including `ReFlightNo = 1` keys; a replay cell with no oracle key, or
    an oracle key never compared, fails.
  - **INV-9 Ledger identity.** In a multi-task fixture every ledger entry or cell, in the
    parity ledger (`DivergenceEntry`) and the parallel-run ledger (`ParallelRunDifferenceEntry`,
    `ParallelRunExpectedCell`) alike, names its
    task (and re-flight number where above 0) or fails to load; two mismatches that differ
    only by task are two cells; an entry for task 2 never covers task 3's mismatch.
    Single-task ledgers need no new field and stay byte-identical.
  - **INV-10 Aggregation cells.** The cells the ranking grain re-arranges carry the
    task-round's own ordinal, and a make-up's destination is matched per task.
  - **INV-11 Behaviour preserved.** For all 16 existing modes the verdict is unchanged and
    the compared-cell counts per fixture, mode and grain equal the pre-change counts.
  - **INV-12 Discards guard.** A multi-task fixture whose oracle declares a non-empty
    discard set fails loudly (an empty, proven-empty set compares as today).
- **Scenarios:** no Gherkin. The harness self-tests are xunit, `Category=gliderscore`, in
  `tests/Soarscore.Acceptance.Tests/MultiTaskReplayTests.cs`, built on an in-memory
  `GliderscoreFixture` (precedent `CompleteResultOracleTests`): a hand-computed three-task,
  two-round, six-pilot fixture with a sparse group number, a same-round Distance re-flight,
  a Duration make-up, a zero-leg row and a zero-time Speed row, replayed under a doctored
  F3B definition with lowered group minimums, and once in parallel run under the F3B seed
  as it is (its group minimums are `Should`, so a six-pilot fixture runs).
  Test names: "A multi-task fixture replays and compares exact in parity", "A multi-task
  fixture replays in parallel run under the F3B seed", "The same pilot
  in three tasks gets three entries", "A sparse group number replays", "A same-round
  re-flight scores the class rule's figure", "A re-flight without a registry
  declaration fails naming the group", "A ledger entry for task 2 does not cover task 3" (run against both ledgers),
  "A missing task in a round fails naming it", "A zero-leg Distance row counts as a
  valid result", "A seeded mismatch in one task fails naming the task". Plus pure
  decode tests for the capture map and the registry-slot parse.

## Work items

- **WI-1 Baseline.** On the unchanged tree run `dotnet test --filter Category=gliderscore`
  on both stores and keep `TestResults/gliderscore-compared-cells.json` (written by
  `ComparedCellsRecorder`) as the INV-11 gate. Not committed; compared at the end.
- **WI-2 Slot identity.** Widen `ReplayOutcome` (`ReplayDriver.cs` :155-161) so group, entry
  and task-round lookups key by (task position, round, group, re-flight number, pilot) and
  carry the task code and task-round ordinal; move `Comparator`, `ParallelRunComparator`,
  `SnapshotResultParityTests` and `RecordingAGliderscoreFixtureSteps` to it. Single-task
  fixtures map to task position 1 and re-flight 0. Map GliderScore `TaskNo` to definition
  position by ascending distinct order, asserted against tasks per round (INV-3).
- **WI-3 Draw.** For a multi-task phase prescribe `PrescribedRound(null, [], TaskRounds)`,
  one task-round per task in definition order, groups in ascending `GroupNo` with members in
  `SeqNo` order, sparse numbers allowed; read back with the task-round list instead of
  `TaskRounds.Single()` (:719); fail loudly on a partial round (INV-3).
- **WI-4 Flying walk.** Replace the literal ordinal 1 (:820, :845, :857) with the
  task-round's ordinal; open, fly and capture per task-round, then `complete-task-round` per
  task-round. Keep the existing order within a task-round: originals, then re-flight group,
  then make-ups. Replace the hard-coded `TaskNo: 1` in the synthetic-slot rows (:561, :570).
- **WI-5 Capture (Decision 1, option A).** Add the F3B capture map beside the duration, F3K and
  F5K maps (`CaptureInputs` :1189), dispatched on the fixture's class: Duration as the duration
  family, Distance `legs` from `Laps`, Speed `courseTime` from GliderScore's stored raw
  (`expected-scores.json`, the one place the answer key is read as input, stated in the
  method's summary and the fixture provenance). Add a `Spd` record (`spdNumberOfTimekeepers`,
  `spdDecimalsForTiming`) to `FamilyRowsTable`; narrow the two-timekeeper refusal (:1254) to
  Duration (INV-5). Flown means `Updated = True` for this map only; existing maps are untouched.
- **WI-6 Same-round re-flight.** Split `DeriveDrawRows` (:1088-1103) into originals,
  destination-bearing make-ups, and same-round re-flight groups (`ReFlightNo > 0`,
  `OriginalRoundNo = RoundNo`). Replay each re-flight group with `AppendReflightGroup`
  then `OpenEntry` role Entitled or Filler (no counts-for round). Add registry data
  `replay.sameRoundReflights` (task, round, group, entitled pilot numbers, `basisRef`),
  required for every such group, in the registry schema, `validate.py` (:576-:620 shape
  checks) and `CorpusReplayRegistry.cs`; no inference of entitlement. Refuse the shapes in INV-6.
- **WI-7 Task-keyed synthetic slots.** Add optional `taskNo` to `syntheticSlots`
  `prescriptionOnly` and `flightLess` entries (schema :187-, `validate.py` :596-, 
  `CorpusReplayRegistry.cs` :82-93 and :261-269, `ReplayDriver.cs` :227-231), required when the
  fixture has more than one task per round, and an entry without it fails loudly there (INV-7).
- **WI-8 Comparators and ledgers.** Remove the single-`TaskNo` guards (`Comparator.cs`
  :311-316, `ParallelRunComparator.cs` :254-260); thread the task through all three grains;
  `taskRoundOrdinal` at `Comparator.cs` :665, :838, :1503 and `ParallelRunComparator.cs` :461;
  `OracleCell` (:2255) and `RecordCell` (:2209) take the re-flight number;
  `TaskOrdinal: 1` (:876, :1517) becomes the task-round's ordinal. Add optional task and
  re-flight identity to `GrainMismatch`, `DivergenceEntry` (`FixtureModels.cs` :330),
  `ParallelRunDifferenceEntry` and `ParallelRunExpectedCell`; a ledger for a multi-task fixture
  must supply them (INV-9), a single-task ledger needs none. Guard INV-12.
- **WI-9 Self-tests.** Write `MultiTaskReplayTests.cs` and the decode and registry-parse tests
  of the Test plan. A defect the first end-to-end multi-task score exposes in `src/` stops here.
- **WI-10 Tooling text.** Where `extract/README.md` and `extract/templates/` say multi-task
  replay is unsupported or describe single-task keys, state the new shape (registry fields,
  `Spd` family row) and run `python3 extract/corpus.py regen` then `regen --check`. The
  `f3b-international` registry row and `20-f3b.json` pairing stay as they are; the F3B
  fixtures story retires them.
- **WI-11 Gate.** Both stores (`SOARSCORE_TEST_STORE` = postgres and sqlite),
  `dotnet test --filter Category=gliderscore`, INV-11 diff against WI-1, `validate.py --registry`,
  build, `dotnet format --verify-no-changes`, `build/check-inspections.sh`,
  `build/check-citations.sh`.

## Acceptance criteria

- All 16 existing registry modes pass on both stores in strict mode, and the compared-cell
  counts per fixture, mode and grain are identical to the WI-1 baseline.
- `MultiTaskReplayTests` pass on both stores: the in-memory three-task fixture replays and
  compares exact in parity; each of the loud-refusal cases in INV-3, INV-5, INV-6, INV-7 and
  INV-12 fails with a message naming the fixture and the round, task or group.
- A multi-task fixture also replays in parallel run under the F3B seed, and a parallel-run
  ledger entry or expected cell without a task fails to load.
- A mismatch seeded in task 2 is reported with its task and is not absorbed by a ledger
  entry for task 3; a multi-task ledger entry without a task fails to load.
- The same-round re-flight in the self-test yields `Replacement` for the declared entitled
  pilot and `BetterOf` for fillers, and the original and re-flight cells each compare
  against their own oracle key.
- `git diff` shows changes only under `tests/` (harness, tests, registry schema, `validate.py`,
  `CorpusReplayRegistry.cs`, extract README and templates, regenerated `index.md`), plus this
  story; nothing under `src/`, `docs/` or `tools/`.
- A fixture folder plus a registry entry (with `sameRoundReflights` and task-keyed synthetic
  slots where needed) is all a multi-task fixture needs; no harness edit.
- `validate.py --registry`, `corpus.py regen --check`, build, `dotnet format
  --verify-no-changes`, `build/check-inspections.sh` and `build/check-citations.sh` are clean.

## Before starting

- **Dependency order.** Owner order: (1) `kanban/completed/f3b-seed-minimum-and-penalty-gaps.md`
  (full) lands first; (2) `kanban/backlog/unify-gliderscore-comparators.md` only if the owner
  takes it, and if so it lands before this story (both edit `Comparator.cs`,
  `ParallelRunComparator.cs`, `ParallelRunLedger.cs` and the ledger records; never in parallel; with
  unify first, WI-8's task identity is added once to the one record); (3) this story;
  (4) `kanban/backlog/f3b-nz-parallel-run-fixtures.md`. This story's code does not need the
  seed-gaps story (its self-test uses a doctored definition), so the order is a sequencing
  rule, not a build dependency.
- Re-verify every line number above (rule 8), the 11 / 16 counts, and comp 3's `TaskNo`
  values 1 / 2 / 3 against the curated `scores-raw.json` once the F3B story slices it.
- The corrections owed to `kanban/backlog/f3b-nz-parallel-run-fixtures.md` (the `minNewGroup`
  binding claim and the Speed "mean to 2 places" evidence) are already made there. Its
  INV-14 stands (pilot 12 official figure 26 under both selections).
- Out of scope, recorded elsewhere: per-task discard identity in the oracle
  (`kanban/backlog/gliderscore-multi-task-discard-identity.md`); a round that flies fewer tasks
  than the definition declares (needs a domain concept the owner has not approved; comp 3
  round 9 is excluded by the F3B story's Decision 3); a Speed re-flight ruling.
