# Story — Show the task-round in the penalty list

**Raised:** 2026-12-06 (refining the per-task-round penalty accrual story)

## What

The competition penalty list shows which task-round each penalty was recorded
against.

## Why it matters

A Contest Director cannot check why a Pilot was charged twice.

## Before starting

- `CompetitionPenaltyView` (`GetCompetitionPenalties.cs`) carries no task-round.
