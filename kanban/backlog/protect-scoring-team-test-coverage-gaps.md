# Story — Close the protect-scoring-team test coverage gaps

**Raised:** 2026-10-27 (retrospective QA verify of
`kanban/completed/ui_protect-scoring-team.md` at 735ad933, judged by the
post-b81e6d0 QA standard; mutants run for real in a throwaway clone)

## What

Tests only — no `src/` change unless a new test exposes a real defect.
Verified still true on master 9a50f0c:

1. **Cross-team isolation is untested.** The PT-1…PT-7 generator
   (`ProtectScoringTeamPropertyTests.cs`) and every example, handler, roster
   and BDD test use a single scoring team. Two mutants survive the full Domain
   and Application suites: gathering members of *every* team (team filter
   removed), and adopting *any* linked group (`ScoringTeamRef != null`). The
   second is user-visible: protecting team B tops up team A's group and B never
   gets its own. → a multi-team generator that presses a non-first team, plus
   an example test.
2. **The properties pass vacuously under refusal.** Every PT property returns
   early on `IsFailure` (master `:166, 194, 214, 239, 282, 305, 356, 391`) and
   never asserts when the press must succeed; the header's "a refused scenario
   asserts no events" is not in the code. Mutants "always refuse" and "refuse
   whenever any member is withdrawn" pass all seven. → assert
   `IsSuccess == (live team members > 0)` and `Classify` refused vs succeeded.
3. **A trivially-true BDD assertion.** In "the protection is refused because
   the draw exists" (`ProtectScoringTeamSteps.cs:238-249`) the event count
   `before` is read *after* the refused press, so the "changes nothing" check
   compares the count with itself. → capture the count in the When step.
4. **Ordering by competitor number is unpinned.** Competitor ids are minted in
   registration order, so id order equals number order in every fixture;
   ordering adds and advisories by `CompetitorId` survives. → a fixture whose
   number order differs from its id order.
5. **Generator reach:** 2–6 competitors (`Gen.Int[2, 6]`, ceiling ~65), never a
   withdrawn member already in the group, never a team member who sits in
   another protection group (both of those mutants survive the properties,
   caught only by one example each), no `Classify`.

## Why it matters

The Contest Director (`docs/users.md`) protects a scoring team so its members
are never drawn into the same group and can score each other. With more than
one team in a contest — the normal case — a regression in which team or group
the command acts on would ship green.

## Before starting

- Re-verify each premise against the tree (kanban rule 8); citations are from
  2026-10-27.
- Out of scope (belongs to `kanban/completed/teams-mvp.md` /
  `DrawProtectionPropertyTests`): the draw-engine separation and least-bad
  properties, whose generators also stop short of the scale ceiling (field
  ≤16, rounds ≤5). Raise separately if wanted.
- A test that exposes a real defect becomes a fix — raise it with the owner.
