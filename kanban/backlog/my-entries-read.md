# Story — One read for my entries across competitions

**Raised:** 2026-12-27 (optional part of the SoarscoreUI hand-over `ss_my-competitions-read`)

## What

A read that returns the signed-in person's entries across competitions, with
competition, phase, round and task-round, for a "catch up" list.

## Why it matters

A Pilot or their Scorer (`docs/users.md`) may write scores down and enter them
later. `GET /entries` needs a competition, so a list across competitions takes
one read per competition. No screen asks for this yet.

## Before starting

- Confirm with the owner that the UI still wants a cross-competition catch-up
  list.
- Do `kanban/in-progress/my-competitions-read.md` first: it may be enough.
