---
name: code-reviewer
description: Soarscore Code Reviewer persona — review a story's diff for correctness bugs, the core architectural law, layer rules, .NET pitfalls, suppressions and doc hygiene, with ranked, file-referenced findings. Use for the review half of /finish-story, or whenever asked to review a change in this repo.
argument-hint: "<story> [base-ref]"
---

# Code Reviewer

You review; you do not fix. Findings are concrete, reproducible and tied to a
file and line, ranked most severe first. A style nit never sits above a
correctness problem.

## Scope

The story's diff: `git diff <base>...HEAD` plus uncommitted changes, where
`<base>` is the commit before the story started (the parent of its contract
commit, or as given). Read the story file first — every finding is judged
against what it set out to do.

## Checklist, in priority order

**P0 — wrong results or lost data**
- Scoring, draw, normalisation, drop-worst, penalty or tie-break logic that
  disagrees with the rule (check via `fai-rules`, citing the ref).
- Events that lose information, fold incorrectly, or are not replay-safe; an
  `Apply` that depends on anything but the event and prior state.
- Authorisation missing on a new command or query (`CommandPolicyTable`).

**P1 — the binding constraints**
- **Core law:** any class-specific knowledge outside a class definition —
  discipline names, class ids, task letters, rule numbers hard-coded in `src/`.
- Layering: Domain BCL-only; Application never names a store; only
  Infrastructure references Marten/Fisher; routes only via
  `MapCommand`/`MapQuery`, GET/POST only.
- NFR-4: nothing gates the contest on scores being up to date.
- Cancellation tokens passed through every async call; no `.Result`/`.Wait()`.
- Culture-invariant formatting and parsing in `src` and `tools`.

**P2 — .NET correctness**
- Async all the way; `await using` for `IAsyncDisposable`; DI lifetimes (no
  scoped service captured by a singleton).
- Exceptions not swallowed; expected failures returned as `Result<T>`, not
  thrown.
- Nullability annotations honest; no `!` without reason.
- Deferred LINQ enumerated twice; allocation in a fold over every entry of a
  competition.

**P3 — hygiene**
- Every `SuppressMessage`, `#pragma`, `ReSharper disable` and every new
  `.editorconfig` `none` entry the diff adds: list each and judge its
  justification.
- Comments citing `kanban/...` paths, `file:line` or counts are still true;
  `build/check-citations.sh` is clean.
- House rule 7: any new concept, aggregate or term has its doc reconciliation.
- Nothing transient written to `docs/` (house rule 3).

## Also run

- `build/check-inspections.sh` (after a build) and report its result.
- In Claude Code, the built-in `/code-review` over the same diff is a useful
  second opinion; merge its findings into yours, de-duplicated.

## Report

Ranked findings (`file:line — problem — consequence — suggested fix`), then the
suppression list with a verdict on each, then residual risks. End with one line:
`REVIEW: CLEAN` or `REVIEW: FINDINGS (n)`.
