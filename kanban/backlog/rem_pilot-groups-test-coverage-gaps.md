# Story — Close the pilot-groups test coverage gaps

**Raised:** 2026-10-27 (retrospective QA verify of
`kanban/completed/pilot-groups.md` at 9162c5a0, judged by the post-b81e6d0
QA standard)

## What

Tests only — no `src/` change unless a new test exposes a real defect. The
retrospective gate found behaviour the Pilot Groups story promised but no test
pins (verified still true on master 1d90739):

1. **Invariant 1 (owner-scoped name uniqueness) has no property test.** Renaming
   a group onto a name the owner already uses is untested at every layer
   (`RenamePilotGroup` has no pre-read; no store test proves the unique index
   rejects an *update* on both backends). Handler-level case-sensitivity
   (`CreatePilotGroup.cs:72`, `g.Name == command.Name`) is pinned only at the
   store, which bypasses the handler.
2. **Policy rows for the seven pilot-group messages are unpinned**
   (`CommandPolicyTable.cs`). Totality tests only check a row exists; mapping
   them to `AuthenticatedPolicy` would let a competitor create or mutate groups
   with no test failing.
3. **`Stale_version_surfaces_concurrencyConflict` is trivially true.**
   `RecordingEventStore.CorruptNextAppendVersion`
   (`PilotGroupCommandHandlerTests.cs:40-49`) overwrites the handler's expected
   version, so a handler sending `ExpectedVersion.Any` survives.
4. **Property generators fall short of the hard cases:** member pool
   `Gen.Int[1, 8]` (scale ceiling is ~65), creates always start with `[]`
   members (so `members.duplicate` and initial ordering are never generated), no
   `Classify`; the owner-isolation listing check runs against a
   `FakePeopleQuery` rebuilt from folds rather than the real projection.
5. **Replay and BDD holes:** the drop-and-replay read-model test has no deleted,
   renamed or edited group in its history; no scenario shows a second
   *organiser* refused over HTTP; add/remove member never succeed over HTTP (only
   their refusals run); "builds a field from the group" reads the local pilot
   list, not the group's members from the API.

## Why it matters

The Organiser (`docs/users.md`) relies on pilot groups being private to them
and on names staying unique per owner. Today a regression in rename collision,
the access policy, optimistic concurrency or replay of deleted groups would ship
green.

## Before starting

- Re-verify each premise above against the tree (kanban rule 8); file:line
  citations are from 2026-10-27.
- Ask the owner whether name uniqueness is meant to be case-sensitive at the
  handler (the store already pins case-sensitive coexistence).
- A test that exposes a real defect (e.g. rename collision not refused) turns
  that item into a fix — raise it with the owner rather than widening scope
  silently.
