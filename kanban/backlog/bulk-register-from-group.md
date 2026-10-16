# Story — Bulk register from a pilot group

**Status:** Backlog · **Raised:** 2026-10-17 (WI-9 of
`kanban/completed/pilot-groups.md`)

## What

A single command that registers every member of a pilot group into a
competition's field at once, instead of the picker client fanning out over
the existing `RegisterCompetitor` — one person, one command.

## Why it matters

Only if organisers feel the pain: at club scale (≤ 20 pilots) the fan-out is
a handful of round trips on a local network. Do not build this on
speculation.

## Before starting

- Read the deferred-decisions.md §Pilot groups entry refusing this *for
  now*: a bulk command duplicates the RegisterCompetitor enforcement surface
  (person-existence + duplicate checks) for one fewer round trip. Reopen
  deliberately, carrying that reasoning across — the bulk decide must refuse
  unknown persons and already-registered persons with the same codes, never
  partially apply.
- Partial application is the design question: all-or-nothing vs per-person
  results. The event-sourced answer is one event per competitor (the field is
  person-by-person in the log either way); the command is a fan-in, not a new
  field shape.
- House rule 2 cross-check: `docs/users.md` (organiser's setup need),
  NFR-4 (no new gate on capture from a setup convenience).
