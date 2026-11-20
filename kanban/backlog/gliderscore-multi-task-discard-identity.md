# Story — Let the GliderScore result oracle name which task a dropped score belongs to

**Raised:** 2026-11-16 (found while refining
`kanban/completed/gliderscore-multi-task-replay.md`; not fixed there, per house rule 6)

## What

The result oracle's discards (`ExpectedPilotDiscards`, `FixtureModels.cs`) list the
dropped round numbers and values only, and the comparator's dropped-cell record is
keyed by round. In a multi-task class that drops the lowest partial of each task
(F3B.2.8), one pilot can have up to three dropped cells, one per task, and round
numbers alone cannot say which is which. Give the oracle and the comparator a task
identity for each dropped cell, so a multi-task fixture can pin and compare its drops.

## Why it matters

The **Organiser** and **Pilot** (`docs/users.md`) need to see which F3B scores a
pilot's total dropped. GliderScore drops the lowest partial of each task once six rounds
are flown (the F3B International's `Drop1AtRound` is 6; in that comp the cells it drops
are zeros, so its totals are unchanged), and the seed does the same, so a parallel run of
that comp will want to say which scores moved. Until then the replay harness refuses a
multi-task fixture whose oracle declares a non-empty discard set.

Worked example: pilot 12 drops round 3's Duration, round 5's Distance and round 2's
Speed. Today the oracle can say "rounds 2, 3, 5" and nothing about which task each
belongs to.

## Before starting

- Depends on `kanban/completed/gliderscore-multi-task-replay.md` (which adds the
  guard this story removes).
- Needs the owner to confirm the oracle file shape change (an optional task code per
  dropped cell) before any fixture file changes.
