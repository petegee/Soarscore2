# Story — Show the other time metrics and time parameters as minutes and seconds

**Raised:** 2026-11-26 (left over when `metric-duration-hint` merged into `kanban/in-progress/metric-role-in-class-model.md`)

## What

The merged `duration` flag marks one metric per task, the flown time. Other
time values still read as plain seconds: Poker `targetTime` (shares a task with
`flightTime`), X5j `motorRestartRunTime` (shares a task with `glideTime`), `overflySeconds` (F5J, F3J, F5L), and
time parameters such as `contestTime`. Give the class a way to say these display
as minutes and seconds too.

## Why it matters

The Scorer (`docs/users.md` §3) enters Sam's Poker target of 7:00 as 420 while
the flight beside it takes 7:05.

## Before starting

Needs an owner decision on a new concept: a display-only hint distinct from
`duration`, since the one-per-task flag cannot serve. Re-verify the metric names
and tasks above against the seeds first.
