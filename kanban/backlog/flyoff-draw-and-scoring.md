# Story — Draw and score a fly-off

**Raised:** 2026-12-05 (owner, from the plan audit of the NZ Class Q seed story)

## What

A Contest Director draws a fly-off from the preliminary ladder, the finalists fly
it, and the final places follow the class's final-ranking rule: for NZ Class Q
(NZ.7.8(ff)) and FAI F5K, earlier points do not count.

## Why it matters

A class can declare a fly-off phase, but a Contest Director cannot run one. A
second draw is refused as already drawn, scoring adds the phases' totals
together instead of applying the final-ranking rule, and nothing reads the
fly-off's penalty carry-over.

## Before starting

- `kanban/deferred-decisions.md` §Draw, "Flyoff-phase draws", defers this: the
  fly-off field is a different selection algorithm.
- Re-verify the three gaps above in `Competition.Draw`, `ScoringService.Walk` and
  `PromotionRule.CarryPenalties`.
