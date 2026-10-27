# Story — Close the scoring engine and steel-thread test coverage gaps

**Raised:** 2026-10-27 (retrospective QA verify of
`kanban/completed/scoring-service-plan.md` at 3f85b182 and
`kanban/completed/scoring-steel-thread-plan.md` at 96608da5, judged by the
post-b81e6d0 QA standard; mutants run for real against master c6d5c55)

**Started:** 2026-10-28

## What

Tests only — no `src/` change unless a new test exposes a real defect. Most of
what the two snapshots lacked is now covered on master (GliderScore replay
oracles, annulment, zero-routing and penalty tests, ParameterResolver tests,
ranking tie tests). What still holds on master:

1. **Scoring refusals are untested.** A mutant that swallows
   `score.taskNotDeclared` and returns success
   (`src/Soarscore.Domain/Scoring/ScoringService.cs:356-362`) survives every
   suite. No test asserts the `scoreTaskRound.taskRoundNotFound`,
   `groupNotFound` or `taskNotDeclared` refusals
   (`src/Soarscore.Application/Queries/Scoring/ScoreTaskRound.cs`). → refusal
   tests on both scoring queries, at handler and API level.
2. **`ClassAgnosticismTests` is easy to evade and was never shown red.** Its
   pattern (`tests/Soarscore.Architecture.Tests/ClassAgnosticismTests.cs:105`)
   is whole-word and case-sensitive, so an identifier like `isF5J` or a literal
   like `StartsWith("f5")` passes it. → match class tokens inside identifiers
   and case-insensitively inside string literals, and add a self-test that
   plants a sample and proves the scan fails.
3. **`ExactlyNInOrder` taking the last N instead of the first N survives**
   master's Domain tests and all 13 GliderScore replay scenarios
   (`FlightSelector.cs:206`; F3K uses it at `SeedF3K.cs:184`, `:219`) — the
   fixtures record exactly N flights. → an example with more than N flights.
4. **F3B/F3F `courseTime > 0` validity is untested and uncited**
   (`SeedF3B.cs:146`, `SeedF3F.cs:64`). → an example that a captured zero
   course time gives no result, and a rule reference or owner-approved
   rationale in the seed comment.
5. **Minor:** the drop-worst property generator is capped at 2–6 rounds with
   drop count below round count (`PhaseAggregatorPropertyTests.cs`); no
   `Classify` in the engine property tests; `FlightInterpreterTests.cs:20` is
   named `..._scores_599` but correctly asserts 699 (599 + the 1 m landing
   bonus) — rename it.

## Why it matters

The Scorer and Contest Director (`docs/users.md`) rely on a scoring request
either returning correct results or refusing clearly. A swallowed refusal
publishes a partial leaderboard as if complete; an evaded class-agnosticism
guard lets class-specific logic into the core (NFR-1, NFR-2) unnoticed.

## Before starting

- Re-verify each premise against the tree (kanban rule 8); citations are from
  2026-10-27.
- Item 2: a task-code branch (`Tasks[0].Code == "D"`) cannot be caught by a
  text scan. Ask the architect whether an IL/semantic rule is wanted, or record
  the limit in `kanban/deferred-decisions.md`.
- Item 4: check `fai-rules` for F3B/F3F; if no rule backs the predicate, ask
  the owner whether it stays as a CD decision.
- The F3K equal-penalty defect is a separate bug story:
  `kanban/completed/rem_equal-penalties-in-an-exclusion-group-both-deducted.md`.

## Decisions (owner, 2026-10-27)

1. **Item 1 (refusal tests): test-first = YES.** Scoring queries are domain behaviour; a swallowed refusal publishes a partial leaderboard as if complete (Contest Director, Scorer). Property tests for the refusal codes are meaningful invariants.

2. **Item 2 (ClassAgnosticismTests): test-first = YES.** The architectural law (CLAUDE.md core law, NFR-1, NFR-2) is a domain invariant. The scan must fail on a planted class-name-in-identifier and class-name-in-string-literal to prove it catches the evasion patterns. The task-code-branch limit (`Tasks[0].Code == "D"`) is recorded in `kanban/deferred-decisions.md` under **Competition class model** as a known limit of the text-scan approach — no IL rule for v1.

3. **Item 3 (ExactlyNInOrder first-N): test-first = YES.** Flight selection is core domain behaviour; the invariant "the first N flights in capture order are selected for ExactlyNInOrder" is precisely stateable. The existing fixtures record exactly N flights so they never distinguish first-N from last-N; a property test with more than N flights is the discriminator.

4. **Item 4 (courseTime > 0): test-first = YES.** The predicate `Predicate.GreaterThan("courseTime", 0)` is a defensive data-integrity check, not a rulebook clause. F3B.2.5.g ("Model aircraft which come to rest before having completed the task will score zero") and F3F.1.6.e ("the flight is not carried through") are recorded via the `courseCompleted` flag (whenNotRecorded: true → absence means completed). A captured `courseTime = 0` with `courseCompleted = true` is a mis-capture, not a zero-time flight. The seed comment is the rationale; no rule reference is required. Add a test that `courseTime = 0` yields `NoResult` via `validWhen`, and cite the seed comment as the source.

5. **Item 5 (minors): test-first = NO for generator bounds and Classify; test-first = YES for test rename.** The drop-worst generator cap (2–6 rounds) is a test-configuration choice, not a domain invariant; widening it is a refactor. Adding `Classify` to engine property tests is a coverage increase, not a new invariant. The test rename is a doc-hygiene fix.

## Test plan

- **Test-first:** see Decisions above per item.

- **Invariants** (one per line, named for property tests):
  - `Refusal_score_taskNotDeclared`: a task-round referencing an undeclared task code refuses with `score.taskNotDeclared` at both `ScoreTaskRound` handler and API level.
  - `Refusal_scoreTaskRound_taskRoundNotFound`: a `ScoreTaskRound` query for a non-existent phase/round/task-round refuses with `scoreTaskRound.taskRoundNotFound`.
  - `Refusal_scoreTaskRound_groupNotFound`: a `ScoreTaskRound` query for a non-existent group in a valid task-round refuses with `scoreTaskRound.groupNotFound`.
  - `Refusal_taskRoundRecording_taskRoundNotFound`: same refusals for the `TaskRoundRecording` query handler.
  - `Refusal_taskRoundRecording_groupNotFound`: same refusals for the `TaskRoundRecording` query handler.
  - `Refusal_taskRoundRecording_taskNotDeclared`: same refusals for the `TaskRoundRecording` query handler.
  - `ClassAgnosticism_scan_catches_class_token_in_identifier`: an identifier containing `F3K`, `F5J`, etc. as a substring (e.g. `isF5J`, `f3kHelper`) is flagged.
  - `ClassAgnosticism_scan_catches_class_token_in_string_literal_case_insensitive`: a string literal containing `f5j`, `F3K`, `ales`, `radian` in any case is flagged.
  - `ClassAgnosticism_self_test_proves_red`: the test suite itself plants a temporary sample file and asserts the scan fails on it.
  - `ExactlyNInOrder_selects_first_N_flights_in_capture_order`: given more than N flights, the selector takes flights 1..N by sequence, not the last N.
  - `ExactlyNInOrder_target_assignment_follows_capture_order`: when `TargetValues` are provided, flight 1 gets target[0], flight 2 gets target[1], etc.
  - `F3B_TaskC_courseTime_zero_yields_NoResult`: a flight with `courseTime = 0` and `courseCompleted = true` yields `NoResult` via `validWhen`.
  - `F3F_TaskS_courseTime_zero_yields_NoResult`: same for F3F.
  - `PhaseAggregator_drop_worst_conservation_bounds_hold_for_arbitrary_round_counts`: the aggregate never exceeds the full sum and never falls below the best (n - dropCount) sum for any round count ≥ 2.
  - `PhaseAggregator_drop_worst_conservation_bounds_hold_for_arbitrary_tasks_per_round`: same invariant for ByTask dimension with any number of tasks.

- **Scenarios** (Gherkin titles by feature file under `tests/Soarscore.Acceptance.Tests/Features/`):
  - `Scoring/refusal_errors.feature`: "ScoreTaskRound refuses when task-round does not exist", "ScoreTaskRound refuses when group does not exist", "ScoreTaskRound refuses when task is not declared", "TaskRoundRecording refuses when task-round does not exist", "TaskRoundRecording refuses when group does not exist", "TaskRoundRecording refuses when task is not declared".
  - `Architecture/class_agnosticism.feature`: "Class name in identifier is detected", "Class name in string literal is detected case-insensitively", "Self-test proves scan fails on planted sample".
  - `Scoring/exactly_n_in_order.feature`: "ExactlyNInOrder selects first N flights when more than N are recorded", "ExactlyNInOrder assigns targets in capture order".
  - `Scoring/course_time_validity.feature`: "F3B Task C captured courseTime zero yields no result", "F3F Task S captured courseTime zero yields no result".
  - `Scoring/drop_worst_bounds.feature`: "Phase aggregate stays within full-sum and best-n-minus-drops bounds for many rounds", "Phase aggregate stays within bounds for multi-task rounds".
  - `Scoring/flight_interpreter_naming.feature`: "F3B Task A 601s with landing bonus test is named for the total score".

## Work items

- **WI-1** — Add refusal tests for `ScoreTaskRound` query handler and API endpoint: `taskRoundNotFound`, `groupNotFound`, `taskNotDeclared`. File: `tests/Soarscore.Application.Tests/Queries/Scoring/ScoreTaskRoundHandlerTests.cs` (new) + API integration tests.

- **WI-2** — Add refusal tests for `TaskRoundRecording` query handler and API endpoint: `taskRoundNotFound`, `groupNotFound`, `taskNotDeclared`. File: `tests/Soarscore.Application.Tests/Queries/Scoring/TaskRoundRecordingHandlerTests.cs` (new) + API integration tests.

- **WI-3** — Strengthen `ClassAgnosticismTests.ClassNames()` regex: match class tokens inside identifiers (word-boundary → token boundary) and case-insensitively inside string literals. Add a self-test that writes a temporary `.cs` file with `isF5J` and `StartsWith("f5")` and asserts the scan fails. File: `tests/Soarscore.Architecture.Tests/ClassAgnosticismTests.cs`.

- **WI-4** — Add property test for `ExactlyNInOrder` selecting the first N flights (not the last N) when more than N flights exist. Add a companion property test for target assignment following capture order. File: `tests/Soarscore.Domain.Tests/FlightSelectorTests.cs`.

- **WI-5** — Add example tests for `courseTime = 0` yielding `NoResult` in F3B Task C and F3F Task S. Update seed comments at `SeedF3B.cs:146` and `SeedF3F.cs:64` to cite the defensive rationale explicitly. File: `tests/Soarscore.Domain.Tests/FlightSelectorTests.cs` (or new `CourseTimeValidityTests.cs`).

- **WI-6** — Widen the drop-worst property generator to arbitrary round counts (e.g. 2–20) and arbitrary tasks per round. File: `tests/Soarscore.Domain.Tests/PhaseAggregatorPropertyTests.cs`.

- **WI-7** — Add `Classify` coverage to the engine property tests (property that the final classification is a permutation of the competitors ordered by aggregate score with tie-breaks applied). File: `tests/Soarscore.Domain.Tests/PhaseAggregatorPropertyTests.cs` or new `ClassificationPropertyTests.cs`.

- **WI-8** — Rename `F3B_TaskA_601s_with_landing_scores_599` to `F3B_TaskA_601s_with_landing_scores_699` in `FlightInterpreterTests.cs:20`. File: `tests/Soarscore.Domain.Tests/FlightInterpreterTests.cs`.

## Acceptance criteria

1. **WI-1, WI-2:** All six refusal codes are asserted at both handler and API level; a mutant that returns success instead of any refusal code is killed (verified by running the test suite with the mutant or by inspection of the test assertions).

2. **WI-3:** `ClassAgnosticismTests` fails on a planted `isF5J` identifier and a `StartsWith("f5")` string literal; the self-test passes (proving the scan catches them); the existing scan still passes on production `src/` (no false positives outside comments).

3. **WI-4:** A CsCheck property test exists with > N flights (e.g. N=3, 5 flights) and asserts the selected flights are sequences 1, 2, 3. A second property asserts target assignment follows capture order. Both properties pass; a mutant that changes `Take` to `Skip(flights.Length - take).Take(take)` (last N) fails.

4. **WI-5:** Two example tests exist (F3B Task C, F3F Task S) asserting `courseTime = 0` with `courseCompleted = true` yields `TaskResultState.NoResult`. Seed comments at `SeedF3B.cs:146` and `SeedF3F.cs:64` explicitly cite the defensive rationale (mis-capture guard, not rulebook clause).

5. **WI-6:** `PhaseAggregatorPropertyTests` generators use wider ranges (e.g. `Gen.Int[2, 20]` for rounds, `Gen.Int[1, 5]` for tasks per round); all existing and new property tests pass.

6. **WI-7:** A property test for `Classify` exists and passes; it asserts the final ranking is a permutation of competitors ordered by aggregate score with tie-break directives applied per phase definition.

7. **WI-8:** The test method is renamed; the test still passes and its name matches the asserted total score (699).

All acceptance criteria are observable through test runs (`dotnet test`) and API calls (`GET /score-task-round`, `GET /task-round-recording`). No `src/` changes are required unless a test exposes a real defect.
