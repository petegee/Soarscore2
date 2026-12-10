# Story — A zeroed flight takes no target in any-order tasks

**Started:** 2026-12-10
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

- **The rule is core and uniform.** It applies to every `BestNFlights` task with
  `TargetAssignment.AnyOrder`, in every class — FAI F5K, NZ Class Q, F3K Task H
  and the NZ F3K variants alike. F3K.11.8's literal "the competitor's four
  longest flights ... are assigned to the four target flight times" is read as
  four *scoring* flights: a flight the class has zeroed has not entered a
  scoring time, so it takes no target and the remaining selected flights move
  up. This deliberately bends that sentence's literal reading; it matches the
  fairness rule above and GliderScore's task H replay, which drops zero slots
  before assigning the targets (`ReplayDriver.CaptureHSlotsSortedDescending`).
- **The zeroed flight keeps its BestN slot.** It was flown, so it is selected
  at 0 and consumes one of the task's `count`; no further flight is promoted
  into the selection. This carries the settled reading already pinned by
  `FlightZeroingTaskGateTests.Recordedness_gate_zeroed_flight_survives_the_target_clamp`
  ("the zeroed flight is FLOWN and consumes a BestN slot").
- **"Scores zero" means the interpreted score is 0 before target assignment** —
  a flight zeroed by the task's `flightValidWhen` (landing outside the field or
  the Launch and Landing Area, a late landing, a recordedness absence) or a
  genuine 0 s flight. A flight whose pre-target score is *negative* is not
  zeroed: its penalties still apply and it keeps its target.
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
  (`src/Soarscore.Domain/Scoring/FlightInterpreter.cs`); a genuine 0 s flight
  also scores 0. A negative pre-target score is possible (a launch penalty
  larger than the flight time) and is not a zeroed flight.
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
- The corpus witnesses no cell that moves. The only zeroed flight in an
  any-order round is Steve Warner's 0 s flight 4 in Nats 2025 round 1 (task A;
  his others are 94, 73 and 61 s) — it is the shortest, so the other three
  already take the three largest targets and the score is the same either way.
  The F5K replays have no out-of-field or motor-restart flight in task A or D
  (the OOF rows are all in rounds 2 and 3, tasks B and C), and the F3K task H
  capture drops zero slots before the engine. The full corpus still runs
  (corpus-affecting).
- One existing test pins the old pairing and must be re-baselined in the red
  phase: `FlightZeroingTaskGateTests.Recordedness_gate_zeroed_flight_survives_the_target_clamp`
  has the zeroed 300 s flight take the 240 s target, so the 200 s flight clamps
  to 120 and scores 170. Its point — the clamp cannot un-zero the flight —
  stands, but the 200 s flight now takes the 240 target and scores 250.
  `F5K_TaskA_one_flight_off_field_zeroes_only_that_flight` stays green: there
  the zeroed flight is the shortest and already last.
- `docs/users.md` (Pilot and Contest Director) and the NFRs are consistent with
  the change; no deferred decision covers it. NFR-1/NFR-2 hold because the rule
  is uniform core semantics, not a per-class branch.

## Test plan

- **Corpus-affecting: yes.** The scoring path changes for every any-order task,
  so run the full GliderScore corpus locally, not only its smoke tier. Expected:
  no cell moves, for the reasons above; record any that do and why.
- **Invariants** (CsCheck, named):
  - **A zero-scored flight takes no target:** in a `BestNFlights` AnyOrder task,
    every selected flight whose interpreted score is 0 is left unassigned; every
    other selected flight is paired, in rank order, with the largest remaining
    targets.
  - **The zeroed flight still consumes its selection slot:** the selected count
    is `min(count, flights available)` whatever the zero pattern; no extra flight
    is promoted.
  - **A zero-scored flight adds nothing and subtracts nothing:** the task raw
    score with a zero-scored selected flight equals the raw score of the same
    selection without it, under the same per-task caps.
  - **The zeroed flight does not demote the others:** a selected flight scoring
    0 never causes another selected flight to take a smaller target than it
    would with the zeroed flight absent.
  - **No zero, no change:** with no selected flight scoring 0, the pairing is
    exactly today's — best flight to the largest target.
  - **In-order and ladder shapes are unchanged:** a zero-scored flight in
    `ExactlyNInOrder` still takes its position's target, and `LadderFlights`
    still moves a target only when one is reached.
  - **A fully zeroed task is a valid zero:** every selected flight scoring 0
    gives a `Valid` result with raw 0 and every selected flight at 0.
  - **Ties keep capture order:** two flights tied on the ranking metric pair in
    flight-sequence order.
- **Scenarios:**
  - New `tests/Soarscore.Acceptance.Tests/Features/ScoringAnAnyOrderTargetTask.feature`
    (a test-only class, as `ScoringALadderTask.feature` does):
    - A flight zeroed by the flight gate takes no target and the others move up
    - A zeroed longest flight leaves the smallest target unfilled
    - A round with every flight zeroed is a valid zero
    - A zeroed flight in an in-order ladder still takes its rung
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
  for the invariants above, plus the Gherkin scenarios. Re-baseline
  `FlightZeroingTaskGateTests.Recordedness_gate_zeroed_flight_survives_the_target_clamp`
  to the new numbers (its assertion that the zero survives stays); keep
  `F5K_TaskA_one_flight_off_field_zeroes_only_that_flight` unchanged. Prove each
  new test fails for the right reason before WI-3.
- **WI-3 — Green: skip zero-scored flights when pairing AnyOrder targets.**
  Implement at the AnyOrder branch of `FlightSelector.ApplyTargets` only: pair
  the non-zero-scored selected flights, in rank order, with the largest targets;
  return every selected flight, zeroed ones at 0. No class branch, no seed
  change. Leave selection, pending flights, `validWhen`, per-task caps and
  rounding untouched.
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

- [ ] Through the scorer's pipeline, F5K Task A with flights 250 and 200
      (landed outside the field) and 170 and 110 s scores 520, the zeroed flight
      is still present at 0, and the other three score 240, 170 and 110.
- [ ] Through the scorer's pipeline, NZ Class Q Task D with flights 250 (landed
      outside the Launch and Landing Area), 230 and 200 s scores 410, not 360.
- [ ] F3K Task H with flights 240 and 200 (late landing) and 180 and 120 s
      scores 540, and the rule book's zero-free worked example still scores 569.
- [ ] An any-order task with no zeroed flight scores exactly as before, in both
      the domain tests and the full GliderScore corpus.
- [ ] An exactly-in-order ladder and a Poker task score exactly as before.
- [ ] An any-order round with every flight zeroed is `Valid` with raw 0.
- [ ] The class diagram carries the one-sentence note; no glossary entry or
      other `docs/` file changes.
- [ ] The full gate and both stores pass.
