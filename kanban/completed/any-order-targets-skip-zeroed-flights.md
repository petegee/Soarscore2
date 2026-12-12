# Story — A zeroed flight takes no target in any-order tasks

**Started:** 2026-12-10
**Red commit:** 20bb9f6cfc22a45b45fba82a8c1374110a5d7adc
**Raised:** 2026-12-05 (owner, from the plan audit of the NZ Class Q seed story)

## What

In a task of "X flights in any order" the flight times move to fill their closest
targets, so a flight that scores zero takes no target. Task A flights of 250,
200 (landed outside), 170 and 110 s against targets 240, 180, 120 and 60 score
240 + 170 + 110 = 520; today they score 240 + 0 + 120 + 60 = 420. The zeroed
flight still appears in the task-round result at 0 and still uses one of the
task's launches; the other selected flights move up to the targets it vacated.
Tasks that require a time to be achieved before the next target (Poker, ladders)
are not affected: there a zero counts (owner, 2026-12-05).

## Why it matters

A Pilot with one flight zeroed loses points on their other flights as well,
because each is clamped to a smaller target than it should be. A Contest
Director reading the result cannot explain why a 200 s flight that landed
outside costs the pilot points on the 250 s and 170 s flights too.

## Decisions (owner, 2026-12-10)

**Track:** full — it changes domain scoring behaviour (which flight takes which
target) for every any-order task; test-first with locked red tests.

**Plan-audit corrections (2026-12-10, owner approved):** seven findings fixed in
place — the corpus reason, the second re-baselined test, the exact-zero
definition, the Class Q reading, the writable invariant statements, the two code
comments and the 60 m launch anchor on both worked criteria.

- **The rule is core and uniform.** It applies to every `BestNFlights` task with
  `TargetAssignment.AnyOrder`, in every class — FAI F5K, NZ Class Q, F3K Task H
  and the NZ F3K variants alike. F3K.11.8's literal "the competitor's four
  longest flights ... are assigned to the four target flight times" is read as
  four *scoring* flights: a flight the class has zeroed has not entered a
  scoring time, so it takes no target and the remaining selected flights move
  up. This deliberately bends that sentence's literal reading; it matches the
  fairness rule above and GliderScore's task H replay, which drops zero slots
  before assigning the targets (`ReplayDriver.CaptureHSlotsSortedDescending`).
- **The Class Q derived wording is read the same way.** `docs/rules/nz/class-q-f5k.md`
  says "The longest flight takes the longest target, whatever the flying
  order." Read as the longest *scoring* flight, exactly as F3K.11.8 is above: a
  flight the class has zeroed is not scoring, so it takes no target and the
  next-longest scoring flight moves up. `docs/rules/` is read-only and stays
  untouched (house rule 1).
- **The zeroed flight keeps its BestN slot.** It was flown, so it is selected
  at 0 and consumes one of the task's `count`; no further flight is promoted
  into the selection. This carries the settled reading already pinned by
  `FlightZeroingTaskGateTests.Recordedness_gate_zeroed_flight_survives_the_target_clamp`
  ("the zeroed flight is FLOWN and consumes a BestN slot").
- **"Scores zero" means the interpreted score is exactly 0 before target
  assignment** — a flight zeroed by the task's `flightValidWhen` (landing
  outside the field or the Launch and Landing Area, a late landing, a
  recordedness absence), or one whose terms net to exactly 0 (a 0 s flight with
  no bonus or penalty). A flight that scores other than 0 keeps its target: a
  negative pre-target score is not zeroed, and neither is a 0 s flight whose
  height bonus outweighs its penalty. Corrected at close (2026-12-11, owner
  approved): the witness for that last arm is synthetic, not corpus — a
  compliant 0 s flight 21 m below the 60 m reference on a task with a 0.5/m
  launch bonus and a −10 pilot-area penalty nets +0.5 and keeps its target
  (the shape `P_a_zero_second_flight_whose_bonus_outweighs_its_penalty_is_not_zero_scored`
  and the BDD scenario use). The plan audit's second premise finding — the
  inline `FlightSelector.cs` pairing comment and the two re-baselined tests'
  scenario comments — was fixed in the work (red commit rewrote the test
  comments; green removed the inline comment with its line) even though the
  work items did not list them.
- **Scope is `BestNFlights` with `TargetAssignment.AnyOrder` only.**
  `ExactlyNInOrder` keeps position pairing; `LadderFlights` still moves a target
  only when one is reached; Poker is untouched (owner, 2026-12-05).
- **GliderScore prior art: adopt desktop task A's behaviour.** Desktop F5K task
  A gives a zeroed flight no target (`Scoring_MOD.vb` `CalcRawScoreF5K2024`,
  task A: `Continue For` skips the target decrement); desktop task D stops
  scoring at the zeroed flight (`Exit Select`), and the web screen
  (`App_Code/F5KCode.vb`) lets it take a target. Neither of the other two is
  copied.
- **Docs:** one sentence under `BestNFlights` in
  `docs/soaring-domain-class-diagram.md`, and nothing else under `docs/`
  (owner approved 2026-12-10, house rule 4). No glossary change: no concept is
  added.

## Before starting

Premises, verified against the tree on 2026-12-10; re-verify at start (kanban
rule 8):

- `FlightSelector.SelectBestN` ranks the candidate flights by the class's
  ranking metric, zeroed flights included, and `FlightSelector.ApplyTargets`
  then pairs every selected flight, rank 0 to the largest target
  (`src/Soarscore.Domain/Scoring/FlightSelector.cs`). Every any-order task
  definition sets `RankByMetric = "flightTime"`.
- The interpreter returns a flight-gate failure as `Score: 0m` with empty term
  contributions, still `Valid` and still counted
  (`src/Soarscore.Domain/Scoring/FlightInterpreter.cs`); a 0 s flight with no
  bonus or penalty also scores 0. A left-of-zero pre-target score is possible (a
  launch penalty larger than the flight time) and is not a zeroed flight, and a
  0 s flight's height bonus can lift it above 0.
- The any-order seeds are `SeedF3K.TaskH`, `SeedF5K.TaskA` and `TaskD`,
  `SeedF5kNdc.TaskA`, `SeedNzF3kNdc.TaskH`, `SeedNzF3kGliderscore.TaskH` and
  `SeedNzQf5K.TaskA` and `TaskD`.
- The rules, checked with `fai-rules`: F5K 5.5.10.2 puts the target times in any
  order and says every flight counts even if its target is not achieved, while
  5.5.10.12 b zeroes "that flight only" on a landing outside the field;
  NZ.7.8(ll)(i) and (iv) say "time flown will be entered into the scoring, with
  a maximum of the target time per flight"; NZ.7.8(l)(iv) scores a flight landed
  outside the Launch and Landing Area zero. F3K.11.8 assigns targets to the four
  longest flights and F3K.9.3 scores a late-landing flight zero — the one place
  the letter cuts against the rule, resolved by the owner's decision above.
- **The corpus witnesses no cell that moves, for a different reason than "no
  zeroed flight".** Corrected at close (2026-12-11, owner approved): the
  corpus's one flight-gate-zeroed any-order flight is Nats 2025 round 1 (task
  A) pilot 102 flight 4 — its LOT tick maps to `landedInLandingArea` false
  under Class Q (NZ.7.8(l)(iv)), so our engine zeroes it at 0; the +0.5
  GliderScore shows is that tool's own cell arithmetic (a triaged permanent
  difference), not ours. It is the shortest flight, so the cell is 277 under
  both pairings; the other 0 s rows (pilots 105, 104, 95) are unflown
  placeholders that never reach the engine. Every other 0 s flight is a
  shortest flight or sits in an all-zero cell, so skipping its target cannot
  move the total, and the F3K task H capture drops zero slots before the
  engine. The full corpus ran green — no cell moved.
- Two existing tests pin the old pairing and must be re-baselined in the red
  phase, both in `FlightZeroingTaskGateTests`; their point — the clamp cannot
  un-zero the flight — stands, and the zeroed flight now takes no target:
  - `Clamp_recompute_does_not_un_zero_a_flight_zeroed_by_flight_gate`: the
    zeroed 300 s flight takes no target, the 200 s flight takes 240 and scores
    200, and the raw is 200 + 110 + 50 = 360 (was 180 + 110 + 50 = 340).
  - `Recordedness_gate_zeroed_flight_survives_the_target_clamp`: the zeroed
    300 s flight frees the 240 target for the 200 s flight, which scores 250
    (was 170 at the 120 target).
  `F5K_TaskA_one_flight_off_field_zeroes_only_that_flight` stays green: there
  the zeroed flight is the shortest and already last.
- `docs/users.md` (Pilot and Contest Director) and the NFRs are consistent with
  the change; no deferred decision covers it. NFR-1/NFR-2 hold because the rule
  is uniform core semantics, not a per-class branch.

## Test plan

- **Corpus-affecting: yes.** The scoring path changes for every any-order task,
  so run the full GliderScore corpus locally, not only its smoke tier. Expected:
  no cell moves, for the reasons above; record any that do and why.
- **Invariants** (CsCheck, named; all scoped to `BestNFlights` AnyOrder tasks
  whose `Count` equals `TargetValues.Length`, the shape every class uses):
  - **A zero-scored flight takes no target:** every selected flight scoring
    exactly 0 stays at 0; each of the remaining selected flights, in rank order,
    pairs with the next-largest target (target `TargetValues[Length-1-k]` for
    the k-th non-zero-scored flight), so a smaller target is left unfilled.
    Assert on the resulting flight scores, since `TargetAssignments` is always
    empty.
  - **The zeroed flight still consumes its selection slot:** the selected count
    is `min(count, flights available)` whatever the zero pattern; no extra flight
    is promoted.
  - **A gate-zeroed flight adds nothing and subtracts nothing:** with a
    flight-gate zero in the selection (score 0, no term contributions), the task
    raw score equals the raw score of the same selection without it under the
    same per-task caps; an arbitrary synthetic zero whose terms consume a metric
    is out of scope.
  - **The zeroed flight does not demote the others:** a selected flight scoring
    0 never causes another selected flight to take a smaller target than it
    would with the zeroed flight absent.
  - **No zero, no change:** with no selected flight scoring 0, the pairing is
    exactly today's — best flight to the largest target.
  - **In-order and ladder shapes are unchanged:** a zero-scored flight in
    `ExactlyNInOrder` still takes its position's target, and `LadderFlights`
    still moves a target only when one is reached.
  - **A fully zeroed task is a valid zero:** a cell whose every selected flight
    is zeroed by the flight gate is `Valid` with raw 0 and every selected flight
    at 0. (A zero-scored flight that passes the flight gate can still fail the
    task gate and void the cell — that is existing behaviour, not this rule.)
  - **Ties keep capture order:** two flights tied on the ranking metric pair in
    flight-sequence order.
- **Scenarios:**
  - New `tests/Soarscore.Acceptance.Tests/Features/ScoringAnAnyOrderTargetTask.feature`
    (a test-only class, as `ScoringALadderTask.feature` does):
    - A flight zeroed by the flight gate takes no target and the others move up
    - A zeroed longest flight leaves the smallest target unfilled
    - A cell whose every flight is zeroed is a valid zero
    - A zeroed flight in an exactly-in-order task still takes its position's target
    - A 0 s flight whose bonus outweighs its penalty keeps its target
    - An any-order task with no zeroed flight scores as before
  - `NzClassQ.feature`:
    - A flight landed outside takes no target, so the other flights move up
    - Task D's longest flight landing outside moves the other two up

## Work items

- **WI-1 — Record the contract.** The rule reading and its citations (F5K
  5.5.10.2 and 5.5.10.12 b; NZ.7.8(ll)(i)/(iv) and (l)(iv); F3K.11.8 and 9.3)
  are confirmed against the source text with `fai-rules`; no public API surface
  changes. Nothing in `src/` moves until the red tests are locked.
- **WI-2 — Red tests first (QA, locked).** The CsCheck property and examples
  for the invariants above, plus the Gherkin scenarios. Re-baseline both tests
  named under "Before starting"
  (`Clamp_recompute_does_not_un_zero_a_flight_zeroed_by_flight_gate` to
  200/110/50 and raw 360; `Recordedness_gate_zeroed_flight_survives_the_target_clamp`
  to 250), keeping their assertion that the zero survives; keep
  `F5K_TaskA_one_flight_off_field_zeroes_only_that_flight` unchanged. Prove each
  new test fails for the right reason before WI-3.
- **WI-3 — Green: skip zero-scored flights when pairing AnyOrder targets.**
  Implement at the AnyOrder branch of `FlightSelector.ApplyTargets`: pair the
  non-zero-scored selected flights, in rank order, with the largest targets;
  return every selected flight, zeroed ones at 0. Correct the two comments that
  state the old pairing — the `BestNFlights.TargetValues` XML doc in
  `ScoringVocabulary.cs` ("the longest flight takes the LARGEST target") and the
  `FlightSelector.cs` header (`AnyOrder pairs with TargetValues[n-1-i]`) — to
  say the highest-ranked *non-zero-scored* flight takes the largest target. No
  class branch, no seed change. Leave selection, pending flights, `validWhen`,
  per-task caps and rounding untouched. Keep the file's worst-member cyclomatic
  at its 14 baseline (a LINQ filter, or a justified `--accept-regression`
  recorded in WI-5).
- **WI-4 — Doc reconciliation (owner approved 2026-12-10).** Add one sentence
  under `BestNFlights` in `docs/soaring-domain-class-diagram.md`: a selected
  flight that scores zero is not assigned a target, and the remaining selected
  flights take the largest targets in rank order. No other `docs/` change.
- **WI-5 — Verify and close.** The fast loop, the full GliderScore corpus, the
  BDD suite on both stores (`sqlite` and `postgres`), `dotnet format
  --verify-no-changes`, `build/check-inspections.sh`, `build/check-complexity.sh`
  and `build/check-duplication.sh`; `graphify update .`; then move the story to
  `completed/`. No `tech-debt.md` or `deferred-decisions.md` entry is expected.

## Acceptance criteria

- [x] Through the scorer's pipeline, F5K Task A with flights 250, 200 (landed
      outside the field), 170 and 110 s, each launched at the 60 m reference
      height, has a raw task result of 520: the zeroed flight is still present
      at 0 and the other three score 240, 170 and 110.
- [x] Through the scorer's pipeline, NZ Class Q Task D with flights 250 (landed
      outside the Launch and Landing Area), 230 and 200 s, each launched at the
      60 m reference height, has a raw task result of 410, not 360.
- [x] F3K Task H with flights 240, 200 (late landing), 180 and 120 s has a raw
      task result of 540, and the rule book's zero-free worked example still
      scores 569.
- [x] An any-order task with no zeroed flight scores exactly as before, in both
      the domain tests and the full GliderScore corpus.
- [x] An exactly-in-order (positional-target) task, a ladder task and a Poker
      task score exactly as before.
- [x] An any-order cell whose every selected flight is zeroed by the flight gate
      is `Valid` with raw 0.
- [x] The class diagram carries the one-sentence note; no glossary entry or
      other `docs/` file changes.
- [ ] The full gate and both stores pass. (PostgreSQL leg pending — this
      machine has no Docker; run `SOARSCORE_TEST_STORE=postgres` over the
      solution and acceptance suites on the owner's machine or CI before
      merging. Owner approved closing with it outstanding, 2026-12-11.)

## Full gate

Run 2026-12-11 at `1ea504c4` (green) on `story/any-order-targets-skip-zeroed-flights-qa`,
plus the comment fix above: build 0 warnings/0 errors (NuGetAudit suppressed for
the pre-existing NU1903 advisory — being fixed separately on
`fix/bcl-cryptography-advisory`); Domain, Application, Architecture and
Infrastructure suites green; full BDD on SQLite green (600 tests) including the
full GliderScore corpus — no cell moved; `dotnet format --verify-no-changes`
clean; inspection gate 0 findings; complexity and duplication ratchets pass
(FlightSelector.cs at 14 cyclomatic / 408 non-blank lines, baseline lowered
409 → 408); test lock held until close. The PostgreSQL leg is the pending item
above. Gates: code-reviewer REVIEW: FINDINGS (2) — both fixed at close (the
baseline committed; the "(failing first)" header phrase deleted with the
owner's unlock) — ACCEPT: YES; QA verify QA: GAPS (1) — the PostgreSQL leg.
