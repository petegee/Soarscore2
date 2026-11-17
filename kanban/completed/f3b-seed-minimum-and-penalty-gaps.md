# Story — Close two F3B seed gaps found by replaying real F3B competitions

**Started:** 2026-11-17
**Red commit:** 81eb697c08a59310b32a3d619cc459114b66174f

**Raised:** 2026-11-16 (found while refining
`kanban/in-progress/f3b-nz-parallel-run-fixtures.md`; not fixed there, per house rule 6)
**Refined:** 2026-11-16 (product-owner; premises re-verified against the tree, see
"Premises verified")

## What

Two places where `20-f3b.json` (`tools/Soarscore.SeedData/SeedF3B.cs`) says less
than the F3B rules, found by comparing it with real competitions:

1. **Group minimums warn, never refuse.** The seed sets the F3B group minimums
   (Duration 5, Distance 3, Speed 8) with no `MinEnforcement`, which resolves to
   `Shall`, so a draw below them is refused (`groupBelowClassMinimum`, or
   `fieldTooSmall` for a field smaller than the minimum). Make the three minimums
   `Should` so an undersized group schedules with a recorded warning. The
   two-pilot floor stays.
2. **Penalty catalogue.** The seed declares two infractions
   (`safetyPlaneCrossing`, `nonConformingWinch`). `docs/rules/f3b.md` lists eight.
   GliderScore's F3B International has a -300 on a Duration flight (round 4, pilot
   37) that no seed infraction can carry: the rule is contact with an object in the
   safety area, -300 (`F3B.1.10 b`).

## Why it matters

The **Organiser** and **Contest Director** (`docs/users.md`) run F3B events of 6 to
19 pilots (the NZ master holds 36 F3B competitions, 26 flown). Worked example: a
10-pilot club F3B day flies Duration groups of 3 and 4. Today the seed refuses to
schedule them; after this story the CD gets the draw and a recorded warning on each
affected task-round (a requested size of 3 gives one Duration warning per round, not
one per group). And a CD who must apply the contact penalty has no infraction to
record. Both also block honest parallel runs of those competitions.

## Decisions (owner, 2026-11-16)

**Track:** full — class-model data that changes draw behaviour and the penalty
list (scoring), and several existing tests pin the old behaviour and must change
deliberately.

1. **An undersized F3B group warns; it is never refused** (owner Decision 1,
   recorded in `kanban/in-progress/f3b-nz-parallel-run-fixtures.md`). NZ events do not
   always fly the minimum group size, and matching GliderScore matters more than
   enforcing it. The seed's three minimums (5 / 3 / 8) become
   `MinEnforcement.Should`, the existing mechanism from
   `kanban/completed/should-level-minima-warn-dont-refuse.md`. The two-pilot floor
   (`prescribeDraw.groupTooSmall`) stays. `F3B.1.8 b` says "must" for Duration and
   Distance, so this deliberately runs looser than the FAI rulebook; `docs/rules/`
   is untouched, and the seed comment and the deferred-decisions line say the
   marking records NZ club practice, not the rule.
2. **Add the missing contact infraction** (owner Decision 4 in the same story) so
   comp 3's Duration -300 maps: contact with an object in the safety area, -300
   (`F3B.1.10 b`). It is class data only (no new concept; NFR-2 additive). Widened
   by Decision 4 below.
3. **The Task C "eight competitors or all competitors" wording needs no new
   expression.** With a warning instead of a refusal, a field smaller than 8 flies
   one Speed group with a warning (`docs/high-level-architecture.md` already makes
   "a field smaller than `minPerGroup` flies as one group" a core-owned rule).

4. **Add all six missing F3B penalties** (owner, 2026-11-16, option A — decided, not
   open; the person-contact cases are plain requirements): lost part
   -100 (`F3B.1.7 b`), disqualification for outside control (`F3B.1.7 c`), pulley or
   turnaround torn out -1000 (`F3B.1.7 e`), winch torn out or parts separated -1000
   (`F3B.1.7 f`), object contact -300 and person contact -1000 (`F3B.1.10 b`, one
   exclusion group: maximum one penalty for one attempt). Wider than Decision 2's
   wording, approved explicitly. F3F already encodes the contact pair.

## Corrections (2026-11-17, plan audit, owner-approved)

Decisions renumbered (option A is decided); the six new infractions named and
pinned by INV-8; INV-1b added for the requested-size path (one warning per
task-round); the prescribe example uses Speed groups of 4 and 8; the changed-files
list reconciled with WI-8.

Review corrections (owner-approved, 2026-11-17): the six new penalty rows permit only
TaskRound and Competition scope, because the rules deduct them from the final score
and a Flight-scoped record acts before normalisation (INV-8 pins it; the scenario
"A final-score F3B penalty cannot be recorded on a flight" proves the refusal). The
object-contact scenario now records at task-round scope and asserts the competition
total. A penalty recorded at these scopes still counts once per competition, not once
per task-round; that engine gap is `kanban/backlog/aggregate-penalties-accrue-per-task-round.md`.
Slow-draw debt is in `kanban/tech-debt.md`.

## Premises verified (2026-11-16, against the tree)

- **Seed minimums:** `SeedF3B.cs` `Group = new() { MinPerGroup = 5 | 3 | 8,
  MinValidResults = 2 }` on Tasks A, B, C; no `MinEnforcement`; `20-f3b.json` carries
  `minPerGroup` 5 / 3 / 8 and no `minEnforcement` (only `30-f5j`, `50-f3j`,
  `85c-nz-f5j-ndc` carry it). True.
- **Engine:** every refusal site is generic and reads
  `resolvedGroup.MinEnforcement` (`Competition.cs` `ResolveSchedule`, the
  `fieldTooSmall` branch ~:2056-2076 and the target-size branches ~:2018-2050;
  `CheckPrescribedGroups` ~:1680-1740). `Should` warns through with
  `fieldTooSmall` / `groupBelowClassMinimum` advisories kept on `PhaseDrawn.Warnings`;
  the sub-two floor refuses on both hardnesses
  (`ShouldMinimaWarnTests.A_singleton_group_refuses_under_SHOULD_too_with_no_warning`).
  No code change is needed. The stub's old `Competition.cs:1371` citation was stale.
- **Class data only, core law holds:** nothing under `src/` branches on a
  discipline; the change touches only `SeedF3B.cs` and the generated JSON. NFR-1
  (one place knows a class's shape) and NFR-2 (additive) hold; no glossary, class
  diagram, `aggregate-roots.md`, `users.md` or NFR change is needed (`MinEnforcement`,
  `ExclusionGroups`, `Disqualify` already exist).
- **No other class changes:** the edit is inside `SeedF3B.Definition`; the other
  seeds are separate files and the CI drift check shows any stray change.
- **Penalty list:** `docs/rules/f3b.md` penalty schedule has eight rows; the seed
  has two (`safetyPlaneCrossing` -300, F3B.2.5 h; `nonConformingWinch` zero flight
  and -1000, F3B.2.2 p). Missing six: lost part -100 (F3B.1.7 b), disqualification
  (F3B.1.7 c), pulley/turnaround -1000 (F3B.1.7 e), winch -1000 (F3B.1.7 f), object
  contact -300 and person contact -1000 (F3B.1.10 b). Amounts and refs confirmed
  against the source text in `docs/rules/source-docs/f3-soaring-2025.md`.
- **The `f3b-international` registry row** (`tests/GliderscoreFixtures/corpus-registry.json`,
  status `skipped`, `seedPairing.status` `refused`, reason
  `unsupportedRoundComposition`) is stale for the draw (multi-task fixed-sequence
  draws work) but stays skipped because the replay harness is separate
  (`kanban/completed/gliderscore-multi-task-replay.md`). **This story changes neither
  the row nor the `20-f3b.json` pairing note, and unblocks no corpus fixture.**
  Its only effect on the replay work is that undersized NZ groups will warn instead
  of refuse, and comp 3's Duration -300 gets an infraction to map to.
- **Not re-verified here:** the six-or-seven-pilot NZ comp numbers (93, 154, 165,
  172) from the original stub; they need the GliderScore master extraction, are
  not in the tree, and the decision does not depend on them (the parallel-run story
  has the measured counts).

## Test plan

- **Invariants:**
  - INV-1 An undersized F3B group never refuses: for any eligible field of 2 to 65,
    any round count and no requested group size, drawing F3B succeeds; each
    task-round whose resolved minimum exceeds the field carries exactly one
    `fieldTooSmall` warning naming that task-round, and a task-round whose minimum
    the field meets carries none.
  - INV-1b A requested F3B group size of 2 or more but below that task's minimum
    draws, with exactly one `groupBelowClassMinimum` warning per affected
    task-round and none for tasks whose requested size meets the minimum. Example: 10 pilots, CD asks Duration groups of 3: each
    round draws 3 + 3 + 4; two warnings over two rounds; Distance and Speed silent.
  - INV-2 A prescribed F3B group below its task's minimum but of two or more
    pilots is accepted with exactly one `groupBelowClassMinimum` warning per such
    group; a group at or above the minimum adds none; the warnings are retained on
    `PhaseDrawn.Warnings`.
  - INV-3 The two-pilot floor stands: a prescribed F3B group of one pilot is refused
    with `prescribeDraw.groupTooSmall` for each of Tasks A, B and C.
  - INV-4 The seed hardness is per task and uniform: `20-f3b` resolves
    `MinEnforcement.Should` with minimums 5 / 3 / 8 on A / B / C, and the three
    still bind their own task-round (the per-task-minimum behaviour of
    `kanban/completed/ss_multi-task-round-draws.md` is unchanged).
  - INV-5 Only F3B moved: every other corpus class resolves the same enforcement
    per task as before (guarded by the seed drift check plus a diff limited to
    `20-f3b.json`).
  - INV-6 One contact penalty per attempt: an object contact recorded any number
    of times on one flight deducts 300 once. An object contact and a
    person contact on one flight deduct 1000 in total (the larger wins), and a
    contact together with a safety-plane crossing on one flight both apply.
  - INV-7 The existing infractions are unchanged: `safetyPlaneCrossing` -300 and
    `nonConformingWinch` zero flight plus -1000 keep their effects.
  - INV-8 The F3B penalty list is exactly the eight rows of the `docs/rules/f3b.md`
    penalty schedule, with their effects and amounts (`lostPart` -100,
    `outsideControl` disqualify, `turnaroundTornOut` -1000, `winchTornOut` -1000,
    `safetyAreaObjectContact` -300, `safetyAreaPersonContact` -1000,
    `safetyPlaneCrossing` -300, `nonConformingWinch` zero flight and -1000). Only
    the two contact infractions share the `contact` exclusion group.
- **Scenarios** (by feature file under `tests/Soarscore.Acceptance.Tests/Features/`):
  - `PerTaskGroupSizes.feature`: "A six-pilot F3B day draws Speed as one group with a
    warning"; "The CD draws F3B Duration in groups of three and the draw carries one
    Duration warning per round".
  - `PrescribingADraw.feature`: "An F3B Speed group of four prescribes with a
    warning, retained on the phase"; "A single-pilot F3B group is still refused".
  - `PenaltiesPerAttempt.feature`: "An object contact on a Duration flight deducts
    300 once however many contacts are recorded"; "A person contact and an object
    contact on one flight deduct only 1000"; "A winch torn out takes 1000 off the
    total"; "Outside control disqualifies the pilot".

## Work items

- **WI-1** `SeedF3B.cs`: set `MinEnforcement = MinEnforcement.Should` beside
  `MinPerGroup` on Tasks A, B and C. Rewrite the three group comments so each states
  the rule ref in words and that `Should` records NZ club practice (an undersized
  group warns), not the rule (`F3B.1.8 b` says "must" for A and B; "a minimum of
  eight competitors or all competitors" for C). Comments are short and forward-facing
  (AGENTS.md "Code comments").
- **WI-2** Add the object-contact infraction to `Penalties` in `SeedF3B.cs`:
  `InfractionType` named as F3F names it (`safetyAreaObjectContact`), effect
  `DeductPoints 300`, once per attempt, comment `F3B.1.10 b` in words. It joins the
  `contact` exclusion group with the person contact.
- **WI-3** Add the remaining F3B infractions, named: `lostPart` -100 (the word F5L and
  the F5K NDC seed use for the lost-part flag), `outsideControl` (Disqualify), `turnaroundTornOut` -1000,
  `winchTornOut` -1000 and `safetyAreaPersonContact` -1000 (name as in F3F) in the
  `contact` exclusion group with the object contact. Each
  carries its rule ref in words.
- **WI-4** Regenerate `tools/Soarscore.SeedData/json/20-f3b.json` with
  `dotnet run --project tools/Soarscore.SeedData` and commit the result (CI's drift
  check fails otherwise).
- **WI-5** Change the tests that pin the old behaviour, deliberately (below). For
  "Shall still refuses" coverage, use `SeedF3K` or a `WithTaskGroup`-doctored F3B
  `Shall` group, not the F3B seed.
- **WI-6** Add the new tests of the Test plan (INV-1, INV-1b and INV-2 to INV-8, scenarios above),
  with a property over field size for INV-1.
- **WI-7** `kanban/deferred-decisions.md`, entry "How SHOULD-level breaches surface
  as warnings" (the Draw section): replace "shall-hard unchanged: F3K 5, F3B 5/3/8,
  F3F 10" with "shall-hard unchanged: F3K 5, F3F 10", and add that F3B 5/3/8 is also
  `Should` by owner decision 2026-11-16, recording NZ club practice and **not** the
  rule (`F3B.1.8 b` says "must"), so the seed deliberately runs looser than the
  rulebook. The history text above it is retained.
- **WI-8** Fix the drifting comment in
  `tests/Soarscore.Infrastructure.Tests/MultiTaskDrawEventStoreTests.cs:41-42`,
  which cites `20-f3b.json` line numbers (:98,313,374 and :157,344,414) that the
  edit moves: rewrite it to state the order and minimums without line cites.

### Tests that must change deliberately

| Test | Why |
|---|---|
| `Soarscore.Domain.Tests/PhaseDrawnDecideTests.cs` `ResolveSchedule_for_a_multi_task_fixed_sequence_resolves_each_round...` (~:73) | asserts `EnforcementByTaskRound` all `Shall`; becomes all `Should` |
| same file, `..._names_the_task_round_when_a_shall_minimum_exceeds_the_field` (~:117-127) | F3B C with 7 pilots now succeeds with a `fieldTooSmall` warning; re-point the refusal case at a `Shall` group, add the warning case |
| `Soarscore.Domain.Tests/PerTaskGroupSizesDecideTests.cs` `Shall_breach_on_one_task_round_refuses_atomically_naming_it` (~:120) | C's minimum is no longer shall; use a doctored `Shall` group or F3K |
| `Soarscore.Domain.Tests/PrescribeDrawDecideTests.cs` `..._undersized_group_in_one_task_round_fails_naming_that_task_round` (~:290) and `ResolveSchedule_for_a_multi_task_prescription_names_the_task_round_under_the_prescribeDraw_prefix` (~:340) | both expect refusal on F3B Speed; now a warning |
| `PerTaskGroupSizesDecideTests.Should_breach_on_one_task_round_warns_through_with_unchanged_codes` (~:136) and `PhaseDrawnDecideTests` `..._warns_through_a_should_minimum_on_one_task_round_only` (~:130) | still pass (they override groups with `WithTaskGroup`), but their comments say A and C are shall/silent; re-read and fix the wording, and re-assert that the other task-rounds are silent |

`MultiTaskDrawEventStoreTests` changes only its comment (WI-8). Verified as not
needing a change (they use F3K, F3J, F5J or doctored data):
`ShouldMinimaWarn*Tests`, `GroupConstraintHardnessTests`, `BackToBackWarnTests`,
`PrescribingADraw.feature` (shall scenario uses F3K), `DrawPhaseHandlerTests`
(12 pilots, within minimums), `MultiTaskDrawPropertyTests`, `MultiTaskRoundDecideTests` and
`ScoringCorpusPropertyTests` (field of 12-20, no warning assertions; corpus guard
stays 17). `ClassCorpusSeederTests` reads the JSON but pins no F3B penalty or
minimum count. `RecordCompetitionPenaltyDecideTests` and
`RecordDiscretionaryPenaltyDecideTests` use the F3B seed only for
`nonConformingWinch`, which is unchanged (re-run to confirm). Hand-run artifact
`docs/verification/publish-f3b-body.json` is a copy of the old definition (all
`Shall`, two infractions); it still publishes and is left alone (a `docs/` edit
needs the owner's say, house rule 4). The generated hash-checked JSON is the only
committed copy CI keeps in step.

## Acceptance criteria

- `GET /competition` after a `draw-phase` for an F3B competition of 6 pilots returns
  a drawn phase with one Speed group of 6 and a `fieldTooSmall` warning naming that
  task-round; nothing is refused.
- `prescribe-draw` for 12 F3B pilots with Speed groups of 4 and 8 is accepted, the
  response carries exactly one `groupBelowClassMinimum` advisory (naming group 1, 4
  pilots), and the phase retains it.
- `prescribe-draw` with a group of one pilot in any F3B task is refused with
  `prescribeDraw.groupTooSmall`.
- F3K's refusal for a group below 5 and F3F's below 10 are unchanged (existing tests
  green).
- Recording an object-contact infraction on a Duration flight deducts exactly 300
  from the competition total; recording it twice on one flight still deducts 300;
  `safetyPlaneCrossing` and `nonConformingWinch` are unchanged. Person contact
  deducts 1000; object plus person deducts 1000. Recording `winchTornOut` on pilot
  37's round-2 Distance flight takes 1000 off his total; recording `outsideControl`
  disqualifies him.
- `git diff` shows changes only in `SeedF3B.cs`, `20-f3b.json`, test projects
  (including feature and step files) and `kanban/deferred-decisions.md`; `dotnet run --project tools/Soarscore.SeedData`
  leaves no drift; no change under `docs/` or `src/`.
- The deferred-decisions entry no longer lists F3B 5/3/8 as shall-hard and says the
  marking records NZ club practice, not the rule.
- Build, tests, `dotnet format --verify-no-changes` and `build/check-inspections.sh`
  pass, on both stores for the store-backed suites.

## Before starting

- `docs/rules/` is read-only; nothing here contradicts it except the deliberate,
  recorded looseness of Decision 1. Keep FAI and NZ separate: `docs/rules/nz/` has no
  F3B rule.
- Dependency note: this story does not unblock a corpus fixture; the replay-harness
  story (`kanban/completed/gliderscore-multi-task-replay.md`) and
  `kanban/in-progress/f3b-nz-parallel-run-fixtures.md` need it landed first for comp 3's
  Duration -300 and for undersized groups.
