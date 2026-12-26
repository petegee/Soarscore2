# Story — Remove the unused team-id parsers and pin the protected-pair order

**Raised:** 2026-12-15 (found by the mutation gate in `kanban/completed/mutation-testing-with-stryker.md`)
**Started:** 2026-12-27

## What
`ScoringTeamId` and `ProtectionGroupId` (`src/Soarscore.Domain/Competitions/Teams.cs`)
each declare `IParsable`, `Parse` and `TryParse`, and nothing calls them. Remove
all three from both ids. Also add the missing test that `ProtectedPair.A` is the
pair's smaller Guid, as its summary says.

## Why it matters
Nobody at a contest sees a change. The Organiser and Contest Director rely on
the mutation gate to show a real gap in the draw's protection rules, and unused
code with no test is noise it has to carry. `Teams.cs` is the only file left in
`build/mutation-baseline.json` with unkilled mutants.

## Premise correction (2026-12-27)
The stub said these ids arrive in requests and a bad parser could protect the
wrong team in a draw. They do not: commands carry them in the request body, and
no query takes either id, so the query-string parsing is never reached.

## Before starting
Re-verify (kanban rule 8):
- No query record has a `ScoringTeamId` or `ProtectionGroupId` property. The
  ones in `GetTeamRosters.cs` are results, not requests.
- Nothing calls `Parse` or `TryParse` on either id, in `src/`, `tests/` or `tools/`.
- `Teams.cs` has 7 unkilled mutants: six in the two `TryParse` methods, one in
  `ProtectedPair` (`<= 0` flipped to `> 0`). The `< 0` flip beside it is
  equivalent and already listed in `build/mutation-accepted.json`.

## Decisions (owner, 2026-12-27)
- Delete the parsers rather than test code nothing calls. A future query that
  takes one of these ids adds `IParsable` back, with its tests.
- The other ids keep their parsers and are out of scope.

**Track:** standard — a behaviour-preserving removal in `src/`, plus one test.

## Test plan
Not corpus-affecting: pairing, the draw and scoring are unchanged.

- **Invariants:**
  - For any two competitor ids, `A` and `B` of their `ProtectedPair` are those
    two ids, and `A` compares less than or equal to `B`.
  - `ProtectedPair(x, y)` equals `ProtectedPair(y, x)`.
- **Scenarios:** none new. `ScoringTeams.feature` passes unchanged.

## Work items
- **WI-1** Remove `IParsable`, `Parse` and `TryParse` from `ScoringTeamId` and
  `ProtectionGroupId`, and the query-string sentence from their summaries. Keep
  `New` and `ToString`.
- **WI-2** A property test in `tests/Soarscore.Domain.Tests` for both
  `ProtectedPair` invariants.
- **WI-3** Lower the mutation baseline: run `build/check-mutation.sh --files
  src/Soarscore.Domain/Competitions/Teams.cs`, then `--update-baseline`, and
  commit `build/mutation-baseline.json`.

## Acceptance criteria
- Neither id declares `IParsable`, `Parse` or `TryParse`, and the solution builds.
- The team and protection-group scenarios pass on both stores with no edit.
- The new property test fails if `ProtectedPair` puts the larger id in `A`.
- The mutation gate reports no unkilled mutant in `Teams.cs`, and
  `build/mutation-baseline.json` records 0 for it.

## Outcome (2026-12-27)
- WI-1, WI-2 and WI-3 are done as planned; `Teams.cs` went from 7 unkilled mutants to 0.
- Added beyond the plan: `tests/Soarscore.Domain.Tests/TeamIdTextTests.cs`. With
  the parsers gone, the mutation gate reported two unkilled `ToString` mutants, one
  per id. WI-1 keeps `ToString` and the last criterion needs 0, so each id now has a
  test that it prints as its bare Guid. Why the earlier recorded runs did not list
  these two is not known.
