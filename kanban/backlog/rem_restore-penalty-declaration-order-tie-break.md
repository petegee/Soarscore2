# Story — Restore the penalty declaration-order tie-break dropped by the per-attempt exclusion rewrite

**Raised:** 2026-10-28 (found while running the gate on
`rem_protect-scoring-team-test-coverage-gaps`, in flight in its story worktree)

## What

Master's `rem_penalty-exclusion-is-per-entry-not-per-attempt` rewrite
(`4c1eb60`) accidentally dropped the declaration-order tie-break for equal
contributions in an exclusion group — the behaviour established by
`rem_equal-penalties-in-an-exclusion-group-both-deducted` (master `baa3bfb`).
On master's tip, two equal 100-point safety penalties recorded in one flight
attempt deduct **200 points instead of 100**: with the tie-break lost, the
group's suppression logic treats the second equal penalty as a distinct
contribution.

The regression is caught by a committed BDD scenario,
`ScoringACompetition.feature:82` ("Two equal safety penalties in one attempt
deduct only once"), and the 58-line restoration in
`src/Soarscore.Domain/Scoring/PenaltyEngine.cs` is proven load-bearing:
reverting it fails the scenario.

This story formally owns that restoration so it has its own audit trail
(owner decision 2026-10-28, Option A). The fix itself already exists in the
`rem_protect-scoring-team-test-coverage-gaps` green commit (`839d5bc`) and
must not be reverted.

## Why it matters

On a contest day, a pilot committing two equal safety penalties in one attempt
would be over-deducted — a real, user-visible scoring regression against the
rule `F3K.4.3` "each flight attempt may only incur a single penalty" and the
equal-penalties decision already accepted by the owner.

## Before starting

- [ ] Confirm the restoration is present on master once the
      protect-scoring-team branch lands (if it lands before this story starts,
      this story reduces to documenting the ownership + verifying the
      scenario stays green on master).
- [ ] Re-verify the scenario citation (`ScoringACompetition.feature:82`) —
      line numbers drift.
