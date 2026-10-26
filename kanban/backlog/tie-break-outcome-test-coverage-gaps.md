# Story — Close the tie-break outcome test coverage gaps

**Raised:** 2026-10-27 (retrospective QA verify of
`kanban/completed/operational-tie-break-resolution.md` at 349fa65c, judged by
the post-b81e6d0 QA standard)

## What

Tests only — no `src/` change unless a new test exposes a real defect. The
retrospective gate ran mutants in a throwaway clone and found behaviour the
story promised but no test pins (verified still true on master 1d90739):

1. **Surviving mutants — need example tests:**
   - an outcome whose set is a *superset* of the tie group still applies
     (`RankingEngine.cs:335`, `!=` → `<` survives; `Set_mismatch_is_inert`
     uses a non-superset pair) — the story's traps 3 (union) and 4 (DQ'd member);
   - resolving one tie group clears *other* groups' pending entries (every
     property case resolves all groups at once; BDD has one tie);
   - `RecordTieBreakOutcome` accepts dense numbering `[1,1,2]` without the
     skip-ahead (decide tests register only two competitors).
2. **Invariant O's generator rarely reaches the hard cases**
   (`RankingEngineOutcomePropertyTests.cs`): ~80% of samples contain no pending
   tie and return early; field size `RawEntry.Array[2, 8]` (ceiling is ~65);
   50% disqualification leaves a quarter of samples with ≤1 active pilot; no
   `Classify`; no `EqualPlaces` / NZ-shaped ladder.
3. **Property clauses weaker than stated, unrecorded:** clause 3 quantifies only
   over competitors in no pending group; clause 6 only tests an outcome wrong on
   both directive *and* set, so neither criterion is isolated.
4. **Story behaviours with no test:** finalising after a recorded outcome
   declares the resolved places (D5); recording before the tie exists and after
   finalisation (D5/D6); a score amendment or DQ re-surfacing the tie as pending,
   end to end (D4, traps 3–4); `GetPendingTieBreaks.SharedPlace` ≠ 1 (every BDD
   tie is at place 1, and the query has no Application test).
5. **Latent:** the dormant `QualifyingPosition` comparator direction is
   unpinned (production passes empty positions today) — test or record.

## Why it matters

The Contest Director (`docs/users.md`) records a tie-break outcome to separate
pilots for the podium; a wrong match, a cleared pending tie elsewhere in the
field, or a mis-numbered outcome would publish wrong places with every test
green.

## Before starting

- Re-verify each premise against the tree (kanban rule 8); file:line citations
  are from 2026-10-27.
- Confirm tie-break rule values with `fai-rules` before writing example tests.
- For item 3, ask the owner whether to strengthen the property or record the
  narrowing in the completed story's successor (completed stories are not
  edited).
- A test that exposes a real defect becomes a fix — raise it with the owner.
