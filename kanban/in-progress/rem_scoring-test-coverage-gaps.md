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

**Track:** tests-only — every work item is a test; `src/` changes only if a
new test exposes a real defect. (Recorded 2026-10-29 at finish-story: the
owner's decisions below establish it; the refined story omitted the line.)

1. **Item 1 (refusal tests): test-first = YES.** Scoring queries are domain behaviour; a swallowed refusal publishes a partial leaderboard as if complete (Contest Director, Scorer). Property tests for the refusal codes are meaningful invariants.

2. **Item 2 (ClassAgnosticismTests): test-first = YES.** The architectural law (AGENTS.md core law, NFR-1, NFR-2) is a domain invariant. The scan must fail on a planted class-name-in-identifier and class-name-in-string-literal to prove it catches the evasion patterns. The task-code-branch limit (`Tasks[0].Code == "D"`) is recorded in `kanban/deferred-decisions.md` under **Competition class model** as a known limit of the text-scan approach — no IL rule for v1.

3. **Item 3 (ExactlyNInOrder first-N): test-first = YES.** Flight selection is core domain behaviour; the invariant "the first N flights in capture order are selected for ExactlyNInOrder" is precisely stateable. The existing fixtures record exactly N flights so they never distinguish first-N from last-N; a property test with more than N flights is the discriminator.

4. **Item 4 (courseTime > 0): test-first = YES.** The predicate `Predicate.GreaterThan("courseTime", 0)` is a defensive data-integrity check, not a rulebook clause. F3B.2.5.g ("Model aircraft which come to rest before having completed the task will score zero") and F3F.1.6.e ("the flight is not carried through") are recorded via the `courseCompleted` flag (whenNotRecorded: true → absence means completed). A captured `courseTime = 0` with `courseCompleted = true` is a mis-capture, not a zero-time flight. The seed comment is the rationale; no rule reference is required. Add a test that `courseTime = 0` yields `NoResult` via `validWhen`, and cite the seed comment as the source.

5. **Item 5 (minors): test-first = NO for generator bounds and Classify; test-first = YES for test rename.** The drop-worst generator cap (2–6 rounds) is a test-configuration choice, not a domain invariant; widening it is a refactor. Adding `Classify` to engine property tests is a coverage increase, not a new invariant. The test rename is a doc-hygiene fix.

## Test plan

- **Test-first:** see Decisions above per item.

- **Invariants** (one per line, named for property tests; amended 2026-10-28
  per the owner decisions above):
  - `Refusal_scoreTaskRound_taskNotDeclared`: a task-round referencing an undeclared task code refuses with `scoreTaskRound.taskNotDeclared` at handler level only — reached by a fabricated `PhaseDrawn` event no decide function would emit, commented as defence-in-depth (owner decision 2: no competition can hold a task the adopted definition does not declare, so no API-level test can reach the branch).
  - `Refusal_scoreTaskRound_taskRoundNotFound`: a `ScoreTaskRound` query for a non-existent phase/round/task-round refuses with `scoreTaskRound.taskRoundNotFound` (handler and API level).
  - `Refusal_scoreTaskRound_groupNotFound`: a `ScoreTaskRound` query for a non-existent group in a valid task-round refuses with `scoreTaskRound.groupNotFound` (handler and API level).
  - `Refusal_taskRoundRecording_taskRoundNotFound`: same refusals for the `TaskRoundRecording` query handler (handler and API level).
  - `Refusal_taskRoundRecording_groupNotFound`: same refusals for the `TaskRoundRecording` query handler (handler and API level).
  - `Refusal_taskRoundRecording_taskNotDeclared`: same defence-in-depth handler-level refusal for the `TaskRoundRecording` query handler (owner decision 2).
  - `ClassAgnosticism_scan_catches_class_token_in_identifier`: an identifier containing `F3K`, `F5J`, etc. as a substring (e.g. `isF5J`, `f3kHelper`) is flagged.
  - `ClassAgnosticism_scan_catches_class_token_in_string_literal_case_insensitive`: a string literal containing `f5j`, `F3K`, `ales`, `radian` in any case is flagged.
  - `ClassAgnosticism_self_test_proves_red`: the test suite itself plants a temporary sample file and asserts the scan fails on it.
  - `ExactlyNInOrder_selects_first_N_flights_in_capture_order`: given more than N flights, the selector takes flights 1..N by sequence, not the last N.
  - `ExactlyNInOrder_target_assignment_follows_capture_order`: when `TargetValues` are provided, flight 1 gets target[0], flight 2 gets target[1], etc.
  - `F3B_TaskC_courseTime_zero_yields_NoResult`: a flight with `courseTime = 0` and `courseCompleted = true` yields `NoResult` via `validWhen`.
  - `F3F_TaskS_courseTime_zero_yields_NoResult`: same for F3F.
  - `PhaseAggregator_drop_worst_conservation_bounds_hold_for_arbitrary_round_counts`: the aggregate never exceeds the full sum and never falls below the best (n - dropCount) sum for any round count ≥ 2.
  - `PhaseAggregator_drop_worst_conservation_bounds_hold_for_arbitrary_tasks_per_round`: same invariant for ByTask dimension with any number of tasks.

- **Scenarios** (Gherkin titles by feature file under `tests/Soarscore.Acceptance.Tests/Features/`; amended 2026-10-28 per the owner decisions above — the three non-user scenarios are dropped, and the two `taskNotDeclared` scenarios are dropped from the feature since API level is dropped for those codes):
  - `Scoring/refusal_errors.feature`: "ScoreTaskRound refuses when task-round does not exist", "ScoreTaskRound refuses when group does not exist", "TaskRoundRecording refuses when task-round does not exist", "TaskRoundRecording refuses when group does not exist".

## Work items

- **WI-1** — Extend `ScoreTaskRoundHandlerTests` (existing) with refusal tests for the `ScoreTaskRound` handler and API endpoint: `taskRoundNotFound`, `groupNotFound` at handler and API level, plus one defensive handler-level `taskNotDeclared` example built from a fabricated `PhaseDrawn` event (owner decision 2). File: `tests/Soarscore.Application.Tests/Queries/Scoring/ScoreTaskRoundHandlerTests.cs` + `Scoring/refusal_errors.feature`.

- **WI-2** — Extend `TaskRoundRecordingHandlerTests` (existing) with refusal tests for the `TaskRoundRecording` handler and API endpoint: `taskRoundNotFound`, `groupNotFound` at handler and API level, plus one defensive handler-level `taskNotDeclared` example built from a fabricated `PhaseDrawn` event (owner decision 2). File: `tests/Soarscore.Application.Tests/Queries/Scoring/TaskRoundRecordingHandlerTests.cs` + `Scoring/refusal_errors.feature`.

- **WI-3** — Strengthen `ClassAgnosticismTests.ClassNames()` regex: the caseless substring rule over `f3b|f3f|f3j|f3k|f5j|f5k|f5l|nzmaa|ales|radian|f3|f5` against `src/` with comments stripped, keeping the "scan reaches the real tree" guard (audit A-1). Add a self-test that writes a temporary `.cs` file (outside `src/`) with `isF5J` and `StartsWith("f5")` and asserts the scan fails. File: `tests/Soarscore.Architecture.Tests/ClassAgnosticismTests.cs`.

- **WI-4** — Add property test for `ExactlyNInOrder` selecting the first N flights (not the last N) when more than N flights exist. Add a companion property test for target assignment following capture order. File: `tests/Soarscore.Domain.Tests/FlightSelectorTests.cs`.

- **WI-5** — Add the two example tests for `courseTime = 0` yielding `NoResult` in F3B Task C and F3F Task S (the seed rationale is already cited at `SeedF3B.cs:146` and `SeedF3F.cs:64` — audit premise check). File: `tests/Soarscore.Domain.Tests/FlightSelectorTests.cs`.

- **WI-6** — Widen the drop-worst property generator to arbitrary round counts (e.g. 2–20) and arbitrary tasks per round. File: `tests/Soarscore.Domain.Tests/PhaseAggregatorPropertyTests.cs`.

- **WI-8** — Rename `F3B_TaskA_601s_with_landing_scores_599` to `F3B_TaskA_601s_with_landing_scores_699` in `FlightInterpreterTests.cs:20`. File: `tests/Soarscore.Domain.Tests/FlightInterpreterTests.cs`.

- **WI-9** — Record the text-scan limit in `kanban/deferred-decisions.md` under **Competition class model**: a task-code branch (`Tasks[0].Code == "D"`) cannot be caught by a text scan (owner decision 2's deferred-decisions entry, audit P-5). File: `kanban/deferred-decisions.md`.

## Acceptance criteria

1. **WI-1, WI-2:** Five handler+API refusals (`taskRoundNotFound`, `groupNotFound` for both queries) plus two defensive handler-level `taskNotDeclared` refusals (built from fabricated `PhaseDrawn` events); a mutant that returns success instead of any refusal code is killed (verified by running the test suite with the mutant or by inspection of the test assertions).

2. **WI-3:** `ClassAgnosticismTests` fails on a planted `isF5J` identifier and a `StartsWith("f5")` string literal; the self-test passes (proving the scan catches them); the existing scan still passes on production `src/` (no false positives outside comments).

3. **WI-4:** A CsCheck property test exists with > N flights (e.g. N=3, 5 flights) and asserts the selected flights are sequences 1, 2, 3. A second property asserts target assignment follows capture order. Both properties pass; a mutant that changes `Take` to `Skip(flights.Length - take).Take(take)` (last N) fails.

4. **WI-5:** Two example tests exist (F3B Task C, F3F Task S) asserting `courseTime = 0` with `courseCompleted = true` yields `TaskResultState.NoResult`. The seed rationale is already cited at `SeedF3B.cs:146` and `SeedF3F.cs:64` (audit premise check — no seed edit needed).

5. **WI-6:** `PhaseAggregatorPropertyTests` generators use wider ranges (e.g. `Gen.Int[2, 20]` for rounds, `Gen.Int[1, 5]` for tasks per round); all existing and new property tests pass.

6. **WI-8:** The test method is renamed; the test still passes and its name matches the asserted total score (699).

7. **WI-9:** The text-scan limit entry exists in `kanban/deferred-decisions.md` under **Competition class model**.

All acceptance criteria are observable through test runs (`dotnet test`) and API calls (`GET /task-round-result`, `GET /task-round-recording`). No `src/` changes are required unless a test exposes a real defect.

## Audit (2026-10-28, master 606165c)

Two audits, both report-only. Three of the problems below need an owner
decision before any test is written; they are collected at the end of this
section. Nothing has been implemented.

### Architect

- **Core law** — clean. Every work item is a test or a seed comment; nothing
  puts a class name, class id or class branch into `src/`. One constraint the
  plan does not state: WI-3's planted sample (`isF5J`, `StartsWith("f5")`) must
  be written to a temporary directory *outside* `src/`, and the scan must become
  a pure function over explicit file paths — otherwise the sample is itself a
  class name inside the tree the scan reads, and the self-test proves nothing.
- **Layers** — clean. Domain property tests in `Soarscore.Domain.Tests`,
  handler/fake tests in `Soarscore.Application.Tests`, the scan in
  `Soarscore.Architecture.Tests`, HTTP scenarios in `Soarscore.Acceptance.Tests`.
  No new dependency points outward.
- **LADRs** — clean. LADR-0003 already settles CsCheck and Reqnroll for these
  jobs; LADR-0001 (inline projections, no async daemon) is untouched.
- **Aggregates and house rule 7** — clean. No new aggregate, event, term or
  concept, so no glossary, class-diagram or `AGENTS.md` reconciliation.
- **Contract** — identifiable but empty: the tests target the *existing* public
  surface (`ScoreTaskRound`, `GetTaskRoundRecording`, `FlightSelector`,
  `PhaseAggregator`, `ClassAgnosticismTests`) and two seed definitions. There is
  no new command, query, event or handler signature, so the contract commit can
  only record those signatures in this file.
- **A-1 problem: WI-3's matching rule is under-specified and, as written, cannot
  catch the two examples the plan demands.** Decision 2 and WI-3 ask for class
  tokens *inside identifiers* and *case-insensitively inside string literals*,
  but invariant `ClassAgnosticism_scan_catches_class_token_in_identifier` gives
  `f3kHelper` (all lowercase) — which case-sensitive identifier matching misses —
  and WI-3's self-test plants `StartsWith("f5")`, which needs the bare family
  prefix `f5`, a token the plan never lists. Measured on this tree with comments
  stripped, a caseless substring rule over
  `f3b|f3f|f3j|f3k|f5j|f5k|f5l|nzmaa|ales|radian|f3|f5` finds **zero** matches
  in `src/`, so the stricter rule is safe today. The residual risk is English
  words: `ALES` as a caseless substring also matches `NullCoalescing` and
  `scales` (both in `src/` comments today, stripped before matching) and
  `radian` matches `radians` in any future angle code.
  → **Proposed fix:** one stated rule — caseless, substring, no word boundaries,
  over exactly `f3b, f3f, f3j, f3k, f5j, f5k, f5l, nzmaa, ales, radian` plus the
  bare prefixes `f3` and `f5`; comments stripped first; the existing
  `The_scan_reaches_real_source_files` guard kept as the "the scan is reading the
  real tree" check. Zero current offenders, so the scan stays green.

AUDIT: PROBLEMS (1)

### Product Owner

- **Premises re-checked (kanban rule 8):**
  - Item 1 — true for `ScoreTaskRound` (no test asserts any of its three
    refusals). Overstated for `TaskRoundRecording`: one refusal is already
    asserted at store level in
    `tests/Soarscore.Infrastructure.Tests/TaskRoundRecordingEventStoreTests.cs:342-352`
    (`An_unknown_task_round_is_refused`, `taskRoundNotFound` only). The other
    two codes and the handler level are genuinely uncovered.
  - Item 2 — true. `ClassAgnosticismTests.ClassNames()`
    (`ClassAgnosticismTests.cs:105`) is `\bF3B\b|…` — whole-word and
    case-sensitive, so `isF5J`, `f3kHelper` and `StartsWith("f5")` all pass.
  - Item 3 — true, and worse than stated: `FlightSelectorPropertyTests` has no
    `ExactlyNInOrder` case at all, and `SelectExactlyN`
    (`FlightSelector.cs:203-207`) takes the first N, so a last-N mutant survives
    every suite. F3K.11.11/K and F3K.11.13/M say "Exactly 5/3 flights … in
    order", so first-N is the rule-backed behaviour.
  - Item 4 — half stale: `SeedF3B.cs:146-150` and `SeedF3F.cs:64-68` already
    carry the mis-capture rationale word for word, so WI-5 is only the two
    tests. The predicate itself is `Predicate.GreaterThan("courseTime", 0)` as
    claimed, and no rule clause contradicts it (F3B.2.5.g, F3F.1.6.e are
    recorded through `courseCompleted`).
  - Item 5 — true: the drop-worst generators are capped at
    `Gen.Int[2, 6]` (`PhaseAggregatorPropertyTests.cs:26,70,139,173`) and the
    ByTask cases hard-code two task codes; `FlightInterpreterTests.cs:21` is
    `F3B_TaskA_601s_with_landing_scores_599` and asserts 699.
  - Citations drift: `ScoreTaskRoundHandlerTests.cs` and
    `TaskRoundRecordingHandlerTests.cs` already exist (WI-1/WI-2 say "new"), and
    the score endpoint is `GET /task-round-result`
    (`src/Soarscore.Api/Queries/Queries.cs:55`), not `/score-task-round` as the
    closing paragraph says.
- **Scope — P-1 problem: WI-7 rests on a false premise.** There is no
  `Classify` in the scoring engine. The only `Classify` is
  `TeamClassificationEngine.Classify` (team standings, `TeamClassification.cs:150`),
  covered by `TeamClassificationPropertyTests` (338 lines); competitor
  classification is `RankingEngine.Rank`, covered by `RankingEnginePropertyTests`
  (Invariant T: placings realise the full tie-break ladder, equal ladders share
  a place), `RankingEngineTieBreakOutcomeTests` and
  `RankingEngineOutcomePropertyTests`. Acceptance criterion 6 cannot be
  satisfied by new work. Needs the owner (see below).
- **Conflict — P-2 problem: `taskNotDeclared` is unreachable through any public
  path.** AC1 demands it "at both handler and API level", but the draw refuses a
  task code outside the phase catalogue
  (`Competition.cs:1885-1891`, `taskNotInCatalogue`) and the adopted definition
  never changes (`RulesAmended` only appends an audit record,
  `Competition.cs:737-742`), so no real competition can hold a
  `TaskRound.TaskRef` the definition does not declare. A handler test can reach
  the branch only by appending a hand-built `PhaseDrawn` event that no decide
  function would emit; an HTTP test cannot reach it at all. Needs the owner.
- **Test plan — P-3 problem: three scenarios are not user journeys.**
  `Scoring/flight_interpreter_naming.feature` asserts the name of a test method;
  `Architecture/class_agnosticism.feature` asserts a source scan;
  `Scoring/drop_worst_bounds.feature` asserts a property-test bound. None has an
  actor from `docs/users.md` or an API call, and Reqnroll scenarios here drive
  real HTTP against a real store. Under the `qa` skill, a scenario is a moment a
  user recognises. Needs the owner.
- **Test plan — P-4 problem: "test-first = YES" cannot go red on shipped
  behaviour.** Every item tests code that already exists, so no new test can
  fail on an assertion before implementation. The honest red proof is
  mutation-based: apply the swallow-`taskNotDeclared` / last-N mutant, watch the
  new test fail, revert. Process note, no owner decision; recorded so the red
  commit is not mistaken for a failing-behaviour commit. Decision 5's
  "test-first = YES for test rename" is likewise not a red phase — a rename has
  no failing state and is verified by the build.
- **Missing work — P-5: Decision 2's `deferred-decisions.md` entry has no work
  item.** Decision 2 requires the text-scan limit (`Tasks[0].Code == "D"` cannot
  be caught by a scan) recorded under **Competition class model**; that section
  (`kanban/deferred-decisions.md:206`) has no such entry and no WI carries it.
  → **Proposed fix:** add WI-9, which executes an already-taken decision, so no
  new approval is needed.
- **Users, NFRs, rules, glossary** — clean. The work serves the Scorer and the
  Contest Director (`docs/users.md`); nothing gates the contest on scores being
  current (NFR-4); F3K's "exactly N flights in order" backs first-N selection;
  no new vocabulary.

AUDIT: PROBLEMS (5)

### Problems for the owner

1. **Drop WI-7 (`Classify`), or re-point it?** WI-7 asks for a `Classify`
   property test that does not exist because the method does not; the ranking
   behaviour it describes is already covered twice over. In contest terms:
   nothing the Contest Director sees would change either way — this is one fewer
   work item, not a scoring decision. **Option A (recommended):** drop WI-7 and
   acceptance criterion 6 — the coverage is already there and stronger.
   **Option B:** re-point it at the `PhaseAggregator.Aggregate` →
   `RankingEngine.Rank` composition as a permutation property; real work, small
   value.
2. **How should the two `taskNotDeclared` refusals be covered?** No competition
   can hold a task the class does not declare, so the guard is defence in depth.
   In contest terms: a Scorer asking for `GET /task-round-result` can see a
   clear refusal for an unknown round or group, but the "task not declared"
   refusal can only be produced from a record the domain itself refuses to
   write. **Option A (recommended):** one handler-level example per query,
   built from a fabricated `PhaseDrawn` event and commented as such, and drop
   "API level" from AC1 for those two codes — five API-and-handler refusals plus
   two defence-in-depth ones. **Option B:** drop the two `taskNotDeclared`
   invariants as unreachable code. **Option C:** leave AC1 as written; it cannot
   be met.
3. **Drop the three non-user scenarios from the Test plan?** A Gherkin scenario
   about a test method's name, a source scan and a property bound reads as a
   fake scenario in a suite whose whole job is the HTTP surface. **Option A
   (recommended):** drop `Scoring/flight_interpreter_naming.feature`,
   `Architecture/class_agnosticism.feature` and `Scoring/drop_worst_bounds.feature`;
   the rename is proved by the build, the scan by `ClassAgnosticismTests`, the
   bound by the WI-6 property test. **Option B:** keep `drop_worst_bounds` only,
   rewritten as a Contest Director scenario over a flown phase (needs a full
   competition fixture for one bound).

## Owner decisions (2026-10-28)

All three decided: **Option A** on every question above, and the mechanical
corrections applied per the audit's own fixes.

1. **WI-7 and AC6 dropped** — `Classify` does not exist in the scoring engine;
   `RankingEngine.Rank` and `TeamClassificationEngine.Classify` already have
   dedicated property tests covering the ranking behaviour twice over.
2. **`taskNotDeclared` refusals: one handler-level example per query, built
   from a fabricated `PhaseDrawn` event and commented as defence-in-depth;
   "API level" dropped from AC1 for those two codes.** Five handler+API
   refusals, two defensive. (Option A.)
3. **The three non-user scenarios dropped** (`Scoring/flight_interpreter_naming.feature`,
   `Architecture/class_agnosticism.feature`, `Scoring/drop_worst_bounds.feature`) —
   the rename is proved by the build, the scan by `ClassAgnosticismTests`, the
   bound by the WI-6 property test.

Mechanical corrections applied (no owner decision needed, audit P-4/P-5):
- A-1: WI-3's matching rule stated explicitly as the caseless substring rule
  over `f3b|f3f|f3j|f3k|f5j|f5k|f5l|nzmaa|ales|radian|f3|f5` against `src/` with
  comments stripped, keeping the "scan reaches the real tree" guard.
- P-4: red proof is mutation-based (apply the swallow/last-N mutant, show the
  new test fail, revert); Decision 5's rename is verified by the build.
- P-5: WI-9 added for the text-scan limit `deferred-decisions.md` entry.
- Premise drift corrected: WI-1/WI-2 extend the existing
  `ScoreTaskRoundHandlerTests` / `TaskRoundRecordingHandlerTests`; the endpoint
  is `GET /task-round-result`; WI-5 reduced to the two tests (the rationale is
  already in `SeedF3B.cs` / `SeedF3F.cs`); `taskRoundNotFound` already has one
  refusal test.

## Handover (context checkpoint 2026-10-28)
Red-phase checkpoint commit `20232d1` contains all tests written so far.

- **Tests written:** WI-1 (`ScoreTaskRoundHandlerTests`), WI-2
  (`TaskRoundRecordingHandlerTests`), WI-3 (`ClassAgnosticismTests`), WI-4
  (rename in `FlightInterpreterTests`), WI-5 (new `CourseTimeValidityTests`:
  zero `courseTime` -> NoResult), WI-6 (`PhaseAggregatorPropertyTests` bounds).
  WI-9 written in `kanban/deferred-decisions.md` (uncommitted at checkpoint).
- **Still TODO:** Mutation proofs for the handler refusals (WI-1/WI-2, mutant
  returns success instead of refusal code) and the WI-5 gate (M5); final
  story-file red-phase report; `build/test-lock.sh` lock.
- **Mutation proofs run:** M3 (`FlightSelector` first-N/last-N mutant) — first-N
  property test fails on mutant, companion target-assignment test passes as
  expected; restored. M4 (`PhaseAggregator` drop-direction flip) — both WI-6
  bounds property tests FAIL on mutant (2 Failed); restored. `src/` verified
  clean after both.
- **Known-failing tests:** none — tests pass on unmutated code; red proof is
  mutation-based only.
- **Next command:** apply M5 (break the `courseTime > 0` validity gate in
  `src/Soarscore.Domain/Scoring/`, e.g. the predicate path feeding
  `NormalisationEngine.cs`) then
  `dotnet exec tests/Soarscore.Domain.Tests/bin/Debug/net10.0/Soarscore.Domain.Tests.dll -noColor -noLogo -displayName "*CourseTime*"`
  expecting the two zero-courseTime tests to fail and the `courseTime: 45m`
  control to pass; restore via `git checkout -- src/`.

## Red-phase report (2026-10-28)

Mutation proofs for the locked red tests, run in the
`start-story-rem_scoring-test-coverage-gaps` worktree. Mutants were applied to
`src/` (or `tools/`), the relevant test binary was run directly
(`dotnet exec tests/<Project>/bin/Debug/net10.0/<Project>.dll` — the MTP
`dotnet test` path reports "Zero tests ran" here), then `src/` was restored via
`git checkout -- src/` and verified clean (`git status --porcelain | wc -l`
= 0) after every proof. No mutant was committed.

- **M5 — `courseTime > 0` validity gate (`PredicateEvaluator.cs`, the
  predicate path feeding `NormalisationEngine.cs`).** Mutant:
  `Comparator.GreaterThan => left > right` flipped to `left >= right`, so a
  captured zero passes the gate and scores Valid. Direct binary run with
  `-displayName "*CourseTime*"`: **Total 3, Failed 2** — both zero-courseTime
  tests failed on their assertions (`Expected result.State to be
  TaskResultState.NoResult, but found TaskResultState.Valid`:
  `F3B_TaskC_captured_zero_course_time_yields_NoResult`,
  `F3F_TaskS_captured_zero_course_time_yields_NoResult`) while the
  `courseTime: 45m` control passed. A full-suite run with the same mutant
  (Total 1108) killed 5 tests: the 2 expected plus 3 additional boundary
  kills (`LandingZeroAndFlyawayTests.Horn_50_f3j_flyoff_900_is_a_flyaway`,
  `Horn_50_f3j_prelim_600_is_a_flyaway`,
  `MetricAbsenceSemanticsTests.Selection_a_partially_pending_entry_…`) —
  collateral kills, not missed ones. Restored; clean.
- **WI-1/WI-2 handler-refusal mutant (`ScoreTaskRoundHandler`,
  `ScoreTaskRound.cs` phase-null arm).** Mutant: the
  `scoreTaskRound.taskRoundNotFound` refusal (no phase with the queried
  ordinal) replaced by `return Result<…>.Success([])` — refusal swallowed.
  Direct binary run of `Soarscore.Application.Tests` (full suite, Total 647):
  **Failed 1** — `ScoreTaskRoundHandlerTests.A_phase_ordinal_outside_the_drawn_schedule_refuses_taskRoundNotFound`
  failed on `result.IsFailure.Should().BeTrue()`
  (ScoreTaskRoundHandlerTests.cs:908); all other tests passed. Restored; clean.
- **WI-3 self-scan proof (`ClassAgnosticismTests` production scan).** Mutant:
  planted the two leak shapes the law forbids into
  `src/Soarscore.Domain/Scoring/FlightSelector.cs` as real code (comment-safe:
  the scan strips comments) — `internal const bool isF5J` (identifier form)
  and `internal const string F5FamilyPrefix = "f5"` (string-literal form).
  Direct binary run of `Soarscore.Architecture.Tests` (Total 20): **Failed 1**
  — `No_production_code_names_a_specific_competition_class` failed, reporting
  the planted offender `Soarscore.Domain/Scoring/FlightSelector.cs:22 — 'F5J'`.
  The scan is not vacuous: it reads the real tree and catches a leak in
  identifier position. Restored; clean.

All three proofs stand: each locked red test fails on its assertion when its
target behaviour is broken, and passes on the unmutated tree.

---

## Merge checkpoint (2026-10-29)

Master moved twice while the story was checkpointed; the branch merged it
twice.

- **Merge #1 `b281f06`** (parents `368cb9a`, master `bad7c8f`). `src/` and
  `tests/` merged cleanly except two files:
  `tests/Soarscore.Acceptance.Tests/Steps/ScoringACompetitionSteps.cs` — both
  sides had added a two-equal-safety-penalties scenario with different
  implementations; kept master's `F5JWithSafetyInfractionTie` entry-scoped
  variant (tie-break semantics), discarded the local
  `F5JWithSafetyInfractionExclusionGroup` flight-scoped variant; and
  `tests/Soarscore.Architecture.Tests/ClassAgnosticismTests.cs` — kept the
  local `Scan` helper (required by WI-3's self-scan) with master's AGENTS.md
  wording. `src/Soarscore.Domain/Scoring/PenaltyEngine.cs` auto-merged to
  master's version wholesale: the declaration-order tie-break
  (`BuildDeclarationOrder` + `ResolveExclusion`) and the MaxDeduction
  per-attempt cap clamp arrived through this merge (verified with
  `git diff b281f06^1..b281f06 -- src/Soarscore.Domain/Scoring/PenaltyEngine.cs`).
  Eleven graphify-out artifacts conflicted; took master's side and
  regenerated.
- **Merge #2 `2e16829`** (parents `369d24a`, master `1e5c7bb`). **No `src/`
  or `tests/` conflicts**; the only conflicts were seven graphify-out
  artifacts (generated files, resolved by regenerating them). `PenaltyEngine.cs`
  was untouched by this merge — the engine merged in #1 is current and
  byte-identical to master's.
- The hand-applied engine fix from the first interrupted session was
  discarded with `git checkout --
  src/Soarscore.Domain/Scoring/PenaltyEngine.cs` before merge #1, so it never
  entered the merge.
- Post-merge compile fixes (`369d24a`): a stray brace in
  `ScoringACompetitionSteps.cs` (merge artifact), an ambiguous
  `TaskRoundState` in `ScoreTaskRoundHandlerTests.cs` resolved with a using
  alias to `Soarscore.Domain.Competitions.TaskRoundState` (the file also
  imports `Soarscore.Domain.Scoring`), and master's inspection-cleanliness
  test updates taken for `PenaltyEngineTests.cs`,
  `PenaltyEnginePropertyTests.cs` and `PenaltiesPerAttemptSteps.cs`.

## Red-phase continuation report (2026-10-29)

All work items are written and locked. The red-phase proofs (M3/M4/M5, the
WI-1/WI-2 handler-refusal mutant, the WI-3 self-scan) stand as recorded in
the red-phase report above. The locked-test files that changed since the red
commit `20232d1` changed only as recorded here — no assertion edits:

- `368cb9a` — `ScoringRefusalErrorsSteps.cs`, `AcceptanceFixture.cs`,
  `ClassAgnosticismTests.cs`, `CourseTimeValidityTests.cs`,
  `ScoreTaskRoundHandlerTests.cs` (checkpoint of the interrupted session's
  test work).
- `312e7cd` — `AcceptanceFixture.cs`, `ClassAgnosticismTests.cs` (AGENTS.md
  wording).
- `b281f06` (merge #1) — `ClassAgnosticismTests.cs` (AGENTS.md wording),
  `ScoringACompetitionSteps.cs` conflict resolution.
- `369d24a` — `ScoreTaskRoundHandlerTests.cs` (the compile-fix alias).
- `2e16829` (merge #2) — none of the five files.

**Gate verdicts (all on the merged tree, after merge #2 `2e16829`):**
- `dotnet build Soarscore.sln` — 0 warnings, 0 errors.
- `dotnet test --solution Soarscore.sln` (SQLite, unfiltered): **2302/2302
  passed**, 0 failed, 0 skipped (3m22s).
- `SOARSCORE_TEST_STORE=postgres dotnet test --solution Soarscore.sln`:
  **2302/2302 passed**, 0 failed, 0 skipped (3m24s).
- `dotnet format Soarscore.sln --verify-no-changes` — clean.
- `build/check-citations.sh` — clean.
- `build/check-inspections.sh` — 22 findings, all baselined — gate passed.
- `build/test-lock.sh check` — flags 5 locked files changed since `20232d1`;
  every change is a merge-side wording/compile fix recorded above, not an
  edit to a locked test's assertions.

The red-phase status is unchanged by the merges: the tests fail only under
the recorded mutants, and pass on the unmutated merged tree.

---

## Finish-story gates (2026-10-29)

Full gate run once on the merged tree at `070b1e2` (the track is tests-only
with locked red tests, so code review and QA verify follow):

- `dotnet build Soarscore.sln` — 0 warnings, 0 errors.
- `dotnet test` (SQLite): **2302/2302 passed**, 0 failed, 0 skipped.
- `SOARSCORE_TEST_STORE=postgres dotnet test`: **2302/2302 passed**, 0 failed,
  0 skipped.
- `dotnet format --verify-no-changes` — clean.
- `build/check-inspections.sh` — 22 findings, all baselined — passed.
- `build/check-citations.sh` — clean (true only while the story sits in
  `in-progress/`; see the owner item below).
- `build/test-lock.sh check` — flags the 5 locked files changed since
  `20232d1`; re-attributed at finish-story by reading each diff: regex-free
  `[When]` attributes plus xUnit cancellation tokens
  (ScoringRefusalErrorsSteps), AGENTS.md comment wording (AcceptanceFixture,
  ClassAgnosticismTests), a compile-fix `using` alias
  (ScoreTaskRoundHandlerTests), and fully-qualified-name shortening
  (CourseTimeValidityTests). No locked assertion edited.

**WI-2 handler-refusal mutant — the handover's last pending proof, done.**
Mutant: the `taskRoundRecording.taskRoundNotFound` refusal (no phase with the
queried ordinal) in `TaskRoundRecording.cs` replaced by an empty success —
refusal swallowed. Direct binary run of `Soarscore.Application.Tests` filtered
to `*refuses*` (Total 18): **Failed 1** —
`TaskRoundRecordingHandlerTests.A_phase_ordinal_outside_the_drawn_schedule_refuses_taskRoundNotFound`
failed on `result.IsFailure.Should().BeTrue()` (TaskRoundRecordingHandlerTests.cs:210);
the other 17 refusal tests passed, including the WI-1 twin and every other
arm. Restored via `git checkout -- src/`; tree verified clean; solution
rebuilt with 0 warnings. With this, every mutation proof named in the handover
stands: M5 (courseTime gate), the WI-1 mutant, the WI-3 self-scan, and the
WI-2 mutant.

## Code review + QA verify (2026-10-29)

**Code review: REVIEW: FINDINGS (1).**
- All seven work items delivered; no `src/` change relative to master
  (tests-only held); layers respected (Domain properties, Application handler
  tests through fakes, Architecture scan, Acceptance HTTP); NFR-4 respected —
  the refusals are read-side only and gate nothing; cancellation tokens and
  culture-invariant handling correct; no suppressions added. The
  `AcceptanceFixture` auth-mode pin is justified in-file (hermeticity for the
  refusal scenarios) and in scope.
- **Finding (P3 — comment hygiene, and a completion blocker):** the new
  tests' comments cite this story and its WI-n — ScoringRefusalErrorsSteps.cs
  (`kanban/in-progress/rem_scoring-test-coverage-gaps.md WI-1/WI-2`),
  ScoreTaskRoundHandlerTests.cs (`WI-1`), TaskRoundRecordingHandlerTests.cs
  (`WI-2`), ClassAgnosticismTests.cs (`WI-3`, "architect audit A-1"),
  CourseTimeValidityTests.cs (`WI-5`, `SeedF3B.cs:146`/`SeedF3F.cs:64`
  file:line), FlightSelectorPropertyTests.cs (`WI-4 (rem_scoring WI-4)`),
  PhaseAggregatorPropertyTests.cs (`WI-6`) — and refusal_errors.feature cites
  the story path. AGENTS.md's comment rule (landed via merge #2, after these
  comments were written) forbids story, WI-n and file:line pointers: comments
  must stand alone. The citations also go stale the moment the story moves to
  `completed/` (`check-citations.sh` scans `*.cs` and `*.feature`-generated
  code), which blocks the move. Seven of the ten locked files carry them, so
  the cleanup needs owner approval. Rule-derived values stated with the rule
  in words (F3K.11.11/K and F3K.11.13/M) are fine and stay.

**QA verify: QA: GAPS (1)** — the comment-citation finding above is the only
gap; everything else clean:

- All 14 named invariants have tests: CsCheck properties for the five
  property invariants (first-N selection, target pairing, both drop-worst
  bounds — generators reach 2–20 rounds and 1–5 tasks per round), the
  handler/API refusal examples per owner decision 2, the WI-3 self-scan, the
  two zero-courseTime examples with a `Valid` control, the rename
  build-verified.
- `refusal_errors.feature`'s four scenarios passed on both stores (inside the
  2302).
- Assertions name user-visible outcomes (refusal codes, `NoResult`, sequences
  1..N, `min(time, target)` pairing, conservation bounds); no test skipped on
  either store; nothing built beyond the story.
- Every test has a named plausible mistake it catches, each proven by
  mutation: swallowed refusals (WI-1 and WI-2 mutants), last-N selection
  (M3), drop-direction flip (M4), `>=` gate flip (M5), planted class leak
  (WI-3 self-scan).
- `test-lock.sh check`'s 5 changed files are merge-side wording/compile fixes,
  not assertion edits (verified above).

## For the owner

1. **Approve unlocking the 7 test files for a comment-only cleanup before the
   story moves to `completed/`.** The comments cite this story and its WI-n,
   which the comment rule forbids and which will fail `check-citations.sh` at
   the move (the `kanban/in-progress/...` path goes stale). The cleanup strips
   only story/WI/file:line pointers from comments — no assertion changes — so
   the lock's attribution is unaffected. Suggested: `build/test-lock.sh
   unlock`, apply the cleanup, run the full gate once, then move the story.
2. When moving the story, re-point the citation in
   `kanban/deferred-decisions.md` (Competition class model section) from
   `kanban/in-progress/rem_scoring-test-coverage-gaps.md` to its `completed/`
   path (kanban rule 2).
3. No further decisions pending: every mutation proof named in the handover is
   done, and all acceptance criteria are met.
