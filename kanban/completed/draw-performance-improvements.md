# Story — Draw large fields in seconds, not minutes

**Started:** 2026-12-09

**Raised:** 2026-12-09 (owner, from the tech-debt review: the two draw-speed items)

## What

Drawing a phase for a large field finishes quickly at every field size and group size
the product supports (up to about 65 pilots, 16 rounds, groups of 2 to 10). The draw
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

- **D1. Same draw, byte for byte, wherever today's search finishes.** For any field,
  group sizes, history, protected pairs and back-to-back constraint where today's search
  finishes within the reference time limit, the faster search returns exactly the groups
  the current search returns: same members, same order within and between groups, same
  ordinals and dummy flyers (group ids are fresh each draw and never compared). The
  reference time limit is 5 s per generated case. Example:
  a 30-pilot F3B field drawn in 3 groups of 10 gets the same three groups as today, in
  seconds. Beyond a fixed search budget, the new search stops trying to prove that no
  repeat-free round exists and allows the repeat pairing sooner, so in those slow cases
  the draw may differ from today's; it is still a valid draw (every pilot once per round, groups of the requested sizes), but it may repeat pairings earlier than the search would. The budget is a
  count of search steps, never time, so the same inputs give the same draw on every
  machine; WI-2 sets its value from WI-1's measurements and records it in this story.
  The identical-draw property fails if the new search exhausts its budget on a case the
  reference finished within 5 s, which forces the budget to be large enough.
- **D2. Fast enough means:** 65 pilots over 16 rounds for every group size from 2 to 10,
  and a full 16-round F3B draw (48 task-rounds), each finish in under 10 s on a laptop.

*Corrections 2026-12-09 (re-audit, owner approved): the search budget is a step count
with the reference limit at 5 s per case; the per-group-size check draws 16 rounds.*

*Corrections 2026-12-09 (plan audit, owner approved): D1 narrowed to "where today's
search finishes" because proving no repeat-free round exists is slow for groups of 3 or
more; D2 widened from groups 2 to 5 to 2 to 10 because F3B Task C needs 8 or more per
group; "16 rounds" means 16 F3B rounds, 48 task-rounds.*

## Test plan

**Track:** standard. **Corpus-affecting:** yes.

- **Invariants** (generator ranges: field 2 to 30, group size 2 to 10, 1 to 6
  task-rounds, protected pairs on and off, back-to-back on and off, dummy setting
  Off/Fill/Drawn):
  - Identical to the reference: wherever the reference search finishes within the
    reference time limit, the new search returns the same competitor-id partitions, and
    for the dummy overload the same ordinals and dummy flyers (never group ids). The
    current search is kept in the test project as the reference.
  - Deterministic: the same inputs always give the same groups.
  - Where the new search finishes within its budget, each task-round's worst pairing is
    the lowest any partition of that task-round can reach, given the earlier
    task-rounds (checked by brute force on small fields).
  - Each task-round has at most v protected pairs together, where v is the smallest
    per-round cap that works for every task-round in the phase.
  - Where the new search finishes within its budget, the first group of a task-round
    holds nobody from the previous task-round's last group, whenever some partition with that first group exists within the current
    protection budget and repeat ceiling; otherwise the search falls back as today.
  - Past the search budget the draw is still valid: every pilot placed once in groups of
    the requested sizes.
  - The existing placement, back-to-back, protection and dummy properties in
    `PhaseDrawPropertyTests`, `DrawProtectionPropertyTests`,
    `MultiTaskDrawPropertyTests` and `DummyDrawPropertyTests` stay unchanged and pass.
- **Scenarios** (by feature file; existing ones unchanged and passing on both stores):
  - `AcceptingTheDraw.feature`: "A CD reviews the drawn groups and accepts the draw";
    "A rejected draw is redrawn after a latecomer registers, then accepted".
  - `DrawingADummy.feature`: "The same draw gives the same dummy pilot".
  - New, in `AcceptingTheDraw.feature`: "A full F3B field of 65 pilots is drawn for 16
    rounds and every pilot is placed in every round" (no time assertion).
- **Timing guard:** one Domain test per group size 2 to 10 (65 pilots, 16 rounds) and one
  for the 16-round F3B draw, each failing above the D2 budget with headroom for slow CI machines. Tagged
  `Trait("Category", "Timing")` and excluded from the developer fast loop; the full gate
  runs them.

## Work items

- **WI-1.** Measure the current draw on the D2 grid (65 pilots; group sizes 2 to 10;
  1 and 16 rounds; 16 F3B rounds), recording "stopped after 5 minutes" where the old
  search does not finish, and where the time goes (listing candidates versus failed
  searches). Keep the current search in the test project as the reference. Checkpoint:
  if failed searches dominate at a grid point, the search-budget fallback (D1) is what
  meets D2 there.
- **WI-2.** Speed up the search so every grid point meets D2 and the identical-draw
  invariant holds against the reference wherever the reference finishes. Candidates are
  produced in rank order rather than built and sorted; dead ends are remembered; a fixed
  search budget bounds the repeat-free proof. Ranking and tie-breaks are unchanged. No
  solver package enters Domain (BCL only). Rewrite any comment on a line changed to meet
  the code-comment rules; update `kanban/tech-debt.md`'s `PhaseDraw` parameter-count
  entry if the rewrite moves or removes that site.
- **WI-3.** In `F3BSeedMinimumAndPenaltyTests`, remove the `DrawnFieldLimit` cut-off so
  the full-draw check runs 2 to 65 pilots, tagged `Timing`; add the timing guards and the
  65-pilot scenario; add `Category!=Timing` to the fast-loop filter in
  `.claude/skills/developer/SKILL.md`.
- **WI-4.** Delete the two draw-speed items from `kanban/tech-debt.md`.

## Measurements and search budget (WI-1, WI-2)

Before: the old search, 65 pilots, back-to-back prevention off (the product default; the
allowed setting is within a factor of two), a pilot field drawn once each, stopped after 5 minutes.

| Group size | 1 round | 16 rounds |
|---|---|---|
| 2 | 0.3 s | stopped after 5 minutes |
| 3 | 2.4 s | stopped after 5 minutes |
| 4 | 28 s | stopped after 5 minutes |
| 5 | 56 s | stopped after 5 minutes |
| 6 to 10 | stopped after 5 minutes | stopped after 5 minutes |
| 16 F3B rounds (48 task-rounds) | | stopped after 5 minutes |

Where the time goes: at every 1-round point that finishes, all of it is listing candidates
(the first candidate works, so there are no failed searches); at 6 to 10 the first group's
candidate list alone (C(65,6) = 82 million subsets and up) never finishes. Over 16 rounds failed
searches dominate: size 2 made 114 million of them in 5 minutes, the F3B draw 83 thousand, and
each failed search re-lists its candidates. Failed searches are therefore what the search budget
bounds.

After: 65 pilots over 16 rounds finish in 0.2 to 1.3 s (release build, slowest at group sizes 2
and 3) and the 16-round F3B draw in 0.4 s; the timing guards run the debug build in 1 to 3 s.

Search budget: one round may spend 25 million search steps (a step is one pilot considered
for a group) proving which repeat ceiling works; past that the round stops proving and, at the
top ceiling (which constrains no repeats), builds each remaining group pilot by pilot, adding
whoever has the fewest protected pairs, then the lowest worst and total of resulting pairings,
then field order. Each search that runs out halves the allowance for the next, down
to 250 thousand. With back-to-back prevention a round may search twice (the avoid attempt, then
its fallback without it), each with its own allowance; both can run out, halving twice and
counting twice in the exhausted-rounds tally, so a phase never pays the full budget more
than a few times. Every case the old search finished within 5 s needed at most about 1.1
million steps (largest seen over 2000 generated cases and a grid of 24 to 30 pilots in groups of
3 to 7), so the budget was first set at 10 million. A later random case needed 12.3 million steps
(16 pilots, back-to-back prevention on, groups of 6, 6 and 4) while the reference still finished in 5 s,
so the budget is now 25 million, about twice that case. Rounds typically need under a million steps.

## Acceptance criteria

- 65 pilots over 16 rounds finish in under 10 s for every group size 2 to 10, and a 16-round F3B draw
  (48 task-rounds) finishes in under 10 s (timing guards).
- Wherever the reference search finishes, the new draw equals it (property test).
- `F3BSeedMinimumAndPenaltyTests` draws in full for every field from 2 to 65 pilots.
- The existing draw scenarios and properties pass unchanged on SQLite and PostgreSQL,
  and the full GliderScore corpus is unchanged.
- The two draw-speed items are gone from `kanban/tech-debt.md`.
