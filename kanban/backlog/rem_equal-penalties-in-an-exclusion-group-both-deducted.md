# Story — Deduct only one penalty when equal penalties share an exclusion group

**Raised:** 2026-10-27 (retrospective QA verify of
`kanban/completed/scoring-service-plan.md` at 3f85b182; reproduced by probe on
master c6d5c55)

## What

A bug. `PenaltyEngine` suppresses a penalty in an exclusion group only when its
deduction is *strictly less* than the group's maximum
(`src/Soarscore.Domain/Scoring/PenaltyEngine.cs:283`,
`info.TotalDeduction < max`). When two or more penalties in one group tie at
the maximum, none is suppressed and all are deducted.

F3K puts four safety infractions in one exclusion group
(`tools/Soarscore.SeedData/SeedF3K.cs:293-296`): object contact in the safety
area (100), person contact in it (300), person contact outside it (100),
landed in it (100). A competitor who incurs two of the 100-point infractions
in the same attempt loses 200; the probe on master deducted 200.

`docs/rules/f3k.md` (`F3K.4.3`): only one penalty per flight attempt — where
several safety infractions occur in the same attempt, only the highest
applies. The correct deduction is 100.

Fix: when contributions tie at the group maximum, exactly one survives. The
engine is class-generic (core law), so the fix is in the exclusion-group
semantics, not in F3K.

## Why it matters

The Scorer and Contest Director (`docs/users.md`) publish F3K results that
must match the rules. Today a pilot with two equal safety infractions in one
attempt is penalised twice, which changes totals and can change places.

## Before starting

- Re-verify the premise on the tree (kanban rule 8): line numbers are from
  2026-10-27.
- Confirm the rule with `fai-rules` (`F3K.4.3`) and check every other seed class
  (FAI and NZ) that declares an exclusion group for the same tie.
- Ask the owner which tied penalty survives. The deduction is the same either
  way, but the per-term score breakdown and the event log name the surviving
  penalty, so the choice must be deterministic (e.g. first in declaration
  order) and recorded.
- Test plan seed: an example test with two equal F3K safety penalties in one
  attempt deducting 100 (cite `F3K.4.3`), a three-way tie, and a property that
  an exclusion group never deducts more than its maximum single contribution.
  The test must fail on master before the fix.
