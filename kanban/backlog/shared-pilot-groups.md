# Story — Shared / club-visible pilot groups

**Status:** Backlog · **Raised:** 2026-10-17 (WI-9 of
`kanban/completed/pilot-groups.md`)

## What

Let a pilot group be visible (and usable) beyond its owning organiser:
club-wide groups, delegation, or shared curation.

## Why it matters

Private-to-the-owner is the v1 ownership model, full stop. Sharing is the
obvious next request and stays a stub until asked for.

## Before starting

- This is an ownership-model change, not a flag: the `auth.forbidden`
  handler-resolved fact, the `FindPilotGroupsByOwnerAsync` port shape, the
  `(OwnerId, Name)` unique arbiter, and the `AuthenticatedPolicy` pipeline
  rows all assume one owner. A trust-model check comes first — who may see
  whose working sets, and whether sharing is read, use, or co-edit.
- Name uniqueness is currently owner-scoped; shared visibility needs the
  collision rule restated (club-scoped names? owner-qualified display?).
- House rule 2 cross-check: the trust model in CLAUDE.md and
  `kanban/completed/authentication-and-authorisation.md` (per-command policy
  table, D2 identity from the token) — sharing must not reintroduce a
  caller-named owner.
