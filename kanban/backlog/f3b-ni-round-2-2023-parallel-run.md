# Story stub - F3B NI Round 2 2023 (NZ master comp 118) parity and parallel run

**Real oracle held (2026-11-24):** `gliderscore/oracle-reports/F3B NI Round2 - Overall Results R1-R4.csv` is GliderScore's own report for this comp; it matches the persisted best-per-cell scores for all 11 pilots and shows pilot 102's round 3 group 6 flight not counting. It is gitignored: copy it into the fixture as `overall-results-transcript.csv` when this story is built (skill `gs-oracle-from-report` step 5), which makes the oracle `gs-report-transcript`, not `proxy-gs-report`.

**Unblocked 2026-11-25:** the dummy story landed the fixture `tests/GliderscoreFixtures/f3b-nz-ni-round-2/` (extract slice, transcript, `gs-report-transcript` oracle, parity replay green with pilot 102's group 6 row replayed as a dummy). What is left is the parallel run against `20-f3b.json` and its ledger, and a product-owner review of this story. The `Fixture` and `oracle` steps below are done.

**Parked 2026-11-24 (owner):** blocked on `kanban/in-progress/filler-completes-a-regular-group.md`. Pilot 102's round 3 group 6 flight is a dummy flown so lone pilot 77 has someone to normalise against; the replay cannot express a filler completing a regular group, so the draw refuses the group and the engine refuses the second round 2 Distance flight. Unblock: that story lands, then re-run the product-owner review of this one (its second make-up, pilot 152's Duration flight, is the comp 134 shape and runnable).

**Raised:** 2026-11-24 (owner: add an F3B competition with re-flight-like make-up
flights from the NZ master to the parallel-run set, in place of comp 49)

**Replaces** the stub for NZ master comp 49 ("2020 F3B NZ Nats"), which the owner
chose to swap out after its product-owner review found it unrunnable on the current
harness and engine: its round 2 Duration flights exist only as make-ups hosted in round
3 groups with no regular member, a lone pilot is drawn in round 1 Distance group 6, a
make-up is hosted before the round it counts for (a `src/` rule), and two placeholder
rows carry `OriginalRoundNo` 0. Comp 49's stub was never committed; the point to carry
forward is that a make-up in a host group whose regular rows are fewer than two can
make the replayed draw refuse.

## What

Curate NZ master comp 118, "F3B NI Round2" (GS class `F3B`, 2023-05-06, Haumoana), as a
fixture, build its oracle with `gs_report.py` (skill `gs-oracle-from-report`), run it in
parity against its own class definition, then parallel-run it against
`tools/Soarscore.SeedData/json/20-f3b.json` and land the ledger.

## Why it matters

The three F3B pairs already done carry at most one make-up flight and the penalty cases
sit in `f3b-international`. Comp 118 adds two make-up flights across two tasks (pilot 152's
Duration round 1 flown in round 2 group 3; pilot 102's Distance round 2 flown in round 3
group 6), a retired pilot, and the F3B per-task structure across a fourth round that is
partly unflown. It checks that Soarscore keys a make-up flight to the round it counts for
as GliderScore did. Serves the Organiser and Pilot (`docs/users.md`).

## Before starting

Facts measured 2026-11-24 from `gliderscore/NZContests.mdb`; re-verify (rule 8).

- Comp 118: 11 pilots, 130 `Scores` rows, 3 tasks (TaskNo 1 Duration, 2 Distance, 3 Speed),
  4 drawn rounds. Pilot 77 is `Retired`. No penalties. No row has `OriginalRoundNo` 0.
  `Drop1AtRound` 6 (does not fire: four rounds), `DropScoreOption` 0, `GroupScoreOption` 1,
  `GroupScoreDecimals` 2, `RoundOrTruncate` 0, no teams, `CompSeriesNo` "0",
  `PrelimCompNo` -1, `MergedComps` empty. `Dur`: target 600 s, `durLndg` 12, one timekeeper.
- Flown (`Updated='True'`) rows: Duration 10, 11, 10, 10 in rounds 1-4 (round 2 has one
  `Updated='False'` slot); Distance 11, 11, 12 in rounds 1-3 and none in round 4 (10
  placeholders); Speed 11, 11, 9 in rounds 1-3 (round 3 has two unflown slots) and none in
  round 4 (11 placeholders). So the scored window and the per-task last updated round
  differ by task; decide the window against `gs_report.py`'s per-task rule.
- Two make-up rows (`OriginalRoundNo` differs from `RoundNo`, `ReFlightNo` 0): Duration
  pilot 152, original round 1, flown in round 2 group 3; Distance pilot 102, original
  round 2, flown in round 3 group 6.
- **Make-up rows, corrected 2026-11-24 (review).** Only pilot 152's is a make-up. Pilot 102's
  Distance row with `OriginalRoundNo` 2 in round 3 group 6 (7 legs, normalised 437.5) is a
  second flight for a round he already flew: he also has a regular round 2 Distance row in
  group 1 (17 legs, 850), and GliderScore's best-per-original-round aggregation
  (`gs_report.py` `collapse_to_best_cells`) keeps the 850. Pilot 152 has no Duration row in
  round 1 at all, so his round 2 group 3 row counts for round 1 (452 s, 554.44) and his
  regular round 2 row (group 2, 807 s) is separate.
- **Retired pilot 77, corrected 2026-11-24.** He flew Duration rounds 1-2, Distance rounds
  1-3 and Speed rounds 1-2; Speed round 3 and 4 rows are `Updated='False'`. He has no
  Duration round 3-4 rows and no Distance round 4 row, so three flight-less synthetic slots
  would be needed (as comp 134's retired pilots).

## Review 2026-11-24 (product-owner): BLOCKED, owner decision needed

Read from `ReplayDriver.cs` and `Competition.cs`/`OpenEntry.cs`, nothing run. Comp 118 is
not replayable, in parity or parallel run, for two independent reasons:

1. **Distance round 3 group 6 is drawn as a lone pilot.** `DeriveDrawRows` keeps every
   make-up row (`OriginalRoundNo` differs from `RoundNo`) out of the realised draw, so
   group 6 prescribes `[77]` and `prescribeDraw.groupTooSmall` (`Competition.cs` ~:1724,
   a group needs at least 2 members) refuses the draw. Pilot 102 cannot be added as a
   second slot there: he is already in round 3 group 1 (`prescribeDraw.competitorRepeated`).
   The host group of pilot 152's make-up (Duration round 2 group 3) is fine: three regular
   pilots (75, 90, 94).
2. **Pilot 102's second round 2 Distance flight is refused at open.** Pass 1 opens his
   regular round 2 Distance entry; pass 3 then opens the round 3 row as an Entitled
   make-up counting for round 2, and `OpenEntryHandler` refuses it with
   `openEntry.reflightDestinationTaken` ("a make-up cannot count for a round the
   competitor also flew"). Soarscore forbids exactly the shape GliderScore stored here.

No other F3B master comp offers a clean second make-up (comp 28's is hosted before its
original round, comp 34 was rejected, comp 49 was rejected, comp 93's pilot also flew the
destination round), so comp 118's only usable make-up witness is pilot 152's, which is the
same shape as comp 134's pilot 90.

Everything else checked clean: all other groups are at least 2 (Duration 4/3/3, 4/4/3,
4/3/3, 4/3/3 plus synthetic slots; Distance pairs with one triple per round; Speed one
group of 11); pilot 152's make-up is hosted later than its destination (round 1 < 2);
landing readings 50-100 incl. 92 sit on scheme 12 / `tape-nz-f3j-side`; five flights run
1001-1004 (decay arm), none over 630 s; `Drop1AtRound` 6 never fires (at most four rounds
per task); the window is rounds 1-4 with Distance and Speed round 4 replayed as flight-less
zero cells (`excludedRounds` cannot express a per-task tail and Duration round 4 is flown).

Options put to the owner are in the review hand-off; this stub waits on that decision.
- Group sizes (regular rows): Duration 4/3/3 in rounds 1, 3 and 4 and 4/4/3 in round 2; Distance
  pairs and some triples with sparse group numbers; Speed one group of 11 per round.
- Landing scheme 12 on `tape-nz-f3j-side`, as the earlier F3B pairs.
