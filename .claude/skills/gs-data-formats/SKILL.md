---
name: gs-data-formats
description: How GliderScore stores its data in the NZ master and the fixture slices (scores-raw.json) and how the harness reads it - packed mmss flight times, OriginalRoundNo vs RoundNo make-ups and dummies, Updated placeholders. Use when curating a GliderScore fixture, reading Scores rows or NZContests.mdb, or triaging a parity or parallel-run ledger difference that might be a misread value.
---

# Reading GliderScore data

Each fact names where it is verified. Re-check before relying on one for a new
comp, and add facts here only once verified the same way.

## Flight times are packed `mmss`

`Time1Mins` holds the time as entered, minutes and seconds run together, with no
conversion: `1004` is 10:04 = 604 s, and `Time1Secs` is 0. GliderScore tells the
scorer "enter the displayed time as mmss"
(`gliderscore/GliderScore_Master/GlobalFunctions_MOD.vb:1076`, display at ~:3758
rebuilds it as `100 * mins + secs`). The harness decodes it with
`ReplayDriver.DecodePackedMinutesSeconds` (`minutes * 60 + (packed - 100 * minutes)`).
Never read a `Time1Mins` value as seconds or minutes. Example: comp 118 pilot 94's
round 1 Duration `1004` is 604 s, 4 s over the 600 s target, not near the 630 s
landing cutoff.

## Which round a flight counts for

`OriginalRoundNo` is the round the flight counts for; `RoundNo` is the round whose
group hosted it. When they differ the row is a make-up (flown later) or a second
flight for a round the pilot may also have flown. GliderScore's report keeps the
highest `NormalisedScore` per pilot, original round and task
(`gs_report.py` `collapse_to_best_cells`), so a lower second row never counts.
Soarscore replays such a second row as a dummy when its host group is short (see
the glossary entry "Dummy"). Check a pilot's other rows before calling a row a
make-up.

## Placeholders and the scored window

`Updated='False'` rows are drawn slots with no flight (placeholders), not zero
scores. GliderScore's drop looks only at rounds up to the last one flagged
`Updated`; see `gs-oracle-from-report` for the scored window and `excludedRounds`.

## Retired pilots

A retired pilot has no rows after retiring, but a Soarscore draw needs every
registered pilot in every round, so the replay adds flight-less synthetic slots
(registry `replay.syntheticSlots`). They appear in the ledger as permanent
`syntheticSlot` entries and have no oracle cell.
