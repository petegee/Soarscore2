# Story — A zeroed flight takes no target in any-order tasks

**Raised:** 2026-12-05 (owner, from the plan audit of the NZ Class Q seed story)

## What

In a task of "X flights in any order" the flight times move to fill their closest
targets, so a flight that scores zero takes no target. Task A flights of 250,
200 (landed outside), 170 and 110 s against targets 240, 180, 120 and 60 score
240 + 170 + 110 = 520; today they score 240 + 0 + 120 + 60 = 420. Tasks that
require a time to be achieved before the next target (Poker, ladders) are not
affected: there a zero counts (owner, 2026-12-05).

## Why it matters

A Pilot with one flight zeroed loses points on their other flights as well,
because each is clamped to a smaller target than it should be.

## Before starting

- `FlightSelector.SelectBestN` ranks by the class's ranking metric, zeroed
  flights included (`src/Soarscore.Domain/Scoring/FlightSelector.cs`). Core
  scoring, so it applies to every any-order task of every class: check the FAI
  F3K and F5K rules and the NZ rules with `fai-rules` first.
- GliderScore disagrees with itself: the desktop F5K entry screen
  (`CalcRawScoreF5K2024`) gives a zeroed task A flight no target; the web
  version (`F5KCode.vb`) lets it take one; desktop task D stops scoring at the
  zeroed flight.
- Check the any-order seeds (F3K, F5K, the NZ F3K and F5K seeds) and the corpus
  ledgers for cells that move.
