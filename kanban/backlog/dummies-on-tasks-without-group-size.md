# Story stub - Dummies on tasks that have no group size

**Raised:** 2026-11-26 (code review of `kanban/completed/filler-completes-a-regular-group.md`)

## What

When a draw is given one group size for the whole phase and a task has no group constraint
(the NZ operational-group classes), the draw still adds dummy slots to that task's short
group, and the group shows "awaiting dummy" until someone flies a dummy that affects no
score. Decide whether such tasks should get dummies at all.

## Why it matters

The Contest Director would be asked to fly, and record, a dummy that changes nobody's
score. Worked example: NZ Class N, ten pilots, group size 3; the odd pilot's group gets two
dummies and stays flagged until both are entered.

## Before starting

Re-verify against `Competition.Draw.cs` (per-task group sizing) and `PhaseDraw.cs`. Owner to
decide: no dummies where scores do not normalise within a group, or dummies as drawn.
Track probably **full**.
