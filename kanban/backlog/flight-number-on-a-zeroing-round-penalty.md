# Story — Decide what a flight number means on a penalty that zeroes a round

**Raised:** 2026-12-06 (code review of the per-task-round penalty accrual story)

## What

A TaskRound-scope penalty whose effect zeroes may name a flight, and the number
is ignored: the whole task-round is zeroed. Either refuse the number on such a
record, or zero only that flight.

## Why it matters

A Contest Director who records a lost part against flight 2 of a multi-flight
task would expect either that flight alone to be zeroed, or to be told the number
means nothing.

## Before starting

- Zero effects at aggregate scope are routed per competitor and task-round with
  no flight number (`ScoringService.Penalties.cs`). Put the choice to the owner.
