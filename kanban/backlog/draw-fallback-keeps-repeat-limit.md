# Story — Keep the lowest workable repeat limit when the draw search runs out of steps

**Raised:** 2026-12-10 (code review of `kanban/completed/draw-performance-improvements.md`)

## What

When a round's search runs out of its step budget, the draw fills that round with no
limit on how often two pilots have already met. It should instead keep the lowest
repeat limit that a quick greedy fill can still meet, trying the limits lowest first
before giving up on any limit.

## Why it matters

The **Contest Director** accepts or rejects a draw on whether it is fair, and a pair
flying together twice early is the first thing a pilot notices. Say 65 pilots are
drawn in groups of 5 over 16 rounds. Today round 2 already puts one pair together a
second time, although a round 2 where nobody meets twice exists (put pilot j of old
group i into new group (i+j) mod 13). By round 5 some pairs have flown together three
times. After 16 rounds the worst pairing is 3 for group sizes 5 and 6, and 5 for sizes
9 and 10. The draw is still valid and the speed target holds, but it is less fair than
it could be.

## Before starting

- Re-measure against the tree: the fallback is in `GroupCandidates.cs` and
  `RoundSearch.cs` in `src/Soarscore.Domain/Competitions/`.
- Must keep the 10 s budget of `kanban/completed/draw-performance-improvements.md` and
  the identical-draw guarantee wherever the old search finishes.
- Track: full (draw behaviour changes; corpus-affecting).
