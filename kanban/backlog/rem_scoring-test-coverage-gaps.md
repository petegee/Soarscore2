# Story — Close the scoring engine and steel-thread test coverage gaps

**Raised:** 2026-10-27 (retrospective QA verify of
`kanban/completed/scoring-service-plan.md` at 3f85b182 and
`kanban/completed/scoring-steel-thread-plan.md` at 96608da5, judged by the
post-b81e6d0 QA standard; mutants run for real against master c6d5c55)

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
  `kanban/in-progress/rem_equal-penalties-in-an-exclusion-group-both-deducted.md`.
