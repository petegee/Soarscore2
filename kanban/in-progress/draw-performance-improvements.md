# Story — Draw large fields in seconds, not minutes

**Started:** 2026-12-09

**Raised:** 2026-12-09 (owner, from the tech-debt review: the two draw-speed items)

## What

Drawing a phase for a large field finishes quickly at every field size and group size
the product supports (up to about 65 pilots, 16 rounds, groups of 2 to 5). The draw
the Contest Director gets is the same fair draw as today; only the wait changes.

## Why it matters

The **Contest Director** (and the Organiser setting up the event) draws the rounds
before the contest and re-draws when they reject one. Today a 30-pilot, 1-round F3B
draw takes about 68 s, and a 65-pilot, 16-round F3B draw did not finish in 3 minutes.
A 65-pilot draw in groups of 5 takes about 26 s for a single task-round, groups of 4
about 12 s. A draw that appears to hang at the field is a draw nobody trusts, and
re-drawing is part of the fairness story (`docs/users.md`: reject and re-draw).
The cost grows with every pilot added, and fly-off draws will add more draws on top.

The cause is the same in both tech-debt items: `PhaseDraw.CandidateGroups` builds every
k-subset of the unplaced pilots for each group, then scores and sorts all of them.

## Before starting

- Premises re-checked 2026-12-09: `CandidateGroups`/`Combinations` in
  `src/Soarscore.Domain/Competitions/PhaseDraw.cs` enumerate every k-subset; the F3B
  seed test draws in full only up to `DrawnFieldLimit = 16` and checks 17 to 65 through
  `ResolveSchedule` alone. The timings above are the tech-debt notes' own measurements;
  WI-1 re-measures them.
- Cross-referenced 2026-12-09: no conflict with `docs/users.md` (reject and re-draw
  stays), the NFRs, the rules (a draw's fairness rules are unchanged) or
  `deferred-decisions.md`. No new concept: no glossary, class-diagram or `docs/`
  change.
- Out of scope: flyoff-phase draws (`kanban/backlog/flyoff-draw-and-scoring.md`).

## Decisions (owner, 2026-12-09)

**Track:** standard — a behaviour-preserving change to one decide-side function; tests
sit alongside the code. **Corpus-affecting:** yes (the draw), so the full GliderScore
corpus runs locally.

- **D1. Same draw, byte for byte.** For any field, group sizes, history, protected
  pairs and back-to-back constraint, the faster search returns exactly the groups the
  current search returns (same order within and between groups). Example: today a
  30-pilot F3B field drawn in 3 groups of 10 gets groups A, B, C; after this story it
  gets the same A, B, C, in seconds.
- **D2. Fast enough means:** a 65-pilot, 16-round draw finishes in under 10 s on a
  laptop, for every group size from 2 to 5.

## Test plan

**Track:** standard. **Corpus-affecting:** yes.

- **Invariants:**
  - The draw is identical to the reference draw: for any field, group sizes, pairing
    history, protected pairs and back-to-back boundary, the new search returns exactly
    what the current search returns (the current search is kept in the test project as
    the reference for fields small enough to run it).
  - The draw is deterministic: the same inputs always give the same groups.
  - Every drawn round places each non-withdrawn pilot exactly once, in groups of the
    requested sizes.
  - No group holds a pilot who was in the previous round's last group, where the
    back-to-back rule applies and the field allows it.
  - A group never holds more protected pairs than the violation budget allows.
  - No pair of pilots meets more often than the lowest ceiling the field allows (the
    ceiling-escalation result is unchanged).
- **Scenarios** (by feature file, all existing and unchanged — they must still pass on
  both stores):
  - `AcceptingTheDraw.feature`: "A CD reviews the drawn groups and accepts the draw";
    "A rejected draw is redrawn after a latecomer registers, then accepted".
  - `DrawingADummy.feature`: "The same draw gives the same dummy pilot".
  - New, in `AcceptingTheDraw.feature`: "A full F3B field of 65 pilots draws in
    seconds" (65 pilots, 16 rounds, asserts the draw completes within the D2 budget and
    places every pilot in every round).
- **Timing guard:** one test per group size 2 to 5 draws 65 pilots over 16 rounds and
  fails above the D2 budget with generous headroom for slow CI machines. It is tagged
  so it can be excluded from the fast loop.

## Work items

- **WI-1.** Measure the current draw at the D2 grid (65 pilots; groups of 2 to 5; 1 and
  16 rounds), record the numbers in the story, and keep the current search in the test
  project as the reference implementation.
- **WI-2.** Speed up the search so every grid point meets D2 and the identical-draw
  property (D1) holds against the reference. Behaviour, ranking and tie-breaks are
  unchanged.
- **WI-3.** Restore the full-draw check across the whole 17-to-65 range in
  `F3BSeedMinimumAndPenaltyTests` (remove the `DrawnFieldLimit` cut-off), and add the
  timing guard and the 65-pilot scenario.
- **WI-4.** Delete the two draw-speed items from `kanban/tech-debt.md`.

## Acceptance criteria

- A 65-pilot, 16-round draw completes in under 10 s for group sizes 2, 3, 4 and 5
  (timing guard test).
- For every generated input the new draw equals the reference draw (property test).
- `F3BSeedMinimumAndPenaltyTests` draws in full for every field from 1 to 65 pilots.
- The existing draw scenarios pass unchanged on SQLite and PostgreSQL, and the full
  GliderScore corpus is unchanged.
- The two draw-speed items are gone from `kanban/tech-debt.md`.
