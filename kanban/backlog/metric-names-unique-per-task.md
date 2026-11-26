# Story — Refuse two metrics with the same name in one task

**Raised:** 2026-11-27 (code review of `kanban/completed/metric-role-in-class-model.md`)

## What

Class adoption does not check that a task's metric names are unique. The engine
finds a term's metric by name within the task, so a duplicate name makes the
lookup ambiguous (for example one `flightTime` flagged `duration` and one not).

## Why it matters

The Organiser (`docs/users.md` §1) authoring a class gets no warning and a
window check that depends on which duplicate is found first.

## Before starting

Re-verify with a failing definition against `ClassDefinitionValidation` checks
1–30 that no existing check already covers it.
