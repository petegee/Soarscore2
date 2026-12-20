# Story — Test how team and protection-group ids parse

**Raised:** 2026-12-15 (found by the mutation gate in `kanban/completed/mutation-testing-with-stryker.md`)

**Track:** tests-only — adds tests for existing behaviour; no `src/` change.

## What
`ScoringTeamId` and `ProtectionGroupId` (`src/Soarscore.Domain/Competitions/Teams.cs`)
bind from query-string values through `TryParse`. No test feeds `TryParse` a bad
value or checks the id it returns. Six mutants survive there: negating the
`Guid.TryParse` test, and flipping the `true`/`false` it returns, in each of the
two ids. Add tests: a valid Guid string parses to that id and returns true; a
malformed string, an empty string and null return false with the default id.

## Why it matters
The Organiser and Contest Director pass these ids in requests. A parser that
accepted garbage, or refused a good id, would send a team's protection to the
wrong group in a draw, and no test would notice.

## Before starting
Re-verify the survivors with `build/check-mutation.sh --files
src/Soarscore.Domain/Competitions/Teams.cs`. A seventh survivor flips
`first.Value.CompareTo(second.Value) <= 0` to `> 0` in `ProtectedPair`: no test
checks that `A` is the pair's smaller Guid, as its summary says. Add that
assertion to this story. The `<= 0` to `< 0` mutant beside it is equivalent (two
equal ids give the same pair either way) and is already listed with its reason in
`build/mutation-accepted.json`.
