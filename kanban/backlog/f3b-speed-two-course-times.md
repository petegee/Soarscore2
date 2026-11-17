# Story — Capture two course times for F3B Speed and score their average

**Raised:** 2026-11-17 (feasibility question from the owner; not started)

## What

F3B Speed takes two course times — a second, optional timekeeper's — and the task's
official result is their average. With only one time recorded, that single time is
the result. Today `20-f3b.json` (`tools/Soarscore.SeedData/SeedF3B.cs`, Task C) has one
`courseTime` metric and scores it directly, so the average cannot be expressed.

The class model has two gaps, both to be closed generically (NFR-1, NFR-2 — no
class-specific code in the core):

1. **No term combines metrics.** Score terms (`Rate`, `Lookup`, `Piecewise`,
   `Constant`, `Conditional`) each read one metric. Needs a generic term that takes
   the mean of the named metrics that are recorded.
2. **No optional metric.** A metric with no `whenNotRecorded` makes the flight
   `Pending` when absent (`FlightMetricResolution`), and an assumed value would
   corrupt a mean. Needs a way to declare a metric optional: absent is neither
   assumed nor pending.

Then F3B Speed declares `courseTime` (required) and `courseTime2` (optional), scores
the mean of the recorded ones, and extends `ValidWhen` so a recorded second time must
also be positive. Normalisation (`LowerIsBetter`, winner 1000) already reads the task
result, so it is unchanged.

Touch points: the vocabulary in `ScoringVocabulary.cs`, the term evaluator, the
referenced-metrics walk, adoption checks, the JSON shape, the recording read model
(a scorer enters one or two times), the F3B seed and regenerated JSON.

## Why it matters

Scorers at an F3B contest have two timekeepers' times for Speed. Without this they
average by hand and enter one number, so the audit trail (the event log) loses the
original times and a mis-average cannot be seen or corrected.

## Before starting

- **Parallel-run fixture.** `kanban/in-progress/f3b-nz-parallel-run-fixtures.md` (comp 3,
  `f3b-international`) captures GliderScore's stored Speed raw as a single
  `courseTime`, per Decision 1 of `kanban/completed/gliderscore-multi-task-replay.md`,
  so the raw matches by construction. That decision exists only because the model
  has one time; this story would supersede it.
  - Of comp 3's 123 two-timer Speed rows, GliderScore's stored raw is the unrounded
    mean in 98, the mean rounded to 2 places in 22, and no mean of the two timers
    in 3 (round 4 pilot 56: 24.20 and 24.24, stored 24.0). Replaying the real two
    times would make those 3 rows real parallel-run differences for triage, and
    would put the 98/22 rounding split on the engine's rounding rule.
  - Decide whether to land this before, after or instead of that fixture's Speed
    capture. If after, the fixture's capture map changes from stored raw to the two
    timers, and its ledger is re-triaged.
- **Rounding.** The mean of two times at 0.01 s can fall between grid points; the
  seed's `courseTime` truncates to 0.01 s. Owner to say whether the mean is
  truncated, rounded or left exact (the corpus shows both rounded and unrounded).
- **Rule.** Check the F3B clause on two timekeepers and averaging with the
  `fai-rules` skill before refining; not yet verified. Nothing may contravene it.
- **New concept.** A "mean of recorded metrics" term and an optional metric are
  additions to the class vocabulary: per AGENTS.md they go to the owner first, and
  the glossary, `aggregate-roots.md` and class diagram are reconciled in the same
  story.
- **Track:** expected full (domain behaviour, test-first); the product owner sets it.
- **Other classes.** Check whether any other seed class (F3J, F5J, F3K, NZ) records
  two observations that this term and flag should also serve, so the vocabulary is
  designed once.
