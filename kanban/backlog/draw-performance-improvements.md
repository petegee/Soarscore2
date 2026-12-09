# Story — Draw large fields in seconds, not minutes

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
  re-measure before setting a target.
- **Owner question (for refinement):** must the new search pick *exactly* the groups it
  picks today (same field, same draw, byte for byte), or is any draw equally fair
  acceptable? Recommended: exactly the same. The current ranking (worst pairing, then
  sum, then field order) is documented as deterministic, and identical output lets the
  existing draw tests and the GliderScore corpus prove nothing changed.
- **Owner question (for refinement):** what is fast enough? Recommended: a 65-pilot,
  16-round draw under 10 s on a laptop, for every group size from 2 to 5.
- On completion, delete the two draw-speed items and the "no full-draw check above 16
  pilots" note from `kanban/tech-debt.md`.
- Corpus-affecting (the draw): the full GliderScore corpus runs locally.
