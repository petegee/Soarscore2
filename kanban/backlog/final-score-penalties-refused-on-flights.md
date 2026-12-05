# Story — Refuse flight and entry records for penalties taken from the final score

**Raised:** 2026-12-06 (refining the per-task-round penalty accrual story)

## What

Seeds whose rules deduct a penalty from the final score allow it to be recorded
only against a task-round or the competition.

## Why it matters

A Flight or Entry record acts before normalisation. A Pilot's F3K ground contact
recorded on a flight comes off their raw seconds, and the same contact also
recorded on the round is charged twice.

## Before starting

- F3K.4.3, F3J.2.4 and F3F.1.10 among others deduct from the final score; today
  only the F3B seed restricts the permitted scopes. Check each seed against its
  rules with `fai-rules`.
