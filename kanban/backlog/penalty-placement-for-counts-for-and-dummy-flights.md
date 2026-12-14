# Story — Place a penalty by where its score lands, for re-flights and dummy flights

**Raised:** 2026-12-14 (code review of the penalty-list placement story)

## What

In the penalty list, a penalty on an entry is placed on the task-round that
entry was flown in and on the pilot who flew it. Two kinds of entry do not land
there: a re-flight that counts for another round, and a dummy flight. Place
those penalties where their effect lands, or mark them so a results grid can
tell.

## Why it matters

Pilots and the Contest Director read the grid to see why a score is lower.

- **Re-flight:** Sam's round-3 flight is re-flown in round 4 and counts for
  round 3. A flight penalty on the re-flight reads task-round 4, so the note
  sits in Sam's round-4 cell. The score it changed is his round-3 one.
- **Dummy flight:** Tama flies the dummy slot in group B and gets a flight
  penalty. The row names Tama at her own task-round, so the note sits under
  Tama's real result, which the penalty does not affect.

## Before starting

- Premises to re-verify (kanban rule 8): an entry records which round it counts
  for (`CountsForRoundOrdinal`) and a dummy label (`DummyLabel`) in its opening
  event; `EntrySummary` does not carry either; the handler already reads each
  entry stream.
- **Owner questions:** for a counts-for re-flight, report the round it counts
  for, or both rounds? For a dummy flight, drop the row, or keep it and mark it
  as a dummy flight?
- Depends on the penalty-placement story (competitor id and task-round on each
  row) having landed.
